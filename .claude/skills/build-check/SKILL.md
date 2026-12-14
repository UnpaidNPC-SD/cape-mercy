---
name: build-check
description: Deploy-free build plus BuildingCheck selftest, reported in one line. Use after each small step.
argument-hint: [selftest | <house> lamps]
allowed-tools: Bash(powershell -NoProfile -File tools\build-check.ps1:*)
---
Run `powershell -NoProfile -File tools\build-check.ps1 -CheckArgs <args>` (default args: selftest). It never copies to the game folder.
Report ONE line: `BUILD OK|FAILED | CHECK NO FAULTS|N faults`, and only on failure the first 5 fault lines. The build-validator agent may do this for you.
