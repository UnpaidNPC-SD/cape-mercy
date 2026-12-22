# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Wind is too weak on the ice field. Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- 5 NullReferenceExceptions in PortDude.OnTriggerEnter each time the island is built (Player.log). Probable cause, not confirmed: decorations round the counter still tagged "Good" without a usable Good. No visible effect.
