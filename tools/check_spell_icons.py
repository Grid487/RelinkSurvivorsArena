"""Check the ability icons the overlay decodes at run time (Ui/SpellIconSheet.cs) against GBFRDataTools and Pillow.
Reads the user's Relink installation; writes only to .cache. Requires Pillow and NumPy.
"""
from pathlib import Path
import subprocess
import re
import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
GAME = PROJECT.parents[2]
TOOL = GAME / "mods/GBFRDataTools.exe/net9.0/GBFRDataTools.exe"
CACHE = PROJECT / ".cache/icons"
SIZE = 64
SPRITES = re.findall(r'"(cmn_icablt_\w+)", // (.+)', (PROJECT / "Ui/SpellIconSheet.cs").read_text(encoding="utf-8"))

def command(*args):
    result = subprocess.run([str(TOOL), *map(str,args)], capture_output=True, text=True)
    if result.returncode:
        raise RuntimeError(result.stdout + result.stderr)

def extract(rel):
    path = CACHE / rel
    if not path.is_file():
        command("extract", "-i", GAME/"data.i", "-o", CACHE, "-f", rel)
    if not path.is_file():
        raise FileNotFoundError(path)
    return path

def main():
    CACHE.mkdir(parents=True, exist_ok=True)
    meta = extract("ui/atlas/common_icon_ability.tex.texb")
    texture = extract("ui/fhd/atlas/common_icon_ability.wtb")
    yaml = CACHE/"ability.yaml"
    dds = CACHE/"ability.dds"
    if not yaml.is_file():
        command("b-convert", "-i", meta, "-o", yaml)
    if not dds.is_file():
        command("tex-to-dds", "-i", texture, "-o", dds)
    records = {}
    for match in re.finditer(r"- Name: (\S+)\s+Rect: [^\n]+\s+Border: [^\n]+\s+Padding: [^\n]+\s+Uv: ([^\n]+)", yaml.read_text(encoding="utf-8")):
        records[match[1]] = tuple(float(v.strip()) for v in match[2].split(","))
    atlas = Image.open(dds).convert("RGBA")
    assert atlas.size == (4096,2048), atlas.size
    built = CACHE / "runtime.rgba"
    run = subprocess.run(["dotnet", "run", "-c", "Release", "--project", str(PROJECT / "tools/uipreview"), "--",
                          "--spell-icons", str(built)], capture_output=True, text=True, cwd=PROJECT)
    assert run.returncode == 0, run.stdout + run.stderr
    runtime = np.frombuffer(built.read_bytes(), np.uint8).reshape(SIZE, SIZE * len(SPRITES), 4).astype(np.float32)
    worst = 0
    for index,(key,name) in enumerate(SPRITES):
        u0,v0,u1,v1 = records[key]
        assert 0 <= u0 < u1 <= 1 and 0 <= v0 < v1 <= 1, key
        # Relink .tex.texb UVs use bottom-up V (v=0 at bottom, v=1 at top); PIL crop is top-down.
        rect = (
            round(u0 * atlas.width),
            round((1.0 - v1) * atlas.height),
            round(u1 * atlas.width),
            round((1.0 - v0) * atlas.height),
        )
        tile = atlas.crop(rect)
        assert tile.getbbox() and tile.width > 16 and tile.height > 16, key
        # Reference: the same reduction done by Pillow in floating point, on premultiplied colour.
        texels = np.asarray(tile, np.float32)
        shrink = lambda plane: np.asarray(Image.fromarray(plane).resize((SIZE, SIZE), Image.Resampling.LANCZOS))
        opacity = np.clip(shrink(texels[..., 3]), 0, 255)
        colour = np.stack([shrink(texels[..., c] * texels[..., 3] / 255) for c in range(3)], -1)
        colour = np.minimum(np.clip(colour, 0, None), opacity[..., None])
        icon = runtime[:, index * SIZE:(index + 1) * SIZE]
        worst = max(worst, abs(icon[..., 3] - opacity).max(), abs(icon[..., :3] * icon[..., 3:] / 255 - colour).max())
        tile = Image.fromarray(icon.astype(np.uint8))
        # Validate centered Relink diamond shape: opaque center, full diamond area, transparent outer corners.
        alpha = tile.getchannel("A")
        opaque_total = sum(1 for a in alpha.tobytes() if a > 20)
        center_alpha = alpha.crop((SIZE // 4, SIZE // 4, SIZE * 3 // 4, SIZE * 3 // 4)).tobytes()
        opaque_center = sum(1 for a in center_alpha if a > 20)
        corners = [alpha.getpixel(pt) for pt in ((0, 0), (tile.width - 1, 0), (0, tile.height - 1), (tile.width - 1, tile.height - 1))]
        assert opaque_center >= len(center_alpha) * 0.80, f"{key}: center not opaque ({opaque_center}/{len(center_alpha)})"
        assert opaque_total >= SIZE * SIZE * 0.35, f"{key}: icon coverage too low ({opaque_total}/{SIZE*SIZE})"
        assert all(c < 16 for c in corners), f"{key}: corners not transparent ({corners}); possible UV misalignment"
    assert worst < 1.5, f"runtime icons differ from the reference by up to {worst:.1f} of 255"
    print(f"PASS {len(SPRITES)} ability icons decoded at run time are within {worst:.1f} of 255 of the reference ({run.stdout.strip().splitlines()[-1]})")

if __name__=="__main__":
    main()
