# PreToolUse guard for Edit / Write. Reads the tool call JSON from stdin.
# Exit 2 = block (message on stderr). Rules:
#  1. Never write under G:\ (the game folder).
#  2. If env CM_AREA is set (thread area), the file must be owned by that area in .claude\ownership.json.
#     Shared files and other areas' files are blocked; the thread proposes the change to the coordinator.
#  3. CM_AREA unset = coordinator: only rule 1 applies.
$ErrorActionPreference = 'Stop'
try {
    $in = [Console]::In.ReadToEnd() | ConvertFrom-Json
    $path = $in.tool_input.file_path
    if (-not $path) { exit 0 }

    $full = [System.IO.Path]::GetFullPath($path)
    if ($full -match '^[Gg]:[\\/]') {
        [Console]::Error.WriteLine("BLOCKED: writing to the game folder (G:\) is not allowed from a session. Use the deploy step.")
        exit 2
    }

    $area = $env:CM_AREA
    if (-not $area) { exit 0 }

    $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $rootFull = [System.IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
    if (-not $full.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase)) {
        [Console]::Error.WriteLine("BLOCKED: $full is outside this checkout ($rootFull).")
        exit 2
    }
    $rel = $full.Substring($rootFull.Length).Replace('\', '/')

    $own = Get-Content (Join-Path $root '.claude\ownership.json') -Raw | ConvertFrom-Json

    function Test-Glob($pattern, $text) {
        $rx = '^' + [regex]::Escape($pattern).Replace('\*\*', '.*').Replace('\*', '[^/]*') + '$'
        return $text -match $rx
    }

    # owner: exact entries first, then wildcard entries; shared checked first
    foreach ($p in $own.shared) { if (Test-Glob $p $rel) { [Console]::Error.WriteLine("BLOCKED: '$rel' is a SHARED file (coordinator only). Put a proposal in your reply."); exit 2 } }

    $owner = $null
    foreach ($pass in 'exact', 'wild') {
        foreach ($a in $own.areas.PSObject.Properties) {
            foreach ($p in $a.Value) {
                $isWild = $p.Contains('*')
                if (($pass -eq 'exact') -eq $isWild) { continue }
                if (Test-Glob $p $rel) { $owner = $a.Name; break }
            }
            if ($owner) { break }
        }
        if ($owner) { break }
    }

    if ($owner -eq $area) { exit 0 }
    if ($owner) { [Console]::Error.WriteLine("BLOCKED: '$rel' belongs to area '$owner', you are '$area'. Propose the change in your reply."); exit 2 }
    [Console]::Error.WriteLine("BLOCKED: '$rel' has no owner in .claude\ownership.json (area '$area'). Ask the coordinator.")
    exit 2
}
catch {
    [Console]::Error.WriteLine("guard.ps1 error: $($_.Exception.Message)")
    exit 2
}
