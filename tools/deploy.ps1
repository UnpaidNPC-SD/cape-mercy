# Puts the current code into the game for a test: checks the game is closed, runs build-check, then the deploying build.
# Prints a few short lines. The ONLY way a session changes the game folder.
#   powershell -NoProfile -File tools\deploy.ps1          (-SkipCheck: skip the building validator, build only)
param([switch]$SkipCheck)

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (Get-Process -Name 'Sailwind' -ErrorAction SilentlyContinue) {
    'GAME RUNNING: close Sailwind first, then deploy again.'
    exit 3
}

if (-not $SkipCheck) {
    & (Join-Path $PSScriptRoot 'build-check.ps1')
    if ($LASTEXITCODE -ne 0) { 'NOT DEPLOYED (fix the check first)'; exit 1 }
}

$out = dotnet build "$root\LampOilIsland.csproj" -v q -nologo 2>&1
if ($LASTEXITCODE -ne 0) {
    'DEPLOY BUILD FAILED'
    $out | Where-Object { $_ -match ': error ' } | Select-Object -Unique -First 5
    exit 1
}
$sw = ([xml](Get-Content "$root\LampOilIsland.csproj")).Project.PropertyGroup.SailwindDir | Where-Object { $_ } | Select-Object -First 1
$plug = Join-Path $sw 'BepInEx\plugins\LampOilIsland'
# The build only copies; remove files in the game's CapeMercy\sfx and \textures that no longer exist in the repo
# (renamed or deleted sounds would still be loaded, e.g. old mp3s next to the new oggs).
$stale = 0
foreach ($sub in 'CapeMercy\sfx', 'CapeMercy\textures') {
    $dst = Join-Path $plug $sub
    if (-not (Test-Path $dst)) { continue }
    Get-ChildItem $dst -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($plug.Length + 1)
        if (-not (Test-Path (Join-Path $root $rel))) { Remove-Item $_.FullName; $stale++ }
    }
}
if ($stale) { "Removed $stale stale file(s) from the game's CapeMercy folder." }
$marker = Join-Path $plug 'DEPLOYED_BRANCH.txt'
'DEPLOYED: ' + $(if (Test-Path $marker) { (Get-Content $marker -TotalCount 1) } else { '(no marker)' })
'Test with a NEW save.'
exit 0
