# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Incorrect footsteps sounds.
- The lighthouse and beacons are visible from too far away. FIX BUILT (lighthouse gone at 6 km, flash halved, beacons at 1 km), test in game.
- Wind is too weak on the ice field. Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- Color transitions between daytime and dusk palettes jump abruptly. Suspects: the season re-tint (0.05 steps, CapeMercyEnv.ApplyArcticLook) at dawn / dusk; the morning / evening palette swap at 12:00.
