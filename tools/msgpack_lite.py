"""Dependency-free MessagePack reader/writer for GBFR `.msg` files.

Granblue Fantasy: Relink stores quest data (`quest/<id>/baseinfo.msg`,
`sectionlist.msg`, ...) as a raw MessagePack map of flat, `_`-suffixed keys.
The game's own writer is not available, so this tool keeps the exact wire type
of every scalar it reads: a file that is loaded and written back is
byte-identical unless a value was changed.  Values that *are* changed are
written with the smallest legal encoding for their Python type.

Usage:
  python tools/msgpack_lite.py dump   <file.msg> [--out out.json]
  python tools/msgpack_lite.py write  <file.msg> <out.json> <out.msg>
  python tools/msgpack_lite.py patch   <in.msg> <out.msg> key.path=value [...]
  python tools/msgpack_lite.py roundtrip <dir-or-file> [--limit N]

`patch` understands the flat key bags the quest files use: a path is a `/`
separated list of map keys and list indices, e.g.
  `targetList_/0/count_=101`  or  `multi_/enemyNum_/2=40`.
Values are JSON: 12, 1.5, true, null, "text".

`write` reads a JSON produced by `dump` and rebuilds a .msg.  json cannot carry
the wire-width hints, so every scalar is written minimally; that is fine for
new files and for `sectionlist.msg` experiments where the game parses values,
not bytes.
"""

from __future__ import annotations

import json
import re
import struct
import sys
from pathlib import Path


# --------------------------------------------------------------------------
# value wrappers: identical to int/str/float but remember the wire encoding
# --------------------------------------------------------------------------

class UInt(int):
    """Unsigned integer that remembers its original byte width (0 = minimal)."""

    def __new__(cls, value: int, width: int = 0):
        obj = int.__new__(cls, value)
        obj.width = width
        return obj


class Int(int):
    """Signed integer that remembers its original byte width (0 = minimal)."""

    def __new__(cls, value: int, width: int = 0):
        obj = int.__new__(cls, value)
        obj.width = width
        return obj


class Float(float):
    """Float that remembers whether it was stored as float32 or float64."""

    def __new__(cls, value: float, width: int = 64):
        obj = float.__new__(cls, value)
        obj.width = width
        return obj


class Str(str):
    """String that remembers its header family: 'fix', 8, 16 or 32."""

    def __new__(cls, value: str, family="fix"):
        obj = str.__new__(cls, value)
        obj.family = family
        return obj


class Map:
    """An ordered MessagePack map that keeps duplicate keys.

    GBFR writes some list-shaped structures as repeated keys (three `uuid`
    entries in `npcUniqueIdHash`, `rcommendedCombatPower_[0]`..`_[3]`), so a
    plain dict would silently drop data.  Lookups see the last occurrence and
    the suffix `#N` addresses the Nth one, which is also how `dump` names
    duplicates in JSON.
    """

    __slots__ = ("pairs", "width")

    def __init__(self, pairs=None, width: int = 0):
        self.pairs = list(pairs or ())
        self.width = width

    # -- addressing -------------------------------------------------------
    @staticmethod
    def _select(key):
        match = re.fullmatch(r"(.*)#(\d+)", str(key))
        if match:
            return match.group(1), int(match.group(2)) - 1
        return str(key), -1

    def __getitem__(self, key):
        name, nth = self._select(key)
        hits = [v for k, v in self.pairs if str(k) == name]
        if not hits:
            raise KeyError(key)
        try:
            return hits[nth]
        except IndexError:
            raise KeyError(key) from None

    def __setitem__(self, key, value):
        name, nth = self._select(key)
        indices = [i for i, (k, _) in enumerate(self.pairs) if str(k) == name]
        if not indices:
            self.pairs.append((Str(name), value))
            return
        index = indices[nth] if nth >= 0 else indices[-1]
        self.pairs[index] = (self.pairs[index][0], value)

    def __delitem__(self, key):
        name, _ = self._select(key)
        self.pairs = [(k, v) for k, v in self.pairs if str(k) != name]

    def __contains__(self, key):
        try:
            self[key]
        except KeyError:
            return False
        return True

    def __iter__(self):
        seen = set()
        for k, _ in self.pairs:
            name = str(k)
            if name not in seen:
                seen.add(name)
                yield name

    def __len__(self) -> int:
        return len({str(k) for k, _ in self.pairs})

    def get(self, key, default=None):
        try:
            return self[key]
        except KeyError:
            return default

    def keys(self):
        return list(iter(self))

    def values(self):
        return [self[k] for k in self]

    def items(self):
        return [(k, self[k]) for k in self]

    def raw_items(self):
        """Every pair in wire order, duplicates included."""
        return list(self.pairs)

    def __repr__(self) -> str:  # pragma: no cover - debugging aid
        return f"Map({len(self.pairs)} pairs, width={self.width})"

    def __eq__(self, other) -> bool:
        return isinstance(other, Map) and self.pairs == other.pairs


class Array(list):
    """An array that remembers whether it was written with fixarray/array16/array32."""

    def __init__(self, *args, width: int = 0):
        super().__init__(*args)
        self.width = width


class Ext:
    """An extension value (type byte + payload)."""

    __slots__ = ("type", "data", "width")

    def __init__(self, type_: int, data: bytes, width: int = 0):
        self.type = type_
        self.data = data
        self.width = width

    def __repr__(self) -> str:  # pragma: no cover - debugging aid
        return f"Ext(type={self.type}, len={len(self.data)}, width={self.width})"

    def __eq__(self, other) -> bool:
        return isinstance(other, Ext) and (self.type, self.data) == (other.type, other.data)


# --------------------------------------------------------------------------
# reader
# --------------------------------------------------------------------------

class Reader:
    def __init__(self, data: bytes):
        self.data = data
        self.pos = 0

    def take(self, n: int) -> bytes:
        if self.pos + n > len(self.data):
            raise ValueError(f"truncated at {self.pos}: wanted {n} bytes")
        chunk = self.data[self.pos:self.pos + n]
        self.pos += n
        return chunk

    def u8(self) -> int:
        return self.take(1)[0]

    def unpack(self, fmt: str):
        size = struct.calcsize(fmt)
        return struct.unpack(fmt, self.take(size))[0]

    def read(self):
        b = self.u8()
        if b <= 0x7F:                       # positive fixint
            return UInt(b, 1)
        if 0x80 <= b <= 0x8F:               # fixmap
            return self.read_map(b & 0x0F, 0)
        if 0x90 <= b <= 0x9F:               # fixarray
            return self.read_array(b & 0x0F, 0)
        if 0xA0 <= b <= 0xBF:               # fixstr
            return Str(self.take(b & 0x1F).decode("utf-8"), "fix")
        if b >= 0xE0:                       # negative fixint
            return Int(b - 0x100, 1)

        if b == 0xC0:
            return None
        if b == 0xC1:
            raise ValueError(f"0xc1 is not valid MessagePack (offset {self.pos - 1})")
        if b == 0xC2:
            return False
        if b == 0xC3:
            return True
        if b == 0xC4:
            return self.take(self.u8())
        if b == 0xC5:
            return self.take(self.unpack(">H"))
        if b == 0xC6:
            return self.take(self.unpack(">I"))
        if b == 0xC7:
            n = self.u8()
            return Ext(self.u8(), self.take(n), 8)
        if b == 0xC8:
            n = self.unpack(">H")
            return Ext(self.u8(), self.take(n), 16)
        if b == 0xC9:
            n = self.unpack(">I")
            return Ext(self.u8(), self.take(n), 32)
        if b == 0xCA:
            return Float(self.unpack(">f"), 32)
        if b == 0xCB:
            return Float(self.unpack(">d"), 64)
        if b == 0xCC:
            return UInt(self.u8(), 1)
        if b == 0xCD:
            return UInt(self.unpack(">H"), 2)
        if b == 0xCE:
            return UInt(self.unpack(">I"), 4)
        if b == 0xCF:
            return UInt(self.unpack(">Q"), 8)
        if b == 0xD0:
            return Int(self.unpack(">b"), 1)
        if b == 0xD1:
            return Int(self.unpack(">h"), 2)
        if b == 0xD2:
            return Int(self.unpack(">i"), 4)
        if b == 0xD3:
            return Int(self.unpack(">q"), 8)
        if b == 0xD4:
            return Ext(self.u8(), self.take(1), 1)
        if b == 0xD5:
            return Ext(self.u8(), self.take(2), 2)
        if b == 0xD6:
            return Ext(self.u8(), self.take(4), 4)
        if b == 0xD7:
            return Ext(self.u8(), self.take(8), 8)
        if b == 0xD8:
            return Ext(self.u8(), self.take(16), 16)
        if b == 0xD9:
            return Str(self.take(self.u8()).decode("utf-8"), 8)
        if b == 0xDA:
            return Str(self.take(self.unpack(">H")).decode("utf-8"), 16)
        if b == 0xDB:
            return Str(self.take(self.unpack(">I")).decode("utf-8"), 32)
        if b == 0xDC:
            return self.read_array(self.unpack(">H"), 16)
        if b == 0xDD:
            return self.read_array(self.unpack(">I"), 32)
        if b == 0xDE:
            return self.read_map(self.unpack(">H"), 16)
        if b == 0xDF:
            return self.read_map(self.unpack(">I"), 32)
        raise ValueError(f"unhandled byte 0x{b:02x} at {self.pos - 1}")

    def read_map(self, n: int, width: int = 0) -> Map:
        pairs = []
        for _ in range(n):
            key = self.read()
            if not isinstance(key, str):
                key = Str(str(key))
            pairs.append((key, self.read()))
        return Map(pairs, width=width)

    def read_array(self, n: int, width: int = 0) -> Array:
        return Array((self.read() for _ in range(n)), width=width)


def loads(data: bytes):
    root = Reader(data).read()
    return root


# --------------------------------------------------------------------------
# writer
# --------------------------------------------------------------------------

def _pack_str(value: str, family) -> bytes:
    raw = value.encode("utf-8")
    n = len(raw)
    fam = family if family in ("fix", 8, 16, 32) else None
    if fam == "fix" and n < 32:
        return bytes([0xA0 | n]) + raw
    if fam == 8 and n < 0x100:
        return b"\xd9" + bytes([n]) + raw
    if fam == 16 and n < 0x10000:
        return b"\xda" + struct.pack(">H", n) + raw
    if fam == 32:
        return b"\xdb" + struct.pack(">I", n) + raw
    # minimal encoding
    if n < 32:
        return bytes([0xA0 | n]) + raw
    if n < 0x100:
        return b"\xd9" + bytes([n]) + raw
    if n < 0x10000:
        return b"\xda" + struct.pack(">H", n) + raw
    return b"\xdb" + struct.pack(">I", n) + raw


def _pack_int(value: int) -> bytes:
    width = getattr(value, "width", 0)
    unsigned = isinstance(value, UInt)
    if unsigned:
        if width == 1 and 0 <= value <= 0x7F:
            return bytes([value])
        if width == 1 and 0x80 <= value <= 0xFF:
            return b"\xcc" + bytes([value])
        if width == 2 and 0 <= value <= 0xFFFF:
            return b"\xcd" + struct.pack(">H", value)
        if width == 4 and 0 <= value <= 0xFFFFFFFF:
            return b"\xce" + struct.pack(">I", value)
        if width == 8 and 0 <= value <= 0xFFFFFFFFFFFFFFFF:
            return b"\xcf" + struct.pack(">Q", value)
    else:
        if width == 1 and -32 <= value <= -1:
            return bytes([value & 0xFF])
        if width == 1 and -0x80 <= value <= 0x7F:
            return b"\xd0" + struct.pack(">b", value)
        if width == 2 and -0x8000 <= value <= 0x7FFF:
            return b"\xd1" + struct.pack(">h", value)
        if width == 4 and -0x80000000 <= value <= 0x7FFFFFFF:
            return b"\xd2" + struct.pack(">i", value)
        if width == 8 and -0x8000000000000000 <= value <= 0x7FFFFFFFFFFFFFFF:
            return b"\xd3" + struct.pack(">q", value)
    # minimal encoding for plain/tweaked values
    if 0 <= value <= 0x7F:
        return bytes([value])
    if -32 <= value < 0:
        return bytes([value & 0xFF])
    if 0 <= value <= 0xFF:
        return b"\xcc" + bytes([value])
    if 0 <= value <= 0xFFFF:
        return b"\xcd" + struct.pack(">H", value)
    if 0 <= value <= 0xFFFFFFFF:
        return b"\xce" + struct.pack(">I", value)
    if 0 <= value:
        return b"\xcf" + struct.pack(">Q", value)
    if -0x80 <= value:
        return b"\xd0" + struct.pack(">b", value)
    if -0x8000 <= value:
        return b"\xd1" + struct.pack(">h", value)
    if -0x80000000 <= value:
        return b"\xd2" + struct.pack(">i", value)
    return b"\xd3" + struct.pack(">q", value)


def _pack(obj) -> bytes:
    if obj is None:
        return b"\xc0"
    if obj is True:
        return b"\xc3"
    if obj is False:
        return b"\xc2"
    if isinstance(obj, Ext):
        n = len(obj.data)
        head = b""
        if obj.width == 1 and n == 1:
            head = b"\xd4"
        elif obj.width == 2 and n == 2:
            head = b"\xd5"
        elif obj.width == 4 and n == 4:
            head = b"\xd6"
        elif obj.width == 8 and n == 8:
            head = b"\xd7"
        elif obj.width == 16 and n == 16:
            head = b"\xd8"
        elif obj.width == 8:
            head = b"\xc7" + bytes([n])
        elif obj.width == 16:
            head = b"\xc8" + struct.pack(">H", n)
        elif obj.width == 32:
            head = b"\xc9" + struct.pack(">I", n)
        else:
            if n in (1, 2, 4, 8, 16):
                head = bytes([0xD4 + {1: 0, 2: 1, 4: 2, 8: 3, 16: 4}[n]])
            elif n < 0x100:
                head = b"\xc7" + bytes([n])
            elif n < 0x10000:
                head = b"\xc8" + struct.pack(">H", n)
            else:
                head = b"\xc9" + struct.pack(">I", n)
        return head + bytes([obj.type & 0xFF]) + obj.data
    if isinstance(obj, float):
        width = getattr(obj, "width", 64)
        if width == 32:
            return b"\xca" + struct.pack(">f", obj)
        return b"\xcb" + struct.pack(">d", obj)
    if isinstance(obj, bool):
        return b"\xc3" if obj else b"\xc2"
    if isinstance(obj, int):
        return _pack_int(obj)
    if isinstance(obj, str):
        return _pack_str(obj, getattr(obj, "family", None))
    if isinstance(obj, (bytes, bytearray)):
        n = len(obj)
        if n < 0x100:
            return b"\xc4" + bytes([n]) + bytes(obj)
        if n < 0x10000:
            return b"\xc5" + struct.pack(">H", n) + bytes(obj)
        return b"\xc6" + struct.pack(">I", n) + bytes(obj)
    if isinstance(obj, Map):
        n = len(obj.pairs)
        hint = obj.width
        if hint == 32:
            head = b"\xdf" + struct.pack(">I", n)
        elif hint == 16:
            head = b"\xde" + struct.pack(">H", n)
        elif hint == 0 and n < 16:
            head = bytes([0x80 | n])
        elif n < 0x10000:
            head = b"\xde" + struct.pack(">H", n)
        else:
            head = b"\xdf" + struct.pack(">I", n)
        body = bytearray()
        for key, value in obj.pairs:
            body += _pack_str(str(key), getattr(key, "family", None))
            body += _pack(value)
        return head + bytes(body)
    if isinstance(obj, (list, tuple)):
        n = len(obj)
        hint = getattr(obj, "width", 0)
        if hint == 32:
            head = b"\xdd" + struct.pack(">I", n)
        elif hint == 16:
            head = b"\xdc" + struct.pack(">H", n)
        elif hint == 0 and n < 16:
            head = bytes([0x90 | n])
        elif n < 0x10000:
            head = b"\xdc" + struct.pack(">H", n)
        else:
            head = b"\xdd" + struct.pack(">I", n)
        return head + b"".join(_pack(v) for v in obj)
    if isinstance(obj, dict):
        n = len(obj)
        hint = getattr(obj, "width", 0)
        if hint == 32:
            head = b"\xdf" + struct.pack(">I", n)
        elif hint == 16:
            head = b"\xde" + struct.pack(">H", n)
        elif hint == 0 and n < 16:
            head = bytes([0x80 | n])
        elif n < 0x10000:
            head = b"\xde" + struct.pack(">H", n)
        else:
            head = b"\xdf" + struct.pack(">I", n)
        body = bytearray()
        for key, value in obj.items():
            body += _pack_str(str(key), getattr(key, "family", None))
            body += _pack(value)
        return head + bytes(body)
    raise TypeError(f"cannot pack {type(obj)!r}")


def dumps(obj) -> bytes:
    return _pack(obj)


# --------------------------------------------------------------------------
# json bridge
# --------------------------------------------------------------------------

def to_json_value(obj):
    """Plain JSON value, losing wire-width hints (bytes/ext become hex tags).

    Duplicate map keys are written as `key`, `key#2`, `key#3` ... so that no
    data is lost and `patch` can address them.
    """
    if isinstance(obj, Map):
        out = {}
        counts = {}
        for key, value in obj.pairs:
            name = str(key)
            counts[name] = counts.get(name, 0) + 1
            labelled = name if counts[name] == 1 else f"{name}#{counts[name]}"
            out[labelled] = to_json_value(value)
        return out
    if isinstance(obj, dict):
        return {str(k): to_json_value(v) for k, v in obj.items()}
    if isinstance(obj, list):
        return [to_json_value(v) for v in obj]
    if isinstance(obj, Ext):
        return {"__ext__": obj.type, "hex": obj.data.hex()}
    if isinstance(obj, (bytes, bytearray)):
        return {"__bin__": bytes(obj).hex()}
    if isinstance(obj, float):
        return float(obj)
    if isinstance(obj, bool):
        return obj
    if isinstance(obj, int):
        return int(obj)
    if isinstance(obj, str):
        return str(obj)
    return obj


def from_json_value(obj):
    """Rebuild packable values from JSON in GBFR style (map32/array32 headers)."""
    if isinstance(obj, dict):
        if "__ext__" in obj:
            return Ext(int(obj["__ext__"]), bytes.fromhex(obj["hex"]))
        if "__bin__" in obj:
            return bytes.fromhex(obj["__bin__"])
        out = Map(width=32)
        for k, v in obj.items():
            name = re.sub(r"#\d+$", "", str(k))
            out.pairs.append((Str(name), from_json_value(v)))
        return out
    if isinstance(obj, list):
        return Array((from_json_value(v) for v in obj), width=32)
    if isinstance(obj, str):
        return Str(obj)
    if isinstance(obj, bool) or obj is None:
        return obj
    if isinstance(obj, int):
        return UInt(obj) if obj >= 0 else Int(obj)
    if isinstance(obj, float):
        return Float(obj, 64)
    return obj


# --------------------------------------------------------------------------
# path patching
# --------------------------------------------------------------------------

def _parse_scalar(text: str):
    try:
        return json.loads(text)
    except json.JSONDecodeError:
        return text


def set_path(root, path: str, value):
    parts = [p for p in path.replace("\\", "/").split("/") if p != ""]
    node = root
    for raw in parts[:-1]:
        node = node[int(raw)] if isinstance(node, list) else node[raw]
    last = parts[-1]
    key = int(last) if isinstance(node, list) else last
    old = node[key]
    if isinstance(old, float) and isinstance(value, (int, float)):
        value = Float(value, getattr(old, "width", 64))
    elif isinstance(old, int) and not isinstance(old, bool) and isinstance(value, (int, float)) and not isinstance(value, float):
        value = UInt(value, 0) if isinstance(old, UInt) else Int(value, 0)
    elif isinstance(old, str) and not isinstance(old, str):
        # GBFR quest bags store their scalars as text: 1 -> "1", true -> "true"
        if isinstance(value, bool):
            value = Str("true" if value else "false")
        else:
            value = Str(str(value))
    elif isinstance(value, str):
        value = Str(value)
    node[key] = value
    return old


# --------------------------------------------------------------------------
# cli
# --------------------------------------------------------------------------

def cmd_dump(path: Path, out: Path | None):
    obj = loads(path.read_bytes())
    text = json.dumps(to_json_value(obj), indent=1, ensure_ascii=False)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    if out is None:
        print(text)
    else:
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(text, encoding="utf-8")
        print(f"{path} -> {out} ({len(text)} bytes)")
    return obj


def cmd_write(src_json: Path, out: Path):
    obj = from_json_value(json.loads(src_json.read_text(encoding="utf-8")))
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(dumps(obj))
    print(f"{src_json} -> {out} ({out.stat().st_size} bytes)")


def cmd_patch(src: Path, out: Path, assignments: list[str]):
    obj = loads(src.read_bytes())
    for item in assignments:
        if "=" not in item:
            raise SystemExit(f"bad assignment (need path=value): {item}")
        path, _, raw = item.partition("=")
        old = set_path(obj, path.strip(), _parse_scalar(raw.strip()))
        print(f"{path.strip()}: {old!r} -> {_parse_scalar(raw.strip())!r}")
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(dumps(obj))
    print(f"{src} -> {out} ({out.stat().st_size} bytes)")


def cmd_roundtrip(target: Path, limit: int):
    files = [target] if target.is_file() else sorted(target.rglob("*.msg"))
    files = files[:limit] if limit else files
    bad = []
    same = 0
    for path in files:
        raw = path.read_bytes()
        try:
            again = dumps(loads(raw))
        except Exception as exc:  # noqa: BLE001 - report, do not stop
            bad.append((path, f"error: {exc}"))
            continue
        if again == raw:
            same += 1
        else:
            diff = next((i for i, (a, b) in enumerate(zip(raw, again)) if a != b), min(len(raw), len(again)))
            bad.append((path, f"differs at {diff} ({len(raw)} -> {len(again)} bytes)"))
    print(f"byte-identical: {same}/{len(files)}")
    for path, why in bad[:20]:
        print(f"  {path}: {why}")
    if len(bad) > 20:
        print(f"  ... and {len(bad) - 20} more")
    return 0 if not bad else 1


def main(argv: list[str]) -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    if len(argv) < 2:
        print(__doc__)
        return 2
    cmd = argv[1]
    args = argv[2:]
    if cmd == "dump":
        if not args:
            raise SystemExit("dump needs a .msg file")
        out = None
        if "--out" in args:
            i = args.index("--out")
            out = Path(args[i + 1])
            args = args[:i] + args[i + 2:]
        cmd_dump(Path(args[0]), out)
        return 0
    if cmd == "write":
        cmd_write(Path(args[0]), Path(args[1]))
        return 0
    if cmd == "patch":
        cmd_patch(Path(args[0]), Path(args[1]), args[2:])
        return 0
    if cmd == "roundtrip":
        limit = 0
        if "--limit" in args:
            i = args.index("--limit")
            limit = int(args[i + 1])
            args = args[:i] + args[i + 2:]
        return cmd_roundtrip(Path(args[0]), limit)
    raise SystemExit(f"unknown command {cmd}")


if __name__ == "__main__":
    sys.exit(main(sys.argv))
