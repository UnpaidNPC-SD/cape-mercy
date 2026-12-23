# Roadmap

One section per topic. Open tasks only, no progress log (history = git commit messages). Details live in the topic file in brackets.

Bugs are tracked separately in [docs/bugs.md](bugs.md).

## Buildings / village (docs/buildings.md, fittings.md, village-boats.md)
- Swing doors: all 10 walk-in doors (13 leaves) confirmed in the game (walking and carried items) (docs/buildings.md).
- Game tests done: whale station, market hall, harbour layout, village houses.
- Market hall: furnished (2026-12-15, commit 3f1208d); fireplace, tray fish and salmon confirmed in game; goods on the counters and in the aisle need fine-tuning (docs/fittings.md, TO TUNE).
- Inn rework (plan approved by the user 2026-12-23): steps 1-2 (common table, benches, plates with food for sale) built, to be tested in the game.
  Next: whale-rib chandelier with 2-3 lamps over the common table (hung from the ridge, bottom ~2.3 m); hearth corner (two chairs with
  hides, kettle, firewood, crossed harpoons above); coat pegs + boots right of the door; memorial wall between the guest doors (clock,
  bone, old net with floats); framed charcoal picture of a whale among the ice on the kitchen wall between the kitchen door and the bar
  (dark frame like the trading house picture, about 75 x 100 cm; the user supplies the picture).
- Inn: COMPLETE (user 2026-12-15). The game stove behind the bar was removed. Bar buying works in the game (user test 2026-12-15, commit dfdd1cd: every bar item picks up and buys; the copied inn's own shop removed). Fittings done and validated; rest-until-morning sign on guest door 2 works in the game (2026-12-15), now the mod's own sign (no vanilla tavern copied). Open: the raw price is fixed at 75 (no config).

## Mercury thermometer (docs/thermometer.md)
- Done, confirmed in game (docs/thermometer.md): C and F version, hangs on a lamp hook, sold at the light & oil stall.

## Effects (docs/effects.md)
- Done. Only new requests from other threads.
- Done (tested in game 2026-12-16): chimney smoke zigzag (docs/effects.md), thickness via F1 sliders. Later, only if asked: wind look (/12 guess), night brightness.
- Footsteps: the game's own sounds by tag (snow and ice = sand, rocks = stone); verified in game. An own snow sound only if asked.
- Northern lights (2026-12-18): done; F6 peak scene, glow and the monolith 25 m trigger tested in game. Natural nights (with sky clearing) tested too. Open: watch their frequency at 0.3.

## Terrain / ice / textures (docs/terrain-ice.md, textures.md)
- Done (terrain, dock, lighthouse).
- Preparation in the main menu: played by the user 2026-12-21 (all four test points), no errors of ours in the last two logs. Island 8.4 s -> 1.7-2.0 s,
  snow surface 2.0 s -> 0.2 s, ready 20-26 s after the menu starts; the quick click's log was not seen. Left: stone meshes 1.0 s; the ice built at once 9.5-10.4 s
  (as before: its pictures were not the slow part; time its steps first).

## Climate / seasons (docs/seasons.md)
- Seasonal floe field per save: deployed; F11 rebuild with a new layout per step verified in game, rest not yet (docs/terrain-ice.md "SEASONAL floe field").
  Test: new save -> log "ice floe field (new field ...; seed N ...)"; save + reload -> "restored from the save", same seed/step;
  TestDayOffset to summer + sail 8 km away -> "rebuilding the field"; no hitch, boats clear.
  Open: hum/crack sounds at the summer edge;.
  Not changing: the inner ice sheet (1.26 km), the channel, dock, beacons, wreck, the 8 km region.
- Village paths done (8 paths, game-tested).
- Done: snow depth follows the season (20 cm summer, 60 cm winter), F8 timelapse test. Open: offline depth table in SnowPreview.
- Weather overview and current documents: docs/weather.md. Experimental Gjoa Haven climate model details and open in-game checks: docs/weather-plan.md and docs/weather-report.md.

## Economy (docs/economy.md)
- Done (tested in game): lamp oil buyable and mission board working; trade table by good name (exports lamp oil, trout, north fish; imports lumber, logs, iron, fruit, staples, comfort goods).
- Open: tune BottlesPerBarrel (40 is a guess); should a part-empty barrel weigh less / sell cheaper?
- Open: tune the economy rates after a few game weeks (log lines "Cape Mercy day N"); test in game: trader boats and price report ages.
- Open: Legacy model: imports recover within about 10 days, stock stops at 16.5, and goods missions to and from far ports (log "offers goods missions to": lamp oil to alankh / emerald; log "missions offered here by": fewer than 23 ports with none).
- Open: test the Vanilla economy model (F1 > Port > EconomyModel): switch both ways, new save (imports about -9..-16, log line "economy model": 7 ports, 47 goods, stops at 16.5).
- Recovery point: verified in game (two ropes; the boat stays as left elsewhere; also after save + load).

## Easter eggs (all easter eggs belong here, the horror wreck included)

### Horror wreck (docs/wreck.md)
- In progress: horror wreck details.
- Open, not yet game-tested (needs a NEW save):
  - Hold cargo: do crate/barrel labels show now (items at the root)? Do they fit under the deck?

### Whale skeleton (bálna csontváz)
- Built and verified in game (Landmarks/WhaleSkeleton.cs, west of the bay, half sunk in the snow).

### Collectables (snow globes) (docs/snowglobes.md)
- Empty globe (25 cm glass, hammer-nailable) verified in game. Dioramas in game: monolith, lighthouse, king crab on
  pot, igloo; deployed, to be tested: wreck, the Thing's ice block. Dropped by the user: beacon, whaleboat, whale bones, lights.
- Shake snow (right click while held): flake size verified; flakes escaping the glass fixed, deployed, to be tested.
- Bone Christmas tree globe (slot 445) verified in game.
- Collectibles only; placed at their seven spots (deployed, to be tested). Then: remove the J test key.

### Point Randy (docs/point_randy.md)
- Design approved: frozen sitting Randy from the game's modular NPC parts, sunk in snow; snow globe on the head later.
- Figure on the rock in game: judge pose/colours, then icicles, snow globe.

### Tricycle (tricikli)
- Not started.

### The Thing (A dolog)
- Built (docs/thing.md; verified in game): spider-head frozen in an ice block beside its pit at x 700, z 700, one leg
  sticking out, pickaxe + 2 shovels + lantern left behind, looping The_thing_sfx.ogg. No animation.

### Monolith (monolit)
- Built (docs/monolith.md): black slab 2.2 x 4.9 x 0.54 m at x -981.8, z 98.0, looping hum within 65 m. Verified in game.
