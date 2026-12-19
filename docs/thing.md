# The Thing (A dolog) - built (Landmarks/Thing.cs), not yet tested in game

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
- Our own bare-ice picture (the floe-side material, 2.5 m tile), 99% opaque and brightened (at 95% the creature was still clearly visible). The pit uses the same ice, solid. Lies on the ice beside the pit,
  rotated a few degrees as if dropped there.
- BoxCollider (solid, can be climbed), layer 14 like the ice. Snow systems do not know it (stays clean).

## Pit and props
- The ice sheet is not cut: the hole is a raised rim of chopped ice (inner 1.6 x 1.2 m, rim 0.25 m wide, 0.22 m high,
  outer slope 0.25 m) round a dark blue floor just over the ice top. Jittered corners, flat-shaded.
- Abandoned props: the project's own pickaxe (struck into the ice, west) and two digging shovels (ToolModels.cs; one
  planted south, one lying north), plus the game's `lantern m big` (unlit, on its side, south-east; TradeHouse.PlaceGameItem).
- Ground height: layer-14 raycast onto the ice (as the wreck and monolith). Inner sheet, no tide handling.

## Sound
- `CapeMercy\sfx\EasterEggs\The_thing_sfx.ogg` (already in the repo, seamless loop). Load through the existing loader
  in Effects\CapeMercySfx.cs (effects rule: the landmark only calls the helper).
- One 3D AudioSource at the block: loop, spatial blend 1, linear roll-off ~6 m (full) .. ~60 m (silent), plays only
  within ~70 m, same pattern as the monolith. Range/volume tuned in game.

## Code
- `Landmarks\Thing.cs`: `BindConfig`, `Build` (after the ice), `Tick`; called from World\Island.cs after the monolith.
  Site frame: origin = pit centre on the ice top; block at +2.3, 0, +0.2 (yaw 8). Creature: block-local, own mini mesh
  builder (lumpy ellipsoids, tapered tubes; every triangle turned away from an "inside" point).
- Ice: Standard "Transparent" (lighthouse glass recipe), no shadow, BoxCollider layer 14. Creature opaque and near black (user: only its silhouette should show through the ice).
- Sound: `CapeMercySfx.EasterEggLoop` + `PlayNear` (shared helpers for easter egg loops).
- Dev.File `[Thing]`: Enabled, X 700, Z 700, Bearing 0, SoundRange 60, SoundVolume 0.8, IceAlpha 0.99.
- Report line "Cape Mercy the Thing: ..." (position, ice top, triangles, props); load line "easter egg sound ... loaded".

## Open (game test: pit and sound OK; ice now textured, IceAlpha 0.99 - waiting for test)
- Placement (F9), does the pit read as a hole, is the creature visible through the ice (IceAlpha), leg tip outside,
  tools/lantern on the ice, sound range.
