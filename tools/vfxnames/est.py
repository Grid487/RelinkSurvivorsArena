"""Parser for Granblue Fantasy: Relink ``.est`` effect containers.

The format is PlatinumGames' EST container (same family as NieR:Automata /
Bayonetta).  Everything below was measured on real files, not guessed; the
numbers come from ``python tools/vfxnames/census.py`` (see
``research/est_census.md``).

Layout (all integers little-endian)::

    header          <4s7I>   magic b"EFF\\0", record_count, record_table_offset,
                             chunk_table_offset, data_offset, chunk_size,
                             chunks_per_record, reserved
    record_table            record_count * u32   file offset of each record payload
    chunk_table             record_count * chunks_per_record entries of chunk_size
                            bytes, record major; each entry is
                            <I4sII> = (unknown, tag, size, offset)
                            where ``offset`` is relative to THAT record's base
    payloads                per record, contiguous, in entry order; the last
                            payload ends exactly at EOF

Measured invariants (446-file sample, 0 exceptions; see the census):
``chunk_size == 16``, ``chunks_per_record == 28``, ``reserved == 0``,
per-entry ``unknown == 0``,
``data_offset == chunk_table_offset + record_count * chunks_per_record * chunk_size``,
record bases ascending, payloads contiguous and flush with EOF, and the bytes
between the record table and the chunk table are zero padding (0..12 bytes).

Public API (frozen; other workers import this)::

    parse(path) -> Effect
    Effect.path, Effect.records
    Record.index, Record.chunks, Record.part_type, Record.fwk_mode,
    Record.fwk_target
    sub_effects(effect) -> list[int]
    iter_est_files(root) -> iterator of paths
    read_i16(chunk_bytes, off)

Malformed input never gets skipped: :class:`ParseError` carries the file path,
a reason, the first 32 header bytes and, where it applies, the record index and
the offending chunk.
"""

from __future__ import annotations

import os
import struct
from dataclasses import dataclass, field
from typing import Dict, Iterator, List, Optional, Tuple

__all__ = [
    "MAGIC",
    "HEADER_SIZE",
    "CHUNK_SIZE",
    "CHUNKS_PER_RECORD",
    "CHUNK_STRUCT",
    "SPAWN_PART_TYPE",
    "SPAWN_FWK_MODE",
    "ParseError",
    "Header",
    "ChunkEntry",
    "Record",
    "Effect",
    "parse",
    "parse_bytes",
    "sub_effects",
    "iter_est_files",
    "read_i16",
    "try_read_i16",
    "read_u16",
    "read_u32",
    "read_f32",
]

MAGIC = b"EFF\0"
HEADER_STRUCT = struct.Struct("<4s7I")
HEADER_SIZE = HEADER_STRUCT.size          # 32
CHUNK_STRUCT = struct.Struct("<I4sII")    # unknown, tag, size, offset
CHUNK_SIZE = CHUNK_STRUCT.size            # 16
CHUNKS_PER_RECORD = 28                    # measured on every file so far

#: ``part_type`` of a record that only spawns another effect (cEsp02).
SPAWN_PART_TYPE = 2
#: ``fwk_mode`` of the verified cEsp02 spawn rule.
SPAWN_FWK_MODE = 2

EST_SUFFIX = ".est"

#: Sanity ceiling so a corrupt header cannot make us loop for hours.
_MAX_RECORDS = 100_000
_MAX_CHUNKS_PER_RECORD = 4096


class ParseError(Exception):
    """A ``.est`` file that does not follow the container layout.

    Attributes
    ----------
    path, reason, header : the file, what is wrong, and its first 32 bytes
    record_index, chunk_tag, offset : filled in for chunk-level problems
    """

    def __init__(
        self,
        path: str,
        reason: str,
        header: bytes = b"",
        record_index: Optional[int] = None,
        chunk_tag: Optional[str] = None,
        offset: Optional[int] = None,
    ) -> None:
        self.path = path
        self.reason = reason
        self.header = bytes(header[:HEADER_SIZE])
        self.record_index = record_index
        self.chunk_tag = chunk_tag
        self.offset = offset
        detail = ""
        if record_index is not None:
            detail += f" record={record_index}"
        if chunk_tag is not None:
            detail += f" tag={chunk_tag!r}"
        if offset is not None:
            detail += f" offset={offset}"
        self.detail = detail.strip()
        message = f"{path}: {reason}{(' [' + self.detail + ']') if detail else ''}"
        message += f" (header: {self.header.hex()})"
        super().__init__(message)

    @property
    def header_hex(self) -> str:
        return self.header.hex()


@dataclass(frozen=True)
class Header:
    """The 32-byte container header, decoded."""

    magic: bytes
    record_count: int
    record_table_offset: int
    chunk_table_offset: int
    data_offset: int
    chunk_size: int
    chunks_per_record: int
    reserved: int

    @property
    def record_table_end(self) -> int:
        return self.record_table_offset + 4 * self.record_count

    @property
    def chunk_table_end(self) -> int:
        return (
            self.chunk_table_offset
            + self.record_count * self.chunks_per_record * self.chunk_size
        )


@dataclass(frozen=True)
class ChunkEntry:
    """One chunk-table entry (16 bytes).  ``offset`` is record-relative."""

    index: int          # slot in the record's chunk table
    tag: str            # 4 characters, verbatim (some end in a space)
    size: int
    offset: int
    unknown: int

    def __str__(self) -> str:  # pragma: no cover - diagnostics only
        return (
            f"[{self.index}] {self.tag!r} size={self.size} "
            f"offset={self.offset} unknown={self.unknown}"
        )


@dataclass
class Record:
    """One effect record (a layer of the effect)."""

    index: int
    base: int                                   # file offset of the payload
    end: int                                    # exclusive end of the payload
    chunks: Dict[str, bytes] = field(default_factory=dict)
    part_type: int = -1
    fwk_mode: int = -1
    fwk_target: int = -1
    entries: Tuple[ChunkEntry, ...] = ()
    duplicate_tags: Tuple[str, ...] = ()

    @property
    def span(self) -> int:
        """Bytes of payload owned by this record."""
        return self.end - self.base

    @property
    def tags(self) -> Tuple[str, ...]:
        return tuple(c.tag for c in self.entries if c.size > 0)

    def has(self, tag: str) -> bool:
        return tag in self.chunks

    def get(self, tag: str) -> bytes:
        """Chunk bytes, tolerant of the tag being given without its padding."""
        try:
            return self.chunks[tag]
        except KeyError:
            pass
        padded = tag.ljust(4) if len(tag) < 4 else tag
        return self.chunks[padded]

    def chunk_offset(self, tag: str) -> Optional[int]:
        """File offset of ``tag``'s payload, or ``None`` when absent/empty."""
        for entry in self.entries:
            if entry.tag == tag and entry.size > 0:
                return self.base + entry.offset
        return None


@dataclass
class Effect:
    """One parsed ``.est`` file."""

    path: str
    header: Header
    records: List[Record] = field(default_factory=list)
    file_size: int = 0

    @property
    def record_count(self) -> int:
        return len(self.records)

    @property
    def chunks_per_record(self) -> int:
        return self.header.chunks_per_record

    def __len__(self) -> int:
        return len(self.records)

    def __iter__(self) -> Iterator[Record]:
        return iter(self.records)


# --------------------------------------------------------------------------
# small field helpers
# --------------------------------------------------------------------------


def read_i16(chunk_bytes: bytes, off: int) -> int:
    """Little-endian signed 16-bit read.  Raises ``IndexError`` when short."""
    return struct.unpack_from("<h", chunk_bytes, off)[0]


def try_read_i16(chunk_bytes: bytes, off: int) -> int:
    """Like :func:`read_i16` but returns ``-1`` when the bytes are missing."""
    if len(chunk_bytes) < off + 2:
        return -1
    return struct.unpack_from("<h", chunk_bytes, off)[0]


def read_u16(chunk_bytes: bytes, off: int) -> int:
    return struct.unpack_from("<H", chunk_bytes, off)[0]


def read_u32(chunk_bytes: bytes, off: int) -> int:
    return struct.unpack_from("<I", chunk_bytes, off)[0]


def read_f32(chunk_bytes: bytes, off: int) -> float:
    return struct.unpack_from("<f", chunk_bytes, off)[0]


# --------------------------------------------------------------------------
# parsing
# --------------------------------------------------------------------------


def parse(path: str) -> Effect:
    """Parse one ``.est`` file.  Raises :class:`ParseError` if it is malformed."""
    try:
        with open(path, "rb") as handle:
            data = handle.read()
    except OSError as exc:
        raise ParseError(path, f"cannot read file ({exc.__class__.__name__}: {exc})") from exc
    return parse_bytes(data, path)


def parse_bytes(data: bytes, path: str = "<bytes>") -> Effect:
    """Parse ``.est`` bytes that were already read from ``path``."""
    size = len(data)
    if size < HEADER_SIZE:
        raise ParseError(
            path,
            f"file is shorter than the {HEADER_SIZE}-byte header ({size} bytes)",
            data,
        )
    (
        magic,
        record_count,
        record_table_offset,
        chunk_table_offset,
        data_offset,
        chunk_size,
        chunks_per_record,
        reserved,
    ) = HEADER_STRUCT.unpack_from(data, 0)

    if magic != MAGIC:
        raise ParseError(path, f"bad magic {magic!r}, expected {MAGIC!r}", data)
    if chunk_size != CHUNK_SIZE:
        raise ParseError(
            path, f"chunk size is {chunk_size}, expected {CHUNK_SIZE}", data
        )
    if record_count > _MAX_RECORDS:
        raise ParseError(path, f"implausible record count {record_count}", data)
    if chunks_per_record > _MAX_CHUNKS_PER_RECORD:
        raise ParseError(
            path, f"implausible chunks-per-record {chunks_per_record}", data
        )

    header = Header(
        magic=magic,
        record_count=record_count,
        record_table_offset=record_table_offset,
        chunk_table_offset=chunk_table_offset,
        data_offset=data_offset,
        chunk_size=chunk_size,
        chunks_per_record=chunks_per_record,
        reserved=reserved,
    )

    if header.record_table_end > size:
        raise ParseError(
            path,
            f"record table ends at {header.record_table_end}, past EOF ({size})",
            data,
        )
    if header.chunk_table_end > size:
        raise ParseError(
            path,
            f"chunk table ends at {header.chunk_table_end}, past EOF ({size})",
            data,
        )

    bases: List[int] = []
    if record_count:
        bases = list(struct.unpack_from("<%dI" % record_count, data, record_table_offset))
    previous = HEADER_SIZE
    for index, base in enumerate(bases):
        if base < HEADER_SIZE:
            raise ParseError(
                path,
                f"record base {base} is inside the {HEADER_SIZE}-byte header",
                data,
                record_index=index,
                offset=base,
            )
        if base > size:
            raise ParseError(
                path,
                f"record base {base} is past EOF ({size})",
                data,
                record_index=index,
                offset=base,
            )
        if base < previous:
            raise ParseError(
                path,
                f"record base {base} is not ascending (previous {previous})",
                data,
                record_index=index,
                offset=base,
            )
        previous = base

    effect = Effect(path=path, header=header, records=[], file_size=size)
    entry_size = chunk_size

    for index, base in enumerate(bases):
        end = bases[index + 1] if index + 1 < len(bases) else size
        record = Record(index=index, base=base, end=end)
        chunks: Dict[str, bytes] = {}
        duplicates: List[str] = []
        entries: List[ChunkEntry] = []
        table_base = chunk_table_offset + index * chunks_per_record * entry_size

        for slot in range(chunks_per_record):
            unknown, tag_bytes, chunk_len, chunk_off = CHUNK_STRUCT.unpack_from(
                data, table_base + slot * entry_size
            )
            tag = tag_bytes.decode("latin-1")
            entries.append(
                ChunkEntry(
                    index=slot, tag=tag, size=chunk_len, offset=chunk_off, unknown=unknown
                )
            )
            if chunk_len == 0:
                continue
            chunk_end = base + chunk_off + chunk_len
            if chunk_off + chunk_len > end - base:
                raise ParseError(
                    path,
                    (
                        f"chunk runs past its record: record payload is "
                        f"{base}..{end}, chunk payload is {base + chunk_off}..{chunk_end}"
                    ),
                    data,
                    record_index=index,
                    chunk_tag=tag,
                    offset=chunk_off,
                )
            if chunk_end > size:
                raise ParseError(
                    path,
                    f"chunk ends at {chunk_end}, past EOF ({size})",
                    data,
                    record_index=index,
                    chunk_tag=tag,
                    offset=chunk_off,
                )
            if tag in chunks:
                duplicates.append(tag)
                continue
            chunks[tag] = data[base + chunk_off : chunk_end]

        record.chunks = chunks
        record.duplicate_tags = tuple(duplicates)
        record.entries = tuple(entries)
        record.part_type = try_read_i16(chunks.get("PART", b""), 0)
        fwk = chunks.get("FWK ", b"")
        record.fwk_mode = try_read_i16(fwk, 2)
        record.fwk_target = try_read_i16(fwk, 4)
        effect.records.append(record)

    return effect


def sub_effects(effect: Effect) -> List[int]:
    """Effect ids this effect spawns from the same bank, in first-seen order.

    Verified rule: a record whose ``part_type`` is 2 (cEsp02) and whose
    ``fwk_mode`` is 2 spawns effect ``int16(FWK+4)`` from the same bank.
    """
    spawned: List[int] = []
    for record in effect.records:
        if (
            record.part_type == SPAWN_PART_TYPE
            and record.fwk_mode == SPAWN_FWK_MODE
            and record.fwk_target >= 0
            and record.fwk_target not in spawned
        ):
            spawned.append(record.fwk_target)
    return spawned


def iter_est_files(root: str) -> Iterator[str]:
    """Yield every ``.est`` file under ``root`` in a deterministic order."""
    root = os.fspath(root)
    if os.path.isfile(root):
        if root.lower().endswith(EST_SUFFIX):
            yield root
        return
    for dirpath, dirnames, filenames in os.walk(root):
        dirnames.sort()
        for name in sorted(filenames):
            if name.lower().endswith(EST_SUFFIX):
                yield os.path.join(dirpath, name)
