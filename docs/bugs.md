# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Wind is too weak on the ice field. Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- Cape Mercy shop stays loaded at extreme range and its chip log breaks physics (player report, not yet verified). The curve-of-earth sim pulls the island ~30-60 km underwater; the chip log float then gets huge buoyancy (grows with the cube of depth) and blows out part of the physics engine. Effect: with the player's eyes below height 0 (e.g. in a hold in a wave trough) items lose highlighting, the raycasting goes wrong around the chip log.
