# Cape Mercy seasons, snow, and paths

Current behavior and configuration summary, checked against the code on 2026-12-17. The full implementation notes, design decisions, and test history are preserved in the [dated snapshot](archive/weather/seasons-2026-12-17.md). Start at [weather.md](weather.md) for the weather system overview.

## Season clock

`CapeMercySeason` maps the game day to a repeating seasonal snow value from 0 (summer) to 1 (winter). The default year is 92 days: winter 0–22, spring 23–45, summer 46–68, autumn 69–91. If the Sailwind Climate mod is present and `FollowClimateMod` is enabled, its configured year length is used; otherwise `[Season] DaysInYear` defaults to 92. Snow melts during the second half of spring and returns during the first half of autumn. The transition is smoothed and includes time of day.

## Seasonal ground and snow

Seasonal snow cover is enabled by default (`[Season] SnowCover=true`). It varies the snowy share of land from `SummerSnowShare=0.15` to `WinterSnowShare2=1.0`. Winter snow excludes cliffs steeper than 39 degrees and a 2 m strip beside open water in the bay. The map favors high, north-facing, hollow, and lee areas; the implementation and weighting details are in the dated snapshot.

Snow depth changes with the written cover: `[Season] SnowDepthSummerM=0.2`, `[Season] SnowDepthWinterM=0.6`. `[Season] RockSnow=true` adds caps/rings or buries stones under snow. `[Season] SnowSurface=true` creates the walkable-height snow surface and is enabled by default; it has no collider. Snow is excluded from cleared building yards; gaps narrower than 18 m between them are cleared too (SnowSurface `GapM`), and the snow slopes down to the yards over 3 m (`EdgeM`); verified in game. The yards themselves (TradeHouse.BlocksAny + 2.5 m) show the paths' trodden snow: a ninth ground layer painted by CapeMercySnow. `[Season] RoofSnow=true` (RoofSnow.cs) puts up to 18 cm on every mesh with the "roof" material (bare in summer, no collider). Verified in game: the rim texture (no stripes), bare roofs after the full melt.

Pitfall: the snow surface must sink/rise with the ground (`IslandRange.Follow`, see terrain-ice.md). Verified in game on a new save: 60 cm winter snow visible. F7 logs the height over the ground and the terrain y offset (0.00 expected).

Snowfall flakes never enter the sea: a collision plane at the sea level (`CapeMercySnowfall.SeaPlane`) kills them, the flake box is cut above the water, and the renderers are off underwater (`SwimEffects.isUnderwater`). Verified in game: no snow underwater. Not yet verified: no flakes falling below the surface seen from a deck or dock.

## Trodden paths

`[Paths] Enabled=true` adds bare-earth paths in summer and packed snow in winter. Defaults: `WidthM=1.4`, `PackedSnowM=0.04`, `TroddenSnowTexture=Snow006`. The default network connects the dwellings, trading house, market hall, inn, fish house, whale station, boathouse, and lighthouse. Path routes and waypoint adjustments are documented in the snapshot and `TrailPaths.DefaultSpec`.

## Seasonal region appearance and diagnostics

`[Environment] ArcticFollowsSeason=true` blends the island region's appearance between summer and winter settings. Sea colour remains seasonally constant. Use F7 for the season report; F8 runs a diagnostic year timelapse without changing the saved game date.

Important controls include `[Season] Enabled`, `FollowClimateMod`, `DaysInYear`, `ForceSnow`, `TestDayOffset`, `SnowCover`, `SummerSnowShare`, `WinterSnowShare2`, `SnowDepthSummerM`, and `SnowDepthWinterM`. The complete historical list, implementation details, and game test results are in [the dated snapshot](archive/weather/seasons-2026-12-17.md).


## Arctic sun (removed)

A trial midnight sun / short winter day (Harmony postfix on `Sun.Update`) was tested in game, worked, and was taken out for now at the user's request. Code: commit 7841e4e.
