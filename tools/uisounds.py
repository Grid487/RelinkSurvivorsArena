"""Catalogue Relink's own UI sound events: name, bank, audio files, length and loudness.

Read-only on the game. Names come from the game's `ui_system.msg`/`ui_battle.msg` and the UI prefabs, which reference sounds
as "ui_system,<source>,<trigger>"; the Wwise event is `ui_system_<source>_<trigger>` and its ID is FNV-1 of the lower-case
name. Only names whose ID is a real event in a UI bank are listed. Needs numpy and vgmstream-cli.

Usage: python tools/uisounds.py <vgmstream-cli.exe> <outDir>
Writes <outDir>/ui_sounds.tsv and <outDir>/wav/<mediaId>.wav (local analysis only; never shipped).
"""
import collections
import concurrent.futures as cf
import pathlib
import re
import struct
import subprocess
import sys
import wave

import numpy as np

ROOT = pathlib.Path(__file__).resolve().parents[1]
BANKS = ROOT.parents[2] / "data/sound/SE"
SOFT = ROOT / ".cache/dopamine_audit/sound/softcall"
PREFABS = ROOT.parent / "UI_Asset_Library/raw/ui/layouts"
SOUND, NODES = 2, {2, 5, 6, 7, 9}


def fnv(s):
    h = 2166136261
    for c in s.lower().encode():
        h = (h * 16777619 & 0xFFFFFFFF) ^ c
    return h


def read_banks():
    objs, media = {}, {}
    for f in sorted(BANKS.glob("ui*.bnk")):
        b, o, didx, data = f.read_bytes(), 0, [], 0
        while o < len(b):
            tag, sz = b[o:o + 4], struct.unpack_from("<I", b, o + 4)[0]
            d = o + 8
            if tag == b"DIDX":
                didx = [struct.unpack_from("<III", b, d + 12 * k) for k in range(sz // 12)]
            elif tag == b"DATA":
                data = d
            elif tag == b"HIRC":
                q = d + 4
                for _ in range(struct.unpack_from("<I", b, d)[0]):
                    s, i = struct.unpack_from("<II", b, q + 1)
                    objs.setdefault(i, (b[q], b[q + 9:q + 5 + s], f.name))
                    q += 5 + s
            o += 8 + sz
        for i, a, n in didx:
            media.setdefault(i, b[data + a:data + a + n])
    return objs, media


def graph(objs):
    """child lists by DirectParentID: the first container id referenced inside each node's own data."""
    boxes = {i for i, (t, _, _) in objs.items() if t in NODES - {SOUND}}
    kids = collections.defaultdict(list)
    for i, (t, d, _) in objs.items():
        if t in NODES:
            for k in range(0, len(d) - 3):
                p = struct.unpack_from("<I", d, k)[0]
                if p in boxes and p != i:
                    kids[p].append(i)
                    break
    return kids


def sounds_of(event, objs, kids):
    d, out, kinds = objs[event][1], [], []
    for k in range(d[0]):
        a = objs.get(struct.unpack_from("<I", d, 1 + 4 * k)[0])
        if not a:
            continue
        kind, target = struct.unpack_from("<HI", a[1], 0)
        kinds.append(f"{kind:04x}")
        if kind >> 8 != 4:
            continue
        todo, seen = [target], set()
        while todo:
            n = todo.pop()
            if n in seen or n not in objs:
                continue
            seen.add(n)
            if objs[n][0] == SOUND:
                out.append(struct.unpack_from("<I", objs[n][1], 5)[0])
            todo += kids[n]
    return sorted(set(out)), kinds


def names():
    sources, triggers, direct = set(), set(), set()
    for f in ("ui_system", "ui_battle", "ui_main"):
        for t, n in re.findall(rb"(SourceType|TriggerType|CommonName)\xdf\x00\x00\x00\x01\xa5name_[\xa0-\xbf]([A-Za-z0-9_]+?)(?=[\xa0-\xbf][A-Z]|$)", (SOFT / f"{f}.msg").read_bytes()):
            (triggers if t == b"TriggerType" else sources).add(n.decode())
    for p in PREFABS.rglob("*.prfb"):
        for m in re.findall(rb"(ui_[a-z]+),([A-Za-z0-9_]+),([A-Za-z0-9_]+)", p.read_bytes()):
            m = [x.decode() for x in m]
            direct.add("_".join(m))
            sources.add(m[1]), triggers.add(m[2])
    return direct | {f"{o}_{s}_{t}" for o in ("ui_system", "ui_battle", "ui_main") for s in sources for t in triggers}, direct


def measure(path):
    with wave.open(str(path)) as w:
        n, ch, sr = w.getnframes(), w.getnchannels(), w.getframerate()
        x = np.frombuffer(w.readframes(n), "<i2").reshape(-1, ch).astype(float) / 32768
    e = (x ** 2).mean(1)
    hop = max(1, sr // 100)
    r = np.sqrt(np.convolve(e, np.ones(hop * 5) / (hop * 5), "same")[::hop] + 1e-12)   # 50 ms RMS
    top = r.max()
    loud = np.nonzero(r > top * 0.1)[0]
    X = np.abs(np.fft.rfft(x.mean(1))) ** 2
    fr = np.fft.rfftfreq(len(x), 1 / sr)
    return dict(sec=n / sr, body=(loud[-1] + 1) / 100 if len(loud) else 0, peakAt=int(r.argmax()) / 100,
                rms=20 * np.log10(top + 1e-9), peak=20 * np.log10(np.abs(x).max() + 1e-9),
                bright=float((X * fr).sum() / (X.sum() + 1e-12)))


def main():
    cli, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    (out / "wav").mkdir(parents=True, exist_ok=True)
    objs, media = read_banks()
    kids = graph(objs)
    events = {i for i, o in objs.items() if o[0] == 4}
    cand, direct = names()
    named = {}
    for n in sorted(cand):
        if fnv(n) in events:
            named.setdefault(fnv(n), n)
    print(f"events {len(events)}, named {len(named)}; prefab references {len(direct)}, "
          f"of which in UI banks {sum(fnv(n) in events for n in direct)}")

    def decode(i):
        wav = out / f"wav/{i}.wav"
        if not wav.exists():
            wem = out / f"wav/{i}.wem"
            wem.write_bytes(media[i])
            subprocess.run([str(cli), "-i", "-o", str(wav), str(wem)], capture_output=True)
            wem.unlink()
        return i, measure(wav) if wav.exists() else None

    with cf.ThreadPoolExecutor(6) as ex:
        info = dict(ex.map(decode, media))
    print(f"media {len(media)}, decoded {sum(v is not None for v in info.values())}")
    rows = []
    for i, n in sorted(named.items(), key=lambda kv: kv[1]):
        ids, kinds = sounds_of(i, objs, kids)
        m = [info[k] for k in ids if info.get(k)]
        g = lambda k, f: f"{f(v[k] for v in m):.2f}" if m else ""
        rows.append([n, str(i), objs[i][2], "yes" if n in direct else "", ",".join(kinds), str(len(ids)), g("sec", max), g("body", max),
                     g("peakAt", max), g("rms", max), g("peak", max), g("bright", max), ",".join(map(str, ids[:8]))])
    head = "event id bank in_prefab actions sounds sec body_s peak_at_s rms50_db peak_db brightness_hz media".split()
    (out / "ui_sounds.tsv").write_text("\n".join("\t".join(r) for r in [head] + rows) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
