# Short digest of the game logs after a test (token saving: never read LogOutput.log whole).
#   powershell -NoProfile -File tools\log-digest.ps1               -> what is installed, our lines, errors, report problems
#   powershell -NoProfile -File tools\log-digest.ps1 -Grep barrel  -> only lines with that word (log + report), max -Max lines
#   -All : also errors of OTHER mods (default: only errors that mention our mod)
param([string]$Grep = '', [int]$Max = 40, [switch]$All)

$root = Split-Path -Parent $PSScriptRoot
$sw = ([xml](Get-Content "$root\LampOilIsland.csproj")).Project.PropertyGroup.SailwindDir | Where-Object { $_ } | Select-Object -First 1
$bep = Join-Path $sw 'BepInEx'
$log = Join-Path $bep 'LogOutput.log'
$rep = Join-Path $bep 'LampOilIsland_report.txt'
$marker = Join-Path $bep 'plugins\LampOilIsland\DEPLOYED_BRANCH.txt'
$ours = 'LampOilIsland|Cape Mercy|CapeMercy|hordo'

function Compress-Lines($lines) {
    # same message repeated -> one line with a count (timestamps stripped for the comparison)
    $seen = [ordered]@{}
    foreach ($ln in $lines) {
        $k = ($ln -replace '^\s*\d\d:\d\d:\d\d\s+', '').Trim()
        if ($k.Length -gt 220) { $k = $k.Substring(0, 220) + '...' }
        if ($seen.Contains($k)) { $seen[$k]++ } else { $seen[$k] = 1 }
    }
    foreach ($e in $seen.GetEnumerator()) { if ($e.Value -gt 1) { "$($e.Key)  (x$($e.Value))" } else { $e.Key } }
}

'== INSTALLED: ' + $(if (Test-Path $marker) { Get-Content $marker -TotalCount 1 } else { 'no marker' })
'== GAME: ' + $(if (Get-Process -Name 'Sailwind' -ErrorAction SilentlyContinue) { 'running' } else { 'closed' }) +
    $(if (Test-Path $log) { ' | log written ' + (Get-Item $log).LastWriteTime.ToString('yyyy-MM-dd HH:mm') } else { ' | no LogOutput.log' })

if (-not (Test-Path $log)) { exit 0 }
$LogLines = Get-Content $log

if ($Grep) {
    "== LOG lines with '$Grep'"
    Compress-Lines ($LogLines | Where-Object { $_ -match $Grep }) | Select-Object -First $Max
    if (Test-Path $rep) { "== REPORT lines with '$Grep'"; Compress-Lines (Get-Content $rep | Where-Object { $_ -match $Grep }) | Select-Object -First $Max }
    exit 0
}

# Errors / exceptions: the [Error]/[Fatal] line plus its stack (indented lines after it)
$blocks = @(); $cur = $null
foreach ($ln in $LogLines) {
    if ($ln -match '^\[(Error|Fatal)\s*:') { if ($cur) { $blocks += , $cur }; $cur = @($ln) }
    elseif ($cur -and ($ln -match '^\s+(at |---)' -or $ln -match 'Exception')) { $cur += $ln }
    else { if ($cur) { $blocks += , $cur }; $cur = $null }
}
if ($cur) { $blocks += , $cur }
$mine = @($blocks | Where-Object { ($_ -join "`n") -match $ours })
$other = $blocks.Count - $mine.Count
"== ERRORS: $($mine.Count) about our mod, $other from other mods" + $(if (-not $All -and $other) { ' (-All shows them)' } else { '' })
$show = if ($All) { $blocks } else { $mine }
foreach ($b in ($show | Select-Object -First 6)) {
    $b[0]
    $b | Select-Object -Skip 1 | Where-Object { $_ -match $ours -or $_ -match 'Exception' } | Select-Object -First 4 | ForEach-Object { '   ' + $_.Trim() }
}

'== OUR LOG LINES (problems first)'
$our = $LogLines | Where-Object { $_ -match "^\[[A-Za-z]+\s*:\s*($ours)" -or $_ -match "^\[[A-Za-z]+\s*:Cape Mercy" }
$bad = '^\[(Warning|Error|Fatal)|(?i)\b(empty|fail\w*|missing|not found|cannot|error)\b'
$warn = @($our | Where-Object { $_ -match $bad })
$info = @($our | Where-Object { $_ -notmatch $bad })
Compress-Lines ($warn + ($info | Select-Object -Last 15)) | Select-Object -First $Max

if (Test-Path $rep) {
    $R = Get-Content $rep
    $prob = $R | Where-Object { $_ -match '(?i)\b(faults?|warn\w*|error|fail\w*|missing|cannot|null)\b' -and $_ -notmatch '(?i)NO FAULTS|\b0 (meshes )?not found' }
    "== REPORT ($($R.Count) lines): $(@($prob).Count) problem lines"
    Compress-Lines $prob | Select-Object -First 15
}
