# Monolith (design, not built yet)

Easter egg on the ice sheet. Own design, not a copy of the film prop: proportions 1 : 4 : 9 (thickness : width : height), as the film's commonly cited ratio. The film gives no absolute size.
Picture: `rajzok\monolit_terv.png`; placement map: `rajzok\easter_egg_helyek.png`.

## Place (user's marks on the map, 2026-12-18)
- Zone: circle round island-local x -908, z 236 m, radius about 125 m (938 m from the centre, inside the solid inner sheet).
- Default spot = the centre of the zone, Bearing 105 deg (the wide face looks ESE: from the village and the lighthouse the
  bearing to the slab is about 98..112 deg, so both see the wide face). Move it with F9 in the game, then copy the values.
- Other marks on the same map (not part of this task): alien = 700, 700 (north-east); igloo group near -884, -756; Point Randy near -208, -410.

## Shape and look
- One box mesh: 2.2 m wide, 4.9 m high, 0.54 m thick (12 triangles, flat normals, sharp edges, no bevel). Foot sunk 0.4 m into the ice.
- Material: the same dark material helper as the houses, colour about (0.01, 0.01, 0.012), smoothness low (matt), no texture, no
  snow and no frost: the snow systems do not know it, so it stays clean black. Nothing grows or drifts on it.
- BoxCollider (solid), same layer as the ice (14). Not enterable, no interaction.
- Ground height: a layer-14 raycast onto the ice (as the wreck does). The inner sheet does not follow the tide, so no tide handling.

## Sound
- `CapeMercy\sfx\EasterEggs\Monolith.ogg`: mono, 48 kHz, 30 s. Loaded through the existing loader in Effects\CapeMercySfx.cs.
- One 3D AudioSource on the slab centre: spatial blend 1, linear roll-off 8 m (full) .. 150 m (silent), volume 0.8.
- Plays only while the player is within 160 m (stop outside, saves CPU). Plays through, then waits a random 15..45 s and plays again.
  If the file turns out to loop seamlessly, switch to a plain loop (check by ear in the game).
- Open idea, only if wanted: the wind sound falls to about 40% within 25 m of the slab (quiet next to it).

## Aurora trigger
- Visiting the slab (player within ~15-25 m) calls `CapeMercyAurora.Trigger("monolith")`: forced full-peak aurora with a clear sky
  (waits for dark; one per night). The aurora itself is done (docs/effects.md).

## Code plan
- New `Landmarks\Monolith.cs` (like `Igloo.cs`): `BindConfig`, `Build`, `Tick`; called from Plugin.cs.
- Dev.File `[Monolith]`: Enabled (true), X -908, Z 236, Bearing 105, Width 2.2, Height 4.9, Thick 0.54, SoundRange 150, SoundVolume 0.8.
- Report line: position, ice top, sound file found or not. `IslandRocks.Place` needs no reservation (the zone is on open ice).
- Open: check in a new save: the slab stands on the ice, is visible from the village, the sound starts at about 150 m.
