---
paths:
  - "**/TradeHouse*.cs"
  - "**/Building*.cs"
  - "**/*Plan.cs"
  - "**/*Model.cs"
  - "tools/BuildingCheck/**"
  - "tools/Drawings/**"
  - "PROPS_*.md"
---
# Area: buildings (branch thread/buildings)
- Owns: the `buildings` list in .claude/ownership.json (single source). Topic notes: docs/buildings.md, fittings.md, village-boats.md, props.md. Roadmap section: Buildings / village.
- Required check before a commit proposal: tools\build-check.ps1 (BuildingCheck: NO FAULTS, selftest OK)
- Forbidden: shared files (ownership.json "shared"), effects code (lamps, smoke, lit windows, lighthouse). Put proposals for them in your reply.
