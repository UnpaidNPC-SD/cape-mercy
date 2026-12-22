# Bugs

Open bugs only. Add confirmed defects here; keep feature ideas and planned improvements in `roadmap.md`.

## Open

- Wind is too weak on the ice field. Wind note: the F5 wind is already fully exposed beyond 600 m, so the weak wind there is the game's own / F5 clamp 3.5-12 m/s; needs a measurement, not changed.
- FIX BUILT, test in game: 5 NullReferenceExceptions in PortDude.OnTriggerEnter each time the island was built. The cause is unknown; PortDudeTriggerPatch now guards the trigger and names the thing in the log ("Harbour master").
