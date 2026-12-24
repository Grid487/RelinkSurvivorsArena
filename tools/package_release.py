#!/usr/bin/env python3
"""Build and check the Nexus zip. Usage: python tools/package_release.py [--final]

Ships exactly the files in ALLOWED, taken from the build and docs/ and never from the installed mod folder, which holds the
player's progress. Then extracts the zip into an empty folder and tests that copy. The zip is reproducible: --final only
drops "-rcN" from its name, so the release has the same SHA-256 as the candidate that was play-tested.
"""

import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import zipfile

PROJECT = Path(__file__).resolve().parents[1]
GAME = PROJECT.parents[2]
RUNTIME = PROJECT / "bin/Release/net9.0"
MOD = "gbfr.chaos.survivors"
CANDIDATE = 1

ALLOWED = {
    **{name: RUNTIME / name for name in (
        "gbfr.chaos.survivors.dll", "gbfr.chaos.survivors.deps.json", "ImGui.NET.dll", "cimgui.dll",
        "Reloaded.Hooks.Definitions.dll", "Reloaded.Hooks.ReloadedII.Interfaces.dll", "ModConfig.json",
        "survivors.config.json")},
    "README.txt": PROJECT / "docs/README_RELEASE.txt",
    "THIRD_PARTY_NOTICES.txt": PROJECT / "docs/THIRD_PARTY_NOTICES.txt",
    "licenses/LGPL-3.0.txt": PROJECT / "docs/licenses/LGPL-3.0.txt",
    "licenses/GPL-3.0.txt": PROJECT / "docs/licenses/GPL-3.0.txt",
    **{f"GBFR/data/{path}": PROJECT / "build/GBFR/data" / path for path in (
        "layout/p701/placement_multi_40a332.scene.msg",
        "quest/ex/40a332/baseinfo.msg", "quest/ex/40a332/sectionlist.msg",
        "system/fsm/quest/quest_40a332_0_ex_fsm_ingame.msg",
        "effect/savedata/em1801/9021.est", "effect/savedata/em1805/9110.est", "effect/savedata/em2000/9207.est",
        "effect/savedata/em7200/9300.est", "effect/savedata/em7300/9100.est", "effect/savedata/em7300/9400.est",
        "effect/savedata/em7310/9400.est", "effect/savedata/em7700/9100.est", "effect/savedata/em7700/9158.est",
        "effect/savedata/em8401/9040.est", "effect/savedata/pl0600/9323.est", "effect/savedata/pl1400/9051.est",
        "effect/savedata/so0300/9200.est", "effect/savedata/so0400/9200.est")},
}


def run(*command, ok=lambda text: True):
    result = subprocess.run([str(c) for c in command], capture_output=True, text=True, encoding="utf-8", cwd=PROJECT)
    text = result.stdout + result.stderr
    if result.returncode or not ok(text):
        raise SystemExit(f"FAIL {' '.join(map(str, command))}\n{text[-3000:]}")
    return [line for line in text.splitlines() if line.strip()]


def private_words():
    email = subprocess.run(["git", "config", "user.email"], capture_output=True, text=True, cwd=PROJECT).stdout.strip()
    return [w for w in (os.environ.get("USERNAME", ""), email, email.split("@")[0], "SteamLibrary") if len(w) > 3]


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--final", action="store_true", help="drop -rcN from the name, after the live checklist has passed")
    final = parser.parse_args().final

    for output in (RUNTIME, PROJECT / "obj/Release"):   # nothing old may slip into the package
        shutil.rmtree(output, ignore_errors=True)
    run("dotnet", "build", PROJECT / "gbfr.chaos.survivors.csproj", "-c", "Release", "--nologo", ok=lambda t: "0 Warning(s)" in t)
    with ThreadPoolExecutor() as pool:
        for job in [pool.submit(run, "dotnet", "build", PROJECT / "tests/RunChecks.csproj", "-c", "Release", "--nologo"),
                    pool.submit(run, sys.executable, PROJECT / "tools/build_quest.py", "--check")]:
            job.result()

    version = json.loads(ALLOWED["ModConfig.json"].read_text(encoding="utf-8"))["ModVersion"]
    files = {f"{MOD}/{name}": source.read_bytes() for name, source in sorted(ALLOWED.items())}
    built = {f.relative_to(PROJECT / "build").as_posix() for f in (PROJECT / "build/GBFR").rglob("*") if f.is_file()}
    assert built == {name for name in ALLOWED if name.startswith("GBFR/")}, "The generated files are not the listed ones"
    notices = files[f"{MOD}/THIRD_PARTY_NOTICES.txt"].decode()
    for name in built:
        assert name in notices, f"{name} is made from game data but not listed in THIRD_PARTY_NOTICES.txt"
    assert version in files[f"{MOD}/README.txt"].decode()
    for name, data in files.items():
        for word in private_words():
            for form in (word.lower().encode(), word.lower().encode("utf-16-le")):
                assert form not in data.lower(), f"{name} contains private text"

    folder = PROJECT / "release"
    folder.mkdir(exist_ok=True)
    target = folder / f"RelinkSurvivorsArena-{version}{'' if final else f'-rc{CANDIDATE}'}.zip"
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as z:
        for name, data in files.items():
            entry = zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            entry.external_attr = 0o644 << 16
            z.writestr(entry, data)
    digest = hashlib.sha256(target.read_bytes()).hexdigest().upper()

    # Test what a player gets, not the build folder. One copy stays untouched; the first launch writes into the other.
    empty = PROJECT / ".cache/release-check"
    shutil.rmtree(empty, ignore_errors=True)
    for copy in ("clean", "played"):
        with zipfile.ZipFile(target) as z:
            z.extractall(empty / copy)
    clean, played = empty / "clean" / MOD, empty / "played" / MOD
    found = {f.relative_to(empty / "clean").as_posix(): f.read_bytes() for f in (empty / "clean").rglob("*") if f.is_file()}
    assert found == files, "The extracted zip differs from the list"
    print(f"PASS extracted copy holds exactly the {len(files)} listed files")
    checks = PROJECT / "tests/bin/Release/net9.0/RunChecks.dll"
    with ThreadPoolExecutor() as pool:
        jobs = [pool.submit(run, "dotnet", checks, "--attack-bindings", clean / f"{MOD}.dll", GAME / "granblue_fantasy_relink.exe"),
                pool.submit(run, "dotnet", checks, "--first-launch", played, PROJECT / "lib/Reloaded.Mod.Interfaces.dll"),
                pool.submit(run, sys.executable, PROJECT / "tools/check_mod_orders.py", clean)]
        bindings, first, orders = (job.result() for job in jobs)
    assert not any(line.startswith("FAIL") for line in bindings)
    print(f"PASS native bindings {sum(line.startswith('PASS') for line in bindings)} of {len(bindings)}, from the extracted DLL")
    print(*first, sep="\n")
    print(f"PASS {sum(line.startswith('PASS') for line in orders)} mod combinations and load orders, from the extracted files")
    (folder / f"SHA256SUMS-{version}.txt").write_text(f"{digest}  {target.name}\n", encoding="utf-8")
    print(f"{target}\n{target.stat().st_size:,} bytes\nSHA-256 {digest}")


if __name__ == "__main__":
    main()
