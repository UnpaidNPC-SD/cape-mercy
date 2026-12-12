# Cape Mercy – props we can reuse for the fishing village (round 1)

Date: 2026-12-12. Source: an offline name scan of the game's data files (Sailwind_Data\level*, sharedassets*,
resources.assets; scratchpad script scan_names.py) + what our own code already builds.
NOT yet checked in the game: sizes, looks and whether the object is reachable at our build time. Next step: an
in-game catalogue dump (see the end).

Style key: the game's regions are **M = Medi / Aestrin** (European, the best match for a northern village),
**A = Al'Ankh** (Arab), **E = Emerald** (East Asian), **L = Lagoon**. Prefer M, then neutral wood/stone things.

How we can use them (already working in our code):
- **Items** (PrefabsDirectory.directory[...]) -> a static copy of the LOOKS (TradeHouse.Harbour PropAt / Looks), not an item.
- **Scene objects** of other islands (Resources.FindObjectsOfTypeAll<GameObject>, like 'well_M' was found) -> same, copy the meshes.

## 1. Items (PrefabsDirectory) – good for a fishing village

| Group | Item (index name) | Note |
|---|---|---|
| Fish | 37 north fish (M), trout, 33 salmon (E), 38 blackfin hunter (M), tuna, eel | user: only "north fish" + "trout" so far |
| Fish processing | **374/375/376 drying rack A/E/M**, **377/378/379 smoking rack A/E/M**, **385 salt barrel**, 381 brining jar small, 370-372 slicing knife A/E/M | drying/smoking racks = ready "fish racks" (M version!) |
| Barrels | 10 barrel water, 11 barrel rum, 12 barrel beer, 385 salt barrel, 386 coffee barrel, our lamp oil barrel (215) | already used: barrel/cask/keg filter |
| Crates | 14 crate north fish (M), 104 crate of fishing hooks, 108 crate of firewood, 29 crate generic goods, 1/6/9 fish crates | fish crates fit the dock |
| Fishing gear | 95 fishing rod 1, 99 fishing hook | rods against a wall / rack |
| Firewood | 71 fuel wood, 282/283 fuel wood chopped 1/2, 280/281 junk driftwood 1/2 | woodsheds, the beach (driftwood!) |
| Tools | 158 axe (already used), 159 hammer, 94 broom, 168 oar, 166 oakum | boathouse, workshop |
| Kitchen | 156 pot, 157 pot big, 382-384 kettle A/E/M, 105 stove_small_M, 100 mug wood | inn, tryworks (big pot = try-pot?) |
| Baskets | 109 basket A, 70 bucket | fish baskets, buckets on the dock |
| Lights | 133 lantern M big, 130 lantern candle, 132 lantern oil bottle, 112/113/134 lantern E red/green/blue | M big = the oil-lamp look we want |
| Furniture | 64/65 table M small/large, 74 chair M small, 185-187 wall shelf A/E/M, 180 shelves A, 170-172 clock A/E/M | inn hall (user: Aestrin furniture later) |
| Decoration | 135/136 wind chimes metal/bamboo, 120-126/240-263 paintings (M ones), 190-196 flower pots, 300-302 pipe A/E/M | inn, houses |

## 2. Scene objects (other islands) – candidates

Numbers = how many copies the scan saw, and where (the island scenes).

| Group | Object | Where (style) | Note |
|---|---|---|---|
| Barrels/crates | `open barrel` | Fort Aestrin 56, Dragon Cliffs, Mt Malefic... (M) | open barrel (fish/salt) |
| | `crate (static)`, `crate small (static)`, `big crate` | everywhere, most in Fort Aestrin (M) | stacks on the dock |
| | `Mod_BigBarrel`, `Mod_BigCrate`, `Mod_SmallBarrel`, `Mod_SmallCrate01/02` (Prefab_*_color01) | Gold Rock (A) | a separate barrel/crate pack, neutral look? |
| | `static package big` | hideout, Swamp Temple | bundles/sacks? |
| Wood | `logs` (Swamp Shipyard 37, Chronos 13), `lumber` (Swamp Shipyard 19) | L / M | log piles, plank stacks for the boathouse |
| Dock | `dock_poles` (many islands), `dock`, `stone dock` / `cap` / `low` / `stairs` (Fort Aestrin, M) | M / A | the user wants NO quay; poles may help |
| | `dock_mooring` / `dock_mooring M` / `E` | already used (bollard) | |
| | `crane` | Swamp Shipyard, Gold Rock, Fort Aestrin, Dragon Cliffs | harbour crane / whale station hoist! |
| Fences | `fence planks` (Swamp Temple, onsen), `fence simple` (many, M too), `fence stone` (Neverdin, hideout...) | | yards, fish-rack rows |
| Village life | `clothesline` (Gold Rock 27, Crab Beach, Oasis M, Mt Malefic, Eastwind M...) | M too | washing lines between houses |
| | `cart`, `cart_2w` (Eastwind M 7), `cart_4w` | M / A | hand cart on the dock |
| | `pickaxe` (Eastwind M, cave M), `tools` | M | |
| | `bench medi 1/2` | many M islands | bench in front of the inn |
| | `market stall medi 1/2/3` | Fort Aestrin, Chronos... (M) | fish market stall on the dock |
| | `ladder` | ocean scene, cave M | against the boathouse / fish house |
| | `tent_cloth` + `tent_stakes` | monastery M | a small camp / sail cover |
| | `straw` | Gold Rock | |
| | `well_M` | Chronos, Eastwind M, Mt Malefic, Oasis M... | user: NO well (removed) |
| Lights | `streetlamp medi` (Fort Aestrin 64, Chronos 52...), `lamppost A`, `light post A (big)`, `candle M wall` | M | street lamps along the path (with [Buildings] Lamps later) |
| | `pref_Brazier_03_Lit` (Gold Rock), `fuel fire particles`, `smoke particles` | | a fire / smoke from the tryworks chimney |
| Flags | `flag M`, `banner M post`, `wind_vane`, `wind_flag` | M | flagpole at the trading house, wind vane |
| Inside | `furniture chair M`, `furniture_table_1..5`, `bookshelf`, `bookshelf 2`, `wall shelf`, `shop stove A`, `hammock` | M (Fort Aestrin, Siren Song) | for the furnished inn later |
| Nature | `rock1`, `rock2`, `flatrocks`, `extra rocks` | | we have our own rocks; maybe not |
| Ambience | `seagulls` (ocean scene 7, Alchemist) | | seagull birds/sound over the bay! |
| People | `shopkeeper`, `tavern rumor dude`, `Modular NPC` (Modular_Characters) | | villagers standing around (only if it is simple) |

## 3. Things the game does NOT have (the scan found no such names)

Fishing nets, buoys/floats, lobster/crab pots, rowing boats/dinghies, harpoons, whale bones, sledges, skis, ice tools.
-> these stay built in code (we already have: net racks with a drawn net + cork floats, the rowing boat,
whale-jaw arch, flensing-spade rack, capstan, rope coil).

## 4. Already built in our code (TradeHouse.*)

| Prop | File | State |
|---|---|---|
| Fish racks (A-frame poles + the game's fish) | TradeHouse.Village.cs | on |
| Net racks (posts, pole, net texture Net004B, cork floats) | TradeHouse.Village.cs | on |
| Woodsheds (lean-to, Logs001, chopping block + the game's axe) | TradeHouse.Village.cs | on |
| Rowing boat, oars, workbench (boathouse) | TradeHouse.Boathouse.cs | off ([Boathouse] RowingBoat, [Buildings] Furniture) |
| Capstan, rope coil, flensing-spade rack, whale-jaw arch, lamp post (whale station) | TradeHouse.Harbour.cs | partly off (Furniture) |
| Work table with fish, fish rail, barrels/crates (fish house) | TradeHouse.Harbour.cs | off (Furniture) |
| Mooring posts + the game's bollard | CapeMercyDock.cs | on |

## 5. In-game catalogue and showroom (built: TradeHouse.Props.cs)

- [Props] Catalogue = true -> BepInEx\CapeMercy_props.txt: number, name, source (item index or island scene), real size,
  triangles, LOD, colliders, materials/shaders, notes (SHOWROOM / STATIC BATCH = cannot be copied / particles, light, sound).
- [Props] Showroom = true -> one copy of each usable candidate in rows on the dock ice north of the trading house
  (ShowroomStart "-124,146", rows run east, the next row 7 m further north), a yellow label "number name" above each.
- After choosing: write down the numbers you like, then [Props] Showroom = false.

## 6. The user's first choice (2026-12-12)

Showroom numbers 33, 32, 31, 30, 29, 26, 25, 24, 22, 21, 47, 20, 16, 15, 11, 10, 5, 1, 51, 52, 34, 36 =
oakum, hammer, axe, pot big, pot, lantern M big, lantern oil bottle, lantern candle crate, basket A, crate of firewood,
smoking rack M, stove_small_M, broom, chair M large 2, bucket, table M large, crate generic goods, barrel water, kettle M,
salt barrel, oar, clock M. Stored by name in [Props] Chosen (all are the game's items). Where they go: next step.

## 7. Round 2 of choosing (2026-12-12)

The user wants to choose from more of the game's things (knives, bigger crates...). The in-game catalogue now takes every
crate / barrel / box, the slicing knives, tables, chairs, beds, stoves, lanterns, mugs, navigation tools, maps, paintings,
pipes, tobacco crates etc. The showroom ([Props] ShowroomShows = new) shows only the ones NOT chosen yet, numbered as in
BepInEx\CapeMercy_props.txt. Already used without choosing: slicing knife M (on the fish house's big table).
