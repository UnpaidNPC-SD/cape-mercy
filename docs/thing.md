# The Thing (A dolog) - design, not built yet

Easter egg on the ice sheet: a spider-like head frozen in a block of ice, next to the pit it was cut from.
Own design, inspired by the "spider-head" idea of the film; not a copy of the film prop. NO animation, nothing moves.
Placement map: `rajzok\easter_egg_helyek.png` ("idegen" mark).

## Decisions (user, 2026-12-19)
- Place: the "idegen" mark, island-local x 700, z 700 (north-east, open inner ice). Fine-tune later with F9.
- Only the spider-head form; no large (Blair-size) form, no kennel/Palmer forms.
- Chosen extras: a leg sticking out of the ice (2), the cut-out pit with abandoned tools (3), looping 3D sound (5).
- Rejected for now: inner glow light (4), X mark on the wreck chart (6), snow cap (7).

## Spider-head (inside the block)
- Size from the film form: head ~23 cm, with legs ~60 cm wide and ~35 cm high.
- Built in code: lumpy, noise-deformed sphere for the head; 6 legs of 3 tapered segments, folded under/around the head;
  2 thin eye stalks. Wet-looking flesh material (pinkish red, darker blotches by vertex colour, smoothness ~0.7).
- Pose: tilted, legs bent as if frozen mid-step. One leg reaches through the block side and sticks out ~15-20 cm
  (the tip is outside the ice, slightly frosted/darker).

## Ice block
- About 1.2 x 0.9 x 0.8 m, slightly irregular (chopped faces, not a perfect box), corners a little rounded.
- Transparent, bluish, a bit milky so the head reads as "inside" but not crystal clear. Lies on the ice beside the pit,
  rotated a few degrees as if dropped there.
- BoxCollider (solid, can be climbed), layer 14 like the ice. Snow systems do not know it (stays clean).

## Pit and props
- Rectangular cut in the ice, about 1.6 x 1.2 m and ~0.6 m deep, sharp chopped edges, dark bottom: the block's
  "mould". Code-made mesh (walls + floor) set into the ice top; the ice sheet itself is not cut, the pit rim is a thin
  frame over it so it reads as a hole (check visually; fallback: dark inset plane).
- Abandoned props from PROPS_list: `axe` (stuck at an angle in the ice next to the pit, or lying), `lantern m big`
  (unlit, on its side), optionally `crate generic goods` a few metres away.
- Ground height: layer-14 raycast onto the ice (as the wreck and monolith). Inner sheet, no tide handling.

## Sound
- `CapeMercy\sfx\EasterEggs\The_thing_sfx.ogg` (already in the repo, seamless loop). Load through the existing loader
  in Effects\CapeMercySfx.cs (effects rule: the landmark only calls the helper).
- One 3D AudioSource at the block: loop, spatial blend 1, linear roll-off ~6 m (full) .. ~60 m (silent), plays only
  within ~70 m, same pattern as the monolith. Range/volume tuned in game.

## Code plan
- `Landmarks\Thing.cs` (+ `ThingModel.cs` for the meshes if it grows): `BindConfig`, `Build` (after the ice), `Tick` (sound
  on/off); called from World\Island.cs like Monolith.
- Dev.File `[Thing]`: Enabled (true), X 700, Z 700, Bearing, SoundRange, SoundVolume.
- Report line: position, ice top, sound file found or not.

## Build order (each step tested in game)
1. Pit + ice block + props at 700/700 (placement, look of the pit).
2. Spider-head inside the block, sticking-out leg (size, readability through the ice).
3. Sound.
