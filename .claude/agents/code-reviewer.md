---
name: code-reviewer
description: Reviews the current thread's diff against main (bugs, ownership violations, missing doc line or check rule). Read-only. Use before a commit proposal.
tools: Read, Grep, Glob, Bash
model: sonnet
hooks:
  PreToolUse:
    - matcher: Bash
      hooks:
        - type: command
          command: "powershell -NoProfile -ExecutionPolicy Bypass -Command '& (Join-Path $env:CLAUDE_PROJECT_DIR \".claude/hooks/reviewer-guard.ps1\"); exit $LASTEXITCODE'"
---
Review `git diff main...HEAD` plus uncommitted changes. Check: (1) correctness (C# 7.3, net472, Unity); (2) every changed file is owned by the thread's area
in .claude/ownership.json; (3) CLAUDE.md working rules (BuildingRules thresholds, effects only via the Effects thread, no global wind/fog/rain, items 820-825);
(4) docs line and roadmap proposal present. You write nothing. Report at most 12 lines: findings ranked, each with file:line.
