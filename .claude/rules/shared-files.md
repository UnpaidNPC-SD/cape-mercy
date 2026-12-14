---
paths:
  - "Plugin.cs"
  - "Island.cs"
  - "Dev.cs"
  - "LampOilIsland.csproj"
  - "CLAUDE.md"
  - ".claude/**"
---
# Shared files: coordinator only
Plugin.cs, Island.cs, Dev.cs, the csproj, CLAUDE.md, .claude/**, docs/roadmap.md, sailwind-internals.md, config.md, code-map.md.
A thread session does NOT edit them; it writes a proposal in its reply. The guard hook (.claude/hooks/guard.ps1) enforces it when env CM_AREA is set.
