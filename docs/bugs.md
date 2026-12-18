# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Incorrect footsteps sounds.
- Chimney smoke is visible from too far away.
- The lighthouse and beacons are visible from too far away.
- FIX BUILT 2026-12-18, test in game (old terrain-shader look back; textures pinned against the save's asset unloading, IslandIce.Keep). Inner ice sheet top turns black after saving (since the game update of 2026-12-18; Unity still 2019.1.10). The outer
  floes and the inner ice walls (both Standard shader) stay fine; only the top, which uses the game's terrain shader
  (Nature/Terrain/Standard) on a plain MeshRenderer, breaks. No error in the logs. Suspect: the save now resets state
  that only real Terrain components restore. Next: dump the top material (shader, _Control/_Splat textures, keywords,
  renderer state) before and after a save.
- Purchased items disappear immediately after purchase.
- The mission board does not work: goods cannot be delivered to other ports.
- Wind is too weak on the ice field.
- Waves are too small on the ice field. FIX BUILT 2026-12-18, test in game (WaveCalm: full calm to the inner ice sheet edge, fading to normal at the floe field edge; not deployed yet).
  Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- Thunder occurs during snowstorms. FIX BUILT 2026-12-18, test in game (Harmony prefix NoThunderInSnowPatch skips the game's WanderingStormLightning.LightningStrike near Cape Mercy in snow, sleet or below -1 C; not deployed yet).
- Diamond dust appears over the sea. FIX BUILT 2026-12-18, test in game (Dust() emits only over ice / land, above the surface).
- The inner ice moves with the tides.
- Sea smoke sometimes extends into the water, reaching about 1.5 m below the surface. FIX BUILT 2026-12-18, test in game (puff born 0.35 m above the water, rises at its growth rate). Still dipped about 0.5 m in game; raised the birth margin to 0.85 m (GroundDrift Smoke), not deployed yet.
- Color transitions between daytime and dusk palettes jump abruptly. Suspects: the season re-tint (0.05 steps, CapeMercyEnv.ApplyArcticLook) at dawn / dusk; the morning / evening palette swap at 12:00.
- Color grading does not revert when leaving the region for another region. FIX BUILT 2026-12-18, test in game (CapeMercyEnv.Tick switches the RegionBlender back to the previous region 150 m beyond the border; log line "left the island's region").
