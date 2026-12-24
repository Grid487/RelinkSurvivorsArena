[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$game = (Get-Item -LiteralPath $project).Parent.Parent.Parent.FullName
$mods = Join-Path $game 'mods/Reloaded/Mods'
$destination = Join-Path $mods 'gbfr.chaos.survivors'
if (Get-Process -Name 'granblue_fantasy_relink' -ErrorAction SilentlyContinue) {
    throw 'Close Relink before updating the installed mod.'
}
if (-not (Test-Path -LiteralPath (Join-Path $mods 'gbfrelink.utility.manager/ModConfig.json'))) {
    throw 'The existing GBFR Mod Manager installation was not found.'
}

& python (Join-Path $project 'tools/build_quest.py')
if ($LASTEXITCODE -ne 0) { throw 'Quest pack generation failed.' }
& python (Join-Path $project 'tools/build_quest.py') --check
if ($LASTEXITCODE -ne 0) { throw 'Quest pack validation failed.' }
& dotnet build (Join-Path $project 'gbfr.chaos.survivors.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Survivors runtime build failed.' }

$runtime = Join-Path $project 'bin/Release/net9.0'
$files = @(
    'gbfr.chaos.survivors.dll', 'gbfr.chaos.survivors.deps.json', 'gbfr.chaos.survivors.pdb',
    'ImGui.NET.dll', 'cimgui.dll', 'Reloaded.Hooks.Definitions.dll',
    'Reloaded.Hooks.ReloadedII.Interfaces.dll', 'ModConfig.json', 'survivors.config.json'
)
foreach ($name in $files) {
    if (-not (Test-Path -LiteralPath (Join-Path $runtime $name) -PathType Leaf)) {
        throw "The build did not produce $name."
    }
}
if (Get-Process -Name 'granblue_fantasy_relink' -ErrorAction SilentlyContinue) {
    throw 'Relink started during the build. Close it before copying the mod.'
}

New-Item -ItemType Directory -Force -Path $destination | Out-Null
foreach ($name in $files) {
    if ($name -eq 'ModConfig.json') { continue }
    $target = Join-Path $destination $name
    if ($name -eq 'survivors.config.json' -and (Test-Path -LiteralPath $target)) { continue }
    Copy-Item -LiteralPath (Join-Path $runtime $name) -Destination $target -Force
}
$assetRoot = Join-Path $project 'build/GBFR/data'
# Earlier builds shipped icon pixels and whole copies of shared game files. Both are now made at startup, and an old copy
# left here would still replace the game's file.
$oldIcons = Join-Path $destination 'spell-icons.rgba'
if (Test-Path -LiteralPath $oldIcons) { Remove-Item -LiteralPath $oldIcons -Force }
$installedAssets = Join-Path $destination 'GBFR/data'
if (Test-Path -LiteralPath $installedAssets) {
    foreach ($file in (Get-ChildItem -LiteralPath $installedAssets -File -Recurse)) {
        $relative = $file.FullName.Substring((Get-Item -LiteralPath $installedAssets).FullName.Length + 1)
        if (-not (Test-Path -LiteralPath (Join-Path $assetRoot $relative))) { Remove-Item -LiteralPath $file.FullName -Force }
    }
}
foreach ($file in (Get-ChildItem -LiteralPath $assetRoot -File -Recurse)) {
    $relative = $file.FullName.Substring($assetRoot.Length + 1)
    $target = Join-Path (Join-Path $destination 'GBFR/data') $relative
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $target -Force
    if ((Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
        throw "Quest asset copy did not match $relative."
    }
}
Copy-Item -LiteralPath (Join-Path $runtime 'ModConfig.json') -Destination (Join-Path $destination 'ModConfig.json') -Force
Write-Output "Installed Chaos++ Survivors at $destination"
