# Roadmap

One section per topic. Open tasks only, no progress log (history = git commit messages). Details live in the topic file in brackets.

Bugs are tracked separately in [docs/bugs.md](bugs.md).

## Buildings / village (docs/buildings.md, fittings.md, village-boats.md)
- Swing doors: all 10 walk-in doors (13 leaves) confirmed in the game (walking and carried items) (docs/buildings.md).
- Game tests done: whale station, market hall, harbour layout, village houses.
- Market hall: furnished (2026-12-15, commit 3f1208d); goods on the counters and in the aisle need fine-tuning (docs/fittings.md, TO TUNE).
- Inn: COMPLETE (user 2026-12-15). The game stove behind the bar was removed. Bar buying works in the game (user test 2026-12-15, commit dfdd1cd: every bar item picks up and buys; the copied inn's own shop removed). Fittings done and validated; rest-until-morning sign on guest door 2 works in the game (2026-12-15), also without a nearby vanilla tavern (template saved in the main menu, commit 73ee1b0). Open: the sign's price is the vanilla one (no config).

## Effects (docs/effects.md)
- Done. Only new requests from other threads.
- Done (tested in game 2026-12-16): chimney smoke zigzag (docs/effects.md), thickness via F1 sliders. Later, only if asked: wind look (/12 guess), night brightness.
- TODO: footsteps SFX.
- Northern lights (2026-12-18): built, NOT game-tested. Test: F6 to "aurora peak" at night, Shift+F6 forced event, F7 line. Monolith zone (25 m) trigger done; slab itself not built.

## Terrain / ice / textures (docs/terrain-ice.md, textures.md)
- Done (terrain, dock, lighthouse).

## Climate / seasons (docs/seasons.md)
- Planned (user approved the plan 2026-12-15, not started): ice floe field per save and per season.
  1. Seed per save (stored in the save's modData), new layout each year; same seed on reload.
  2. Seasonal size of the outer floe field: winter 5 km, summer about 2.5-3 km, density about half; 4-5 steps between.
  3. Field rebuilt only on load, or when the player is 8 km+ away. Keep the ships' hulls clear of new floes.
  Not changing: the inner ice sheet (1.26 km), the channel, dock, beacons, wreck, the 8 km region.
  Open: check the hum/crack sounds follow the field size.
- Village paths done (8 paths, game-tested).
- Done: snow depth follows the season (20 cm summer, 60 cm winter), F8 timelapse test. Open: offline depth table in SnowPreview.
- Weather overview and current documents: docs/weather.md. Experimental Gjoa Haven climate model details and open in-game checks: docs/weather-plan.md and docs/weather-report.md.

## Economy (docs/economy.md)
- Done (in-game test pending, new save): lantern refilling from the lamp oil barrel; new barrels show 100 % oil (health = used part).
- Done (tested in game): lamp oil buyable and mission board working; trade table by good name (exports lamp oil, trout, north fish; imports lumber, logs, iron, fruit, staples, comfort goods); export floor 2 units.
- Open: tune BottlesPerBarrel (40 is a guess); should a part-empty barrel weigh less / sell cheaper?
- Open: tune the economy rates after a few game weeks (log lines "Cape Mercy day N"); other ports sending missions to Cape Mercy (step 4).

## Easter eggs (all easter eggs belong here, the horror wreck included)

### Horror wreck (docs/wreck.md)
- In progress: horror wreck details.
- Open, not yet game-tested (last deploy b92995e, needs a NEW save):
  - Stern: ice cut at ice level only, does the open-water gap still show?
  - Hold cargo: do crate/barrel labels show now (items at the root)? Do they fit under the deck?
  - Hull depth: waterline at -0.75 m vs ice top; the requested -2 m would flood the hold. Decide if deeper is wanted.
  - Docs: add WreckCargo.cs and WreckIce.CutIce to docs/code-map.md.

### Whale skeleton (bálna csontváz)
- Not started.

### Collectables (snow globes)
- Not started.

### Igloos (igluk)
- Model built and retained, but switched off in-game at the user's request (2026-12-16): closed decorative ice-block dome at the latest F9 point; dark vent with shared chimney smoke (docs/igloo.md). Re-enable only when requested.

### Point Randy
- Not started.

### Tricycle (tricikli)
- Not started.

### The Thing (A dolog)
- Not started.

### Monolith (monolit)
- Built (docs/monolith.md): black slab 2.2 x 4.9 x 0.54 m at x -981.8, z 98.0, looping hum within 150 m. To be checked in a new save.
