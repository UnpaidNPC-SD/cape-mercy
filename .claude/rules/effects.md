---
paths:
  - "Lighthouse.cs"
  - "CapeMercySfx.cs"
  - "TradeHouse.Lamps.cs"
  - "TradeHouse.LitWindows.cs"
  - "TradeHouse.Smoke.cs"
---
# Area: effects (branch thread/effects)
- Owns: the `effects` list in .claude/ownership.json (single source). Topic notes: docs/effects.md, lighthouse.md. Roadmap section: Effects.
- Required check before a commit proposal: tools\build-check.ps1 (build OK + BuildingCheck lamps)
- Forbidden: shared files (ownership.json "shared"), building geometry and plans. Put proposals for them in your reply.
