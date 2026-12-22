# Village things, crab pot, boats

- NEW (to be tested): TradeHouse.Village.cs, village things for authenticity; places are TEMPORARY (user: "put them as
  you like, we'll arrange them later"): [Village] FishRacks / NetRacks / Woodsheds2 / Well (the inn's woodshed moved behind the turned inn) = lists "x,z,bearing; ...".
  Fish racks: A-frame poles with the game's (northern) fish looks hanging; net racks: posts + pole, a net drawn in
  code (Standard cutout) draped both sides, cork floats; woodsheds: open lean-to with a log-ends texture drawn in code,
  chopping block + axe; well: copies the LOOKS of a game scene object named "...well..." (e.g. building_arab_well;
  [Village] WellTemplate auto / a name / code), else a stone well with windlass built in code. The report lists the
  well candidates. Rocks skip 6 m round every spot.
  User round 2: ONLY two fish models anywhere (fish house too): "north fish" and "trout" (Gather filters). NO well
  ([Village] Well2 = ""; the auto search had found the game's 'well_M'). Round 3: NetRacks3 "-171,135,45; -162,126,30; -153,126,20" (user's 2 new F9 points, 30/20 deg); fish slices/fillets excluded (2026-12-22: salmon added as a third look;
  each fish rack has its own fill: full / mostly salmon / half taken down / thin groups, RackGap in Village.cs; the four racks verified in game)
  ("slice"/"fillet"). Earlier places from the user's F9: NetRacks2
  "-171,135,45; -162,135,40; -153,126,35" (bearing = the way the net faces), FishRacks2 "-144,135,0; -135,135,0;
  -126,135,0" (on the dock ice north of the fish house: GroundAt/GroundRel never go below the ice, 1.15 m).
  Woodsheds: the game's hatchet looks (PrefabsDirectory name with "hatchet"/"axe") lie on the chopping block.
  Round 4 (user: net racks "a bit of a half-arc, the group facing the bay"; fish racks "very artificial, find a sensible
  place and layout"): [Village] NetRacks4 = 4 racks on an arc (r 17 m round (-148, 139)) on the west shore between the fish
  house and the whale station, each net facing the arc's centre / the bay; FishRacks3 = a loose staggered group of 4 on the
  open windy slope behind (SW of) the fish house, each along the slope's contour (yaw 42..51) so it stands level.
  Layout picture: `dotnet run --project tools\BuildingCheck -- villagemap` -> rajzok\falu_terkep.png (heights, contours,
  houses, racks; tools\BuildingCheck\racks.txt = "net|fish x,z,yaw" lines to try other layouts; `grid` prints heights/slopes).
- CRAB POT verified in game; KING CRAB not placed (not tested) (user: "an old-style crab pot, it will be decoration; then a crab model, e.g. a king
  crab"): pure C# triangle models like the whaleboat (WhaleBoatModel.Mesh is now internal and shared). CrabTrapModel.cs: wooden
  lath pot 0.90 x 0.56 x 0.44 m (sills, floor laths, 3 bent bows, 13 laths with ~3 cm gaps, a 3-lath door with battens + leather
  hinge + turn-button, net funnel heads at both ends with rope rings, 2 ballast stones, rope bridle; TrapOptions Rope = coiled pot
  rope beside it, Buoy = red/white wooden spindle buoy). KingCrabModel.cs: red king crab (spiny carapace ~24 cm with gill bumps
  and rostrum, eye stalks, 3 pairs of spread walking legs with spines, folded claws, the right bigger; dark red / cream belly /
  orange spine tips / dark tips; legs ~1.1 m across; Build(scale)). Offline pictures: `-- crabtrap` -> rajzok\rakcsapda.png,
  `-- kingcrab` -> rajzok\kiralyrak.png (ModelPicture = the whaleboat's 6-view drawer, now shared). Game: TradeHouse.SmallModels.cs
  TriModel(parent, name, tris, pos, rot, mat, tile, shadows) = reusable; CrabDecor from BuildVillage. TEMPORARY places inside the
  net racks' arc [MOVED 2026-12-13, user: not wanted there]: now two heaps on the dock ice ([Village] CrabTraps3 / KingCrabs2 = empty, no crab; x -141 and -103, z ~140, between the lantern posts and the ice edge).
  Brick-bond heaps verified in game (upper pots sit right, ropes/buoys clear) (user: never 3 high; 2 rows only if each upper pot rests on two lower ones; drawing
  rajzok\rakcsapda_elrendezes.svg): CrabTraps3 = one entry per pot "x,z,yaw,level,gear"; level 1 = upper row, H - 3 mm up, in
  the valley between two lower pots side by side (pitch 0.58 m); gear = rope + buoy on its +z side, only free-standing pots
  (heap 1: 4 + 3 + 2 free, heap 2: 3 + 2 + 3 free). KingCrabs "x,z,heading", KingCrabScale 1. One box collider per pot;
  rocks skip 2 m / 1.5 m round them.
- Fish house, trading house, boathouse: tested in the game by the user (2026-12-12, OK, "jöhet a bálnafeldolgozó").
- NEW (to be tested) WHALEBOAT (user: "for the boathouse and more places later"): WhaleBoatModel.cs (pure C#, triangles with a
  material name; also compiled by tools\BuildingCheck: `dotnet run --project tools\BuildingCheck -- whaleboat` ->
  rajzok\balnavadasz_csonak.png, 6 views). Double-ended, 8.5 m x 1.86 m, clinker (8 strakes, white, dark sheer strake), raked
  stems rising over the gunwale with line chocks, keel, gunwale rails, floorboards, 5 thwarts on risers, stern sheets + bow box,
  loggerhead, 2 line tubs, harpoon crotch + 2 harpoons (starboard bow), 5 oars on the thwarts, steering oar, thole pins
  (BoatOptions turns the gear on/off). Frame: x = bow, y = up, z = port, keel bottom at y 0. Game: TradeHouse.WhaleBoat.cs
  WhaleBoat(parent, pos, rot, options) = reusable, one mesh per material, looks only (no collider). In the boathouse on the
  slipway (pitched 10 deg, bow to the gate, no steering oar: it would reach the back wall): [Boathouse] WhaleBoat true,
  WhaleBoatX 1.0 (independent of [Buildings] Furniture; the old RowingBoat stays unused).
  The user approved the boat. UPTURNED BOATS (user: "the boats can go to the F9 points, upside down"): TradeHouse.UpturnedBoats
  (called from BuildVillage): keel up (Euler(180,0,0)), gunwales on two timber trestles at x +-2.2, gear out, one hull collider;
  [Village] UpturnedBoats "-177.1,167.9,53; -56.3,170.1,328; -62.5,166.3,328" (the user's 3 F9 points; bearing = bow, our
  choice: #1 along the whale station's slipway, #2/#3 side by side, square to the 7.3 m line between them), UpturnedTrestleHeight
  0.75 (stem heads ~0.15 m off the ground). Rocks skip 6 m round each (VillageBlocks).
