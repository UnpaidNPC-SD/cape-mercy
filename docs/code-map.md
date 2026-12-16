# Code map

Where things live, so a task needs one Grep, not a full read. Big files (over ~25 KB): `Grep` for the method, then `Read` with
`offset`/`limit`. Line numbers drift: re-grep, do not trust them. Update this file when a file is added, split or renamed.

## Plugin / config
- Plugin.cs: BepInEx entry, Harmony patches (PrefabsDirectoryStart, GoodsOrderAwake, RefreshGoodsList), calls every `BindConfig` / `Build` / `Tick`.
- Dev.cs: Dev.File / Dev.User settings (docs/config.md). ShopSurvey.cs: shop item survey (docs/shop-items.md).

## Ground, ice, rocks (docs/terrain-ice.md)
- IslandTerrain.cs: Unity Terrain from cm_ground.bin. Island.cs: fallback mesh.
- IslandIce.cs: ice sheet. `Build` (huge, ~330 lines), `Eval` / `IceHeight` / `IceSurface` heights, `DockZone`, `IsFast`, `BindConfig`.
- FloeLayout.cs + IceFloes.cs + IceTide.cs: floes. `Place` (spots), `AddFloe` / `AddLarge` / `AddPlates` / `AddRidge` (meshes).
- IslandRocks.cs, RockSnow.cs, RockSnowGeom.cs, CapeMercyDock.cs (dock).

## Snow, seasons, paths (docs/seasons.md)
- CapeMercySnow.cs, SnowMap.cs, SnowSurface.cs, CapeMercySeason.cs (AbsDay, DayOfYear), CapeMercyWeather.cs (active local weather model: temperature, precip kind, situations; F7, F6 test scenes), CapeMercyClimateExperiment.cs (Gjoa Haven model preview in F7/F8; optional F5 local wind override, weather unchanged), CapeMercyGroundDrift.cs (blowing snow, sea smoke, diamond dust), TrailPaths.cs, WaveCalm.cs, WaveMeter.cs.

## Buildings (docs/buildings.md, fittings.md, village-boats.md)
- BuildingRules.cs: every threshold. BuildingCheck.cs: the checks. BuildingModel.cs: V3, Part, WallSpec, Model.
  BuildingKit.cs: roofs, walls, stairs helpers. Checker program: tools\BuildingCheck\Program.cs.
- Plans (data only): TradeHousePlan, DwellingPlan, FishHousePlan, InnPlan, MarketHallPlan, WhaleStationPlan, BoathousePlan.
- TradeHouse.* (one static partial class, build in game):
  - TradeHouse.Doors.cs: swing doors (`BuildSwingDoors`, `SwingDoor`: push, fall shut, items in the way).
  - TradeHouse.cs: core. `Build`, `Begin`, textures (`DrawPlanks`, `DrawShingles`), `BuildShell/Porch/Roof/Interior`, `PlaceProps`, `Prop`, `CopyVisual`.
  - .Rules / .Village / .Harbour: placement, village and harbour layout. .Dwelling / .Inn / .Market / .Boathouse: one building each.
  - *Props (Trade, Inn, Market, Fish, Whale, Boat): furniture and goods of that building. .Props: shared props. .SmallModels, .WhaleBoat, .Textures.
  - .Lamps / .LitWindows / .Smoke / .SmokeZigzag (default chimney smoke) / .Fire (fireplace fires): effects hooks (docs/effects.md).
- Models (also drawn by tools): CrabTrapModel, KingCrabModel, WhaleBoatModel.

## Lighthouse, beacons, wreck, port
- BeaconModel.cs (pure C#, drawn by tools: `-CheckArgs beacon`) + Beacon.cs (docs/beacon.md): the two whale-rib channel beacons: `Spots`, `Build`, `BuildFire`, `Tick`.
- Igloo.cs (docs/igloo.md): closed decorative ice-block igloo at the latest F9 point; dark vent and shared chimney smoke.
- Lighthouse.cs (docs/lighthouse.md): `Build`, `BuildLight`, `DrawBlocks`, `Tick` / `UpdateGlare` (night beam), `Flatten` (ground).
- Wreck.cs + WreckSails / WreckIce / WreckSnow (docs/wreck.md): `TryBuild` is ONE ~460-line method; read it by range. `FindBoat`, `CutMast`, `Spar`.
- CapeMercyPort.cs (docs/economy.md): port, goods, prices, LedgerButton. CapeMercyEnv.cs: region look. BetterStormQuarantine.cs: BetterStorm switched off in our region (docs/weather-plan.md). CapeMercySfx.cs: sounds.

## Tools (dotnet run --project tools\<name>)
- BuildingCheck (validator, pictures into rajzok\, output last_*_check.txt is not tracked in git), CapeMercyGen (map), FloePreview, SnowPreview.
