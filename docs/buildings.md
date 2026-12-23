# Building rules, validator, houses, harbour layout

- Off for now (user's wish, structure first): [Buildings] Furniture false (all furniture, fittings, the game's barrel/crate/
  fish looks, the boathouse's rowing boat/oars/workbench, whale-station capstan/spade rack), Chimneys false (trading house 2,
  fish house 1), Lamps (BACK since 2026-12-12 as [Lamps] Enabled, see "Effects thread"; [Buildings] Lamps is no longer read). NO trade ledger in the
  trading house any more (user: the Economy thread places it; CapeMercyPort.MakeLedger returns when the house is on, so the
  port's book cannot be opened until then; without the house the old crate + book at the dock stays).
- Pure C# (no Unity; also compiled by tools\BuildingCheck): BuildingRules.cs = EVERY threshold and module size in one place
  (grid 0.25 m, ContactTol 5 cm, gap 2..15 cm, overlap 10 cm, chimney 0.6..1.0 m over the roof / max 2 / only over a stove,
  MinPier 0.5, MinLintel 0.25, window sill >= 0.5, plinth >= 10 cm in the ground, floor 0.15..1.5 m over it, sink 5 cm,
  piles 30 cm, risers <= 22 cm and even). BuildingModel.cs = parts as convex solids (Prism/Box/FrameBox, Cut by a plane),
  WallSpec/Opening/StairSpec, Model (house frame -> island: same turn as Quaternion.Euler(0, yaw, 0)).
  BuildingKit.cs = modules: Wall (panels round openings + window/door modules; open leaves fold flat BESIDE the opening),
  Shell (long walls full length, end walls between them, corner boards), Plinth (down to the lowest ground - 0.3),
  GableRoof (ridge FROM the wall width and the pitch; slab profiles meet exactly at z = 0 and sit on the walls' outer top
  edge; wall-plate wedges, end gables, barge boards, fascias, ridge cap; "noOverhang" x ranges where a porch joins),
  InnerGable, Truss, RidgeBeam, Porch (its roof cut where it meets the main roof: 3 bands), Steps (from the ground: n risers
  <= StepRiseMax, each block down to its ground - 0.1, invisible slope collider), HangingLamp / WallLamp (WallLampY: clear of
  the eaves), Stove + Chimney (the chimney is COMPUTED from the stove and the roof). BuildingCheck.cs = the validator.
- Validator checks (fault types): FLOATING (nothing within 5 cm, or not connected to a part standing on the ground),
  GAP (only between FACING sides and only if no third part fills the space), OVERLAP (chimney-roof allowed), CHIMNEY,
  OPENING (grid, corner / other opening / joining wall, lintel, sill, door at the floor), GRID (plan sizes), GROUND (plinth
  depth, floor sinks into the snow / too high), SUNK, STEPS (reach the ground, risers), PILE, LAMP (lamp on hook/bracket,
  hook on beam/bracket, bracket on wall/post/beam), MESH (every drawn triangle faces OUTWARDS: Part.DrawOrder is the one
  corner order used by the game, the collider and the offline picture; Unity draws (a, b, c) only from the side
  Cross(b - a, c - a) points to). Round 1 in the game (user: "rengeteg a hiba"): the game side REVERSED the order, so
  every part was inside out (no step tops, see-through plinth, dark seams between wall panels) - the validator only
  checked shapes, and the offline picture hid faces by their normal. Fixed; the picture now hides by corner order too.
  SWING (a swing door's leaf hits a part on its way, tolerance SwingTol 1 cm; furniture: the fittings checks' keepFree boxes).
  Rule: every NEW fault type gets a rule in BuildingRules.cs, a check
  in BuildingCheck.cs, a case in the self test, and a line here.
- Swing doors (user: pushed open with the body, no click, both ways, solid): DoorState.Swing / SwingDouble in a plan (SwingIn /
  SwingOut = limit in degrees per side) -> Model.Swings -> TradeHouse.Doors.cs (own angle maths, no HingeJoint: the player is a
  CharacterController). The leaf gives way PushDistance before the capsule, waits CloseDelay, falls shut as a damped spring,
  never moves into the player or a loose item; a carried item (GoPointer.GetHeldItem; its colliders are triggers while held, so its box is read) pushes the leaf away from the player's side, the player's own push wins. Keep 0.9 m free on BOTH sides.
  Confirmed in the game (user, 2026-12-15): all 10 walk-in doors, 13 leaves (trading house 4, market 3, inn front,
  boathouse 2), walking and carried items. Shut doors stay as they are.
- In the game (TradeHouse.Rules.cs): BuildModel = parts -> meshes (MB.Poly, one mesh per material, uvs like MB.Box) + ONE
  collider mesh (solid parts + step slopes, layer 14) + lights; CheckModel runs the validator on the real terrain ->
  BepInEx\CapeMercy_building_check.txt, a summary line in the report, red balls at the faults ([Validator] Enabled,
  ShowMarkers).
- Offline (tools\BuildingCheck, net10, compiles the same 5 files): from the project folder
  `dotnet run --project tools\BuildingCheck` = the inn on the real map ground (cm_ground.bin + DeepenBay + RaiseLand + the
  site lowering) -> log + tools\BuildingCheck\last_inn_check.txt + picture rajzok\fogado_ellenorzes.png (6 views, depth
  buffer, faults as red dots); `-- lamps` with the lamps; `-- selftest` = a correct test house must have no faults and
  every rule must catch its planted fault; `-- explain "<part A>" "<part B>"` = distance / facing of two parts.
- Work order (user): validator -> fix -> rerun until the log is EMPTY, on the simplest house; the other houses ONLY after
  the user's approval. Rule-based so far: the INN (InnPlan.cs): 18 x 9 m, eaves 2.75, pitch 28 deg -> ridge 5.14 m over the
  floor; porch 4 x 1.75 m, 35 deg, eave overhang 0.125; windows 1.0 x 1.25 m (sill 1.0); doors 2.25 m high; hall walls
  at x 3 / 4.75 / -4.5, z -0.5; trusses every 2.25 m; site lowered to floor - 0.35 over house + porch + 0.5 m.
  REST SIGN (TradeHouse.InnTavern.cs): a copy of the vanilla Tavern's common parent (scroll, price text, GPButtonTavernSleep),
  on the hall side of the guest wall at door 2 (z 1.5, the right-hand door from the hall), 1.45 m high. Price = the vanilla
  rawPrice, region medi. Confirmed in the game (2026-12-15): the sign shows on door 2 and works. Pitfall: vanilla taverns exist only
  while their island scene is loaded (~1.8 km; nearest is 40+ km away). So WatchForTavern keeps a hidden template copy from the
  starting islands the main menu loads (log "inn sign: template saved"). Confirmed in the game (2026-12-15): works. Without it: retry every 2 s for 5 minutes. The log line
  "inn sign:" says whether and when it was placed and where the vanilla parts were. Pitfall: which tavern is the template depends on
  the islands the player's main menu loads, and the scroll's angle under the copied root differs per tavern (Siren Song 2, Eastwind -15,
  Gold Rock 88 deg): the copy is turned by the scroll itself, else the scroll is half sunk in the wall (player's screenshot; fix not yet
  tested in game). The raw price differs too (75-125); the shown price = raw x the save's crown rate - reputation discount. Offline log:
  NO FAULTS (also with the lamps). APPROVED by the user in the game (after the MESH fix).
  FIREPLACE (2026-12-14, user: "a second F9, a fireplace with a chimney, the firebox empty"): on the hall's back wall at house x -1.0
  (the user's second F9 = island -73.7, 114.0), 1.5 m wide, 0.6 m deep, hood 0.4 m, breast carries the chimney (same
  BuildingKit.Chimney as the other houses). Interior furniture: docs/fittings.md. Smoke: Model.Smokes. Glow: none on purpose.
- Rule-based FISH HOUSE (FishHousePlan.cs; TradeHouse.Harbour.BuildFishHouse places it): 20 x 9 m, eaves 4.0, pitch 31 deg
  -> ridge 6.70 m over the floor (floor 2.2 from [FishHouse] FloorHeight). Closed part x -2..10 (front wall from x -2, east
  wall, partition at x -2 with a shut door, barn door 3..6.5 shut, dark panes; inner gable over the partition); open
  workshop x -10..-2: back wall runs the full length (2 glass windows), posts at x -10 / -6 (front) and the west middle,
  front beam + west beam at the eave, truss at x -6, ridge beam. Steps: front 7.5 m (down to the dock ice), west 2.5 m,
  back door 1.5 m. Ground = max(terrain, IceY 1.15). Chimney (with [Buildings] Chimneys) over a tryworks stove at
  (8.25, -2.75). Lamp (with Lamps) under the truss. Offline: `dotnet run --project tools\BuildingCheck -- fish`
  (`-- fish lamps` = lamps + chimney) -> tools\BuildingCheck\last_fish_check.txt + rajzok\halaszhaz_ellenorzes.png:
  NO FAULTS. Furniture/hoist arm/fish rail of the old version: later. To be seen in the game.
- Fish house chimney back (user: the closed part is not walkable, it is decoration): [FishHouse] Chimney true (independent
  of [Buildings] Chimneys).
- CHIMNEY SMOKE (user: fish house first, later every chimney; TradeHouse.Smoke.cs): BuildingKit.Chimney adds a SmokeSpec
  (Model.Smokes, an effect, not a part) at the chimney top; BuildModel calls ChimneySmoke(parent, localPos, size) for each = a
  ParticleSystem (local space, prewarm, cone up, puffs grow ~4x, fade in/out, noise; puff picture drawn in code; Legacy
  Particles/Alpha Blended) + SmokeWind (Wind.currentWind by reflection every 0.5 s -> force over lifetime). [Smoke] Enabled,
  PuffsPerSecond 2.5, Lifetime 9, Size 1, RiseSpeed 0.9, Shade 0.62, Opacity 0.45, WindDrift 0.12. Reusable for any chimney.
- FISH HOUSE FITTINGS from the user's chosen props (TradeHouse.FishProps.cs, [FishHouse] Props true, independent of [Buildings]
  Furniture; TableFlip false): items found by name (ItemKind = PrefabsDirectory + PropKey; ChosenProps is filled too late, after
  the ice). Workshop: work table 'table M large' on the back wall at x -5 (item lies on its side: TableUpright turns its thinnest
  axis up, top end guessed from the mesh's outward face area, the report says which), on it pot big, lantern M big (unlit), axe,
  3 fish; buckets, pot, broom by the table; 3 salt barrels in the back corner at the partition, barrel water + crate generic goods
  along the partition (its door z -1.75..-0.75 free); 2 smoking racks M + crate of firewood at the west end (clear of the west
  steps); 2 baskets A with fish at the front edge. Outside the barn door on the ice: 3 salt barrels + barrel water. Big ones
  solid (BoxCollider, layer 14). CheckFittings: inside the workshop, no prop-prop / prop-post overlap (2 cm) -> report line
  'prop check'. Not used here: oakum, hammer, oar (boathouse), chair/clock/kettle/stove (inn), lantern oil bottle / candle crate (trading house).
  Round 2 (user's screenshot): the smoking racks must face the inside -> both turned the same way, [FishHouse] SmokingRackTurn 270
  (the prefab's front is a guess: try 90/0/180 if wrong). BIG FISH TABLE at the user's F9 (45.013 N, -3.016 E = about island
  -144, 117 = the workshop's middle; F9 has only 3 decimals = +-4.5 m): BigFishTable() built in code, 3 x 1.1 m, top 0.92, two
  plank top + lip on 3 sides (open towards the worker, verified in game with salmon on the tables and in the baskets), 6 legs, apron, stretchers, slatted shelf, colliders; centre house (-6, 0), along x; on it 6 fish +
  2 'slicing knife M', a bucket on the shelf ([FishHouse] BigTable). F9 now also prints island-local x / z (0.1 m).
  Round 3 (user's screenshot: the fish lay on the basket handles): basket fish now lie on the basket floor along its length,
  one each side of the middle ([FishHouse] BasketFloor 0.06 m over the bottom). The user approved the whaleboat ("jó lett").
  BARREL PYRAMID (done, user approved "jó lett"): 'barrel water' items on their sides, 4+3+2+1, each upper one in the groove
  (rise d*sin60), turned by whole quarter turns, colliders; level base on the highest ground of the bottom row. It stands just
  off the fish house's BACK wall (house z -, the west long side) at the user's F9 island (-135.9, 124.2) = house x -7.2.
  [FishHouse] BarrelPyramidWall back (gable = the old spot at the south gable), BarrelPyramidX -7.2 (+ = south),
  BarrelPyramidRows 4 (0 = off), BarrelPyramidGap 0.13. Props are not in BuildingCheck: the game's report prop check decides faults.
  Round 2 (user's screenshot: barrels askew, out of line): placing goes by the TURNED BOX round the item, so the 47 deg spins
  about the barrel's axis grew that box -> floating/shifted barrels. Now only quarter-turn spins. [FishHouse] BarrelPyramidGap 0.13
  (user: 10 cm further off the wall). Rule for every prop: turn items only by multiples of 90 deg unless the box does not matter.
- LIT WINDOWS (user, for ALL houses, also the later ones): the panes of the rooms you cannot enter glow softly
  (TradeHouse.LitWindows.cs: ModelMat("dark") -> an emissive warm material, no real lights; TickWindows from Island.Tick).
  [Buildings] LitWindows true, LitWindowsAlways true (0-24 h for testing; later only evenings: LitWindowsOnHour 18 /
  LitWindowsOffHour 23, half-hour fade). Round 2 (user: same colour as the lighthouse + a glow): pane emission = the
  lighthouse lens colour (3, 2.1, 1) * 0.6 * [Buildings] LitWindowsBrightness2 (1); a soft additive glow quad (the
  lighthouse's GlowTexture, Legacy Particles/Additive) just outside every lit EXTERIOR window (Model.Glows, made by
  BuildingKit.WindowParts; not a part, the validator ignores it): LitWindowsGlow 0.6, LitWindowsGlowSize 2.2.
- Rule-based TRADING HOUSE (TradeHousePlan.cs; TradeHouse.Build): built in its FINAL orientation (no mirroring): trading
  room east (+x, 7.25 m), warehouse west (10.25 m), partition axis x 1.5 with an open door + inner gable; 18 x 9, eaves 4.0,
  pitch 31 (ridge 6.70); all glass (both rooms walkable); front door 4.25..5.25 open, barn door -5.5..-3.0 open double,
  back door -6..-5 open; trusses -6.25/-3.75/-1.25/3.75/6.25. Lean-to porch along the whole front (new module
  BuildingKit.ShedPorch: deck + stone base, ledger beam on the wall (top 3.25, BuildingRules.LedgerT 0.15), posts every
  3 m, front beam, roof slab 15 deg through the two outer top edges, 0.25 overhang). Steps: door 2.0, barn 2.5 (the old
  cart ramp: later), back 1.5. Ground = max(terrain, ice 1.15). Port: WarehouseLocal = middle of the warehouse room.
  Offline `-- trade`.
- Rule-based BOATHOUSE (BoathousePlan.cs; TradeHouse.Boathouse.BuildBoathouse): house frame x = towards the gate, yaw =
  GateBearing - 90. 12 x 7, eaves 3.25, pitch 40 (ridge 6.19). Map: land back to x ~2, water from ~2.5. Workshop
  x -6..-3.5 on a plinth; slipway 10 deg from x -3.5 to 9.5 (user: 1 m longer; end -0.29 m = in the water; piles 3.5/5.5/7.5/9.0), stone base on land (x < 1),
  piles beyond; walkways both sides (plinth strips on land, beams on piles over water), gate sill beam; gate = open
  gateway (new DoorState.NoLeaf); side door + back door open; trusses -3/0/3; 2 mooring piles. New PartKind.Jetty: deck /
  slipway on piles over water: NO "stands too high" rule (the sea floor is far below), all other checks apply.
  Offline `-- boat`; `-- probe` prints the natural ground under the boathouse. Loft, gate leaves, hoist, boat: later.
- Kit fixes found by the validator on these houses: Steps: the number of risers now grows one by one until the rise
  onto the ground at that foot fits (the old fixed-point loop could stop with a 26 cm last riser on sloping ground);
  ridge cap = two prisms whose undersides lie ON the slopes (the flat one overlapped a 40 deg roof by 10 cm).
- Boathouse: [Boathouse] RowingBoat (default false, user: "for now take the boat out"); the boat needs it AND Furniture. Pitfall: PowerShell Edit-Src with ONE pair needs
  @(,@('old','new')) - @( @(...)) silently does nothing.
- Rule-based WHALE STATION (WhaleStationPlan.cs; TradeHouse.Harbour.BuildWhaleStation): house frame x = towards the water,
  yaw = SlipwayBearing - 90 (like the boathouse). Ground (map): falls ~0.1 m/m towards the water, shore at x ~9.5, sea floor
  -6 at the slipway's end. Deck 10 x 9 m (x -5..5), top at [WhaleStation] FloorHeight 2.5 (new key), site lowered to floor-0.35
  (else the deck sinks at the back or stands > 1.5 m at the front); 4 beams along x on 16 piles. Slipway 7 m wide, 13 deg from
  the deck edge x 5 to x 22.5 (end -1.54 m = in the sea), PartKind.Jetty on piles every 2.5 m (3 across), curbs both sides,
  18 cleats. Whale-jaw arch at x 4.5: two quarter-ellipse jaw bones (10 convex quads each, span 2.9, height 5.6, meeting at
  z 0), new material "bone". Back steps 3 m. BoathousePlan.Pile is now internal (shared). Offline `-- whale`
  (`-- probe whale` = ground) -> rajzok\balnaallomas_ellenorzes.png: NO FAULTS. Capstan, rope, spade rack, barrels, lamp
  post: later (furniture/lamps).
- DESIGN, WAITING FOR THE USER'S APPROVAL (2026-12-12): MARKET HALL ("vásárcsarnok"; user: buy items from NPCs: fish
  market, tools & gear, firewood & oil; between the inn and the trading house, the trading house moved towards the fish house)
  + a more NATURAL HARBOUR LAYOUT (user: "1-2 dwelling houses will come too"). Drawings: rajzok\vasarcsarnok_terv.svg (front,
  west end, cross section, plan, notes) and rajzok\kikoto_elrendezes.svg (site plan on the map's ground); generators:
  `python tools\Drawings\market_hall_sheet.py rajzok\vasarcsarnok_terv.svg`, `python tools\Drawings\harbour_site_sheet.py
  rajzok\kikoto_elrendezes.svg CapeMercy\cm_ground.bin`. Hall: 18 x 10 m, eaves 3.5, pitch 31 (ridge 6.50), floor 2.0, gabled
  porch 4 x 1.75 with a double door on the front (north) + steps, end doors (aisle) in both gables; aisle 5 m along the front;
  3 stalls of 6 m at the back (fish W, tools middle, firewood & oil E), low 1.2 m partitions, counters z -0.25..-0.9 top 1.0
  with a 0.9-1 m gap at each stall's end, 2.4 m seller space, shelves/racks on the back wall, high back windows (y 2.4..3.15)
  over them; iron stove in the aisle (x 4.5) with a chimney through the front slope; trusses every 3 m. Proposed places:
  hall centre (-80.5, 118.5), FrontBearing 15; trading house X -99 -> -104 (its woodshed -92.5 -> -97.5); a market square
  between hall, trading house and inn; a village path behind the waterfront row (whale station -> fish house -> square ->
  inn -> boathouse); dwellings 10 x 7 m: (-110.5, 101) bearing 355 and (-61, 101) bearing 340, each with a woodshed.
  APPROVED by the user ("Igen, építsd"). BUILT (structure only, to be tested): MarketHallPlan.cs (rule-based; offline
  `dotnet run --project tools\BuildingCheck -- market` (+ `lamps`) -> rajzok\vasarcsarnok_ellenorzes.png: NO FAULTS; high
  back windows y 2.5..3.25 = on the panel grid), game: TradeHouse.Market.cs BuildMarketHall (Island.cs, after the inn),
  [MarketHall] Enabled, X -80.5, Z 118.5, FrontBearing 15, FloorHeight 2.0, Fireplace true (independent of [Buildings] Chimneys; since 2026-12-15 a brick
  fireplace on the front wall at x 5.6, the user's F9, replaces the iron stove; empty firebox);
  ground = max(terrain, ice 1.15), site lowered to floor - 0.35; rocks skip it (MarketBlocks in BlocksAny). Trading house
  moved: [TradeHouse] X2 -104 (renamed key; offline `-- trade` now at -104: NO FAULTS), woodshed [Village] Woodsheds4
  "-48.1,130.7,315; -97.5,114.4,0; -126.5,113.4,0". Stall fittings DONE 2026-12-13 (docs/fittings.md, MARKET HALL FITTINGS; anchors
  MarketCounterTopLocal / MarketSellerLocal for the Economy thread). NEXT (after the user's game test): the dwellings' path.

- HARBOUR MASTER PLAN (2026-12-12; user on the first layout: "it looks squeezed in afterwards; build it as if every place had
  been planned at once"). rajzok\kikoto_elrendezes.svg (tools\Drawings\harbour_site_sheet.py). A MARKET SQUARE (x -108..-84,
  z 112.8..128) open to the quay in the north; the waterfront houses stand GABLE TO THE WATER (old harbour towns):
  trading house on the square's WEST side ([TradeHouse] X3 -115, Z2 118, FrontBearing2 90: porch onto the square, warehouse at
  the dock end, trading room at the south end), market hall at its SOUTH side facing the bay across it ([MarketHall] X2 -96,
  Z2 106, FrontBearing2 0, FloorHeight2 2.8: the ground rises southwards, cut <= 1 m at the back), inn on its EAST side
  facing the trading house ([Inn] X4 -77.75, Z4 115, FrontBearing4 270; 2 m south of first try: a corner stood 2.0 m over
  the bay), fish house west of the trading house ([FishHouse] X2 -130, Z2 117, FrontBearing2 90: open workshop at the quay,
  barn door onto the 6 m lane to the trading house's back door, the work yard with the racks behind it). Woodsheds5
  "-70.2,122.5,270; -115,105,0; -137.6,108.5,90". Quay along z ~128.5, a back street at z ~99 (whale station -> boathouse),
  lanes: fish/trading x -122.5, both sides of the hall. Dwellings (next): (-117, 91) and (-75, 91), bearing 0, across the
  back street. Boathouse, whale station, racks, lamp posts unchanged. Offline (Program.cs now at these places): market,
  trade, fish, inn (+ lamps) ALL NO FAULTS. Earlier squeezed-in places (hall at -80.5/118.5/15 etc.): commit 0552ac5.

- DWELLINGS (2026-12-13, user: "the two not-walkable dwellings"; to be tested in the game): DwellingPlan.cs (rule-based) from
  the user's drawing "Vintage Hungarian Residence Blueprint.png": 14 x 8 m, eaves 3.0, pitch 35 (ridge 5.80), gabled porch
  3 x 1.5 m with a SHUT door, 3 m steps, 4 + 4 windows (dark panes -> lit windows), a window in each gable end; no rooms inside,
  only trusses + a brick fireplace carrying the chimney (smoke). Variant 2 = mirror image (windows, fireplace). Game:
  TradeHouse.Dwelling.cs, [Dwelling1] X -117 / Z 91 and [Dwelling2] X -75 / Z 91, FrontBearing 0 (onto the back street),
  FloorHeight 0 = ground + 0.45, site lowered to floor - SiteDrop; rocks skip them (DwellingBlocks). Offline:
  `dotnet run --project tools\BuildingCheck -- dwelling lamps` / `-- dwelling2 lamps` -> rajzok\lakohaz1/2_ellenorzes.png:
  NO FAULTS. NEXT: woodsheds / village path round them, shutters (kit has none yet).

- NEW (to be tested): TradeHouse.cs, the trading house + warehouse from the user's drawing (1:100: 18 x 9 m, eaves 4.5,
  ridge 7.2 from the ground, ~35 deg roof, porch along the long FRONT side facing the dock; rooms: trading house 7.5 m
  (west) + warehouse/goods receiving 10.5 m (east), door between). WALKABLE inside (user's wish): BoxColliders on
  layer 14 for plinth/floor, wall segments round the openings, window glass, roof, porch deck, posts, furniture;
  invisible slopes for the steps / cart ramp / back steps; doors drawn open. Place: the user's F9 point
  (45.014 N, -3.011 E = island-local -99, 126): centre [TradeHouse] X -99, Z 122, FrontBearing 0 (front = north),
  floor at 2.0 m (dock ice 1.15 m). Barrels/crates/lanterns are static copies of the LOOKS of the game's item
  prefabs (PrefabsDirectory names with barrel/cask/keg, crate/box, lantern; first LOD only), not items (user's
  wish). Textures drawn in code (red board-and-batten, floor boards, timber, shingles, Lighthouse.DrawBlocks
  granite). NO signs (user's wish, removed). The house is built MIRRORED (TradeMirror, MX/MQ in the builder): seen
  from the dock the trading house is on the LEFT (east), the warehouse on the right (west) - the user's correction.
  CapeMercyPort: with the house on, the warehouse area (IslandMarketWarehouseArea trigger) = the warehouse room,
  the ledger book (LedgerButton + PortDude) lay on the counter (no crate) - REMOVED 2026-12-12, see TRADING ROOM FITTINGS.
- NEW (to be tested): TradeHouse.Harbour.cs (same kit, partial class):
  Fish house from the user's drawing (1:100: 20 x 9 m, eaves 4.5, ridge 7.2): closed part 12 m on the east
  (tryworks + salting room; NOT walkable, doors shut, dark panes) + open roofed workshop 8 m on the west (walkable:
  floor, posts with braces, open trusses, work table with fish, a rail with hanging fish, barrels, crates, steps).
  Place: the user's F9 (45.013 N, -3.015 E = -135, 117) -> [FishHouse] X -135, Z 121, FrontBearing 0, floor 2.2;
  the terrain under it is lowered to floor-0.45 (LowerRect, 6 m blend). Fish = the game's fish item looks.
  Whale station (the user: "only planks, if no better idea"): 10 x 9 m plank deck on piles at the user's F9
  (45.017 N, -3.019 E = -171, 153), a 7 m wide slipway at 13 deg down to -1.8 m towards [WhaleStation] SlipwayBearing 53
  (the water), a whale-jaw arch, capstan, rope coil, flensing-spade rack, barrels, a lamp post.
  Rocks skip all three buildings (TradeHouse.BlocksAny).
- REPLACED (2026-12-12) by the rule-based inn (see "Building rules and validator" below); the old hand-placed version is in
  ..\backup_2026-12-12_01_before_validator. Old notes: TradeHouse.Inn.cs, the inn ("Fogadó", user's 1:100 drawing: 18 x 9 m, eaves 3.2, ridge 5.6 from the
  ground; gabled entrance porch 4 x 1.8 m in the middle of the front, double door). NO chimney (user: wrong place on
  the drawing). Only the guest hall is walkable (open trusses, 2 lamps); kitchen/pantry (east, +x) and the 2 guest rooms
  (west) are closed rooms: shut doors, dark panes, inner gables up to the roof. NO furniture yet: the user will
  furnish the hall with Aestrin furniture later. Place: the user's F9 on the bay's EAST shore (45.015 N, -3.007 E),
  then the user: "turn 45 deg right, 6 m further back" -> [Inn] X3 -58.8, Z3 130.8, FrontBearing3 315 (NW, clockwise from 270;
  back = along bearing 135), FloorHeight 0 = automatic (ground in the middle
  + 0.45; terrain lowered under it). Shared helpers now use _e/_r (eave/ridge, reset in Begin); MB.Face = quad with
  own uvs (porch roof with valleys).
- NEW (to be tested): TradeHouse.Boathouse.cs, the boathouse from OUR drawing rajzok\csonakhaz_terv.svg (the user asked
  for a multi-view drawing first, then gave the place): 12 x 7 m, eaves 3.2, ridge 6.14, ~40 deg, no chimney.
  Local +z = gate (water). Front 5.2 m on piles with an open boat bay between two walkways, slipway 13.4 deg down into
  the water, workshop at the back on a stone plinth; walkable (side/back doors open, gate leaves open outwards); loft
  over the back half = looks only. A rowing boat built in code (RowingBoat) on the slipway, capstan, workbench, oars,
  rope coils, barrels/crates. Place: user's F9 "right next to the ice" (45.020 N, -3.005 E): [Boathouse] X -44,
  Z 179.5, GateBearing 300 (WNW, the shore normal), FloorHeight 2.0. (IslandIce.OpenAt was null at build time, so
  the report's open-water check stays empty.)
- Porch bench (PlaceBench, TradeHouse.cs): against the front wall between windows 2 and 3, facing out; verified in game.
