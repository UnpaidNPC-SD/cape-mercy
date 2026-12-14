---
name: new-check-rule
description: Buildings thread. Add a new fault type to the building validator step by step (rule, check, self-test case, doc line).
disable-model-invocation: true
allowed-tools: Read, Grep, Edit, Bash(powershell -NoProfile -File tools\build-check.ps1:*)
---
A new fault type needs four things, in this order:
1. A threshold in BuildingRules.cs (the only place for thresholds).
2. The check in BuildingCheck.cs / tools\BuildingCheck\Program.cs, reporting the fault with a short code (like STEPS, PILE, SUNK).
3. A self-test case in `selftest` that triggers the fault on purpose and must PASS.
4. One doc line in docs/buildings.md (what it catches, the threshold).
Finish with `tools\build-check.ps1 -CheckArgs selftest`: SELF TEST OK and NO FAULTS on the real houses.
