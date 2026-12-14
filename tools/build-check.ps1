# Compiles the mod WITHOUT copying anything into the game folder, then runs the building validator.
# Usage (from the repo or worktree root):  powershell -File tools\build-check.ps1 [-CheckArgs selftest]
param([string[]]$CheckArgs = @())

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

dotnet build "$root\LampOilIsland.csproj" -v q -nologo -p:DeployToGame=false
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if ($CheckArgs.Count -gt 0) {
    dotnet run --project "$root\tools\BuildingCheck" -- @CheckArgs
} else {
    dotnet run --project "$root\tools\BuildingCheck"
}
exit $LASTEXITCODE
