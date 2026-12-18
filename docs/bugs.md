# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Incorrect footsteps sounds.
- Chimney smoke is visible from too far away.
- The lighthouse and beacons are visible from too far away.
- Wind is too weak on the ice field. Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- The inner ice moves with the tides. FIX BUILT (only the floes follow now), test in game.
- Color transitions between daytime and dusk palettes jump abruptly. Suspects: the season re-tint (0.05 steps, CapeMercyEnv.ApplyArcticLook) at dawn / dusk; the morning / evening palette swap at 12:00.
