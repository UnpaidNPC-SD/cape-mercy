---
paths:
  - "Environment/**"
  - "**/CapeMercySnow.cs"
  - "**/SnowMap.cs"
  - "**/SnowSurface.cs"
  - "**/CapeMercySeason.cs"
  - "**/TrailPaths.cs"
  - "**/RockSnow*.cs"
  - "tools/SnowPreview/**"
---
# Area notes: climate
- Topic notes: docs/seasons.md.
- Check after a change: tools\build-check.ps1; `dotnet run --project tools\SnowPreview` for visual changes
- Design limits: global winds, fog, rain; items 820-825.
