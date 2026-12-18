# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Incorrect footsteps sounds.
- Chimney smoke is visible from too far away.
- The lighthouse and beacons are visible from too far away.
- Purchased items disappear immediately after purchase.
- The mission board does not work: goods cannot be delivered to other ports.
- Wind is too weak on the ice field.
- Waves are too small on the ice field. FIX BUILT 2026-12-18, test in game (WaveCalm: full calm to the inner ice sheet edge, fading to normal at the floe field edge; deployed 2026-12-18, test in game).
  Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- Thunder occurs during snowstorms. FIX BUILT 2026-12-18, test in game (Harmony prefix NoThunderInSnowPatch skips the game's WanderingStormLightning.LightningStrike near Cape Mercy in snow, sleet or below -1 C; deployed 2026-12-18, test in game).
- Diamond dust appears over the sea. FIX BUILT 2026-12-18, test in game (Dust() emits only over ice / land, above the surface).
- Snow / blowing snow under a roof (shelter) is not fully right. FIX BUILT 2026-12-18, test in game (CapeMercySnowfall.Sheltered: 5 rays up, 8 m, smooth fade in 0.33 s / out 0.5 s, renderer off only when fully covered; blowing snow, sea smoke and diamond dust fade the same way). Check: tall rooms (inn, hall), doorways, ship cabin vs open deck under a boom.
- The inner ice moves with the tides.
- Color transitions between daytime and dusk palettes jump abruptly. Suspects: the season re-tint (0.05 steps, CapeMercyEnv.ApplyArcticLook) at dawn / dusk; the morning / evening palette swap at 12:00.
- Color grading does not revert when leaving the region for another region. FIX BUILT 2026-12-18, test in game (CapeMercyEnv.Tick switches the RegionBlender back to the previous region 150 m beyond the border; log line "left the island's region").
