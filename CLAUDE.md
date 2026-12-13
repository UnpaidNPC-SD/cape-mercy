# LampOilIsland – Sailwind mod ("Cape Mercy")

## Language
- Project language is ENGLISH (code, comments, config, logs, docs).
- Chat with the user in HUNGARIAN. The user is a beginner at modding: simple, step-by-step explanations.

## Goal
An arctic island with its own port and trade: **Cape Mercy**. Main export: lamp oil in a large barrel; extra: refilling
lanterns from it. Design: CAPE_MERCY_design.md.

## Environment
- Sailwind 1.0.2, BepInEx 5 + Harmony, net472, C# 7.3. Game: G:\SteamLibrary\steamapps\common\Sailwind
- Build copies the DLL and the CapeMercy folder (cm_ground.bin, textures) to BepInEx\plugins\LampOilIsland
- Many other mods installed; Tamarack Island (MartelloTowerPlugin) STAYS, work next to it
- Custom Island API (com.winter.customislandapi 1.1.0): dependency only, no code copied (no licence)
- Test with a NEW save. Logs: BepInEx\LogOutput.log, BepInEx\LampOilIsland_report.txt
- Config: BepInEx\config\hu.lampoilisland.hordo.cfg (keep this GUID; edit only while the game is closed). It holds ONLY
  the 17 live player settings ([Sound], [Environment] Arctic*, [Season] Enabled/FollowClimateMod/ForceSnow/TestDayOffset).
  Everything else is internal: `Dev.File.Bind(...)` (Dev.cs), hidden and in memory; the default in the code IS the value
  (tune it in code + rebuild). A new setting is internal by default; `Dev.User.Bind` only if the player may change it AND
  the code re-reads it every frame.

## Decisions
- No Unity editor: everything is built in code from fixed data files. Map generated once by tools\CapeMercyGen.
- Location 45 N, 3 W. World: x = lon*9000, z = (lat-36)*9000, FloatingOriginManager.RealPosToShiftingPos,
  parent Refs.shiftingWorld. Ground: Unity Terrain (IslandTerrain.cs), layer 14; fallback Island.cs mesh.
- Island shape from the user's height map (about 930 x 960 m, peak ~22 m, bay faces north), gentle terrain.
- The user dislikes a lot of moss and visible repetition; wants the hand-painted look of the game.

## Git and threads
- Repo in this folder, branch main. Several sessions (threads) share it.
- Before changing anything check `git status` (commit the last state if needed); after a finished step commit with a short
  English message naming the thread. `git add <files>` only your own files, never `git add -A` while others have work.
- If `git` is not found: $env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')
- Old ..\backup_* folders: do not read or search them.

## Working rules
- Structure first: BuildingRules.cs holds every threshold; `dotnet run --project tools\BuildingCheck` (`-- selftest`,
  `-- <house> lamps`) must report NO FAULTS. A new fault type gets a rule, a check, a self-test case and a doc line.
- All effects (lights, smoke, particles, glow, sound) belong to the Effects thread; others only call the helpers.
- Turn placed props only by multiples of 90 deg unless their bounding box does not matter.
- Refer to game props by KEY from PROPS_list.md.
- Climate never touches winds/fog/rain globally, never items 820-825.

## Topic notes: read ONLY the file the task needs
| File | Read when working on |
|---|---|
| docs/buildings.md | houses, validator, harbour layout, market hall |
| docs/fittings.md | furniture and goods inside buildings |
| docs/village-boats.md | racks, woodsheds, crab pots, boats |
| docs/terrain-ice.md | ground, ice sheet, floes, rocks, dock, region look |
| docs/seasons.md | snow, seasons, trodden paths |
| docs/textures.md | textures, painterly style |
| docs/effects.md | lights, lamps, smoke, lit windows |
| docs/lighthouse.md | lighthouse |
| docs/economy.md | port, trade, ledger, lamp oil barrel |
| docs/wreck.md | the wreck |
| docs/props.md | prop catalogue, showroom |

## Writing notes
- Do NOT add progress logs to this file. Put notes in the matching docs/ file: current state and pitfalls only, a few
  lines; history belongs in git commit messages. Keep this file under 120 lines.
- docs/archive_CLAUDE_2026-12-12.md is the old full file: do not read it unless something is missing.

## Game mechanics we learned
- Region (lights, fog, weather colours): RegionBlender, switches only when a Region trigger is crossed.
- Water: Crest; waves are damped in shallow water (AttenuationInShallows 0.95) by sea floor depth.
- Port.ports is originally Port[34] (Refs.portCount), every slot taken (8 = Tamarack). Slot 7
  "Test Port" is used by Terra Incognita too -> NOT usable. New port: a slot above 34 with the Custom
  Island API (avoid 67, another mod uses it).
- The goods array is 65 long; good index -> item index: i<=30 the same, otherwise +170.
- Price: IslandMarket.GetGoodPriceAtSupply from the base price and the stock; the display comes from PriceReports.
- GoPointerButton (clickable button): RequireComponent(Renderer) -> only on a visible model; on an empty
  object AddComponent returns null. (The Cape Mercy port was created at slot 34, the book on the crate.)
- ShipItem: spawn at the root (not under shiftingWorld), sold=true, then SaveablePrefab.RegisterToSave().
- Tamarack creates a port by adding Port, IslandEconomy, IslandMarket, IslandMarketWarehouseArea to an
  empty object in code (PortMake), with its own clickable trade office (EconomyUI is global).


## Next steps
- Waiting for game tests: whale station, market hall, new harbour layout, fittings, oil lamps (details in docs/).
- Then: dwellings and village path, furniture / chimneys back (each validated).
- Later: dock wood textures, keeper's house, horror wreck details, weather and own map, seasons, lantern refilling
  from the barrel (ShipItemLanternFuel).
