# PreToolUse (Bash) guard for the build-validator agent: only deploy-free builds and the building checker may run.
$ErrorActionPreference = 'Stop'
try {
    $cmd = ([Console]::In.ReadToEnd() | ConvertFrom-Json).tool_input.command
    if ($cmd -match '[;&|`>]' -and $cmd -notmatch '^\s*dotnet run --project tools[\\/]BuildingCheck') {
        [Console]::Error.WriteLine("BLOCKED: no command chaining or redirection for the validator."); exit 2
    }
    if ($cmd -match 'G:[\\/]') { [Console]::Error.WriteLine("BLOCKED: the game folder is off limits."); exit 2 }
    $ok = ($cmd -match '^\s*(powershell(\.exe)?\s+(-NoProfile\s+)?-File\s+)?\.?[\\/]?tools[\\/]build-check\.ps1') -or
          ($cmd -match '^\s*dotnet build\b.*-p:DeployToGame=false') -or
          ($cmd -match '^\s*dotnet run --project tools[\\/]BuildingCheck')
    if ($ok) { exit 0 }
    [Console]::Error.WriteLine("BLOCKED: the validator may only run tools\build-check.ps1, 'dotnet build ... -p:DeployToGame=false' or BuildingCheck.")
    exit 2
} catch { [Console]::Error.WriteLine("validator-guard error: $($_.Exception.Message)"); exit 2 }
