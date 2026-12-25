# Chaos++ Survivors (`Relink Survivors Arena`)

A 30-minute offline horde survival quest (`40a332`) — or 15 minutes in Hyper mode — on The Forgotten Sky (`p701`) for **Granblue Fantasy: Relink 2.1.1** (PC), packaged as a Reloaded-II mod. Supports 1–4 party members (solo or with AI companions). The Nexus Mods release is titled **Relink Survivors Arena**; the player guide shipped inside the mod archive is [docs/README_RELEASE.txt](docs/README_RELEASE.txt).

## Prerequisites

- **Granblue Fantasy: Relink 2.1.1** (PC/Steam installation, used read-only as the source of game archives and executable bindings)
- **.NET 9 SDK** (`net9.0`, Windows x64) and NuGet package `ImGui.NET` `1.91.6.1` (restored on build; cached locally in `%USERPROFILE%\.nuget\packages` if building offline)
- **Python 3.10+** (real `python.exe` on `PATH`, not the Windows Store app-execution alias). Standard library only is required for `tools/build_quest.py` and `install.ps1`; `numpy` is additionally required for `tools/check_presentation.py` (which imports `tools/uisounds.py`), and `numpy` + `pillow` are required for `tools/check_spell_icons.py` and `tools/ui_text_audit.py`.
- **GBFRDataTools** (`mods/GBFRDataTools.exe/net9.0/GBFRDataTools.exe` relative to the game folder)
- **Reloaded-II** with **Reloaded.SharedLib.Hooks** and **GBFR Mod Manager** (`gbfrelink.utility.manager` 2.1.0, at `mods/Reloaded/Mods/gbfrelink.utility.manager`)

## Directory Layout Requirement

`install.ps1`, `tools/build_quest.py`, `tools/package_release.py`, `tools/check_presentation.py`, `tools/check_spell_icons.py`, `tools/check_mod_orders.py`, and `tools/packcheck/PackCheck.csproj` resolve the game root as three parent directories above the project folder (`PROJECT.parents[2]`). Place or clone this repository at:

```text
<GameRoot>\mods\_dev\gbfr.chaos.survivors\
```

Where `<GameRoot>` is the folder containing `granblue_fantasy_relink.exe` and `data.i`.

- **Offline / standalone C# build:** `dotnet build gbfr.chaos.survivors.csproj -c Release --nologo` and `dotnet run -c Release --project tests/RunChecks.csproj` can be run from any directory (with `ImGui.NET` `1.91.6.1` restored or cached), but quest generation, installation, and game-file checks require the `<GameRoot>\mods\_dev\gbfr.chaos.survivors\` layout.

## Clean Build & Install

With Granblue Fantasy: Relink closed:

1. Generate and validate the 18 quest and effect files into `build/GBFR/data/`:

   ```powershell
   python tools/build_quest.py
   python tools/build_quest.py --check
   ```

2. Build the .NET 9 plugin (`bin/Release/net9.0/gbfr.chaos.survivors.dll` and dependencies):

   ```powershell
   dotnet build gbfr.chaos.survivors.csproj -c Release --nologo
   ```

3. Run the managed runtime checks:

   ```powershell
   dotnet run -c Release --project tests/RunChecks.csproj
   ```

4. Install into Reloaded-II (`<GameRoot>\mods\Reloaded\Mods\gbfr.chaos.survivors\`, preserving any existing `survivors.config.json` and `survivors.profile.json`):

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
   ```

   (`install.ps1` runs steps 1 and 2 automatically before copying files.)

## Verification & Packaging Commands

| Check | Command | Notes |
| --- | --- | --- |
| Managed rules & state | `dotnet run -c Release --project tests/RunChecks.csproj` | Runs standalone (no game files required for core checks) |
| Native PE bindings | `dotnet tests/bin/Release/net9.0/RunChecks.dll --attack-bindings bin/Release/net9.0/gbfr.chaos.survivors.dll "..\..\..\granblue_fantasy_relink.exe"` | Read-only check against Relink 2.1.1 exe |
| Quest pack | `python tools/build_quest.py --check` | Validates `build/GBFR/data/` against `data.i` via `GBFRDataTools.exe` |
| Shared files beside sibling mods | `python tools/check_mod_orders.py` | Requires `gbfr.chaos.heroes` and `gbfr.playable.bossgallanza` in `mods/Reloaded/Mods/` |
| Effects, PE signatures & tokens | `python tools/check_presentation.py` | Read-only check against Relink 2.1.1 exe and `data.i` |
| Ability icons | `python tools/check_spell_icons.py` | Requires `numpy`, `pillow`, `data.i`, and `GBFRDataTools.exe` |
| Offline UI preview & text audit | `dotnet run -c Release --project tools/uipreview -- .cache/uipreview` then `python tools/ui_text_audit.py .cache/uipreview` | `ui_text_audit.py` requires `numpy` and `pillow` |
| Release zip | `python tools/package_release.py` (add `--final` to omit `-rcN`) | Reproducible zip in `release/`; runs `check_mod_orders.py` |

## Settings (`survivors.config.json`)

Located beside the installed DLL:

- `ConfigVersion`: `3` (config schema version used for automatic defaults migration).
- `DurationSeconds`: `1800` (run length in seconds; `60`–`1800`; Hyper mode halves this to 15 minutes).
- `EnemyLimit`: `300` (enemies at once, including loading ones; `4`–`300`).
- `BossLimit`: `12` (bosses alive at once; `1`–`12`).
- `Seed`: `null` (a fixed whole number repeats the same run).
- `BlockGameInputInMenus`: `true` (blocks game input while a Survivors menu is open; also required for the ESC Main Menu row).
- `EnableProgressionUnlocks`: `true` (`false` opens every unlock and difficulty from the start).
- `DeveloperTools`: `false` (`true` adds F6 effect browser, F7 Animation Studio, and Max Progress on F5's Save tab).
- `CheckForUpdates`: `true` (`false` disables the startup update notice check).
- `UpdateManifestUrl`: URL of the JSON manifest checked once per launch when `CheckForUpdates` is `true`.
- `MasteryVfxSkipFrames` (optional object): per-effect 60 fps charge-up skip overrides (see `Mod.cs`).

## Architecture Overview

- **Quest & VFX Variants (`tools/build_quest.py`, `tools/mastery_effects.py`, `tools/placement.py`):** Builds 18 loose files used only by this mod (4 for quest `40a332` on `p701` and 14 `.est` effect variants) from the local game archives. Rows in shared tables/lists are merged at startup by `Run/QuestPack.cs` and `Native/QuestRegistration.cs`.
- **Native Runtime (`Native/`):** Detours and memory bindings verified against Relink 2.1.1; stays inactive on any other executable version or outside offline sessions.
- **Simulation & Progression (`Run/`, `Contracts.cs`):** Run state, spells, shops, difficulty scaling, rewards, and meta progression. Tested standalone in `tests/` and `tools/BalanceSim/`.
- **Overlay UI (`Ui/`):** Drawn with ImGui over D3D11 using Relink's own sprites read from the player's archives at runtime. Colours, font sizes, and timings are centralized in `Ui/SurvivorOverlay.Tokens.cs`.
- **Persistence & Save Interaction:**
  - Mod progression (gold, Shop ranks, unlocks, records) is stored in `survivors.profile.json` beside the DLL with atomic backup and locking.
  - Real Relink save interactions: Runes cost Rupies, Skill Masteries cost MSP, Rolan's rolls cost Transmarvel Vouchers, and the Exchange tab pays out Rupies, MSP, and materials. The quest itself drops no native Relink rewards.
  - `survivors.log` beside the DLL is overwritten on each launch.

## Third-Party Components & Notices

See [docs/THIRD_PARTY_NOTICES.txt](docs/THIRD_PARTY_NOTICES.txt) and [docs/licenses/](docs/licenses/) for third-party library attributions and licences (`ImGui.NET` / `cimgui` / `Dear ImGui` under MIT; `Reloaded.Hooks.Definitions.dll`, `Reloaded.Hooks.ReloadedII.Interfaces.dll`, and `Reloaded.Mod.Interfaces.dll` under LGPL-3.0/GPL-3.0; `gbfrelink.utility.manager.Interfaces.dll` under MIT).
