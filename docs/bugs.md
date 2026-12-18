# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Incorrect footsteps sounds.
- Chimney smoke is visible from too far away.
- The lighthouse and beacons are visible from too far away.
- Wind is too weak on the ice field. Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- Snow / blowing snow under a roof (shelter) is not fully right; it also vanished on porches. FIX BUILT 2026-12-18, test in game (CapeMercyInteriors: only the ROOM inside a building's exterior walls shelters, porch / steps / eaves keep the snow; elsewhere CapeMercySnowfall.Sheltered: 5 rays up, 8 m, smooth fade in 0.33 s / out 0.5 s, renderer off only when fully covered; blowing snow, sea smoke and diamond dust fade the same way). Check: tall rooms (inn, hall), doorways, ship cabin vs open deck under a boom.
- The inner ice moves with the tides.
- Color transitions between daytime and dusk palettes jump abruptly. Suspects: the season re-tint (0.05 steps, CapeMercyEnv.ApplyArcticLook) at dawn / dusk; the morning / evening palette swap at 12:00.
- Color grading does not revert when leaving the region for another region. FIX BUILT 2026-12-18, test in game (CapeMercyEnv.Tick switches the RegionBlender back to the previous region 150 m beyond the border; log line "left the island's region").
