# LampOilIsland – Sailwind mod ("Cape Mercy")

## Language
- Project language is ENGLISH (code, comments, config, logs, docs).
- Chat with the user in HUNGARIAN. The user is a beginner at modding: simple, step-by-step explanations.

## Goal
An arctic island with its own port and trade: **Cape Mercy**. Main export: lamp oil in a large barrel; the barrel is
a trade good only (no lantern refill). Design: CAPE_MERCY_design.md.

## Environment
- Sailwind 1.0.2, BepInEx 5 + Harmony, net472, C# 7.3. Game: G:\SteamLibrary\steamapps\common\Sailwind
- Build copies the DLL and the CapeMercy folder (cm_ground.bin, textures) to BepInEx\plugins\LampOilIsland
- Many other mods installed; Tamarack Island (MartelloTowerPlugin) STAYS, work next to it
- Custom Island API (com.winter.customislandapi 1.1.0): dependency only, no code copied (no licence)
- Test with a NEW save. Logs: BepInEx\LogOutput.log, BepInEx\LampOilIsland_report.txt
- Config: BepInEx\config\hu.lampoilisland.hordo.cfg, only the live player settings; keep the GUID, edit only with the game
  closed. Details and the Dev.File / Dev.User rule: docs/config.md

## Decisions
- No Unity editor: everything is built in code from fixed data files. Map generated once by tools\CapeMercyGen.
- Location 51 N, 3 W (previous location: 50.75 N, 3 E; defaults in Island.cs). World: x = lon*9000, z = (lat-36)*9000, FloatingOriginManager.RealPosToShiftingPos,
  parent Refs.shiftingWorld. Ground: Unity Terrain (IslandTerrain.cs), layer 14; fallback Island.cs mesh.
- Island shape from the user's height map (about 930 x 960 m, peak ~22 m, bay faces north), gentle terrain.
- The user dislikes a lot of moss and visible repetition; wants the hand-painted look of the game.

## How we work (the user only gives tasks and tests in the game)
- One checkout, branch main, no threads/worktrees. Topics (buildings, terrain, effects, ...) only organise the docs.
  Parallel work only when the user asks: then use the app's own sessions (worktree), and THIS session merges them back.
- Do everything yourself, never ask the user to edit a file or run a command. Loop per task:
  change -> `powershell -NoProfile -File tools\build-check.ps1` (one line, must be BUILD OK / NO FAULTS) -> commit
  (`git add <files>`, short English message `<Topic>: ...`, no approval needed) -> update the topic doc / docs/roadmap.md
  -> `powershell -NoProfile -File tools\deploy.ps1` when the user should look at it in the game -> tell them in 2-4 Hungarian
  lines what to check. deploy.ps1 refuses while Sailwind runs: then ask the user to close the game.
- Bug reports: the `bug` skill (tools\log-digest.ps1, fix, check, commit, deploy). Never read the logs whole.
- Ask the user only about design choices or destroying uncommitted/unmerged work. Never write under G:\ directly (deploy.ps1 does).
- If `git` is not found: $env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')
- Old ..\backup_* folders: do not read or search them.

## Token saving
- Never read a .cs file over ~25 KB whole: docs/code-map.md or `Grep` first, then `Read` with offset/limit. Keep code-map current.
- Use the tools\*.ps1 scripts (short output) instead of agents; `dotnet build -v q -nologo` when building by hand.
- `build-check.ps1 -CheckArgs <house>,lamps` gives full checker output only when working on that house.
- Read only the one topic file the task needs. Merges/conflicts: look only at the conflicting hunks.
- No progress logs anywhere; history = git. CLAUDE.md under 120 lines.

## Working rules
- Structure first: BuildingRules.cs holds every threshold; tools\build-check.ps1 must report NO FAULTS. A new fault type gets a rule, a check, a self-test case and a doc line.
- All effects (lights, smoke, particles, glow, sound) live in the effects code; other code only calls its helpers.
- Turn placed props only by multiples of 90 deg unless their bounding box does not matter.
- Refer to game props by KEY from PROPS_list.md. `Grep` the key there; do not read the whole list.
- Climate never touches winds/fog/rain globally, never items 820-825.
- Generated check output (tools\BuildingCheck\last_*_check.txt, rajzok\*_ellenorzes.png) is NOT tracked in git (.gitignore).

## Topic notes: read ONLY the file the task needs
| File | Read when working on |
|---|---|
| docs/buildings.md | houses, validator, harbour layout, market hall |
| docs/fittings.md | furniture and goods inside buildings |
| docs/village-boats.md | racks, woodsheds, crab pots, boats |
| docs/terrain-ice.md | ground, ice sheet, floes, rocks, dock, region look |
| docs/seasons.md | snow, seasons, trodden paths |
| docs/weather.md | weather overview and document index; open report/plan only for the relevant task |
| docs/textures.md | textures, painterly style |
| docs/effects.md | lights, lamps, smoke, lit windows |
| docs/lighthouse.md | lighthouse |
| docs/economy.md | port, trade, ledger, lamp oil barrel |
| docs/wreck.md | the wreck |
| docs/thing.md | The Thing easter egg (frozen spider-head) |
| docs/point_randy.md | Point Randy easter egg (frozen NPC, snow globe) |
| docs/snowman.md | the snowman above the harbour |
| docs/snowglobes.md | snow globe collectables (model, item, slots) |
| docs/thermometer.md | mercury thermometer (item, hanging, temperature reading) |
| docs/props.md | prop catalogue, showroom |
| docs/shop-items.md | shop items, food, drink, what the player can buy or consume |
| docs/config.md | cfg file, GUID, Dev.File / Dev.User settings |
| docs/sailwind-internals.md | how the game works: regions, water, port slots, goods, prices, ShipItem, buttons |
| docs/code-map.md | which .cs file / method holds what (read before opening any big source file) |
| docs/roadmap.md | what is open, per topic; read at the start of a new task |

## Writing notes
- Do NOT add progress logs to this file. Put notes in the matching docs/ file: current state and pitfalls only, a few
  lines; history belongs in git commit messages. Keep this file under 120 lines.
- The old full CLAUDE.md (before 2026-12-12) is only in git history (`git show af71359^:CLAUDE.md`); look there only if something is missing.
