---
paths:
  - "CapeMercySnow.cs"
  - "SnowMap.cs"
  - "SnowSurface.cs"
  - "CapeMercySeason.cs"
  - "TrailPaths.cs"
  - "RockSnow*.cs"
  - "tools/SnowPreview/**"
---
# Area: climate (branch thread/climate)
- Owns: the `climate` list in .claude/ownership.json (single source). Topic notes: docs/seasons.md. Roadmap section: Climate / seasons.
- Required check before a commit proposal: tools\build-check.ps1; `dotnet run --project tools\SnowPreview` for visual changes
- Forbidden: shared files (ownership.json "shared"), global winds, fog, rain; items 820-825. Put proposals for them in your reply.
