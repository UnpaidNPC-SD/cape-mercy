# Shop items (what the player can buy and consume)

Source: item names read from the game's data files (sharedassets*.assets, 2026-12-13). Numbers are item indexes
(PrefabsDirectory.directory). Prices and which harbour sells what are NOT known yet (the ShopSurvey.cs
tool that listed them was removed on 2026-12-23; it is in the git history).

Two kinds of buying in the game:
- Trade goods (PurchaseGood): crates and barrels, sold by the port by the unit (crate = one trade lot).
- Single items (shop, ShopItemSpawner): one piece per purchase, e.g. "sauteed lamb slice" is one item, not a crate.

## Food (single items)
- Bread 43, bun 50, baguette 155, rice cake 143
- Meat: pork 39, sausage 41, lamb chop 54, chicken 154
- Fish: templefish 31, sunspot fish 32, salmon 33, eel 34, shimmertail 35, trout 36, north fish 37,
  blackfin hunter 38, tuna 46, swamp snapper 141, bubbler 142, swamp fish 3 148, salmon sliced 45, crab cakes 51
- Fruit and vegetables: date 42, banana 44, coconut 49, orange 147, apple 149, carrot 150, cucumber 151,
  potato 152, sweet potato 153, mushroom forest 144
- Cheese: cheese 52, goat cheese 53
- Slices (cut from raw food with a slicing knife 370-372, cooked on the stove): indexes 342-369
  (baguette, chicken, sweet potato, potato, carrot, cucumber, orange, apple, banana, pork, lamb, sausage,
  bread, bun, cheese, goat cheese, gold albacore, templefish, sunspot, swamp snapper, eel, shimmertail,
  trout, north fish, blackfin, bubbler, firefish, tuna)
- Soup: ShipItemSoup class (cooked in a pot)

## Drink
- water bottle 55, empty bottle 40, wine 59, coco wine 56, honey beer 57, rice beer 58
- Barrels: water 10, rum 11, beer 12, wine 13 (trade goods)
- Tea: tea box white 387, black 388, green 389; crate tea (trade good, index 5)
- Coffee: coffee box 373, coffee barrel 386 (trade good)
- Mugs (ShipItem for drinking): mug wood 100, clay 101, metal 102, metal gold 103; kettle 382-384 (tea water)

## Medicine, elixirs
- elixir of random 98 (ShipItemRandomElixir), ShipItemElixir class, crate medicine 26 (trade good)

## Tobacco and pipes
- tobacco white 310, green 312, black 314, brown 316, blue 318; crates 311, 313, 315, 317, 319
- packs: white 320, green 321, black 322, brown 323, blue 324
- pipe A 300, E 301, M 302

## Fuel
- lantern oil bottle 132 (ShipItemLanternFuel), lantern candle 130, lantern candle crate 131
- fuel wood 71, fuel wood chopped 1 169 and 2 283, crate of firewood 108 (stove fuel, ShipItemStoveFuel)

## Other shop items
- Scroll nutrition 380 (ShipItemScroll), scroll generic 91
- Salt barrel 385 (ShipItemSalt), brining jar small 381
- Tools: axe 158, hammer 159, oakum 166, oar 168, broom 94, bucket 70, slicing knife 370-372
- Fishing: fishing rod 1 index 95, fishing hook 99, crate of fishing hooks 104
- Navigation: compass 80-82, chronometer 83-85, quadrant 90, chip log 92-93, map ocean 115, maps 116-119, 139, spyglass 160-162
- Furniture and decor: beds 60-63, tables 64-73, chairs 74-78, lamps, paintings 120-129 and 240-262, clocks 170-172,
  flower pots 190-196, wind chimes 135-136, model ships 137-138, totems 163-164
- Boats: PurchasableBoat class

## Consumed by use (status bars)
- food: foodBar (EatFood), water: waterBar (drink), sleep: sleepBar (ShipItemBed, SleepUI)
- Classes present in the game: ShipItemFood, ShipItemTea, ShipItemBottle, ShipItemTobacco, ShipItemTobaccoPack,
  ShipItemLanternFuel, ShipItemStoveFuel, ShipItemSalt, ShipItemElixir, ShipItemRandomElixir

## Not checked yet
- Harbour stock and prices 
- Energy and health values per food (energyPerBite, vitamins, health)
- Where bread, buns and slices are sold or made

## Cape Mercy chart (map item) - done, works in the game (user test 2026-12-19: on the table, pick up, save + load)
- NOT sold anywhere (user): it can only be found, on the wreck's chart table. Code: Landmarks\Wreck\WreckChart.cs.
- Picture: CapeMercy\cm_chart.png (2048 RGBA, torn transparent edge, north up, +-1650 m; land + inner ice sheet only, no
  floes), made by tools\ChartGen\make_chart.py (game font IMMORTAL, style of "map local E" / "map alankh").
- FIXED item slot 341 (saves keep only the index). Another mod's item there -> it stays, no chart in the wreck (log: 'chart ERROR: item slot 341 is taken').
- Until 0.8.1 the slot was the first free of 341..337. WreckChartSaves.cs finds a chart stored under 340..337 (save notes + map data + slot not
  owned by another map, else left alone and logged) and WreckChart's LoadNeeds prefix moves it to 341 before the game makes the items (crates and
  boats too). If 341 is another mod's, that save's old chart stays in its old, empty slot. modData "CapeMercy.ChartSlot" = the slot in use.
  Checked on made-up data and read-only on real save files; the move itself NOT yet tested in game. Save Cleaner with "Overwrite file" on (default off) cleans the file before us.
- The item: a copy of a local map item (ShipItemFoldable, material "map item local E"
  preferred) with our picture as _MainTex and _EmissionMap (texture/material DontUnloadUnusedAsset).
- Pitfall: the map sheet faces the item's local -Z (not its prefab rotation, that is the scene's); WreckChart.FlatOnTable.
- Always on the table until picked up (put out within 60 m, taken away over 90 m, not saved); the first pick up registers it for saving and sets
  GameState.modData "CapeMercy.ChartTaken" (the old "CapeMercy.Chart2" key is no longer read). To be tested in game.
- Taken, then left loose and destroyed by the game: back on the table (Props/Collectables/LostFinds.cs, modData "CapeMercy.ChartLost"); the silence stays over. To be tested.
- Pitfall: a far boat's items go through the same DestroyItem, but are kept in BoatLocalItems (matched by instanceId in LostFinds): not lost.
- Pitfall: the game DESTROYS a loose sold item over 800 m from the player (ItemRigidbody), so never lay a find out once and mark it done.
