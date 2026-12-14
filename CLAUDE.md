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
- Config: BepInEx\config\hu.lampoilisland.hordo.cfg, only the 21 live player settings; keep the GUID, edit only with the game
  closed. Details and the Dev.File / Dev.User rule: docs/config.md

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
- SHARED files (list: "shared" in .claude/ownership.json, e.g. CLAUDE.md, Plugin.cs, docs/roadmap.md, sailwind-internals.md,
  config.md, code-map.md): only the coordinating session edits them. Another
  thread puts a proposal in its reply (new Sailwind fact, roadmap change) and the coordinator writes it in.
- Each thread edits only its own topic file (table below); roadmap changes go to the coordinator as proposals (roadmap has one section per thread).
- Parallel threads: only an area that works in parallel gets its own worktree (the rest work here, one at a time),
  at CapeMercy_Worktrees\<area>, branch thread/<area>, made by
  `tools\worktree.ps1` after the user approves. Start there with `/thread-start <area>`; end with `/thread-finish`.
  File ownership = .claude/ownership.json (single source; guard hook uses env CM_AREA); area notes = .claude/rules/.
- Build without touching the game: `tools\build-check.ps1`. Deploy only with `/deploy-test` (one branch at a time).
  commit / merge / push / worktree remove always ask the user. The coordinator merges with `/merge-thread <area>`.
- Size: CLAUDE.md under 120 lines; topic files about 200 lines is a recommendation only, never split a document that belongs together.

## Working rules
- Structure first: BuildingRules.cs holds every threshold; `dotnet run --project tools\BuildingCheck` (`-- selftest`,
  `-- <house> lamps`) must report NO FAULTS. A new fault type gets a rule, a check, a self-test case and a doc line.
- All effects (lights, smoke, particles, glow, sound) belong to the Effects thread; others only call the helpers.
- Turn placed props only by multiples of 90 deg unless their bounding box does not matter.
- Refer to game props by KEY from PROPS_list.md. `Grep` the key there; do not read the whole list.
- Climate never touches winds/fog/rain globally, never items 820-825.
- Token saving: never read a .cs file over ~25 KB whole. Find the method with docs/code-map.md or `Grep`, then `Read` with
  offset/limit. Keep tool output short (`dotnet build -v q -nologo`); one topic per session, `/clear` after a commit.
- Generated check output (tools\BuildingCheck\last_*_check.txt, rajzok\*_ellenorzes.png) is NOT tracked in git (.gitignore).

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
| docs/shop-items.md | shop items, food, drink, what the player can buy or consume |
| docs/config.md | cfg file, GUID, Dev.File / Dev.User settings |
| docs/sailwind-internals.md | how the game works: regions, water, port slots, goods, prices, ShipItem, buttons |
| docs/code-map.md | which .cs file / method holds what (read before opening any big source file) |
| docs/roadmap.md | what is open, per thread; read at the start of a new task |

## Writing notes
- Do NOT add progress logs to this file. Put notes in the matching docs/ file: current state and pitfalls only, a few
  lines; history belongs in git commit messages. Keep this file under 120 lines.
- The old full CLAUDE.md (before 2026-12-12) is only in git history (`git show af71359^:CLAUDE.md`); look there only if something is missing.
