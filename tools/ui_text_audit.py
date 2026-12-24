"""Measure every string the overlay draws: size at 1080p, contrast against its real background, clipping and overlaps.

Usage: python tools/ui_text_audit.py <preview dir> [scene filter] [--list]
Reads the `<scene>.png` and `<scene>.text.tsv` pairs tools/uipreview writes. Contrast uses the rendered pixels: the text
colour against the most common other colour behind it, so it needs no list of panel colours.
"""
import collections
import pathlib
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np
from PIL import Image

MIN_SIZE, MIN_CONTRAST = 14.0, 4.5   # Relink: 97 % of menu text is 14 px or larger; WCAG AA for small text


def lum(c):
    c = np.asarray(c, float) / 255
    c = np.where(c <= .03928, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    return c @ np.array([.2126, .7152, .0722])


def scene(args):
    png, scale_h = args
    im = np.asarray(Image.open(png).convert("RGB"), np.int16)
    H, W, _ = im.shape
    s = min(max(min(W / 1920, H / 1080), .55), 2)
    rows, out = {}, []
    for line in open(png.with_suffix("").as_posix() + ".text.tsv", encoding="utf-8-sig"):
        f = line.rstrip("\n").split("\t")
        if len(f) < 12:
            continue
        size, x, y, w, h, cx, cy, cz, cw = map(float, f[1:10])
        rows[(f[11], round(x / 3), round(y / 3))] = (size / s, x, y, x + w, y + h, (cx, cy, cz, cw), int(f[10], 16), f[11])
    items = list(rows.values())
    # a halo or bold pass: the same words drawn again within 4 px; keep the last, which is on top
    items = [t for i, t in enumerate(items) if not any(o[7] == t[7] and abs(o[1] - t[1]) < 4 * s and abs(o[2] - t[2]) < 4 * s for o in items[i + 1:])]
    for size, x0, y0, x1, y1, clip, col, text in items:
        vis = (max(x0, clip[0], 0), max(y0, clip[1], 0), min(x1, clip[2], W), min(y1, clip[3], H))
        if vis[2] - vis[0] < 2 or vis[3] - vis[1] < 2 or not text.strip():
            continue
        cut = x1 > clip[2] + 1 or x0 < clip[0] - 1 or x1 > W + 1 or x0 < -1 or y1 > H + size * .3
        a = (col >> 24) / 255
        px = im[int(vis[1]):int(vis[3]) + 1, int(vis[0]):int(vis[2]) + 1].reshape(-1, 3)
        fg = np.array([col & 255, col >> 8 & 255, col >> 16 & 255], float)
        near = np.abs(px - fg).sum(1)
        if a > .9 and (near < 45).mean() < .004:
            continue  # covered by a later panel or dimmed as a whole
        far = px[near > 60]
        ratio = 1.0
        if a > .3 and len(far) > 4:
            # the background is the brighter or darker side, whichever holds most of the box
            bg = np.median(far, 0)
            f = fg * a + bg * (1 - a)
            l0, l1 = sorted((lum(f), lum(bg)))
            ratio = (l1 + .05) / (l0 + .05)
        out.append((png.stem, round(size, 1), round(float(ratio), 2), a, cut, vis, text, f"{col & 0xffffff:06x}"))
    laps = []
    for i, p in enumerate(out):
        for q in out[i + 1:]:
            if p[6] == q[6] or len(p[6]) < 2 or len(q[6]) < 2:
                continue
            a, b = p[5], q[5]
            iw, ih = min(a[2], b[2]) - max(a[0], b[0]), min(a[3], b[3]) - max(a[1], b[1])
            if iw > 3 * s and ih > .35 * min(a[3] - a[1], b[3] - b[1]):
                laps.append((png.stem, p[6], q[6], round(iw), round(ih)))
    return out, laps


def main():
    root = pathlib.Path(sys.argv[1])
    flt = next((a for a in sys.argv[2:] if not a.startswith("-")), "")
    pngs = [p for p in sorted(root.glob("*.png")) if flt in p.stem and (root / (p.stem + ".text.tsv")).exists()]
    with ProcessPoolExecutor(6) as ex:
        res = list(ex.map(scene, [(p, 0) for p in pngs]))
    allt = [t for r in res for t in r[0]]
    words = [t for t in allt if len(t[6]) > 1]
    sizes = collections.Counter(t[1] for t in words)
    small, low = [t for t in words if t[1] < MIN_SIZE], [t for t in words if t[2] < MIN_CONTRAST and t[3] > .5]
    dots = [t for t in words if t[6].rstrip().endswith("...")]
    cut, laps = [t for t in words if t[4]], [q for r in res for q in r[1]]
    print(f"{len(pngs)} scenes, {len(words)} strings, {len(sizes)} sizes, under {MIN_SIZE:g} px: {len(small)} "
          f"({100 * len(small) / max(1, len(words)):.0f} %), contrast under {MIN_CONTRAST}: {len(low)}, cut: {len(cut)}, shortened: {len(dots)}, overlaps: {len(laps)}")
    print("sizes:", ", ".join(f"{k:g}x{v}" for k, v in sorted(sizes.items())))
    if "--list" in sys.argv:
        for name, rows in (("SMALL", sorted(small, key=lambda t: t[1])), ("LOW CONTRAST", sorted(low, key=lambda t: t[2])), ("CUT", cut), ("SHORTENED", dots)):
            seen = set()
            print("\n" + name)
            for t in rows:
                k = (t[6][:24], t[1])
                if k not in seen and len(seen) < 120:
                    seen.add(k)
                    print(f"  {t[0][:28]:28} {t[1]:5} px  {t[2]:5}:1  #{t[7][4:6]}{t[7][2:4]}{t[7][0:2]}  {t[6][:80]}")
        print("\nOVERLAPS")
        for q in laps[:150]:
            print("  ", q[0][:28].ljust(28), repr(q[1][:40]), "x", repr(q[2][:40]), q[3:])


if __name__ == "__main__":
    main()
