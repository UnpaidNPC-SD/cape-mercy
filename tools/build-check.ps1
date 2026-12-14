# Compiles the mod WITHOUT copying anything into the game folder, then runs the building validator.
# Prints ONE summary line (token saving); details only on failure.
#   powershell -NoProfile -File tools\build-check.ps1                 -> build + selftest + every house
#   powershell -NoProfile -File tools\build-check.ps1 -CheckArgs inn,lamps   -> full raw output of that check
param([string[]]$CheckArgs = @())

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root
$chk = Join-Path $root 'tools\BuildingCheck'

$out = dotnet build "$root\LampOilIsland.csproj" -v q -nologo -p:DeployToGame=false 2>&1
if ($LASTEXITCODE -ne 0) {
    'BUILD FAILED'
    $out | Where-Object { $_ -match ': error ' } | Select-Object -Unique -First 8 | ForEach-Object { ($_ -replace [regex]::Escape("$root\"), '') -replace '\s*\[[^\]]+\.csproj\]$', '' }
    exit 1
}
$out = dotnet build $chk -v q -nologo 2>&1
if ($LASTEXITCODE -ne 0) { 'BUILD OK | CHECKER BUILD FAILED'; $out | Where-Object { $_ -match ': error ' } | Select-Object -First 5; exit 1 }

function Invoke-Check([string[]]$a) { dotnet run --project $chk --no-build -- @a 2>&1 }

# A specific check was asked for: give its full output (building work needs the details).
if ($CheckArgs.Count -gt 0) { Invoke-Check $CheckArgs; exit $LASTEXITCODE }

$bad = @()
$self = Invoke-Check @('selftest')
$selfOk = ($self -match 'SELF TEST OK').Count -gt 0
if (-not $selfOk) { $bad += 'selftest:'; $bad += ($self | Where-Object { $_ -match '^FAIL' } | Select-Object -First 5) }

$houses = 'inn', 'fish', 'trade', 'market', 'dwelling1', 'dwelling2', 'boat', 'whale'
$okCount = 0
foreach ($h in $houses) {
    $arg = @(); if ($h -ne 'inn') { $arg = @($h) }
    $r = Invoke-Check $arg
    if (($r -match 'NO FAULTS').Count -gt 0 -and $LASTEXITCODE -eq 0) { $okCount++ }
    else {
        $bad += "${h}:"
        $bad += ($r | Where-Object { $_ -notmatch '^(drawing:|floor |\s*$)' } | Select-Object -First 6)
    }
}
$line = 'BUILD OK | SELFTEST ' + $(if ($selfOk) { 'OK' } else { 'FAILED' }) + " | HOUSES $okCount/$($houses.Count) NO FAULTS"
$line
if ($bad.Count -gt 0) { $bad; exit 1 }
exit 0
