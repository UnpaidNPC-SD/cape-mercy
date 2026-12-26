# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Wind is too weak on the ice field. Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- FIXED IN CODE 2026-12-26, waiting for a game test (remove when confirmed): far away, the shop's chip log float was dragged under water with the sunk island and broke the physics (no highlighting, wrong raycasts). Shops now drop their unsold goods past 1800 m (docs/terrain-ice.md, Distance streaming).
