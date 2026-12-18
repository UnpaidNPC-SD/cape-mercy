# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Incorrect footsteps sounds.
- Chimney smoke is visible from too far away.
- The lighthouse and beacons are visible from too far away.
- Textures disappear on the inner ice floe after saving.
- Purchased items disappear immediately after purchase.
- The mission board does not work: goods cannot be delivered to other ports.
- Wind is too weak on the ice field.
- Waves are too small on the ice field.
- Thunder occurs during snowstorms.
- Diamond dust appears over the sea. FIX BUILT 2026-12-18, test in game (Dust() emits only over ice / land, above the surface).
- The inner ice moves with the tides.
- Sea smoke sometimes extends into the water, reaching about 1.5 m below the surface. FIX BUILT 2026-12-18, test in game (puff born 0.35 m above the water, rises at its growth rate).
- Color transitions between daytime and dusk palettes jump abruptly. Suspects: the season re-tint (0.05 steps, CapeMercyEnv.ApplyArcticLook) at dawn / dusk; the morning / evening palette swap at 12:00.
- Color grading does not revert when leaving the region for another region. FIX BUILT 2026-12-18, test in game (CapeMercyEnv.Tick switches the RegionBlender back to the previous region 150 m beyond the border; log line "left the island's region").
