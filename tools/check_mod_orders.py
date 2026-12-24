#!/usr/bin/env python3
"""Check what the game would be served with Survivors alone and beside its sibling mods, in every load order.

tools/packcheck runs the installed GBFR Mod Manager's own code with the real mod folders. This script then reads the
served files with a separate parser: every row another mod or the game provides must be unchanged and in place, and the
only additions must be the Survivors rows, once. Nothing outside .cache/mod-orders is written.
Usage: check_mod_orders.py [Survivors mod folder; default: build]
"""

from concurrent.futures import ThreadPoolExecutor
from itertools import permutations
from pathlib import Path
import shutil
import struct
import subprocess
import sys

from msgpack_lite import dumps, loads

PROJECT = Path(__file__).resolve().parents[1]
GAME = PROJECT.parents[2]
MODS = GAME / "mods/Reloaded/Mods"
OUT = PROJECT / ".cache/mod-orders"
SURVIVORS = "gbfr.chaos.survivors"
FOLDER = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else PROJECT / "build"
SIBLINGS = {"gbfr.chaos.heroes": "Skyfarer Arena", "gbfr.playable.bossgallanza": "Playable Bosses"}
TABLES = {  # row size, quest id offset, rows added
    "quest_baseinfo_ex_data.tbl": (112, 84, 1), "infomation_quest.tbl": (4, 0, 1), "quest_bgm_table.tbl": (64, 8, 1),
    "quest_overkill_table.tbl": (64, 60, 1), "loading_lot.tbl": (36, 8, 2),
}
NEW_TEXT = ["TXT_QR_40A332", "TXT_QO_40A332", "TXT_QT_SURVIVE_40A332"]
sys.path.insert(0, str(PROJECT / "tools"))
from mastery_effects import VARIANTS  # noqa: E402


def bxm(raw):
    """Binary XML as nested (name, attributes, children)."""
    nodes, count, size = struct.unpack_from(">HHI", raw, 8)
    data = 16 + nodes * 8
    text = data + count * 4
    assert raw[:4] == b"BXM\0" and len(raw) == text + size

    def string(offset):
        return None if offset == 0xFFFF else raw[text + offset:raw.index(b"\0", text + offset)].decode()

    def pair(index):
        return tuple(string(o) for o in struct.unpack_from(">HH", raw, data + index * 4))

    def node(index):
        children, first, attributes, entry = struct.unpack_from(">4H", raw, 16 + index * 8)
        return (*pair(entry), [pair(entry + 1 + i) for i in range(attributes)], [node(first + i) for i in range(children)])
    # A leaf points past its siblings; the game may walk them that way.
    est = struct.unpack_from(">4H", raw, 16 + struct.unpack_from(">4H", raw, 16)[1] * 8)
    assert all(struct.unpack_from(">4H", raw, 16 + i * 8)[:2] == (0, est[0] + est[1]) for i in range(est[1], est[1] + est[0]))
    return node(0)


def rows(path, raw):
    """The file as a list of (key, content), plus everything around the list."""
    name = path.rsplit("/", 1)[-1]
    if name in TABLES:
        size, at, _ = TABLES[name]
        count = struct.unpack_from("<I", raw)[0]
        assert len(raw) == 8 + count * size
        body = [raw[i:i + size] for i in range(8, len(raw), size)]
        return [(struct.unpack_from("<I", row, at)[0], row) for row in body], raw[4:8]
    if name.endswith(".bxm"):
        root = bxm(raw)
        (est,) = [n for n in root[3] if n[0] == "est"]
        return [(int(dict(n[2])["id"]), n) for n in est[3]], (root[:3], est[:3], len(root[3]))
    doc = loads(raw)
    assert dumps(doc) == raw
    if name == "baseinfofolderlist.msg":
        return [(str(e["folderName"]), dumps(e)) for e in doc["FolderList"]], list(doc.keys())
    return [(str(e["column_"]["id_hash_"]), dumps(e)) for e in doc["rows_"]], list(doc.keys())


def added(path):
    name = path.rsplit("/", 1)[-1]
    if name in TABLES:
        return [0x40A332] * TABLES[name][2]
    if name.endswith(".bxm"):
        return [new for bank, _, new in VARIANTS if bank == name[:-4]]
    return ["40a332"] if name == "baseinfofolderlist.msg" else NEW_TEXT


def scenario(order):
    folder = OUT / "+".join(order).replace("gbfr.", "")
    shutil.rmtree(folder, ignore_errors=True)
    folders = {mod: MODS / mod for mod in SIBLINGS} | {SURVIVORS: FOLDER}
    run = subprocess.run([str(PROJECT / "tools/packcheck/bin/Release/net9.0/PackCheck.exe"), str(GAME), str(folder),
                          ",".join(f"{mod}={folders[mod]}" for mod in order)], capture_output=True, text=True)
    assert run.returncode == 0, run.stdout + run.stderr
    files = sorted(p.relative_to(folder / "served").as_posix() for p in (folder / "served").rglob("*") if p.is_file())
    assert len(files) == 28, len(files)
    kept = 0
    for path in files:
        providers = [folders[mod] / "GBFR/data" / path for mod in order if mod != SURVIVORS]
        source = next((p for p in reversed(providers) if p.is_file()), folder / "original" / path)
        kept += source.is_relative_to(MODS)
        before, frame = rows(path, source.read_bytes())
        after, frame_after = rows(path, (folder / "served" / path).read_bytes())
        ours = [row for row in after if row[0] in added(path)]
        assert [key for key, _ in ours] == added(path), (order, path, "Survivors rows missing or repeated")
        assert [row for row in after if row[0] not in added(path)] == before, (order, path, "another row changed")
        assert frame == frame_after, (order, path)
        if path.endswith("baseinfofolderlist.msg"):
            assert [key for key, _ in after] == sorted((key for key, _ in after), reverse=True), (order, "registry order")
        if path.endswith("quest_bgm_table.tbl"):
            assert struct.unpack_from("<I", ours[0][1], 16)[0] == 270, (order, "stage music")
        if "gbfr.chaos.heroes" in order and (path.endswith((".tbl", "folderlist.msg")) or "/en/" in path):
            arena = {0x40A331, "40a331", "TXT_QR_40A331"}
            assert any(key in arena for key, _ in after), (order, path, "Skyfarer Arena entry lost")
    shutil.rmtree(folder)
    names = SIBLINGS | {SURVIVORS: "Survivors"}
    return f"PASS {' > '.join(names[mod] for mod in order)}: 28 files correct, {kept} built on another mod's copy"


def main():
    subprocess.run(["dotnet", "build", "-c", "Release", str(PROJECT / "tools/packcheck"), "--nologo", "-v", "q"],
                   check=True, stdout=subprocess.DEVNULL)
    present = [mod for mod in SIBLINGS if (MODS / mod / "ModConfig.json").is_file()]
    for mod in set(SIBLINGS) - set(present):
        print(f"SKIP {SIBLINGS[mod]} is not installed")
    orders = [order for size in range(1, len(present) + 2) for order in permutations([SURVIVORS, *present], size)
              if SURVIVORS in order]
    with ThreadPoolExecutor(4) as pool:
        for line in pool.map(scenario, orders):
            print(line)
    shared = {p for p in ("quest/ex/baseinfofolderlist.msg", *(f"system/table/{t}" for t in TABLES),
                          *(f"effect/{bank}.bxm" for bank, *_ in VARIANTS))}
    others = sorted({mod.name for mod in MODS.iterdir() for path in shared if (mod / "GBFR/data" / path).is_file()}
                    - {SURVIVORS, *SIBLINGS})
    print(f"Other installed mods that ship a shared file: {', '.join(others) or 'none'}")


if __name__ == "__main__":
    main()
