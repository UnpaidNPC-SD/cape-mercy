# Snowman

Status: built and verified in game. Drawing: `rajzok\hoember_terv.svg` (`python tools\Drawings\snowman_sheet.py rajzok\hoember_terv.svg`).

## Place
- x -39.56, z 50.83 (tundra, no path or house within 35 m): 3 m west of the user's F9 (2026-12-25: x -36.56). On the F9 spot itself the edge of a
  melting snow patch runs north-south right under him at snow 0.28..0.32, so his mound hung in the air (seen in game).
- Bearing 340. From there the bay is in free view from about 335 deg on; further left dwelling 2 and the inn hide the harbour (measured on
  cm_ground.bin + the house boxes; rocks not counted).

## Look
- Three uneven snowballs (diameters 0.84 / 0.62 / 0.42 m), about 1.5 m over the snow, 1.7 m with the hat.
- Snow: the ground's own snow picture (terrain layer 2 + normal map, Standard shader), as RockSnow makes it.
- Hat: the user's saved look "Snowman Hat" (Player Model mod): headgear=9 = `Chr_HeadCoverings_Base_Hair_09` (222 vertices), c_primary=6,
  c_secondary=5, c_leather=6, c_metal=1, c_secondary_pat=stripes,128,DBB497.
- Nose: `ItemKind("carrot")` = game item 150 (ShipItemFood); looks only, cannot be picked up. Not in PROPS_list.md: the catalogue's word list has no food.
- Eyes, mouth, buttons: small dark faceted stones. Arms: two forked driftwood branches, one raised. One capsule collider.

## Seasons
- He stands on the snow surface, sunk 6 cm: 0.6 m over the ground in winter, about 0.3 m at the edge of the snow season. Where the snow falls away
  within 0.9 m he sinks in further, so the foot of the mound is always under the surface (`SnowSurface.Top`).
- The spot has snow while the season's snow is above about 0.2: bare for roughly 28 of the 92 days (about day 43 to 72).
- Bare ground: the body is hidden, hat, carrot, stones and branches lie on the tundra; he is back with the snow.

## Code
- `Landmarks/SnowmanModel.cs`: balls, mound, stones, branches (standing and the summer remains), and the measures of hat and nose. Pictures:
  `build-check.ps1 -CheckArgs snowman` -> `rajzok\hoember_ellenorzes.png`, `hoember_nyar_ellenorzes.png` (hat and carrot as stand-ins with their real measures).
- `Landmarks/Snowman.cs`: `[Snowman]` Enabled, X, Z, Bearing (Dev.File); `Build`, `Tick` (after SnowSurface.Tick), `Blocks` (no rocks within 2 m).
- The holder stands at ground height and sinks with the land (IslandRange); only its children move with the snow (else the new-save bug).
- Hat: `NpcLooks.Dress(body, "snowman hat")` on a copy of `NpcLooks.Source()`; tried every 5 s until a figure is loaded.

## Measures read from the game's files (2026-12-25)
- Hat mesh: in cm, upright, front (buckle) at +z, 53.7 wide x 44.8 deep x 29.9 high, brim's middle 13% up; its front and back hang 3.9 cm lower. Used at 1.1x.
- Carrot mesh: 0.302 m long on z, tip at -0.168, thick end at +0.134, radius 0.036. Used at 0.9x, 0.20 m of it shows.

## Pitfalls
- The hat's mesh is not readable: no baking or merging, it stays skinned; the whole copied figure is turned so that the hat is upright.
- The snow surface has no collider and the player walks on the ground: the collider reaches 0.6 m below his foot.
- F8 / ForceSnow change the snow, so they also switch him between standing and melted.

## Verified in game
- He stands at the new place, hat and nose fit.
- While the snow melts (ForceSnow 0.30 to 0.20) the mound sits in the snow and he sinks a little, never floating.
- Below about 0.18 he disappears and only his things lie on the ground.
