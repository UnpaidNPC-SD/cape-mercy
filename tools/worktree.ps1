# Creates / removes a thread worktree. Run ONLY after the user approved the command (git worktree is on the ask list).
#   powershell -File tools\worktree.ps1 add buildings
#   powershell -File tools\worktree.ps1 remove buildings
param(
    [Parameter(Mandatory)][ValidateSet('add', 'remove')][string]$Action,
    [Parameter(Mandatory)][ValidateSet('buildings', 'terrain', 'effects', 'climate', 'wreck', 'economy')][string]$Area
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$base = [System.IO.Path]::GetFullPath((Join-Path $root '..\..\..\CapeMercy_Worktrees'))
$dir = Join-Path $base $Area
$branch = "thread/$Area"
Set-Location $root

if ($Action -eq 'add') {
    if (Test-Path $dir) { throw "$dir already exists" }
    New-Item -ItemType Directory -Force $base | Out-Null
    git worktree add $dir -b $branch
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    # settings.local.json is not tracked: it tells the guard hook which area this session owns (env CM_AREA)
    # and denies editing the SHARED files (second layer next to the hook; list comes from ownership.json).
    New-Item -ItemType Directory -Force (Join-Path $dir '.claude') | Out-Null
    $own = Get-Content (Join-Path $root '.claude\ownership.json') -Raw | ConvertFrom-Json
    $deny = @()
    foreach ($s in $own.shared) { $deny += "Edit($s)"; $deny += "Write($s)" }
    $deny += 'Edit(//g/**)'; $deny += 'Write(//g/**)'
    $cfg = [ordered]@{ env = @{ CM_AREA = $Area }; permissions = @{ deny = $deny } }
    Set-Content -Path (Join-Path $dir '.claude\settings.local.json') -Value ($cfg | ConvertTo-Json -Depth 5) -Encoding utf8
    "Worktree: $dir (branch $branch). Start Claude Code there, then /thread-start $Area"
} else {
    git worktree remove $dir
    if ($LASTEXITCODE -eq 0) { "Removed $dir. The branch $branch is kept (delete it after the merge: git branch -d $branch)." }
}
