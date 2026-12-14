---
paths:
  - "IslandTerrain.cs"
  - "IslandIce.cs"
  - "IslandRocks.cs"
  - "FloeLayout.cs"
  - "IceFloes.cs"
  - "IceTide.cs"
  - "CapeMercyDock.cs"
  - "CapeMercyEnv.cs"
  - "Wave*.cs"
  - "tools/CapeMercyGen/**"
  - "tools/FloePreview/**"
---
# Area: terrain (branch thread/terrain)
- Owns: the `terrain` list in .claude/ownership.json (single source). Topic notes: docs/terrain-ice.md, textures.md. Roadmap section: Terrain / ice / textures.
- Required check before a commit proposal: tools\build-check.ps1 (build OK); regenerate nothing in G:\
- Forbidden: shared files (ownership.json "shared"), snow/season code. Put proposals for them in your reply.
