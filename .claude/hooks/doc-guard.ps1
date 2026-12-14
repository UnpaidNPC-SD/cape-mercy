# PreToolUse (Edit|Write) guard for the doc-assistant agent: only docs\*.md, never the shared docs.
$ErrorActionPreference = 'Stop'
try {
    $p = ([Console]::In.ReadToEnd() | ConvertFrom-Json).tool_input.file_path
    $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $rootFull = [System.IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
    $full = [System.IO.Path]::GetFullPath($p)
    if (-not $full.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase)) { [Console]::Error.WriteLine("BLOCKED: outside this checkout."); exit 2 }
    $rel = $full.Substring($rootFull.Length).Replace('\', '/')
    $shared = (Get-Content (Join-Path $root '.claude\ownership.json') -Raw | ConvertFrom-Json).shared
    if ($rel -notmatch '^docs/[^/]+\.md$') { [Console]::Error.WriteLine("BLOCKED: the doc assistant may only edit docs/*.md."); exit 2 }
    if ($shared -contains $rel) { [Console]::Error.WriteLine("BLOCKED: '$rel' is a shared doc (coordinator only)."); exit 2 }
    exit 0
} catch { [Console]::Error.WriteLine("doc-guard error: $($_.Exception.Message)"); exit 2 }
