# Monolith (built, to be checked in game)

Easter egg on the ice sheet. Own design, not a copy of the film prop: proportions 1 : 4 : 9 (thickness : width : height), as the film's commonly cited ratio. The film gives no absolute size.
Picture: `rajzok\monolit_terv.png`; placement map: `rajzok\easter_egg_helyek.png`.

## Place (user's marks on the map, 2026-12-18)
- User's F9 (2026-12-18): island-local x -981.8, z 98.0 m (987 m from the centre, inside the solid inner sheet), facing 248 deg.
  Used as Bearing 248 (one wide face looks 248, the other 68 = towards the island, so the village sees a wide face).
- To move it: stand there, press F9 (the report now prints "you face N deg"), change the defaults in `Monolith.BindConfig`.
- Other marks on the same map (not part of this task): alien = 700, 700 (north-east); igloo group near -884, -756; Point Randy near -208, -410.

## Shape and look
- One box mesh: 2.2 m wide, 4.9 m high, 0.54 m thick (12 triangles, flat normals, sharp edges, no bevel). Foot sunk 0.4 m into the ice.
- Material: the same dark material helper as the houses, colour about (0.01, 0.01, 0.012), smoothness low (matt), no texture, no
  snow and no frost: the snow systems do not know it, so it stays clean black. Nothing grows or drifts on it.
- BoxCollider (solid), same layer as the ice (14). Not enterable, no interaction.
- Ground height: a layer-14 raycast onto the ice (as the wreck does). The inner sheet does not follow the tide, so no tide handling.

## Sound
- `CapeMercy\sfx\EasterEggs\Monolith.ogg`: mono, 48 kHz, 30 s. Loaded through the existing loader in Effects\CapeMercySfx.cs.
- One 3D AudioSource on the slab centre: spatial blend 1, linear roll-off 8 m (full) .. 65 m (silent, F9-marked edge), volume 0.8.
- The file is seamless: a plain loop (AudioSource.loop = true), no pauses.
- Plays only while the player is within 75 m (start at 75 m, stop outside it, saves CPU).
- Open idea, only if wanted: the wind sound falls to about 40% within 25 m of the slab (quiet next to it).

## Aurora trigger
- DONE and tested in game (aurora code, not Monolith.cs): entering the 25 m circle (`[Aurora] TriggerRadiusM`) round the slab (`Monolith.TryGetSpot`, `[Monolith] X/Z`)
  starts the forced full-peak aurora with a clear sky (waits for dark; one per night). Moving the slab moves the trigger.

## Code plan
- `Landmarks\Monolith.cs`: `BindConfig`, `Build` (after the ice, like the wreck), `Tick` (plays/stops the hum); all called from World\Island.cs.
- Dev.File `[Monolith]`: Enabled (true), X -981.8, Z 98.0, Bearing 248, Width 2.2, Height 4.9, Thick 0.54, SinkM 0.4, SoundRange 150, SoundVolume 0.8.
- Report line: position, ice top, sound file found or not. `IslandRocks.Place` needs no reservation (the zone is on open ice).
- Open: check in a new save: the slab stands on the ice, is visible from the village, the loop starts at about 65 m.
