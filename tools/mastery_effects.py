"""Build Survivors-only EST variants from the installed Relink archive."""

from pathlib import Path
import re
import struct

from vfxnames.est import parse_bytes, read_i16, read_u16, sub_effects

QUEST_PACK = Path(__file__).resolve().parents[1] / "Run/QuestPack.cs"

# (bank, source effect, unused destination ID)
VARIANTS = (
    ("pl0600", 5323, 9323),  # final rose explosion
    ("em1801", 2021, 9021),  # magma pool only, drop 92-110f smoke blast (Fraux Insight T3)
    ("em1805", 2110, 9110),  # anchor the dragon joint to the Survivors emitter
    ("pl1400", 2051, 9051),  # first slash only
    ("em7300", 1000, 9100),  # explosion only (phase 2)
    ("em7300", 1400, 9400),  # anchor joint 4095 to the Survivors emitter
    ("em7310", 1400, 9400),  # anchor joint 4095 and cap rim emitters for 7m Vaseraga Ebon Wave
    ("em7700", 2100, 9100),  # anchor positive joints to the Survivors emitter (Maglielle Essence T3)
    ("em7700", 158, 9158),   # anchor joint 4095 to the Survivors emitter (Fraux Heel Flare)
    ("em2000", 8207, 9207),  # anchor the Gallanza joint to the Survivors emitter
    ("em7200", 2300, 9300),  # adapt Furycane's swing to Gale Sever's 0.2s Mastery timing
    ("em8401", 40, 9040),    # keep all 65 recs (preserve PART+0x14 parent links), remap r14 jid=0 -> -1; skip windup via SkipFrames=38
    ("so0300", 200, 9200),   # anchor jid=-3 records to the Survivors emitter (Proto Bahamut Union base)
    ("so0400", 200, 9200),   # anchor jid=-3/1 records to the Survivors emitter (Transcendent Blue Union evo)
)


def build_variant(bank, source_id, data):
    original = parse_bytes(data, f"{bank}/{source_id}")
    key = (bank, source_id)
    records = []
    for record in original.records:
        emif = bytearray(record.get("EMIF"))
        start = read_u16(emif, 8)
        if key == ("pl0600", 5323):
            # Starts at frame 50 and repeats every 30 frames over a 150-frame window.
            # Keep just one emission from each of its four explosion layers.
            if start != 50:
                continue
            if struct.unpack_from("<HH", emif, 8) != (50, 150) or read_u16(emif, 2) != 30:
                raise ValueError("Rosetta explosion timing changed")
            struct.pack_into("<H", emif, 2, 0)
            struct.pack_into("<HH", emif, 8, 0, 1)
        elif key == ("em1801", 2021) and start >= 92:
            # Drop the secondary 92-110f fireball/black-smoke blast so Twin Flame stays a clean magma DoT pool.
            continue
        elif key == ("pl1400", 2051) and start >= 60:
            continue
        elif key == ("em7300", 1000):
            # The impact emitters start at 60f. The two linked debris emitters
            # have the same authored group as the 60f parent (EMIF+0x12).
            if start != 60 and record.index not in (12, 13):
                continue
            struct.pack_into("<H", emif, 8, 0)
        elif key == ("em7310", 1400):
            # Cap continuous rim emitters (originally 190-200f across the 30m boss arena)
            # so new rim particles stop by frame 18 (~0.30s) before the 0.35s (~7m) cutoff
            # (live capture showed ~6.5-7m at 80ms, ~7.5-8m at 220ms, ~11.5m at 650ms).
            dur = read_u16(emif, 10)
            if dur > 18:
                struct.pack_into("<H", emif, 10, max(1, 18 - start))
        elif key == ("em7200", 2300):
            # Keep all five layers and their children. Move the 61f impact
            # forward to 10f (0.17s), inside the Mastery's 0.2s trigger window.
            struct.pack_into("<H", emif, 8, round(start * 10 / 61))

        part = bytearray(record.get("PART"))
        jid = read_i16(part, 0x12)
        if jid >= 0 or (key in (("so0300", 200), ("so0400", 200)) and jid == -3):
            struct.pack_into("<h", part, 0x12, -1)
        records.append((record, part, emif))

    expected_count = {
        ("pl0600", 5323): 4, ("pl1400", 2051): 28, ("em7300", 1000): 4,
        ("em1801", 2021): 29,
    }
    if len(records) != expected_count.get(key, original.record_count):
        raise ValueError(f"{bank}/{source_id} record layout changed ({len(records)} retained)")

    # Preserve each record's chunk table and relative offsets. Only the top-level
    # record bases change when layers are removed.
    header = original.header
    offsets_start = header.record_table_offset
    table_start = (offsets_start + 4 * len(records) + 15) & ~15
    entry_size = header.chunks_per_record * header.chunk_size
    payload_start = table_start + entry_size * len(records)
    result = bytearray(payload_start)
    struct.pack_into("<4s7I", result, 0, b"EFF\0", len(records), offsets_start,
                     table_start, payload_start, header.chunk_size, header.chunks_per_record,
                     header.reserved)
    for index, (record, part, emif) in enumerate(records):
        base = len(result)
        struct.pack_into("<I", result, offsets_start + 4 * index, base)
        old_table = header.chunk_table_offset + record.index * entry_size
        new_table = table_start + index * entry_size
        result[new_table:new_table + entry_size] = data[old_table:old_table + entry_size]
        result.extend(data[record.base:record.base + record.span])
        for tag, payload in (("PART", part), ("EMIF", emif)):
            pos = base + record.chunk_offset(tag) - record.base
            result[pos:pos + len(payload)] = payload

    variant = parse_bytes(bytes(result), f"{bank}/{source_id} Survivors variant")
    expected_children = {
        ("pl1400", 2051): [1001], ("em7200", 2300): [301, 309, 308],
        ("so0300", 200): [99, 100], ("so0400", 200): [100, 99],
    }
    if sub_effects(variant) != expected_children.get(key, []):
        raise ValueError(f"{bank}/{source_id} unexpected nested effects")
    return bytes(result)


def build_mastery_effects(source):
    """The variants under their new ids. Run/QuestPack.cs lists the same ids in effect/<bank>.bxm at startup."""
    listed = {(bank, int(source_id), int(effect_id)) for bank, source_id, effect_id in
              re.findall(r'\("(\w+)", (\d+), (\d+)\)', QUEST_PACK.read_text(encoding="utf-8"))}
    if listed != set(VARIANTS):
        raise ValueError(f"Run/QuestPack.cs and VARIANTS disagree: {sorted(listed ^ set(VARIANTS))}")
    return {f"effect/savedata/{bank}/{effect_id:04}.est":
            build_variant(bank, source_id, source(f"effect/savedata/{bank}/{source_id:04}.est"))
            for bank, source_id, effect_id in VARIANTS}
