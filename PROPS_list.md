# Cape Mercy - the game's props we can copy (shared list for every thread)

Made 2026-12-12 from the game's own dump BepInEx\CapeMercy_props.txt (TradeHouse.Props.cs, [Props] Catalogue = true;
226 candidates). The "No" = the number on the showroom label and in that file (it can change when the list changes:
always refer to a prop by its KEY). Background and the offline name scan: PROPS_catalogue.md.

## How to use a prop in code (looks only, a static copy, NOT a game item)

- `Kind k = ItemKind("key")` (TradeHouse.FishProps.cs): the game's item (PrefabsDirectory) by its key = the name in lower case
  without the leading item number and the " (n)" copy number (TradeHouse.PropKey). null if the game has no such item.
- Scene objects ("scene '...'" in the source column) are found by name only while that island's scene is loaded; only
  "the ocean" ones are certain at our build time. `TradeHouse.ChosenProps[key]` holds the chosen ones' source GameObject,
  but it is filled only AFTER the ice (BuildProps), too late for the houses: use ItemKind for items.
- Placing (inside a TradeHouse Begin(...) frame): `PutItem(done, k, rotation, pos, solid, inside, on, ...)` (bottom at pos.y,
  middle at pos.x/z, recorded for the overlap check CheckFittings) or `PropAt(k, rot, target, top, solid)`; `LayFlat(k.b)` lays a
  long thing (fish, knife, axe) on its side; `TableUpright` stands up an item table (item tables LIE ON THEIR SIDE in the item
  frame: "table M large" 1.05 x 1.85 x 0.75 = lying). solid = a BoxCollider on layer 14.
- Size = the source's real size (with its scale) in ITS OWN frame, before any turn. "has": light / particles / sound /
  animated parts of the source; the copy takes only the meshes (no lights, no particles, no sound).
- Rules from the user: only the fish "north fish (M)" and "trout (M)"; no fish slices/fillets; NO signs; no well; M (Aestrin)
  style preferred. Things the game does NOT have (nets, buoys, traps, boats, harpoons, whale bones) are built in code
  (whaleboat: WhaleBoatModel.cs). To refresh this list: run the game with [Props] Catalogue on, then rebuild this file from
  BepInEx\CapeMercy_props.txt.

## The list

### Fish and fish processing

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 1 | `crate salmon (e)` | item [1] | 1.27 x 0.71 x 1.03 | 676 |  || USED: warehouse room |
| 9 | `crate sunspot fish (a)` | item [9] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 14 | `crate north fish (m)` | item [14] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 18 | `crate trout (m)` | item [18] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 19 | `crate eel (e)` | item [19] | 1.06 x 0.46 x 0.63 | 340 |  |  |
| 31 | `salmon (e)` | item [33] | 0.82 x 0.12 x 0.26 | 324 | particles |  |
| 32 | `trout (m)` | item [36] | 0.68 x 0.11 x 0.31 | 270 | particles | USED: fish house, fish racks |
| 33 | `north fish (m)` | item [37] | 0.48 x 0.09 x 0.33 | 258 | particles | USED: fish house, fish racks |
| 67 | `fishing rod 1` | item [95] | 0.23 x 2.53 x 1.83 | 780 | particles, animated, skinned mesh, sound |  |
| 68 | `fishing hook` | item [99] | 0.01 x 0.25 x 0.07 | 60 |  |  |
| 73 | `crate of fishing hooks` | item [104] | 1.06 x 0.46 x 0.63 | 340 |  || USED: boathouse north walkway |
| 164 | `slicing knife a` | item [370] | 0.03 x 0.15 x 0.61 | 284 |  |  |
| 165 | `slicing knife e` | item [371] | 0.05 x 0.14 x 0.69 | 348 |  |  |
| 166 | `slicing knife m` | item [372] | 0.03 x 0.08 x 0.72 | 200 |  | USED: fish house big table, whale station block |
| 168 | `drying rack a` | item [374] | 0.64 x 1.44 x 1.34 | 1368 |  |  |
| 169 | `drying rack e` | item [375] | 1.17 x 1.17 x 1.21 | 2320 |  |  |
| 170 | `drying rack m` | item [376] | 0.91 x 1.45 x 1.84 | 1256 |  |  |
| 171 | `smoking rack a` | item [377] | 1.06 x 1.33 x 0.71 | 1500 | light, particles, sound |  |
| 172 | `smoking rack e` | item [378] | 0.89 x 1.32 x 0.89 | 1388 | light, particles, sound |  |
| 173 | `smoking rack m` | item [379] | 0.84 x 1.63 x 0.84 | 1560 | light, particles, sound | CHOSEN, USED: fish house west end |
| 174 | `brining jar small` | item [381] | 0.58 x 0.58 x 0.76 | 362 |  |  |
| 178 | `salt barrel` | item [385] | 0.40 x 0.43 x 0.40 | 844 | particles | CHOSEN, USED: fish house + outside the barn door, warehouse room |

### Crates, barrels, boxes

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 2 | `crate dates (good)` | item [2] | 1.06 x 0.46 x 0.63 | 340 |  |  |
| 3 | `crate coconuts (good)` | item [3] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 4 | `crate lamb (good)` | item [4] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 5 | `crate tea (good)` | item [5] | 1.27 x 0.71 x 1.03 | 676 |  || USED: warehouse room |
| 6 | `crate tuna (a)` | item [6] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 7 | `crate cheese (good)` | item [7] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 8 | `crate goat cheese (good)` | item [8] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 10 | `barrel water` | item [10] | 1.00 x 1.07 x 1.01 | 804 |  | CHOSEN, USED: fish house + outside, whale station (oil barrels), warehouse room |
| 11 | `barrel rum` | item [11] | 1.00 x 1.07 x 1.01 | 804 |  |  |
| 12 | `barrel beer` | item [12] | 1.00 x 1.07 x 1.01 | 804 |  |  |
| 13 | `barrel wine` | item [13] | 1.00 x 1.07 x 1.01 | 804 |  |  |
| 15 | `crate sausages` | item [15] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 16 | `crate pork` | item [16] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 17 | `crate bananas` | item [17] | 1.27 x 1.09 x 1.23 | 652 |  |  |
| 20 | `crate gems` | item [20] | 1.06 x 0.46 x 0.63 | 340 |  |  |
| 21 | `crate iron` | item [21] | 1.27 x 0.71 x 1.03 | 676 |  || USED: warehouse room |
| 22 | `crate gold` | item [22] | 1.06 x 0.46 x 0.63 | 340 |  |  |
| 23 | `crate copper` | item [23] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 24 | `barrel spices` | item [24] | 1.00 x 1.07 x 1.01 | 804 |  |  |
| 25 | `crate grain` | item [25] | 1.27 x 1.09 x 1.23 | 652 |  || USED: warehouse room |
| 26 | `crate medicine` | item [26] | 1.06 x 0.46 x 0.63 | 340 |  |  |
| 27 | `crate seafood` | item [27] | 1.06 x 0.46 x 0.63 | 340 |  |  |
| 28 | `crate silk` | item [28] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 29 | `crate generic goods` | item [29] | 1.27 x 0.71 x 1.03 | 676 |  | CHOSEN, USED: fish house, trading room corner, warehouse room |
| 30 | `crate books` | item [30] | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 77 | `crate of firewood` | item [108] | 1.06 x 0.46 x 0.63 | 340 |  | CHOSEN, USED: fish house, whale station, warehouse room |
| 100 | `lantern candle crate` | item [131] | 0.48 x 0.23 x 0.37 | 656 |  | CHOSEN, USED: trading room shelves |
| 150 | `crate of tobacco white` | item [311] | 0.48 x 0.23 x 0.37 | 656 |  || USED: trading room shelves |
| 152 | `crate of tobacco green` | item [313] | 0.48 x 0.23 x 0.37 | 656 |  || USED: trading room shelves |
| 154 | `crate of tobacco black` | item [315] | 0.48 x 0.23 x 0.37 | 656 |  |  |
| 156 | `crate of tobacco brown` | item [317] | 0.48 x 0.23 x 0.37 | 656 |  || USED: trading room shelves |
| 158 | `crate of tobacco blue` | item [319] | 0.48 x 0.23 x 0.37 | 656 |  |  |
| 167 | `coffee box` | item [373] | 0.48 x 0.23 x 0.37 | 656 |  || USED: trading room shelves |
| 201 | `crate with goods` | scene 'the ocean' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 203 | `crate (static)` | scene 'the ocean' | 1.27 x 0.71 x 1.03 | 676 |  |  |
| 209 | `crate small (static)` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 210 | `open barrel` | scene 'island 11 E (Crab Beach)' | 0.40 x 0.43 x 0.40 | 740 |  |  |
| 221 | `big crate` | scene 'island 3 A Neverdin' | 1.27 x 1.09 x 1.23 | 652 |  |  |

### Furniture

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 37 | `bed a` | item [60] | 2.06 x 1.26 x 0.59 | 730 |  |  |
| 38 | `bed e` | item [61] | 1.90 x 0.92 x 0.28 | 394 |  |  |
| 39 | `bed m` | item [62] | 2.03 x 1.23 x 0.71 | 1210 |  |  |
| 40 | `bed m 2` | item [63] | 2.03 x 1.63 x 1.76 | 1706 |  |  |
| 41 | `table m small` | item [64] | 0.78 x 1.21 x 0.59 | 584 |  |  |
| 42 | `table m large` | item [65] | 1.05 x 1.85 x 0.75 | 584 |  | CHOSEN, USED: fish house (work table on the back wall) |
| 43 | `table a small` | item [66] | 0.65 x 0.68 x 0.53 | 312 |  |  |
| 44 | `table a large` | item [67] | 1.10 x 1.53 x 0.61 | 336 |  |  |
| 45 | `table e small` | item [68] | 0.85 x 1.23 x 0.51 | 344 |  |  |
| 46 | `table e large` | item [69] | 1.23 x 1.23 x 0.51 | 344 |  |  |
| 49 | `table generic` | item [72] | 0.94 x 2.15 x 0.70 | 168 |  |  |
| 50 | `table generic 2` | item [73] | 1.40 x 2.15 x 0.77 | 208 |  |  |
| 51 | `chair m small` | item [74] | 0.55 x 0.57 x 0.42 | 584 |  |  |
| 52 | `chair m large 1` | item [75] | 0.52 x 0.57 x 1.11 | 738 |  |  |
| 53 | `chair m large 2` | item [76] | 0.52 x 0.59 x 1.11 | 788 |  | CHOSEN |
| 54 | `chair e` | item [77] | 0.59 x 0.56 x 0.31 | 344 |  |  |
| 55 | `chair a` | item [78] | 0.65 x 0.68 x 0.50 | 312 |  |  |
| 126 | `shelves a` | item [180] | 0.64 x 1.44 x 1.84 | 120 |  |  |
| 127 | `wall shelf a` | item [185] | 1.34 x 0.20 x 0.34 | 40 |  |  |
| 128 | `wall shelf e` | item [186] | 1.07 x 0.24 x 0.34 | 60 |  |  |
| 129 | `wall shelf m` | item [187] | 1.38 x 0.53 x 0.48 | 228 |  |  |
| 179 | `table m nav` | item [450] | 2.30 x 1.21 x 1.47 | 596 |  |  |
| 180 | `bed m large` | item [453] | 1.05 x 0.82 x 2.15 | 1890 |  |  |
| 181 | `bed a large` | item [464] | 1.03 x 0.87 x 2.20 | 1828 |  |  |
| 182 | `table a nav` | item [468] | 2.28 x 1.38 x 1.20 | 3876 |  |  |
| 183 | `bed e large` | item [473] | 1.03 x 0.83 x 2.22 | 10028 |  |  |
| 184 | `table e nav` | item [475] | 2.28 x 1.41 x 1.20 | 3188 |  |  |
| 185 | `bed a wall` | item [476] | 2.08 x 0.38 x 1.02 | 1420 |  |  |
| 186 | `chair e standard` | item [478] | 0.63 x 0.64 x 1.11 | 392 |  |  |
| 187 | `bed m wall` | item [481] | 2.08 x 0.33 x 1.03 | 1450 |  |  |
| 188 | `bed e wall` | item [482] | 2.08 x 0.35 x 1.02 | 1420 |  |  |
| 189 | `chair m standard` | item [483] | 0.68 x 0.68 x 1.12 | 530 |  |  |
| 190 | `chair a standard` | item [484] | 0.65 x 0.68 x 1.14 | 1412 |  |  |
| 191 | `chair a standard 2` | item [491] | 0.61 x 0.69 x 1.14 | 1128 |  |  |
| 195 | `hammock` | scene 'the ocean' | 1.11 x 3.14 x 0.74 | 1396 |  |  |
| 207 | `bench medi 2` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 212 | `furniture_table_1` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 217 | `furniture_table_4` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 218 | `bookshelf 2` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 219 | `furniture chair m` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 222 | `wall shelf` | scene 'island 11 E (Crab Beach)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 223 | `furniture_table_5` | scene 'island 11 E (Crab Beach)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |

### Kitchen, stoves, drink

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 34 | `empty bottle` | item [40] | 0.25 x 0.36 x 0.23 | 252 |  || USED: trading room shelves |
| 35 | `water bottle` | item [55] | 0.21 x 0.36 x 0.15 | 212 |  || USED: trading room shelves |
| 36 | `wine` | item [59] | 0.15 x 0.53 x 0.15 | 152 |  |  |
| 69 | `mug wood` | item [100] | 0.18 x 0.18 x 0.14 | 278 | particles, sound |  |
| 70 | `mug clay` | item [101] | 0.14 x 0.18 x 0.14 | 686 | particles, sound |  |
| 71 | `mug metal` | item [102] | 0.18 x 0.17 x 0.14 | 186 | particles, sound |  |
| 72 | `mug metal gold` | item [103] | 0.18 x 0.17 x 0.14 | 186 | particles, sound |  |
| 74 | `stove_small_m` | item [105] | 0.95 x 2.33 x 0.84 | 2238 | light, particles, sound | CHOSEN |
| 75 | `stove_small_e` | item [106] | 0.88 x 0.78 x 0.88 | 1244 | light, particles, sound |  |
| 76 | `stove_small_a` | item [107] | 1.06 x 0.80 x 0.71 | 2000 | light, particles, sound |  |
| 109 | `pot` | item [156] | 0.40 x 0.25 x 0.32 | 246 | particles, sound | CHOSEN, USED: fish house floor |
| 110 | `pot big` | item [157] | 0.52 x 0.26 x 0.42 | 246 | particles, sound | CHOSEN, USED: fish house table |
| 175 | `kettle a` | item [382] | 0.41 x 0.38 x 0.32 | 626 | particles, sound |  |
| 176 | `kettle e` | item [383] | 0.41 x 0.30 x 0.35 | 602 | particles |  |
| 177 | `kettle m` | item [384] | 0.44 x 0.36 x 0.32 | 654 | particles | CHOSEN |

### Lights

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 56 | `lamp hanger generic` | item [79] | 0.19 x 0.25 x 0.17 | 128 |  |  |
| 79 | `lantern a` | item [110] | 0.21 x 0.48 x 0.21 | 2062 | light, particles |  |
| 80 | `lantern e yellow` | item [111] | 0.23 x 0.45 x 0.23 | 744 | light || USED: trading room shelves |
| 81 | `lantern e red` | item [112] | 0.23 x 0.45 x 0.23 | 744 | light || USED: trading room shelves |
| 82 | `lantern e green` | item [113] | 0.23 x 0.45 x 0.23 | 744 | light || USED: trading room shelves |
| 83 | `lantern m` | item [114] | 0.28 x 0.51 x 0.19 | 878 | light, particles || USED: trading room shelves |
| 99 | `lantern candle` | item [130] | 0.07 x 0.17 x 0.08 | 82 |  || USED: trading room shelves |
| 102 | `lantern m big` | item [133] | 0.35 x 0.56 x 0.28 | 974 | light, particles | CHOSEN, USED: fish house table (unlit) |
| 103 | `lantern e blu` | item [134] | 0.23 x 0.45 x 0.23 | 744 | light |  |
| 193 | `lantern post` | item [20550] | 0.92 x 2.39 x 0.60 | 1440 |  || USED: whale station (unlit) |
| 213 | `streetlamp medi` | scene 'island 21 M (siren song)' | 0.51 x 0.58 x 0.56 | 16 | light |  |
| 101 | `lantern oil bottle` | item [132] | 0.20 x 0.35 x 0.21 | 200 |  | CHOSEN, USED: trading room shelves |

### Tools, wood, boat gear

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 47 | `bucket` | item [70] | 0.34 x 0.27 x 0.30 | 598 | particles, sound | CHOSEN, USED: fish house (floor + big table shelf), whale station, boathouse |
| 48 | `fuel wood` | item [71] | 0.43 x 0.09 x 0.08 | 72 |  |  |
| 66 | `broom` | item [94] | 0.27 x 1.81 x 0.19 | 272 | particles, skinned mesh, sound | CHOSEN, USED: fish house |
| 78 | `basket a` | item [109] | 1.00 x 0.56 x 0.70 | 340 |  | CHOSEN, USED: fish house front edge, whale station, boathouse south walkway |
| 111 | `axe` | item [158] | 0.07 x 0.26 x 0.57 | 120 |  | CHOSEN, USED: fish house table, woodsheds, whale station block, boathouse bench |
| 112 | `hammer` | item [159] | 0.07 x 0.27 x 0.51 | 296 |  | CHOSEN, USED: boathouse bench |
| 119 | `oakum` | item [166] | 0.40 x 0.43 x 0.40 | 804 |  | CHOSEN, USED: boathouse (bench + corner) |
| 121 | `oar` | item [168] | 0.29 x 2.28 x 0.08 | 216 | particles, sound | CHOSEN, USED: boathouse (back wall + south walkway) |
| 122 | `fuel wood chopped 1` | item [169] | 0.54 x 0.11 x 0.04 | 44 |  |  |
| 143 | `junk driftwood 1` | item [280] | 0.34 x 0.11 x 2.33 | 32 |  |  |
| 144 | `junk driftwood 2` | item [281] | 0.41 x 0.11 x 1.84 | 32 |  |  |
| 145 | `fuel wood chopped 2` | item [283] | 0.54 x 0.09 x 0.04 | 44 |  |  |
| 194 | `ladder` | scene 'the ocean' | 0.71 x 0.22 x 0.54 | 96 |  |  |
| 197 | `cart` | scene 'island 21 M (siren song)' | 3.56 x 1.78 x 1.43 | 574 |  |  |
| 199 | `tools` | scene 'the ocean' | 0.64 x 0.41 x 0.67 | 21798 | animated |  |

### Navigation, maps, books

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 57 | `compass a` | item [80] | 0.31 x 0.04 x 0.31 | 3188 |  |  |
| 58 | `compass e` | item [81] | 0.31 x 0.05 x 0.31 | 1758 |  |  |
| 59 | `compass m` | item [82] | 0.29 x 0.05 x 0.29 | 3854 |  |  |
| 60 | `chronometer a` | item [83] | 0.54 x 0.22 x 0.54 | 8492 | animated |  |
| 61 | `chronometer e` | item [84] | 0.44 x 0.22 x 0.46 | 6016 | animated |  |
| 62 | `chronometer m` | item [85] | 0.54 x 0.22 x 0.54 | 17892 | animated |  |
| 63 | `quadrant` | item [90] | 0.04 x 0.43 x 0.67 | 2028 | animated |  |
| 64 | `chip log m` | item [92] | 0.81 x 1.13 x 0.21 | 13054 | sound |  |
| 65 | `chip log e` | item [93] | 0.35 x 1.01 x 0.21 | 9424 | sound |  |
| 84 | `map ocean` | item [115] | 0.90 x 0.76 x 0.03 | 300 |  |  |
| 85 | `map a` | item [116] | 0.90 x 0.76 x 0.03 | 300 |  |  |
| 86 | `map e` | item [117] | 0.90 x 0.76 x 0.03 | 300 |  |  |
| 87 | `map m` | item [118] | 0.90 x 0.76 x 0.03 | 300 |  |  |
| 88 | `map l` | item [119] | 0.90 x 0.76 x 0.03 | 300 |  |  |
| 108 | `map f` | item [139] | 0.90 x 0.76 x 0.03 | 298 |  |  |
| 113 | `spyglass big` | item [160] | 1.27 x 0.32 x 1.66 | 3450 |  |  |
| 114 | `spyglass small` | item [161] | 0.74 x 0.32 x 1.63 | 3450 |  |  |
| 115 | `spyglass tiny` | item [162] | 0.32 x 0.32 x 1.63 | 3450 |  |  |
| 118 | `map mirage mountain` | item [165] | 0.90 x 0.76 x 0.03 | 298 |  |  |
| 120 | `ink set` | item [167] | 0.67 x 0.29 x 0.38 | 1224 |  |  |
| 123 | `clock a` | item [170] | 1.51 x 0.58 x 0.31 | 6858 | animated |  |
| 124 | `clock e` | item [171] | 1.50 x 0.58 x 0.31 | 6642 | animated |  |
| 125 | `clock m` | item [172] | 0.58 x 0.58 x 0.31 | 7222 | animated | CHOSEN |
| 192 | `maple bonsai` | item [20531] | 0.30 x 0.25 x 0.18 | 86772 |  |  |

### Decoration

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 89 | `painting 0 a` | item [120] | 1.33 x 1.32 x 0.03 | 356 |  |  |
| 90 | `painting 1 a` | item [121] | 1.47 x 0.97 x 0.03 | 356 |  |  |
| 91 | `painting 2 (chronos` | item [122] | 1.47 x 0.97 x 0.03 | 356 |  |  |
| 92 | `painting 3 (chronos` | item [123] | 1.67 x 0.97 x 0.03 | 356 |  |  |
| 93 | `painting 4 a` | item [124] | 1.33 x 1.32 x 0.03 | 356 |  |  |
| 94 | `painting 5 m` | item [125] | 1.67 x 0.97 x 0.03 | 356 |  |  |
| 95 | `painting 6 chronos maybe` | item [126] | 1.47 x 0.97 x 0.03 | 356 |  |  |
| 96 | `painting 7 m` | item [127] | 1.23 x 1.56 x 0.03 | 356 |  |  |
| 97 | `painting 8 m` | item [128] | 1.47 x 0.97 x 0.03 | 356 |  |  |
| 98 | `painting 9 (chronos)` | item [129] | 1.67 x 0.97 x 0.03 | 356 |  |  |
| 104 | `wind chimes metal` | item [135] | 0.15 x 0.15 x 0.80 | 1830 | sound |  |
| 105 | `wind chimes bamboo` | item [136] | 0.22 x 0.22 x 0.90 | 2306 | sound |  |
| 106 | `model ship junk (big)` | item [137] | 1.41 x 1.32 x 0.28 | 52566 |  |  |
| 107 | `model ship junk (small)` | item [138] | 0.71 x 0.66 x 0.14 | 52566 |  |  |
| 116 | `totem sun` | item [163] | 0.35 x 0.49 x 0.12 | 744 | particles, sound |  |
| 117 | `totem rain` | item [164] | 0.35 x 0.49 x 0.12 | 1220 | particles, sound |  |
| 137 | `painting a` | item [240] | 1.33 x 1.32 x 0.03 | 356 |  |  |
| 138 | `painting e` | item [241] | 1.33 x 1.32 x 0.03 | 356 |  |  |
| 139 | `painting m` | item [243] | 1.33 x 1.32 x 0.03 | 356 |  |  |
| 140 | `painting m (chronos)` | item [248] | 1.23 x 1.56 x 0.03 | 356 |  |  |
| 141 | `painting sailwind` | item [261] | 1.50 x 2.11 x 0.04 | 356 |  |  |
| 142 | `painting m (porthos)` | item [262] | 1.23 x 1.56 x 0.03 | 356 |  |  |
| 146 | `pipe a` | item [300] | 0.10 x 0.13 x 0.37 | 606 | particles, sound |  |
| 147 | `pipe e` | item [301] | 0.09 x 0.11 x 0.37 | 374 | particles, sound |  |
| 148 | `pipe m` | item [302] | 0.09 x 0.12 x 0.27 | 606 | particles, sound |  |
| 149 | `tobacco white` | item [310] | 0.11 x 0.09 x 0.11 | 122 |  |  |
| 151 | `tobacco green` | item [312] | 0.11 x 0.09 x 0.11 | 122 |  |  |
| 153 | `tobacco black` | item [314] | 0.11 x 0.09 x 0.11 | 122 |  |  |
| 155 | `tobacco brown` | item [316] | 0.11 x 0.09 x 0.11 | 122 |  |  |
| 157 | `tobacco blue` | item [318] | 0.11 x 0.09 x 0.11 | 122 |  |  |
| 159 | `tobacco white pack` | item [320] | 0.24 x 0.10 x 0.10 | 536 |  |  |
| 160 | `tobacco green pack` | item [321] | 0.24 x 0.10 x 0.10 | 536 |  |  |
| 161 | `tobacco black pack` | item [322] | 0.24 x 0.10 x 0.10 | 536 |  |  |
| 162 | `tobacco brown pack` | item [323] | 0.24 x 0.10 x 0.10 | 536 |  |  |
| 163 | `tobacco blue pack` | item [324] | 0.24 x 0.10 x 0.10 | 536 |  |  |
| 196 | `wind_flag` | scene 'the ocean' | 2.20 x 0.39 x 0.00 | 8 |  |  |
| 205 | `wind_vane` | scene 'the ocean' | 0.53 x 1.02 x 0.56 | 132 |  |  |
| 206 | `flag m` | scene 'island 21 M (siren song)' | 0.19 x 1.80 x 1.74 | 132 | skinned mesh |  |
| 216 | `banner m post` | scene 'island 21 M (siren song)' | 0.72 x 0.09 x 0.72 | 4 |  |  |
| 130 | `flower pot` | item [190] | 0.81 x 1.13 x 0.75 | 3586 |  |  |
| 131 | `flower pot 1` | item [191] | 1.10 x 0.99 x 1.15 | 1716 |  |  |
| 132 | `flower pot 2` | item [192] | 1.13 x 1.00 x 1.14 | 1916 |  |  |
| 133 | `flower pot 3` | item [193] | 1.26 x 1.32 x 1.25 | 1700 |  |  |
| 134 | `flower pot 4 (small)` | item [194] | 0.45 x 0.58 x 0.48 | 4788 |  |  |
| 135 | `flower pot 5 (small)` | item [195] | 0.45 x 0.39 x 0.48 | 2108 |  |  |
| 136 | `flower pot 6 (big)` | item [196] | 2.01 x 2.06 x 2.01 | 1916 |  |  |

### Outdoor / village objects

| No | key (for ItemKind) | source | size W x H x D (m) | tris | has | status |
|---|---|---|---|---|---|---|
| 198 | `crane` | scene 'the ocean' | 35.30 x 12.16 x 59.98 | 2318 |  | too big for the showroom |
| 200 | `seagulls` | scene 'the ocean' | 0.00 x 0.00 x 0.00 | 0 | particles, sound | NOT USABLE (no visible mesh) |
| 202 | `fence simple` | scene 'the ocean' | 0.70 x 12.74 x 5.05 | 356 |  |  |
| 204 | `well_m` | scene 'the ocean' | 0.17 x 0.15 x 0.24 | 918 |  |  |
| 208 | `stone dock cap` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 211 | `market stall medi 1` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 214 | `market stall medi 3` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 215 | `market stall medi 2` | scene 'island 21 M (siren song)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 220 | `clothesline` | scene 'island 11 E (Crab Beach)' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 224 | `dock_poles` | scene 'island 3 A Neverdin' | 3.07 x 0.46 x 12.49 | 76 |  |  |
| 225 | `fence stone` | scene 'island 3 A Neverdin' | 0.00 x 0.00 x 0.00 | 0 |  | NOT USABLE (no visible mesh) |
| 226 | `light post a big` | scene 'island 3 A Neverdin' | 0.00 x 0.00 x 0.00 | 0 | light, particles, sound | NOT USABLE (no visible mesh) |
