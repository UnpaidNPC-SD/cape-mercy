# PreToolUse (Bash) guard for the code-reviewer agent: read-only git only (diff, log, status, show).
$ErrorActionPreference = 'Stop'
try {
    $cmd = ([Console]::In.ReadToEnd() | ConvertFrom-Json).tool_input.command
    if ($cmd -match '[;&|`<>]') { [Console]::Error.WriteLine("BLOCKED: no chaining or redirection for the reviewer."); exit 2 }
    if ($cmd -match '^\s*git\s+(diff|log|status|show)\b') { exit 0 }
    [Console]::Error.WriteLine("BLOCKED: the reviewer may only run git diff / log / status / show.")
    exit 2
} catch { [Console]::Error.WriteLine("reviewer-guard error: $($_.Exception.Message)"); exit 2 }
