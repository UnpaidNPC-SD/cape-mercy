# Fittings of the buildings

- WHALE STATION FITTINGS (user: "furnish the whale station"; TradeHouse.WhaleProps.cs, called after BuildModel; [WhaleStation]
  Props true, independent of [Buildings] Furniture; TryworksSmoke true; LanternPost true). House frame of WhaleStationPlan.
  Built in code (the game has no whaling gear): capstan on the centre line at x -2.25 (drum, head, 2 crossing bars, reach
  1.5 m, collider), hauling rope off the drum along the deck through the arch and 14 m down the slipway on the cleats, 2 rope
  coils (-0.6, 3.8), tryworks in the SW corner (brick 2.4 x 1.3 x 0.95 at (-3.5, -3.75), 2 iron try-pot rims, fire holes
  facing the deck, stack with ChimneySmoke), flensing-spade rack on the N edge (x 0.7..3.1, rail 1.5 m, 4 spades leaning
  13 deg), mincing block (1.3, -3.7). Game props (PROPS_list keys): 5 x barrel water (= the lamp oil barrel's model) NW,
  crate of firewood + 2 buckets by the tryworks, axe + 2 slicing knives M on the block, basket A, lantern post (4.3, -4.1)
  unlit. Kept free: flensing floor x 0..5 / z +-2.5, the steps' landing, the jaw bones' feet. CheckWhaleFittings -> report
  "fittings check". Not seen in the game yet.
- BOATHOUSE FITTINGS (user: "furnish the boathouse too"; TradeHouse.BoatProps.cs, called after the whaleboat in BuildBoathouse;
  [Boathouse] Props true, independent of [Buildings] Furniture). BoathousePlan frame (inner faces x +-5.8, z +-3.3; workshop
  x -5.8..-3.5). Code-built: workbench on the south wall (x -5.7..-3.7, top 0.9, shelf, back board below the window sill),
  2 sawhorses with a strake plank (x -4.6, z -1.75), rope coils on both walkways (x -2.6). Game props: hammer, axe, oakum on
  the bench; 3 oars leaning on the back wall (z -0.85..), 2 oars lying on the south walkway; oakum + bucket NW corner; crate
  of fishing hooks + bucket north walkway; basket A south walkway by the gate. Kept free: the boat bay (whaleboat), back door,
  side door. CheckBoatFittings -> the report's boathouse line "fittings check". Not seen in the game yet.
- ROPE COILS + WOODSHEDS (user's screenshot: "the rope looks odd everywhere" = the coils were two plain drums with the rope
  picture; "the firewood places look randomly dropped next to the houses"): TradeHouse.RopeCoil (BoatProps.cs) = smooth rope
  rings (new MB.Ring, a torus with smooth normals, rope r 2.8 cm, u along the rope) side by side from the outside in, layers a
  little narrower (domed); used by the boathouse (2) and the whale station (1). The whaleboat's line tubs (WhaleBoatModel.cs,
  Boats thread) still have a flat disc of line. Woodsheds: [Village] Woodsheds3 (renamed, so the old values are dropped)
  "-48.1,130.7,315; -92.5,114.4,0; -126.5,113.4,0" = the back yard of each house with a stove: 3 m behind the back wall at the
  kitchen / stove end, open front + chopping block facing the house (inn: behind the kitchen by its back door, house-local
  (7.5, -7.6); trading house: behind the trading room (6.5, -7.6); fish house: behind the tryworks by the back door (8.5, -7.6)).
  Ground there varies <= 0.3 m (map probe).
- TRADING ROOM FITTINGS (TradeHouse.TradeProps.cs, called after BuildModel in TradeHouse.Build; [TradeHouse] Props true,
  independent of [Buildings] Furniture). House frame of TradeHousePlan: trading room x 1.6..8.8, z -4.3..4.3. Code-built shop
  counter x 2.0..7.6, z TradeHousePlan.CounterZ = -2.35 (the two counter lamps use it too; depth 0.65, top 1.0), 1.1 m free
  floor behind it, a 1.2 m passage at its east end. CounterTopLocal / TraderLocal (house frame) -> TradeHouse.ToIsland: the
  ledger + scrolls follow the counter by themselves and need its middle free (LedgerX0..X1 = 3.6..6.0).
  - FOR SALE on the counter (TradeShop, parts of InnShop.cs, log label "Trading house shop", area = the whole room): tea box
    black, 6 boxes (two rows of three), on the west end; 2 coffee boxes on the east end. What does not fit is in the report line. Boxes are turned a fixed 180 deg (FaceCustomers): the game's boxes have the label to -z, the keeper's side. The market hall's counter goods (OnCounter default) are turned the same way.
  - Shelves behind the counter (x 1.7..5.05, 6.45..8.7): decoration only (user: unmarked crates or tiny kegs, not goods):
    salt barrel kegs + coffee box crates with Kind.plain (PropAt drops the "box_label" material). ShelfDecoration: one word
    per bay (K keg, L lying keg, C crate, S two crates, . empty).
  - CustomerSide (user: more crowded): stacks along the partition (framed lighthouse picture above, `WallPainting`, CapeMercy/textures/Painting_Lighthouse.jpg, 1.8 x 2.4 m, user: big; verified in game), fireplace corner, front wall east of the
    door, east wall, an island of goods at (6.1, 0.1). No hanging lanterns (user): only the two counter lamps remain. keepFree boxes: doors, hearth,
    stove's place, passage round the counter's east end (nothing south of z -0.85 there), trader's floor.
  Verified in game: the tea and coffee boxes face the customers. Not seen in the game yet: buying, label-free crates, which way the map faces.
  Round 2 (user's screenshots: items reached into the shelves' dividers/boards; "a fireplace at F9 right of the door";
  "furnish the warehouse too"): shelves 0.5 m deep, FillRow fills BAY BY BAY (between the dividers, board top .. next board),
  spread evenly; CheckRoomFittings: every item "on shelf" must lie inside one bay (else "reaches out of its bay").
  FIREPLACE (TradeHousePlan, rule-based, validated: offline `-- trade` and `-- trade lamps` NO FAULTS): user's F9 = island
  (-96.7, 124.4) = house (2.3, 2.4) -> brick fireplace against the partition's east face x 1.6..2.2, z 1.75..3.25, h 1.2,
  HOLLOW firebox (2 jambs + hood, stone floor, iron back plate; no glow since 2026-12-14, the old "dark" material glowed); mantel shelf, hearth stone,
  K.Chimney through the front roof slope + smoke. [TradeHouse] Fireplace true (independent of [Buildings] Chimneys). The
  corner crate moved to the front-EAST corner. WAREHOUSE FITTINGS (WarehouseFittings, same file; it is the port's warehouse
  area, so the middle x -7.3..0.1, z -2.4..2.4 stays FREE for bought goods): 3 barrel water on the west wall between its
  windows, crate salmon (e) / crate tea (good) in the west corners, barrel + crate grain + salt barrels on the back wall between
  its windows, 2 salt barrels stacked by the partition, salt barrels beside the barn door's open leaves (x -6.67..-5.5,
  -3..-1.83), crate generic goods + crate of firewood in the front-east corner, crate iron along the partition (z -2.85).
  Kept free: barn door way, back door + leaf (x -6.84..-6), partition door + leaf. Report: "warehouse fittings ... check".
- MARKET HALL FITTINGS (2026-12-13, user: "furnish the market hall, use the king crab model too"; TradeHouse.MarketProps.cs,
  called after BuildModel in BuildMarketHall; [MarketHall] Props true, KingCrabs true, KingCrabScale 0.6; independent of
  [Buildings] Furniture). Hall frame of MarketHallPlan (floor top y 0, back wall inner face z -4.8, ends x +-8.8, partitions
  x +-3). Three code-built counters (top 1.0, z -0.9..-0.25, 0.12 overhang to the customers), each with a 1 m SELLER GAP at its
  OUTER end (x -8.8..-7.75, 1.95..2.9, 7.75..8.8) and 3.4 m of seller floor behind it; shelves 0.5 m deep, top 2.3 (the high
  windows start at 2.5). Stall 0 FISH: see FISH STALL below. RULE (user, 2026-12-15): behind the counters = decoration only; on the counters (not the crabs)
  and in the aisle = REAL items for sale. No lights but oil lanterns (no coloured ones, not even as decoration); candles only by the crate.
  Stall 1 TOOLS & NAVIGATION, counter: 2 oakum, 2 buckets, axe, hammer, knife, spyglass tiny, 3 x compass M (user 2026-12-19) + sun compass,
  quadrant, chronometer M. Stall 2 LIGHT & OIL, counter: 4 oil bottles, 4 lantern m, 4 lantern m big, 6 lamp hangers, 2 thermometers (C, F), 2 candle
  crates. CounterGoods() lays them in columns by real size; what does not fit is left out and noted in the log ("no room on the
  counter"). Behind: shelves (top level 0.63 m high for the lanterns), oars, iron crate + rope coil, barrel, firewood.
  MIDDLE STALL, behind the counter (user 2026-12-22: the even rows of FillRow looked artificial): the CLOTHES CORNER, ClothesCorner() +
  Props/Outfits/InuitStallGeom.cs, all placed by hand: shelf of unequal bays (furs, tied rolls, folded piles, boots, mittens), bin of
  standing rolls, 2 oars + rope coil, rail with 3 parkas + trousers made from the Inuit clothes, crate of furs. Decoration only. Picture:
  `dotnet run --project tools\OutfitPreview -- stall` -> rajzok\ruhastand_ellenorzes.png (game props not drawn).
  Seen in the game and liked (2026-12-22), but the basket: `basket a` is a flat tray with a handle across, nothing can stand in it; now an own slatted bin (verified in game).
  LIGHT & OIL STALL, behind the counter: the LANTERN WORKSHOP, LampWorkshop() + Props/Outfits/LampStallGeom.cs: shelf of unequal bays, oil barrel
  lying on a cradle with tap + drip bucket, bench (lantern on its side, funnel, wick, rag), 3 lanterns hanging from a wall pole, stack of split
  firewood + 2 crates. `dotnet run --project tools\OutfitPreview -- lamps` draws it (game props as boxes) and checks overlaps / shelf bays. Verified in game: barrel on the cradle, hanging lanterns, lying lantern and fallen bottle.
  FISH STALL: FishStall() + Props/Outfits/FishStallGeom.cs, by hand. Counter: broken ice, 7 crabs in a loose heap (decoration, size = KingCrabScale),
  9 fish for sale (north fish, salmon, trout; 3 deep, leaning, a little askew, belly to the customers). Behind: 2 salt barrels + open salt tub, gutting
  table (half-cut salmon, knife, fillets, balance, bowl), rod with 5 fish hung by the tail + an empty hook + stockfish (user 2026-12-22: the hanging
  fish had been removed by a misunderstanding, so they are wanted), salmon + eel crates with the fish basket, crab pot with buoy. Verified in game.
  `dotnet run --project tools\OutfitPreview -- fish [out.png] [props.txt]` draws it. The game's fish: length along x, tail at -x, belly at -z.
  PITFALL: a prefab may hold other sizes' parts under a switched-off parent (spyglass, clock A, chip log E); Looks() skips them (Shown),
  else the bounds are too big and the item floats (spyglass: fixed, seen in the game).
  AISLE for sale: FishAisle() (user's F9, hall -5.8, 3.4: crates north fish + salmon, table with 3 salt barrels, 2 crates trout) and
  AisleGoods(): rum west of the front door; oars, chip log E, 2 beer, 2 crates of hooks east of it; 4 crates of firewood beside the
  fireplace; water (west) and lamp oil (east, key "(45) lamp oil barrel") on the end walls. Open door leaves lie flat on the
  inner walls (front x +-1..1.95, ends z 1.05..2).
  Sell() -> SaleSlot / ShopCounter in InnShop.cs (shared with the inn; log label "Market shop"); the area box = the whole hall.
  UNSOLD items are kinematic (ItemRigidbody), so they stay as placed; a stacked crate floats if the lower one is bought first
  (until the respawn, 120 s). Bulk goods: price and stock from the port's market; SafeToSell() keeps bulk items without a good
  slot as decoration (noted in the log). Fish and salt were offered in the game; counter goods face the customers (OnCounter
  default turn of 180 deg, the game's boxes have the label to -z) - verified in game. Also verified in game: the fireplace (no iron stove), the tray fish face the customers, salmon on the tray and by the crate, the chopping block and axe gone, the three M compasses. The rest is not yet tested.
  TO TUNE (open, after the first game test; list for the user's decisions):
  - Prices: sale prices of the counter goods (lanterns, compasses, chronometer, bottles) come from the game; check the
    lamp oil bottle and the big lantern against the price the user expects.
  - Amounts: 4 oil bottles, 4 + 4 lanterns, 6 hangers, 2 candle crates, 4 + 4 firewood crates, 1 rum, 2 beer (one in front of the other), 1 water, 1 lamp oil barrel;
    the tools (oakum 2, buckets 2, axe, hammer, knife, 3 compass M + sun compass, quadrant, chronometer). Each count is a guess.
  - Stock: bulk goods (crates, barrels) come from the port's market; a bought one returns after ~120 s.
  - Layout: check the counters (what does not fit is left out, see the log "no room on the counter"); the stacked crates.
  - Lamps: the small lantern is "lantern m" if it burns oil, else "lantern m big" (log note "does not burn oil").
  Kept free: the seller gaps and strips, the doors' ways, the hearth. Anchors for the Economy thread (hall frame; MarketToIsland converts):
  TradeHouse.MarketCounterTopLocal(stall) / MarketSellerLocal(stall), stall 0 fish, 1 tools, 2 firewood & oil. Check: the
  hall report's "fittings check" (CheckRoomFittings: inside the walls, no overlaps, shelf goods inside one bay, keep-free
  zones). Compiles; NOT seen in the game yet - if crabs/fish look wrong: [MarketHall] KingCrabScale, [FishHouse] BasketFloor.
- INN FITTINGS (TradeHouse.InnProps.cs, called from BuildInn after BuildModel; [Inn] Props true; independent of [Buildings] Furniture).
  Decoration (TradeHouse.InnDecor.cs, models InnDecorModels.cs, picture: BuildingCheck "inndecor"): whale-rib chandelier (on a rope wholly BELOW the west truss's tie beam, user: ribs round the beam look wrong; hub 2.18 m, verified in game: hangs free, height fine; 3 lanterns,
  ONE real light in the middle; replaces the west truss lamp, the other hall lamp hangs over the bar's guest side), hearth chairs turned 30 deg to the
  fire, bear skin, kettle, firewood, harpoons, coat pegs with two of our parkas + mukluks (Props/Outfits/InuitPegsGeom.cs, picture: OutfitPreview "pegs") + bucket, memorial wall round the clock, narwhal tusk + kegs behind the bar,
  crossed oars, long oars on the trusses. User does not want: dried fish, rolled net on the beams, wool cap, ordinary coats / sea boots.
  Whale picture on the kitchen wall: `FramedPicture` (TradeProps.cs, any picture on a wall facing +x or -x), CapeMercy/textures/Painting_Whale.jpg, 0.75 x 1.0 m.
  Layout, house frame (InnPlan.cs; hall x -4.4..4.65, z -4.3..4.3; kitchen corner x 2.9..4.65, z < -0.4 closed):
  - BAR: ONE straight counter (user: not an L), top 1.0, along z at x 2.6..3.25, z 0.6..4.3 = from the front (entrance) wall to a
    1 m gap beside the kitchen corner wall. Keeper's pocket east of it (x 3.25..4.65), entered through the gap (z -0.4..0.6).
  - Two serving boards on the top: FOOD 3 slots (bun x2, goat cheese), DRINK 5 slots.
  - FOOD ON PLATES (small tables): `PlateOn(table, food, offset, yaw, material)` puts a plate (PlateModel.cs, sized to
    the food; picture: BuildingCheck "plate") and a sale slot on a table. COMMON TABLE (user: at right angles to the guest wall between
    its doors, 0.25 m gap; one big dish, no plates): `Feast` = long tray, king crab (decoration) in the middle, each side sausage + cheese + crab cakes
    for sale, packed by the items' real sizes (too big = FAULT in the build log). Back window table: crab cakes; front corner: sausage. No fish slices (user's rule). The inn's ShopArea = the whole hall, one keeper: buying is
    the right-click only (Shopkeeper.TryToSellItem, no window, no distance limit); the game opens a window at the keeper only when the
    player SELLS, so tables need no keeper of their own.
  - Anchors (house frame; InnToIsland() gives island-local): InnFoodSlotLocal(0..2), InnDrinkSlotLocal(0..4), InnKeeperLocal,
    InnFireLocal (middle of the empty firebox). Goods: InnFoodGoods, InnDrinkGoods (honey beer x2, wine, water bottle, coco wine). No bread, no rice beer (user).
    Smoked fish: not in the game (no such key); the user chose the game's sausage instead of it.
    Spawn height (InnShop.cs ItemLift): items spawn at SpawnDrop 0.06 + ItemLift(key). Bottles are spawned by their middle,
    so they were sunk into the drink board: honey beer +0.10, water bottle +0.12, wine/coco wine +0.21; crab cakes -0.03
    (user: lower by 3 cm). Final values were tuned in the game by the user; change them only after a new test.
    Buying WORKS in the game (user test 2026-12-15, after dfdd1cd). Buying (IL read): hold an UNSOLD item + right-click = ShipItem.OnAltActivate -> shopArea.keeper.TryToSellItem (needs item.shopArea,
    set by AddToShop; InnShopLink now registers the items by code every 2 s). The log shows "Inn shop: buy attempt" per click;
    Pitfalls: a ShopArea added by code needs itemsForSale = new List (else AddToShop throws, the item has no shopArea, looking at
    it throws every frame: mouse icons without text); the copied vanilla inn (InnTavern) carries its own ShopArea, removed there.
    "Not enough money" = no Medi coins. Old goods bread 0.69 and north fish 0.48 were wider than the 0.44 slots (overlap).
    Check "goods vs slots" in LampOilIsland_report.txt after the next run (sizes of the new goods are not known offline).
  - Game props: mug metal ONLY; back-bar cabinet and
    two shelves on the east wall; barrel beer in the keeper's pocket (front end) with mugs; the common table (built from boards, 1.0 x 3.0 m,
    middle x -1.0, z -0.5, on the fireplace's axis) with two long benches and a chair; 2 x table m small (back window; front corner with a PlaceBench); clock m on the guest wall between the doors (z -0.35, y 1.55); lantern m big (unlit) on the leg.
  - FIREPLACE on the hall's back wall (house x -1.0, the user's second F9): hollow firebox (stone floor, iron back plate),
    hood, breast with chimney. [Inn] Fireplace true. The fire: TradeHouse.Fire.cs (docs/effects.md).
  - Knobs (all guesses until seen in the game): ChairTurn 90 (user: turn right), ChairFlip
    false (the chair item lies on its back; ChairUpright reads its mesh), ClockTurn 180 (first look: it showed its back).
  - PITFALL: material "dark" = the lit-window glow (ModelMat). Never use it for an interior part, or it glows (fixed for both
    fireplaces, 2026-12-14). Interior fireplace parts use "stone" or "iron".
  - Report (BepInEx\LampOilIsland_report.txt, inn line): "fittings check", "goods vs slots" (item sizes against the slots) and
    "NOT FOUND" (missing item keys). Status: DONE (user test 2026-12-15): BuildingCheck NO FAULTS; the game stove (stove_small_m) was removed at the user's request; the bar, goods, props and fireplace are accepted as they are.

## NPC figures (TradeHouse.Npc.cs)

- Figure = copy of a loaded "Modular NPC" without scripts/colliders; picture only. NpcLife: breathes (Spine_02) and turns the head to a player within 4 m, 70 deg in front (verified in game). Point Randy stays still. Selling = the Shopkeeper trigger (InnShop.cs).
- Shop pitfall (fixed, verified in game): only crates could be bought because the EconomicEvents mod's Shopkeeper.GetPrice postfix (EventPriceAdjust) throws a NullReferenceException at our keepers. TradeHouse.ShopGuard.cs: first-priority postfix stores the game's own price, the finalizer restores it when any other mod's postfix throws, for buying AND selling (buying and selling verified in game WITHOUT EconomicEvents; with it installed, not yet confirmed); no reference to that mod; also puts goods back under their ShopItemSpawner (GetPrice reads it on the item's PARENT).
- NPC templates bring things along: zw_merch_dc3 has a lit 'lantern E yellow' beside it (floated at the fish stall). NpcFigure.Build hides lanterns and removes lights (verified in game).
- Inuit clothes (Props/Outfits): own skinned mesh (hooded parka, trousers, mittens, mukluks) for any modular NPC, switched on by
  `AddNpc(..., inuit: true)`; keeps head, eyebrows and beard, hides the other Chr_ parts. First figure: the innkeeper (verified in
  game: fit, hood turning with the head, arms clear of the counter, colours). Look at a change with tools\OutfitPreview before deploying. Geometry is made for the measured skeleton
  (reference pose in InuitOutfitGeom); it is hung on the bones from any pose. The hood turns with the head.
- Looks of the six figures (Props/Outfits/NpcLooks.cs; verified in game: all six in place, colours and patterns, arms clear of the counters,
  heads turn, shopping at the inn and the market): outfits the user made in the Player Model mod, copied in as its text
  lines and built from the game's parts, without that mod; only patterns (stripes, chevron) need it installed. innkeeper = Innkeeper, trader = Harbormaster,
  fish worker = Fisher, market fish = Fish-Merch, market tools (middle stall) = Middle-Merch, market light = Item-Merch. The two market sellers in our coat (market fish, market light) wear it
  with the hood pushed back (torso=31; verified in game: sits well, no clipping when the head turns); market tools wears the game's own clothes. Source figure: a standing
  'Modular NPC' of the ocean scene that still has all 741 parts; none found = the old template figure. To change one: paste the new line.
  Pitfall: a copy keeps its original's pose of that moment (arms crossed, hands on hips), so NpcPose.Stand sets every bone first (verified in game).
  Only the fish worker wears gloves (verified in game, the wrists too); bare hands under our coat need the game's bare forearm, or the sleeve looks empty.
- Fog (Props/Outfits/NpcFog.cs; verified in game: Point Randy and the six figures' swap). Pitfall: a shader packed in another mod's bundle can lack the fog variants, then the figure
  stays black in the fog. Two such: "Standard" in Realistic Skies' bundle (its rs_merchant_fa is Point Randy's template; replaced by the game's
  own Standard, found through the game's materials, not Shader.Find: several of that name are loaded) and "SailwindPlayerModel/PatternedBody"
  (the six figures: from 3 % fog on they wear the game's shader in the same colours, without patterns; back below 2 %).
- The same clothes for the PLAYER (InuitWearable.cs; verified in game: closed wrists, hood, coat from below, legs when walking, sitting, both boots' colours, old saved outfits unchanged): if the Sailwind Player Model mod is installed, its
  Character screen offers them as the LAST choice of Hood, Hips, Legs and Gloves and the last TWO of Torso (the last = the coat with its hood pushed back,
  InuitHoodDownGeom.cs, verified in game: man and woman, hair and beard, colours, walking and head turns; new pieces only after the old ones: saved outfits hold numbers); colours and patterns are that mod's own
  (Cloth = coat, Trim = inserts + trousers, Leather = boots, mittens, bands, Metal = fur). Done by adding our parts to the lists of its
  body template (postfix on BodyTemplate.Ensure). Pitfall: arms follow the torso NUMBER modulo the arm count, so AfterLimbs counts
  without our parts, or the player's old outfits would get other arms. Poses: tools\OutfitPreview body.txt out.png head.png walk|sit -0.5
  (last number below 0 = seen from below). Pitfalls: that mod colours Legs only in the RIGHT leg's list (its own bug, with the game's boots too; InuitWearable.AfterPartColors
  copies the colours to the left, verified in game), so both our boots are one part there;
  the shaders show no back faces, so every open end (hem, cuff, trouser leg) needs a `Lining`.
  At most TWO bones per corner (a third seems to be ignored in game: the left leg came through the coat).
  tools\OutfitPreview walkcheck = the trousers against the coat through that mod's whole step; every line must say R 0 and L 0.
- Pitfall: the game opens the buy / sell window at the Shopkeeper object's position: it must stand at the seller (ShopCounter
  `seller`), and each stall needs its own ShopArea + keeper.
- Plan (user): inn + 3 market stalls = real keepers (buy and sell; market closed 18-7, inn always); trading house and fish
  house = decoration only (the trading house keeps its invisible shop). All six figures are in (static, arms down);
  market closing = NpcHours. A closed stall's sale is stopped in InnBuyLogPatch: returning false is not enough, HarmonyX still
  runs other mods' prefixes (EconomyOverhaul sells in one), so the item argument is set to null too (not tested in game).
- Verified in game: the middle market seller (normal size, clothes, buy window at him). The other figures, selling to a keeper
  and the night closing are not confirmed yet.
