# Code map

Where things live, so a task needs one Grep, not a full read. Big files (over ~25 KB): `Grep` for the method, then `Read` with
`offset`/`limit`. Line numbers drift: re-grep, do not trust them. Update this file when a file is added, split, moved or renamed.

Sources are sorted into topic folders (all namespace `LampOilIsland`; the SDK project compiles every `**\*.cs` except
`tools\**` and `BACKUP_*`). Runtime data stays in `CapeMercy\` (cm_ground.bin, textures, sfx), loaded from the plugin folder.
`TradeHouse` is ONE static partial class: its files all start with `TradeHouse.` and sit in Buildings, Props and Effects
(`Glob **/TradeHouse*.cs` lists the whole class).

## Start by task (open only this folder)
| Task | Folder / files |
|---|---|
| Plugin entry, config binding, Harmony patches | Core/ |
| Ground, ice, floes, rocks, dock, waves, region look | World/ |
| Seasons, weather, snowfall, ground drift | Environment/ |
| Snow cover, rock snow, trodden paths | Environment/Snow/ |
| Port, goods, prices, lamp oil barrel, shop survey | Economy/ |
| A house's shell, layout, doors (game side) | Buildings/TradeHouse/ |
| A house's design, rule thresholds, validator | Buildings/Plans/ |
| Furniture / goods inside one building | Props/Placement/TradeHouse.<Building>Props.cs + TradeHouse.PropKit.cs |
| Game prop catalogue, showroom | Props/Catalogue/ (+ PROPS_list.md, Grep the KEY) |
| Our own triangle models (crab pot, king crab, whaleboat) | Props/Models/ |
| Lights, lamps, smoke, fires, lit windows, sounds | Effects/ |
| Lighthouse, beacons, igloo | Landmarks/ |
| The wreck | Landmarks/Wreck/ |

## Core
- Plugin.cs: BepInEx entry, Harmony patches (PrefabsDirectoryStart, GoodsOrderAwake, RefreshGoodsList), calls every `BindConfig` / `Build` / `Tick`.
- Dev.cs: Dev.File / Dev.User settings (docs/config.md). SettingsMenu.cs: the foldouts of the F1 menu (`Bind`, `DrawDev`).
- MenuPrep.cs: background work in the main menu (`AddStep`, `AddPicture`, `Take`, `TakePicture`, `Report`), `Laps` = part times for the log. Begun by `Island.PrepareInMenu` (docs/terrain-ice.md "Preparation in the main menu").

## World (docs/terrain-ice.md)
- IslandTerrain.cs: Unity Terrain from cm_ground.bin. Island.cs: fallback mesh, location defaults.
- IslandIce.cs: ice sheet. `Build` = `BuildSteps` run at once (iterator, yields every ~30 ms; ~330 lines), `Eval` / `IceHeight` / `IceSurface` heights, `DockZone`, `IsFast`, `BindConfig`.
- FloeLayout.cs (pure C#, also tools\FloePreview) + IceFloes.cs + IceTide.cs: floes. `Place` (spots; `Prepare` = seed offsets, `Keep` = boat circles), `AddFloe` / `AddLarge` / `AddPlates` / `AddRidge` (meshes). IceFloes: `Build` (island build, saved state), `Tick` (season rebuild, worker thread), `Restore` / `Write` (modData).
- IslandRange.cs: distance streaming like the game (details off past 1800 m, all past 10 km, land sinks with the curvature).
- IslandRocks.cs, CapeMercyDock.cs (dock), CapeMercyEnv.cs (region look), WaveCalm.cs, PerfMeter.cs (fps, memory and the mod's own frame time, one report line every 10 s).

## Environment (docs/weather.md, docs/seasons.md)
- CapeMercyAurora.cs (aurora model: natural nights, Trigger event, ApplyClearSky; picture in Effects/CapeMercyAuroraFx.cs), Effects/ColdBreath.cs (visible breath, player and NPCs),
- CapeMercySeason.cs (AbsDay, DayOfYear), CapeMercyWeather.cs (active local weather model: temperature, precip kind, situations; F7, F6 test scenes),
  CapeMercyClimateExperiment.cs (Gjoa Haven model preview in F7/F8; local wind override, weather unchanged), CapeMercySnowfall.cs (+ Sheltered: room shelter), CapeMercyInteriors.cs (each building's room box, filled by TradeHouse.BuildModel),
  CapeMercyGroundDrift.cs (blowing snow, sea smoke, diamond dust), BetterStormQuarantine.cs (BetterStorm switched off in our region),
  CloudMeter.cs (real cloud cover from the living cloud particles: F7 report, Sample() for the snow gate), CloudRevive.cs (wakes a cloud layer that stays empty after an aurora), SnowSky.cs (grey sky and dull sun under precipitation), StarVeil.cs (no stars under a storm or thick clouds), LoadHush.cs (no game rain / thunder while a save at the island loads).
- Snow/: CapeMercySnow.cs, SnowMap.cs, SnowSurface.cs, RockSnow.cs, RockSnowGeom.cs, RoofSnow.cs, TrailPaths.cs (SnowMap, RockSnowGeom, TrailPaths are also compiled by tools\SnowPreview).

## Economy (docs/economy.md, shop-items.md)
- CapeMercyPort.cs: port, goods, prices, LedgerButton. CapeMercyRoutes.cs: missions TO Cape Mercy, trader boats, save-load stand-in port. CapeMercyDelivery.cs: reserved delivery mission. CapeMercyRecovery.cs: recovery point (wake up here after passing out). SharedLedgerPage.cs: shared "Far Isles" trade ledger page (`Ensure`, `Add`, OpenUI postfix).
- Landmarks/PointRandy.cs: easter egg Point Randy (copied NPC, posed by bones, sits on a rock).

## Buildings (docs/buildings.md, village-boats.md)
- Plans/ (pure C#, also compiled by tools\BuildingCheck): BuildingRules.cs (every threshold), BuildingCheck.cs (the checks),
  BuildingModel.cs (V3, Part, WallSpec, Model), BuildingKit.cs (roofs, walls, stairs), and the data-only plans TradeHousePlan,
  DwellingPlan, FishHousePlan, InnPlan, MarketHallPlan, WhaleStationPlan, BoathousePlan. Checker program: tools\BuildingCheck\Program.cs.
- TradeHouse/ (game side):
  - TradeHouse.cs: core. `Build`, `Begin`, textures (`DrawPlanks`, `DrawShingles`), `BuildShell/Porch/Roof/Interior`, `PlaceProps` (trading house barrels/crates), `Builder` (mesh per material).
  - .Rules: Model -> meshes/colliders + validator on real ground. .Doors: swing doors (`BuildSwingDoors`, `SwingDoor`). .Textures: wood pictures.
  - .Village (racks, woodsheds, crab pots) / .Harbour (fish house, whale station, harbour layout; `FishHouseProps`, `Gather`).
  - One building each: .Dwelling, .Inn (+ .InnShop bar items, .InnTavern rest sign), .Market, .Boathouse.

## Props (docs/props.md, fittings.md)
- Placement/TradeHouse.Npc.cs: standing NPC figures (AddNpc; copies of the game's modular NPCs). Placement/NpcPose.cs: their standing pose.
- Outfits/InuitOutfitGeom.cs: shapes and colours of the Inuit clothes (no Unity types; tools/OutfitPreview draws them). Outfits/InuitHoodDownGeom.cs: the pushed-back hood of the second coat. Outfits/InuitOutfit.cs: `Dress(body)` skins them to an NPC.
  Outfits/InuitStallGeom.cs: clothes corner of the market's middle stall (rail, shelf, rolls; tools/OutfitPreview "stall" draws it).
  Outfits/FishStallGeom.cs: fish stall of the market (ice, crabs, table, hanging fish; tools/OutfitPreview "fish" draws it).
  Outfits/LampStallGeom.cs: lantern workshop of the light & oil stall (tools/OutfitPreview "lamps" draws and checks it).
  Outfits/InuitWearable.cs: the same clothes in the Character screen of the Sailwind Player Model mod (soft dependency).
  Outfits/NpcFog.cs: our figures fade in the distance fog (shader swaps).
  Outfits/NpcLooks.cs: the looks of our NPCs (the user's saved outfits as text, `Dress(body, label)`).
- Catalogue/TradeHouse.Props.cs: game prop catalogue + showroom (`BuildProps`, `PropKey` = the KEY of PROPS_list.md, writes CapeMercy_props.txt).
- Placement/TradeHouse.PropKit.cs: the ONE shared way to place game props: `Kind`, `ItemKind(key)`, `Looks`, `VisualBounds`, `Prop`,
  `CopyVisual`, `PropAt` (+ `WithoutLabel`), `PutItem` + `Placed`, poses `RotBounds` / `TableUpright` / `LayFlat` / `HangDown`, `Overlap`.
- Models/BenchModel.cs + Placement/TradeHouse.Benches.cs: the shared bench; `PlaceBench(parent, pos, yaw)` (trading house porch, lighthouse, inn corner; picture: BuildingCheck "bench").
- Models/InnDecorModels.cs + Placement/TradeHouse.InnDecor.cs: the inn's chandelier, hearth chairs, harpoons, peg board, memorial wall. The parkas and mukluks: Outfits/InuitPegsGeom.cs.
- Models/PlateModel.cs: plate for food, any size/oval (inn tables: `PlateOn` in TradeHouse.InnProps.cs; picture: BuildingCheck "plate").
- Placement/TradeHouse.<X>Props.cs: one building's fittings each: Trade, Inn, Market, Fish (+ `CheckFittings`, barrel pyramid), Whale, Boat.
- Models/ (custom geometry only): CrabTrapModel, KingCrabModel, ToolModels (pickaxe, shovels; placed by TradeHouse.ToolProps.cs and Landmarks/Wreck/WreckTools.cs), WhaleBoatModel (pure C#, drawn by tools\BuildingCheck);
  ThermometerModel (mercury thermometer C / F, `-CheckArgs thermometer`, docs/thermometer.md; game item: Props/Collectables/Thermometer.cs; air temperature anywhere: Environment/AirTemperature.cs);
  SnowGlobeModel (empty snow globe) + SnowGlobeDioramas (kinds, slots, dioramas, `Fit`; `-CheckArgs globe[,<id>]`; game item: Props/Collectables/SnowGlobe.cs `Register`, `Spawn`); TradeHouse.SmallModels.cs (`TriModel`: crab pot, king crab in game), TradeHouse.WhaleBoat.cs (whaleboat in game).
- Props/Collectables/LostFinds.cs: a found chart or globe the game destroyed far away returns to its first place.
- Props/Collectables/SnowGlobeSpots.cs: where the collectible globes lie in the world (put out near the player, saved on first pick up).

## Effects (docs/effects.md)
- CapeMercySfx.cs: sounds. WreckSilence.cs: all sound fades out near the wreck. TradeHouse.Lamps / .LitWindows / .Smoke / .SmokeZigzag (default chimney smoke) / .Fire (fireplace fires).

## Landmarks
- Lighthouse.cs (docs/lighthouse.md): `Build`, `BuildLight`, `DrawBlocks`, `Tick` / `UpdateGlare` (night beam), `Flatten` (ground).
- BonePostModel.cs + Effects/TradeHouse.BonePost.cs: the one 4-lantern bone lamp post (docs/effects.md).
- ChristmasTreeModel.cs (pure C#, `-CheckArgs`-free: BuildingCheck `xmastree`) + Effects/TradeHouse.ChristmasTree.cs: whale-rib Christmas tree (docs/effects.md). MakeLamp takes a lantern item KEY + realLight.
- Landmarks/WhaleSkeletonModel.cs + WhaleSkeleton.cs: the ~16 m whale skeleton in the snow west of the bay (x -193.5, z 163, head WSW).
- BeaconModel.cs (pure C#, drawn by tools: `-CheckArgs beacon`) + Beacon.cs (docs/beacon.md): `Spots`, `Build`, `BuildFire`, `Tick`.
- Monolith.cs (docs/monolith.md): easter egg, black slab on the ice + looping hum.
- Igloo.cs (docs/igloo.md): three closed decorative igloos on the ice sheet.
- SnowmanModel.cs (pure C#, `-CheckArgs snowman`) + Snowman.cs (docs/snowman.md): the snowman; `Tick` follows SnowSurface.Over / Built. PropKit `ItemMesh` = bare mesh of a game item.
- Thing.cs (docs/thing.md): easter egg, frozen spider-head in a see-through ice block, pit, tools, loop (CapeMercySfx.EasterEggLoop/PlayNear). TradeHouse.PlaceGameItem: a game item under any parent.
- Wreck/ (docs/wreck.md): Wreck.cs `TryBuild` is ONE ~460-line method; read it by range. `FindBoat`, `CutMast`, `Spar`.
  WreckSails, WreckIce (ridge, convex outline), WreckCargo (hold cargo), WreckName (painted stern name), WreckTable (chart table in the cabin), WreckChart (chart map item, fixed slot 341, lies on the table until taken), WreckChartSaves (finds a chart in an old save under slots 340..337).

## Tools (dotnet run --project tools\<name>; never part of the mod)
- BuildingCheck (validator, pictures into rajzok\, output last_*_check.txt is not tracked in git), CapeMercyGen (map), FloePreview, SnowPreview.
  Their .csproj files link mod sources by path (`..\..\<Folder>\<File>.cs`): update them when a shared source moves.
