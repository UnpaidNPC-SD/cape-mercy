# Snowman – design (not built yet)

Status: PLAN, waiting for the user's go. Drawing: `rajzok\hoember_terv.svg` (`python tools\Drawings\snowman_sheet.py rajzok\hoember_terv.svg`).

## Place
- User's F9 (2026-12-25): island-local x -36.56, z 50.83, ground 6.05 m, slope about 3.5 deg down to the north; tundra, no path or house within 35 m.
- Bearing 340. From there the bay is in free view at 336..351 deg; further left dwelling 2 and the inn hide the harbour (measured on
  cm_ground.bin + the house boxes; rocks not counted).

## Look
- Three uneven snowballs (diameters 0.84 / 0.62 / 0.42 m), about 1.5 m over the snow, 1.7 m with the hat (hat height guessed).
- Snow: the ground's own snow picture (terrain layer 2 + normal map, Standard shader), as RockSnow makes it.
- Hat: the user's saved look "Snowman Hat" (Player Model mod): headgear=9 = `Chr_HeadCoverings_Base_Hair_09` (222 vertices), c_primary=6,
  c_secondary=5, c_leather=6, c_metal=1, c_secondary_pat=stripes,128,DBB497.
- Nose: `ItemKind("carrot")` = game item 150 (ShipItemFood); looks only, cannot be picked up. Not in PROPS_list.md: the catalogue's word list has no food.
- Eyes, mouth, buttons: small dark faceted stones. Arms: two forked driftwood branches, one raised. One capsule collider.

## Seasons
- He stands on the snow surface, sunk 6 cm: 0.6 m over the ground in winter, about 0.3 m at the edge of the snow season.
- The spot has snow while the season's snow is above about 0.31: bare for roughly 30 of the 92 days (about day 42 to 73).
- Bare ground: the body is hidden, hat, carrot, stones and branches lie on the tundra; he is back with the snow.

## Code plan
- `Landmarks/SnowmanModel.cs`: pure C# `List<BoatTri>` (balls, stones, branches); BuildingCheck argument `snowman` -> `rajzok\hoember_ellenorzes.png`.
- `Landmarks/Snowman.cs`: `BindConfig` (`[Snowman]` Enabled, X, Z, Bearing in Dev.File), `Build`, `Blocks` (radius 2 m, for IslandRocks), `Tick`.
- Island.cs: a `Q("snowman", ...)` step inside `IslandRange.Land`. The holder stands at ground height and sinks with the land; only its CHILD moves with the snow
  (otherwise the new-save bug: a height copied from sunk land).
- Snow height: new `SnowSurface.Over(x, z)` = the sum already in `Describe()`; read after `SnowSurface.Tick` when the surface was rebuilt.
- Hat: a copy of `NpcLooks.Source()`, Animator off, everything but the hat removed, sized to the head from its bounds.

## Pitfalls
- The hat's mesh is not readable: no baking or merging, keep the SkinnedMeshRenderer and the bones.
- `NpcLooks.Dress` with torso=0 would index -1 at the arms: needs a "hat only" path.
- The pattern shader has no fog: register the hat with NpcFog, like the NPCs.
- Not known until it runs: the hat's exact size, the carrot's size and which end is the tip. Log both bounds at build; turn the nose if needed.
