# Whale-rib beacons (channel entrance, one on each side)

Status: built and deployed. Lashing round the ribs verified in game; the rest not yet checked with a NEW save.

## What it is
- Two beacons at the north channel entrance, one on each ice wall. Each is three flat curved whale ribs leaned against
  each other, lashed where they touch (about 2.5 m up), with an iron goblet seated above the contact point. The fire burns in the goblet.
- Both towers are the same style: natural rope lashing, pale yellow fire (`RightColor`). Their rib shapes differ slightly (seed and yaw).

## Files
- The lashing wraps the ribs' common outline (`Outline`/`Wrap`), never a plain drum (it sank into the bone). `info.LashAir` < 1 mm is a fault
  (checked by `build-check.ps1 -CheckArgs beacon`, which also draws the close-ups `rajzok\*_kotes.png`).
- `BeaconModel.cs` (pure C#, no Unity): rib arcs, lashing, goblet, rim clips. `BeaconModel.Build(opts, out info)` returns triangles
  and a `BeaconInfo` report. Offline drawing: `tools\build-check.ps1 -CheckArgs beacon` writes `rajzok\csontjelzofeny_*.png`.
- `Beacon.cs` (game code): placement, collider, fire, light, glare, `Blocks()` for rocks and paths, `Tick()` per frame.
- Hooks: `Island.cs` (`BindConfig`, `Build` after the ice and before the wreck, `Tick`), `IslandRocks.cs` (skips `Beacon.Blocks`).

## Placement
- Entrance = the first point on the channel centre line (`IslandIce.ChannelCenter`) where the open water is at least
  `[Beacon] EntranceBack` (10 m) away from the ice edge. Towers stand at centre +- (half channel width + `Offset`, 11 m), on the ice wall crest.
- Feet are found by a raycast on layer 14; the lowest foot decides the base, and the base is sunk 0.3 m into the ice.
- Towers are children of "Cape Mercy ice (uszo)"; that inner sheet does not follow the tide, so the towers stay too.
- A tower with no ice under its feet is skipped, and the log says so.

## Fire and light
- Fire: own additive particle system (lobe flicker from Perlin noise), point light (range `LightRange` 25 m, brightness 2).
  The light is only updated within range + 120 m of the camera.
- Night: `LightAlwaysOn` = true by default, so the fire burns day and night. With false, it lights from `LightOnHour` (19) to `LightOffHour` (6).
- Far glow: billboard, `GlareSize` 0.5 deg, seen up to `GlareMaxDistance` 715 m, gone at 1.4x (~1 km, the flames too), hidden behind layer-14 hills (0.25 s occlusion check). Range verified in game.

## Config `[Beacon]`
Enabled, Offset (11), EntranceBack (10), RibLength (7.4), LightAlwaysOn, LightOnHour, LightOffHour, FireSize (1), LightRange (25),
LightBrightness (2), GlareSize (0.5), GlareMaxDistance (715), GlareBrightness (1), RightColor (1, 0.78, 0.38).

An existing config file keeps its old values: if the game ran before a default changed, edit the value in the config file.

## Open
- Smoke above the fire (not built).
- Game test with a NEW save: placement on the wall, the feet in the ice, fire look, glow range, tide following.
- Possible lit glow on the goblet bowl.
