# Copies the mod source into the game's NML Mods folder. NML compiles Code/*.cs itself on game start.
# gazette_config.json in the deployed folder is kept if it already exists (it holds the user's settings).
param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\worldbox"
)
$ErrorActionPreference = "Stop"
$src = Join-Path $PSScriptRoot "..\mod" | Resolve-Path
$dst = Join-Path $GameDir "Mods\WorldBoxGazette"
New-Item -ItemType Directory -Force $dst | Out-Null

# Replace code wholesale so deleted files don't linger.
$dstCode = Join-Path $dst "Code"
if (Test-Path $dstCode) { Remove-Item -Recurse -Force $dstCode }
Copy-Item -Recurse (Join-Path $src "Code") $dstCode

foreach ($f in Get-ChildItem $src -File) {
    if ($f.Name -eq "gazette_config.json" -and (Test-Path (Join-Path $dst $f.Name))) { continue }
    Copy-Item $f.FullName (Join-Path $dst $f.Name) -Force
}
Write-Host "Deployed to $dst"
