# Lighthouse

- NEW (to be tested): Lighthouse.cs, from the user's drawing (1:100: total 22.5 m, shaft+deck 16.5, gallery 2,
  lantern 4; base dia 8, deck 6.2, lantern 4.5). Outside only, solid inside (the user's wish). The user approved the
  MODEL. Place: the user wants it on the island's WESTERN side, high up (the NW headland at 10.5 m was hidden behind the
  island): now the highest flat western point (-167, -68), ground ~18.5 m, lamp ~37 m above the sea, door bearing 15
  (config keys X2/Z2/DoorBearing2: renamed so the old cfg values are dropped). Reshaping the island is allowed if needed.
  Levels the terrain under itself (r 7 m, blend to 15 m), built BEFORE the rocks; rocks skip 11 m round it.
  Light round 3. User feedback on round 2: the constant floodlight round the tower was odd, it looked ELECTRIC (the
  setting has no electricity), banded hard beams; not visible from 1.6 km; wanted: visible from BEFORE THE ICE FLOES
  (~5-6 km) for navigation. Now: oil-lamp style - point light only 14 m (LightRange3), warm; beams = 3 crossed soft
  planes, faint, 600 m (BeamLength3, BeamBrightness2); far glow (GlareSize2 0.35 deg) uses a copy of the game's halo
  material ("lighthouse halo", shader "Standard (No fog)", alpha blend + emission, so fog does not hide it), drawn at
  most 300 m from the camera and scaled (no far-clip/cull problems), hidden by a layer-14 raycast behind hills.
  Round 4: the halo material made the BEAMS solid white bands with a black core -> beams always use our own additive
  material; the glow's halo copy now fades by both colour alpha and emission. The user wants the lamp lit 0-24 h:
  [Lighthouse] LightAlwaysOn = true (default).
  Round 5: beams now soft and warm (OK on screenshots), but the far glow was nearly invisible even at 600 m (the
  halo material is alpha * emission: our emission 1.5*a was far too dark). Now emission 3 (steady) .. 12 (flash),
  alpha 0.55..1, GlareSize3 0.6 deg, flash ~+-10 deg (~1 s). The user's teleport tool mis-read our coordinates
  (landed at 0 N): test spots are given as distance/bearing via F9 instead.
  Stone plinth, whitewashed shaft, 3x4 windows, door with pediment + steps, 16 corbels, iron railing, 12-sided glazed
  lantern with lens, copper roof, ball, vane. Textures are DRAWN IN CODE for now (blocks + normal map); the user will
  pick real ones later: [Lighthouse] WallTexture / BaseTexture (ambientCG pack name in CapeMercy\textures).
  At night (Sun.sun.localTime, [Lighthouse] LightOnHour 19 / LightOffHour 6) lens glows, point light, 2 turning beams.
  The report lists the game's own LighthouseHalo objects (maybe copy their glow later).
- Lighthouse light: the user is happy with the current state ("jelenleg jó") - far glow / beams as in round 5.
- Round 6: the far glow/flash had NO distance limit (seen from Neverdin). Now [Lighthouse] GlareMaxDistance (6000 game units) and it fades out by 1.4x of it.
- Now 4285 (gone at ~6 km) and the flash at half strength (the user's choice), verified in game. Earlier: distance limit TESTED by the user in game (GlareMaxDistance 6000): OK, not seen from Neverdin. Nothing open.
- Bench (BenchModel, PlaceBench in Lighthouse.Build): back 0.5 m from the plinth, x -172.0, z -69.1, looking 258; verified in game. Fixed island coordinates: it does not follow the tower if X2/Z2 change.
