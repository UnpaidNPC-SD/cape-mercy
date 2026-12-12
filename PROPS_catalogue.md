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

## 8. Numbers and names looked up (2026-12-12, user's request)

Two numberings exist: ROUND 1 = the first showroom (only the 22 chosen ones are known, from section 6; that list file was
overwritten), TODAY = BepInEx\CapeMercy_props.txt of the game run at 15:30:01 (226 candidates; the showroom labels now show
these). 83 and 195 are larger than the round-1 list, so they are today's; 17, 49, 50, 75 were not in the round-1 choice, so
they are read as today's numbers too.

| Szám | Tárgy neve | Megjegyzés |
|---|---|---|
| 33 | oakum | round 1 number (CHOSEN). CONFLICT: today No 33 = north fish (M) |
| 32 | hammer | round 1 number (CHOSEN). CONFLICT: today No 32 = trout (M) |
| 31 | axe | round 1 number (CHOSEN). CONFLICT: today No 31 = salmon (E) |
| 30 | pot big | round 1 number (CHOSEN). CONFLICT: today No 30 = crate books |
| 29 | pot | round 1 number (CHOSEN). CONFLICT: today No 29 = crate generic goods |
| 26 | lantern M big | round 1 number (CHOSEN). CONFLICT: today No 26 = crate medicine |
| 25 | lantern oil bottle | round 1 number (CHOSEN). CONFLICT: today No 25 = crate grain |
| 24 | lantern candle crate | round 1 number (CHOSEN). CONFLICT: today No 24 = barrel spices |
| 22 | basket A | round 1 number (CHOSEN). CONFLICT: today No 22 = crate gold |
| 21 | crate of firewood | round 1 number (CHOSEN). CONFLICT: today No 21 = crate iron |
| 47 | smoking rack M | round 1 number (CHOSEN). CONFLICT: today No 47 = bucket |
| 20 | stove_small_M | round 1 number (CHOSEN). CONFLICT: today No 20 = crate gems |
| 16 | broom | round 1 number (CHOSEN). CONFLICT: today No 16 = crate pork |
| 15 | chair M large 2 | round 1 number (CHOSEN). CONFLICT: today No 15 = crate sausages |
| 11 | bucket | round 1 number (CHOSEN). CONFLICT: today No 11 = barrel rum |
| 10 | table M large | round 1 number (CHOSEN). CONFLICT: today No 10 = barrel water |
| 5 | crate generic goods | round 1 number (CHOSEN). CONFLICT: today No 5 = crate tea (good) |
| 1 | barrel water | round 1 number (CHOSEN). CONFLICT: today No 1 = crate salmon (E) |
| 51 | kettle M | round 1 number (CHOSEN). CONFLICT: today No 51 = chair M small |
| 52 | salt barrel | round 1 number (CHOSEN). CONFLICT: today No 52 = chair M large 1 |
| 34 | oar | round 1 number (CHOSEN). CONFLICT: today No 34 = empty bottle |
| 36 | clock M | round 1 number (CHOSEN). CONFLICT: today No 36 = wine |
| 17 | 17 crate bananas | today's number; item [17], 1.27 x 1.09 x 1.23 m |
| 83 | 114 lantern M | today's number; item [114], 0.28 x 0.51 x 0.19 m, has a light |
| 195 | ladder | today's number; scene object of "the ocean", 0.71 x 0.22 x 0.54 m |
| 49 | 72 table generic | today's number; item [72], 0.94 x 2.15 x 0.70 m (lies on its side in the item frame) |
| 50 | 73 table generic 2 | today's number; item [73], 1.40 x 2.15 x 0.77 m (lies on its side in the item frame) |
| 75 | 106 stove_small_E | today's number; item [106], 0.88 x 0.78 x 0.88 m, East (E) style |
| - | logs huge bundle | nincs a katalógusban |
| - | lumber very large bundle | nincs a katalógusban |
| - | marble very large crate | nincs a katalógusban |

Missing (not in the catalogue): logs huge bundle, lumber very large bundle, marble very large crate. No number was found; the
game's data contains the words "huge bundle", "very large bundle" and "marble", but none of these items is in our catalogue.
Conflicting numbers: all 22 round-1 numbers (33, 32, 31, 30, 29, 26, 25, 24, 22, 21, 47, 20, 16, 15, 11, 10, 5, 1, 51, 52, 34, 36)
mean a DIFFERENT item in today's list (see the last column). Duplicates inside the request: none (no number and no item twice).
Always refer to props by NAME (PROPS_list.md), not by number.
