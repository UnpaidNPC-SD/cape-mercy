# LampOilIsland – Sailwind mod ("Cape Mercy")

## Language
- The working language of the project is ENGLISH: code, comments, config sections/keys/descriptions,
  log and report messages, docs. (Translated from Hungarian on 2026-12-11; backup of the Hungarian
  version: ..\backup_hungarian_2026-12-11.)
- Chat with the user in HUNGARIAN. The user is a beginner at modding: simple, step-by-step explanations.

## Goal
An arctic island with its own port and trade: **Cape Mercy** (earlier working name: Norrvik).
Detailed design: CAPE_MERCY_design.md. Main export: lamp oil, in a large barrel. Extra: refilling lanterns from the barrel.

## Environment
- Sailwind 1.0.2, BepInEx 5 + Harmony, project: net472, C# 7.3
- Game: G:\SteamLibrary\steamapps\common\Sailwind
- The build copies the DLL and the CapeMercy folder (cm_ground.bin map, textures) to BepInEx\plugins\LampOilIsland
- Many other mods are installed; the Tamarack Island mod (MartelloTowerPlugin) STAYS, we must work next to it
- Custom Island API (com.winter.customislandapi 1.1.0) installed: stretches the port lists to 100.
  No licence -> dependency only, no code copied from it.
- Test with a NEW save (prices and barrels can get stuck in an old save).
- Logs: BepInEx\LogOutput.log and BepInEx\LampOilIsland_report.txt
- Config: BepInEx\config\hu.lampoilisland.hordo.cfg. The plugin GUID "hu.lampoilisland.hordo" is kept on
  purpose (changing it would rename the config file). Edit the cfg only while the game is closed.

## Decisions
- No Unity: everything is built in code from fixed data files (not a random world).
  The map is generated once by tools\CapeMercyGen (a separate .NET program, not part of the mod).
- Location: 45 N, 3 W (final; the test location was 30.952 N, 5.477 W).
- Location -> world: x = lon*9000, z = (lat-36)*9000, FloatingOriginManager.RealPosToShiftingPos,
  parent: Refs.shiftingWorld. Ground: Unity Terrain (IslandTerrain.cs) on layer 14; fallback: the old
  mesh ground (Island.cs).
- The island's shape comes from the user's height map (CapeMercy\forras_heightmap2.webp, rotated
  90 degrees left): about 930 x 960 m, peak ~22 m, the bay faces north. The user wants gentle terrain
  (they rejected the first, too steep map).
- Textures: ambientCG (CC0), CapeMercy\textures. Tundra Ground036 (mixed at 2 sizes against
  repetition), rock Rock031, snow Snow010A, shore Gravel024, patches Ground110, rare moss Moss003 (was Snow015; Rock057 also extracted, unused). Moss keeps its own colour ([Textures] MossSaturation 0.85, no LandBrightness), patches ~[Textures] MossPatchSize 14 m, MossShare2 0.08 = real share (threshold measured on the tundra; the report gives the real %).
  The user dislikes a lot of moss and visible repetition. Land saturation 0.4, brightness 0.7.
- Wreck (Horror): built from the game's own ships at runtime (like Terra Incognita; idea only, no code copied).
  Own thread (Wreck). PLACE (user's F9, final, 2026-12-12): island-local x 865.2, z -588.6 (44.935 N, -2.904 E),
  1046 m from the centre, bearing 124 (SE), INSIDE the solid inner ice sheet ~137 m from its edge (edge at 1183 m
  there) - on purpose, the user did NOT want it near the edge. Nearest floe ~230 m. The village (bay) is ~1.2 km away
  behind the island. Vanilla boats in memory (scene names): dhow small/medium/large, junk small/medium/large,
  medi small/medium (Aestrin), no European three-master. User's choice: the BRIG ("medi medium") + a broken third mast stump.
  NEW (to be tested) Wreck.cs v1: Island.BuildIce calls Wreck.Build after the ice (ice top by a layer-14 raycast); not found
  -> Wreck.Tick retries every 15 s for 10 min. Copies the LOD0 MeshRenderers of the scene boat "BOAT <[Wreck] Boat>" (not
  NPC/WALK; SkipParts regex: sails, water masks, triggers...), materials copied + weathered ([Wreck] Weathering 0.35), all on
  layer 14, MeshColliders except NoColliderParts (ropes, yards...). Bow found by rudder/bowsprit ([Wreck] FlipBow). Pose:
  Heading 215, ListDeg 13 (port), PitchDeg 3 (bow up), waterline LiftM 0.4 above the ice top (waterline from the source's
  float height, or WaterlineM). Third mast: the main mast's lower mesh cut into a stump (StumpHeight 2.6 over the deck found by a
  ray onto the wreck, StumpSplinters 0.45, StumpAft 0.7 x fore-main distance aft of the main), the broken-off top lies across the
  low side down onto the ice (FallenMast); non-readable mesh -> a code-made spar. Survey of the source boat's parts ->
  BepInEx\CapeMercy_wreck_survey.txt; the report line gives size, masts, waterline, ice top, stump.
  Game round 1 (user: "the ship is atmospheric"; faults): white capsules = the game's climbing targets 'tp_target_*'
  (Default-Material) -> parts with Default-Material are skipped, SkipParts2 (renamed) adds tp_target|purchase|ui|fender (the
  shipyard's 'purchase boat UI' was copied too); floating coils = 'mooring_rope_*_right' thrown to the source's dock -> parts whose
  centre lies outside the hull ('.../hull' bounds + 0.6 m) are dropped (not sprit/stay/rig/shroud/rudder); the fallen mast was
  21.7 m sticking out -> [Wreck] FallenLength 8 (far end broken too). The brig has a HIDDEN mizzen option
  'structure_container/mast_mizzen_0' (z -10.44, 23.8 m, + metal_parts_002): [Wreck] StumpFrom = that, the stump + fallen piece are cut
  from it (and its bands) at its own place; the main-mast copy (StumpAft) is only the fallback. Brig (survey): 7.9 x 41 m with
  bowsprit, hull 29.7 m, masts fore z 6.6 / main -5.5, deck ~3.1 midships, quarterdeck ~4.6, waterline 1.82 over the keel,
  other hidden options: option_top_cabin, option_forecastle, mast_Back_1, crow's nests. Other mods' boats in memory too
  (SAN JUAN, ASTURIAS, SANTA MARIA) - not used.
  Game round 2: capsules gone; the right-side mooring coils still floated (the keep-list regex "rig" matched "right" -> now
  static_rig); the stump had a fan of bars from its top = the mizzen's own shrouds 'static_rig_011' cut with it -> rigging
  (static_rig|stay|shroud) is no longer taken from StumpFrom (kept: the mast, metal_parts_002, trim_007 chainwale).
  Later: torn sails/rigging,
  ice pressure ridge + snow drifts round the hull, snow on deck, horror mood (Effects thread).

## Done and working (approved by the user)
- Lamp oil barrel (Plugin.cs): item slot directory[215], good slot 45, base price 12000, weight 61.
  In the trade list at slot 63; a Transpiler rewrites the 63 cut-off.
  Price reports (markets, player, trader boats) recomputed after loading.
- Cape Mercy ground with textures (Island.cs + IslandTerrain.cs). Land raised +1 m (Island.RaiseLand,
  [Island] LandRaiseM; 4 m was too much).
- Inner ice sheet (IslandIce.cs): a FLOATING mesh in 128 m chunks (top with the game's terrain shader +
  a 2 m blend map per chunk), the edge cut smoothly with marching squares + a vertical wall down to the
  bottom; wall and bottom use the same Standard material as the floes. Radius 1260 m, snow Snow007A +
  bare ice Ice002 tinted blue ([Ice] IceBlueTint; Snow006 NOT on the open ice, it has footprints),
  ridges max 4.5 m ([Ice] RidgeHeight). In the bay the area spanned by the user's 4 F9 points (+22 m)
  is ice-free (IslandIce._bayOpen); a 25 m (+-6 m) wide, gently winding channel (max ~30 m off) from
  x=-120, north from the bottom of the bay (z=110). Bay water deepened to ~9 m (Island.DeepenBay).
  On the bay's ice strip (dock zone) trodden snow Snow006 ([Ice] BaySnowTexture), no cracks.
  Our own port is skipped when cutting ice holes round ports.
  Seams fixed (2026-12-12, user's F9 at x 898 z -250): cracks/ridges (Line) now use LineFbm = turned + warped octaves (plain
  value noise made long straight N-S / E-W bare-ice bands); the top's control-map uv = local m / 128 (the terrain shader maps
  uv 0..1 onto the first..last texel centre; the old uv shifted the map up to 1 m at chunk edges). Ridges moved a little.
  Side effect: the moved ridges put a 3 m wedge onto the bay's dock strip (user's screenshots) -> IslandIce.DockZone (x -260..40, z 90..177,
  soft edges) = no pressure ridges there (the control map's 'dock' uses the same function). Old Terrain version: IslandIce.cs.terrain.bak.
- Outer ice floe field (IceFloes.cs): ~4100 static, FLOATING floes; size mix from the user: 50% large
  (34-68 m radius), 20% medium (17-30), 30% small (6-14), shrinking outwards to 40%. Own mesh: snow top,
  Ice002 side and bottom, 2.8 m thick, 0.5 m above water, out to 5 km, 600 m chunks with MeshColliders.
- NEW (to be tested, 2026-12-12) floe field REWORK (user: natural sea ice, not evenly spread pieces): layout + shapes in
  FloeLayout.cs (pure C#, also compiled by tools\FloePreview: `dotnet run --project tools\FloePreview` -> rajzok\jegtablak.png:
  old | new by kind | zooms NW/S/far E | one ridged floe oblique). Power-diagram cells (Poisson seeds of varying size) = floes,
  shrunk by half the lane; cells kept by an ice-cover field (packed fields + loose ice + long leads + the north channel lane).
  Kinds by ICE AREA (user): [IceFloes] MixLarge 0.40 (smooth, rounded, gently wavy), MixBroken 0.35 (plates split by
  0.5-2 m cracks, drifted/tilted), MixRidged 0.25 (two plates, one rafted 0.55 m up, rubble mound 1.5-4.5 m + tilted blocks
  along the crack); RidgeSideBearing 295 (more ridging W/NW), CalmSideBearing 180 (big calm floes S), LaneMin 2.5 / LaneMax 30,
  Leads 1, PackLevel 0.40, SizeScale 1. Preview: 7042 floes, 9.9 km2 ice (old 4310 / 6.2), ~790k render vertices (old ~300k),
  separate simpler collider mesh (no blocks/bottoms), layout ~0.5 s. FloeParams.Extent (0..1) is for a later summer field
  (Climate thread). IslandIce.cs untouched (W/NW edge ridging there = possible later).
  Game round 1 (user: 59 fps but felt slower; the dark tilted ridge blocks looked bad, "not needed if it is faster"):
  [IceFloes] RidgeBlocks false (only the snowy mound; 790k -> 594k render vertices), CastShadows false (floes only receive).
- CapeMercyEnv.cs: wave damping with Crest.OceanDepthCache (reflection, layer 14, 3.2 km) and an own
  region (a copy of "Region Medi", Tamarack method, 8 km), because after a teleport the game keeps the
  old region's colours (e.g. Al'Ankh). The copy keeps the name "Region Medi" (Simple Tides and Tamarack
  look regions up by that name) and portRegion medi.
- NEW (to be tested): arctic region look (CapeMercyEnv.MakeArctic): our region gets its OWN WeatherSet /
  VolufogSet copies and sky materials (so Aestrin is untouched), then colours are desaturated and
  cooled, fog denser, sunlight duller. [Environment] ArcticLook, ArcticDesaturation 0.45,
  ArcticCoolness 0.6, ArcticFogMultiplier 1.6, ArcticSunlight 0.85. The report logs before/after values.
- NEW (to be tested): stronger wave damping (storm waves still flooded the bay): only during the Crest
  depth capture (PopulateCache is synchronous) a hidden "false sea floor" disc at -2 m inside the ice ring
  (+60 m, fading to -45 m over 450 m) is put on layer 14, then destroyed. [Environment] CalmInsideIce,
  CalmDepthM. Floes share IslandIce.WallMaterial / WallTile (same side colour as the ice sheet wall).
- Investigated (2026-12-11): a full own ECONOMIC region (5th currency/reputation/ledger page) is not worth
  it: reputation, currency, rates, day logs are fixed [4] arrays saved in the save, and other mods
  assume 4. Middle option for later: an own 5th trade-ledger page (clone a region button), Aestrin money.
- CapeMercyPort.cs: port with the Tamarack method (MIT): Port/IslandEconomy/IslandMarket/WarehouseArea
  from code, the first free slot above 34 (not 67; Tamarack picks from the back), Aestrin region, lamp oil
  production 3, starting stock 30, warehouse area 10x8 m at the dock (island-local -112, 128), crate +
  clickable book (LedgerButton) + PortDude; the stock is in GameState.modData key "CapeMercy.Port".
  The Neverdin test production is OFF (2026-12-12): key renamed to [Test] ProducerPortIndex2, default -1, so only Cape Mercy
  produces lamp oil (an old save may still hold some barrels at Neverdin; the mod no longer raises production there; not yet checked in the game). F8 spawn
  key kept for testing. Backup: backup_2026-12-12_13_before_test_off.
  NEW (to be tested) LEDGER ON THE COUNTER (user: the game's own "trade" book + "missions" scrolls on the trading house counter):
  both are the game's GPButtonPortMissions (field portDude; openEconomyUI true = trade ledger, false = missions list);
  PortDude.ActivateMissionListUI(bool). CapeMercyPort.TryGameLedger: Resources.FindObjectsOfTypeAll, grouped by harbour
  master, an Aestrin (medi) pair preferred; Instantiate under an inactive holder, everything but looks/colliders/button
  stripped, portDude -> ours; layout copied in a frame "harbour master -> book = towards the customers" onto
  TradeHouse.CounterTopLocal (bottom on the top); the source's missionTable (MissionListUI hangs itself on it) copied the
  same way. Not found -> plain book + retry every 15 s (10 min). Our PortDude trigger (mission goods delivered into it)
  r 2.2 m in front of the counter. MISSION OFFICE: Port.GetMissions needs an IslandMissionOffice (its Awake reads
  Port.destinationPorts): copied from the first Aestrin port with one (its destinations + that port). Nobody sends missions
  TO Cape Mercy yet (trade routes task). [Port] GameLedger true, Missions true, LedgerTurn 0 (deg, if it faces wrong).
  The report names the source port and the layout. Save of the office's warehouse with slot > 34: not checked yet.
  Game round 1: copied from Mount Malefic (ui_book + mission_details_UI_bg_001), mission office from Fort Aestrin; the book
  hung over the counter's front (source lays them diagonally) -> each keeps its x, its depth is centred on the top (CounterMidZ).
  Round 2 (user: move them further apart): [Port] LedgerSpread 2.2 multiplies their distance along the counter (x of the source frame).
- IslandRocks.cs: about 2100 flat-sided stones/boulders built in code (fixed layout, the terrain's Rock031
  picture, triplanar projection), 96 m chunks, stones above 0.6 m collide, layer 14. Denser on rocky parts
  and the shore, rare groups on the tundra, none at the dock. [Rocks] Density, Size, TextureSize.
- CapeMercyDock.cs: the user wants NO deck/quay. Wooden posts (r 0.24 m, down to the bottom) on the
  northern edge of the ice strip (found with IslandIce.OpenAt), x -150..-74, every 12 m, tops at 2.1 m;
  on top a copy of the game's mooring bollard ([Dock] BollardTemplate, default "dock_mooring M"; the user
  wants the WOODEN cylindrical one, not the metal "back"; the log lists the kinds). Built AFTER the ice.
  Textures (wood) to be revisited later.
- NEW (to be tested): Lighthouse.cs, from the user's drawing (1:100: total 22.5 m, shaft+deck 16.5, gallery 2,
  lantern 4; base dia 8, deck 6.2, lantern 4.5). Outside only, solid inside (the user's wish). The user approved the
  MODEL. Place: the user wants it on the island's WESTERN side, high up (the NW headland at 10.5 m was hidden behind the
  island): now the highest flat western point (-167, -68), ground ~18.5 m, lamp ~37 m above the sea, door bearing 15
  (config keys X2/Z2/DoorBearing2: renamed so the old cfg values are dropped). Reshaping the island is allowed if needed.
  Levels the terrain under itself (r 7 m, blend to 15 m), built BEFORE the rocks; rocks skip 11 m round it.
  Light round 3. User feedback on round 2: the constant floodlight round the tower was odd, it looked ELECTRIC (the
  setting has no electricity), banded hard beams; not visible from 1.6 km; wanted: visible from BEFORE THE ICE FLOES
  (~5-6 km) for navigation. Now: oil-lamp style - point light only 14 m (LightRange3), warm; beams = 3 crossed soft
  planes, faint, 600 m (BeamLength3, BeamBrightness2); far glow (GlareSize2 0.35 deg) uses a copy of the game's halo
  material ("lighthouse halo", shader "Standard (No fog)", alpha blend + emission, so fog does not hide it), drawn at
  most 300 m from the camera and scaled (no far-clip/cull problems), hidden by a layer-14 raycast behind hills.
  Round 4: the halo material made the BEAMS solid white bands with a black core -> beams always use our own additive
  material; the glow's halo copy now fades by both colour alpha and emission. The user wants the lamp lit 0-24 h:
  [Lighthouse] LightAlwaysOn = true (default).
  Round 5: beams now soft and warm (OK on screenshots), but the far glow was nearly invisible even at 600 m (the
  halo material is alpha * emission: our emission 1.5*a was far too dark). Now emission 3 (steady) .. 12 (flash),
  alpha 0.55..1, GlareSize3 0.6 deg, flash ~+-10 deg (~1 s). The user's teleport tool mis-read our coordinates
  (landed at 0 N): test spots are given as distance/bearing via F9 instead.
  Stone plinth, whitewashed shaft, 3x4 windows, door with pediment + steps, 16 corbels, iron railing, 12-sided glazed
  lantern with lens, copper roof, ball, vane. Textures are DRAWN IN CODE for now (blocks + normal map); the user will
  pick real ones later: [Lighthouse] WallTexture / BaseTexture (ambientCG pack name in CapeMercy\textures).
  At night (Sun.sun.localTime, [Lighthouse] LightOnHour 19 / LightOffHour 6) lens glows, point light, 2 turning beams.
  The report lists the game's own LighthouseHalo objects (maybe copy their glow later).
- Lighthouse light: the user is happy with the current state ("jelenleg jó") - far glow / beams as in round 5.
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
- NEW (to be tested): TradeHouse.Village.cs, village things for authenticity; places are TEMPORARY (user: "put them as
  you like, we'll arrange them later"): [Village] FishRacks / NetRacks / Woodsheds2 / Well (the inn's woodshed moved behind the turned inn) = lists "x,z,bearing; ...".
  Fish racks: A-frame poles with the game's (northern) fish looks hanging; net racks: posts + pole, a net drawn in
  code (Standard cutout) draped both sides, cork floats; woodsheds: open lean-to with a log-ends texture drawn in code,
  chopping block + axe; well: copies the LOOKS of a game scene object named "...well..." (e.g. building_arab_well;
  [Village] WellTemplate auto / a name / code), else a stone well with windlass built in code. The report lists the
  well candidates. Rocks skip 6 m round every spot.
  User round 2: ONLY two fish models anywhere (fish house too): "north fish" and "trout" (Gather filters). NO well
  ([Village] Well2 = ""; the auto search had found the game's 'well_M'). Round 3: NetRacks3 "-171,135,45; -162,126,30; -153,126,20" (user's 2 new F9 points, 30/20 deg); fish slices/fillets excluded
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
- NEW (to be tested) CRAB POT + KING CRAB (user: "an old-style crab pot, it will be decoration; then a crab model, e.g. a king
  crab"): pure C# triangle models like the whaleboat (WhaleBoatModel.Mesh is now internal and shared). CrabTrapModel.cs: wooden
  lath pot 0.90 x 0.56 x 0.44 m (sills, floor laths, 3 bent bows, 13 laths with ~3 cm gaps, a 3-lath door with battens + leather
  hinge + turn-button, net funnel heads at both ends with rope rings, 2 ballast stones, rope bridle; TrapOptions Rope = coiled pot
  rope beside it, Buoy = red/white wooden spindle buoy). KingCrabModel.cs: red king crab (spiny carapace ~24 cm with gill bumps
  and rostrum, eye stalks, 3 pairs of spread walking legs with spines, folded claws, the right bigger; dark red / cream belly /
  orange spine tips / dark tips; legs ~1.1 m across; Build(scale)). Offline pictures: `-- crabtrap` -> rajzok\rakcsapda.png,
  `-- kingcrab` -> rajzok\kiralyrak.png (ModelPicture = the whaleboat's 6-view drawer, now shared). Game: TradeHouse.SmallModels.cs
  TriModel(parent, name, tris, pos, rot, mat, tile, shadows) = reusable; CrabDecor from BuildVillage. TEMPORARY places inside the
  net racks' arc: [Village] CrabTraps "x,z,yaw,stack" ("-156.8,130.2,40,2; -159.5,134.6,70,1; -158.4,127.6,15,1": the bottom
  pot of each place has the rope + buoy, upper ones turned a few deg), KingCrabs "x,z,heading" ("-155.6,132.8,200"),
  KingCrabScale 1. One box collider per pot stack; rocks skip 2 m / 1.5 m round them.
- NEW (to be tested): real wood pictures from the user (zips in the plugin's CapeMercy folder, extracted to
  CapeMercy\textures): TradeHouse.Textures.cs, [Textures] FloorTexture Planks023A (indoor floors), DeckTexture
  Planks023B (outdoor planks: porches, walkways, slipways, whale deck = _mDeck), PileTexture Wood060 (Pile() piles AND
  the dock posts in CapeMercyDock), RoofTexture WoodSiding013 (all roofs). Piles/roofs are TURNED 90 deg (Turn():
  transpose; normal map x/y swapped) so the grain runs up the pile and the shingle rows run along the ridge.
- NEW (to be tested): round 2 of the user's pictures: [Textures] WallTexture WoodSiding005 (house walls, horizontal siding),
  StoneTexture Bricks102 (plinths), TimberTexture Wood098 (beams/posts/doors/furniture + lighthouse door), IronTexture
  Metal053C (tinted darker; houses + lighthouse), CopperTexture Metal047B (lighthouse roof), NetTexture Net004B (alpha from
  _Opacity.jpg, cutout, 1 m per picture), RopeTexture Rope001 (_mRope), LogsTexture Logs001 (woodshed stacks).
  [Lighthouse] WallTexture2 PaintedPlaster017, BaseTexture2 Bricks102 (renamed keys). Every pack falls back to the drawn one.
- NEW (to be tested): PAINTERLY style (user: Cape Mercy looked too realistic next to the game's hand-painted look; they
  sent game screenshots: flat colour patches, soft gradients, sharp simple edges, weak relief). IslandTerrain.Painterly()
  runs in LoadColor/LoadNormal: block average (soft), Kuwahara filter (paint radius; flat patches, edges kept, wraps for
  tiling), contrast towards the mean, saturation; normals averaged + flattened. building=true for TradeHouse.Pack and
  Lighthouse.StoneMaterial, else ground/ice/floes. [Style] Painterly, BuildingSoftness 4, BuildingPaint 2,
  BuildingContrast 0.7, BuildingSaturation 0.85, BuildingRelief 0.35, GroundSoftness 4, GroundPaint 2, GroundContrast 0.8,
  GroundRelief 0.5. Preview: CapeMercy\stilus_elonezet.png (scratchpad stylepreview2.ps1).
- NEW (to be tested): lighthouse round 6 (user: the stone was far too warm, a small gap, wants RED STRIPES - a white
  tower is lost in the snow): [Lighthouse] RedStripes 3 (shaft 1.1..14.55 m in 2n+1 equal bands, odd ones red = copy of
  the wall material with StripeColor 0.62/0.13/0.11), plinth profile now closes inwards onto the shaft (was an open
  ring 0.07 m wide). Building stone (lighthouse granite + TradeHouse StoneTexture) hue-shifted to cold grey-blue
  (IslandTerrain.StoneHue, [Style] StoneColdness 0.85, brightness 0.9). Plinth looked pixelated close up ->
  [Style] BuildingSoftness2 2, BuildingPaint2 3 (renamed keys; 512 px pictures).
- NEW (to be tested): timber from board STRIPS (user's idea, WoodSiding006 = 8 horizontal boards): [Textures] TimberTexture2
  WoodSiding006 + TimberBoards 8. TradeHouse.TimberStrips/Strip(): each board's clean middle half is stretched to the full
  board height (the dark mossy seams and rounded edges cut away), joins blended 5 px, then the building style. MB.Grain
  (only for _mTimber when strips are used): in Quad the uv is swapped so u (the grain) runs along the longer edge of every
  face (beams, posts, Pole/Cyl too). A pack without "siding" in its name is used as a plain picture.
- NEW (to be tested): PROP CATALOGUE + SHOWROOM (TradeHouse.Props.cs; user: collect the game's ready props for the fishing
  village). Offline name scan of the game's data files -> PROPS_catalogue.md (items + objects on other islands, M = Aestrin
  style preferred; the game has NO nets/buoys/traps/boats/harpoons/whale bones -> those stay code-built). In the game (built
  after the ICE + dock, it needs CapeMercyDock.IceEdgeZ): candidates = PrefabsDirectory items whose name starts with a word in PropItemWords + scene objects whose
  name (without " (n)") is in PropSceneNames; per name the first copyable one (static-batched = "Combined Mesh" cannot be
  copied). [Props] Catalogue -> BepInEx\CapeMercy_props.txt (number, source scene/item index, real size with the source's
  scale, tris, LOD, colliders, materials/shaders, particles/light/sound). [Props] Showroom: one copy of each (looks only, no
  colliders, max 14 x 16 x 14 m) in rows on the dock ice, running east from ShowroomX -150 (RowLength2 76 m); round 1 stood
  in open water (z 146 is past the ice edge), so now the LAST row stands just inside the ice edge (min IceEdgeZ over the rows' x
  range, ShowroomEdgeMargin 1.5 m) and the others go SOUTH of it with RowGap2 1.6 m free space (row depth = its deepest prop);
  the report gives the edge z and the rows' z. A dark plate under each and a TextMesh label "number name" (readable from the
  south). Both on by default for now; switch the showroom OFF once the user has chosen.
  Round 2 (game log: edge z 142.3, rows z 132.9..138.2 = on the ice; only "the ocean" scene's objects were found, the other
  islands' scenes are not loaded at build time). USER'S FIRST CHOICE (by showroom number 33, 32, 31, 30, 29, 26, 25, 24, 22,
  21, 47, 20, 16, 15, 11, 10, 5, 1, 51, 52, 34, 36) = [Props] Chosen, stored BY NAME (numbers can change): oakum, hammer, axe,
  pot big, pot, lantern M big, lantern oil bottle, lantern candle crate, basket A, crate of firewood, smoking rack M,
  stove_small_M, broom, chair M large 2, bucket, table M large, crate generic goods, barrel water, kettle M, salt barrel, oar,
  clock M. TradeHouse.ChosenProps (name -> source GameObject) is filled for placing them later; CHOSEN in the list file; the
  report says "chosen n/22" + NOT FOUND names. Round 3 (user: "the game has many more things, knives, bigger crates... I'd choose from those too"):
  PropItemWords widened (every crate/barrel/box, knives, tables, chairs, beds, stoves, lanterns, mugs, navigation tools, maps, paintings,
  pipes, tobacco...); [Props] ShowroomShows new (default) = every candidate NOT chosen yet, chosen = only the chosen, all (the old key
  ShowroomOnlyChosen is gone). The rows grow south from the ice edge (more rows now; the report gives their z).
  Round 4 (game: 186 in the showroom, 5 rows z 115.3..134.5, hidden by the houses; user: "put it round F9"): [Props] ShowroomCentre
  "-101.9,70.8" (the user's F9 behind the houses, island metres) = the block of rows centred there; empty = the old ice-edge layout.
  Rocks are built BEFORE the props, so PropsBlocks keeps a +-(RowLength/2+4) x +-18 m area round the centre free in advance.
  Round 5 (user: "take the showroom out"): [Props] Showroom2 = false (renamed key; the old Showroom=true in the cfg is ignored).
  The catalogue file is still written ([Props] Catalogue). Switch Showroom2 on to choose again.
- SHARED PROPS LIST (for every thread): PROPS_list.md = all 226 copyable game props by group (key for ItemKind, size, source,
  CHOSEN / USED where / not usable) + how to place them in code (ItemKind, PutItem, LayFlat, TableUpright). Refer to props by KEY,
  not by showroom number. Rebuild it from BepInEx\CapeMercy_props.txt when the catalogue changes. Backups: backup_2026-12-12_09_before_props,
  backup_2026-12-12_10_props_showroom, backup_2026-12-12_11_before_showroom_on_ice, backup_2026-12-12_12_showroom_on_ice.
- NEW (to be tested) CLIMATE AND SEASONS step 1, the season clock (CapeMercySeason.cs; no visible change yet): two seasons,
  the user's option "B" (long arctic winter). Calendar = SailwindClimate's (com.raddude.climate, MIT; NOT installed on the
  user's machine): dayOfYear = GameState.day % year; 92: Winter 0-22, Spring 23-45, Summer 46-68, Autumn 69-91; 365: Winter
  355-80, Spring 81-171, Summer 172-263, Autumn 264-354. With Climate installed its "Days In A Year" is read from its public
  BepInEx config (Chainloader, no reference), else [Season] DaysInYear 92. Snow 0..1: Winter + Spring 1st half = 1, thaw in
  Spring 2nd half, Summer 0, freeze-up in Autumn 1st half (smoothstep, time of day included). [Season] Enabled, ForceSnow -1,
  TestDayOffset 0, ReportKey None; a log line every new game day. Rules: never touch winds/fog/rain globally, never items
  820-825, save key "CapeMercy.Season" (reserved).
- WRITTEN, NOT SWITCHED ON (user: "write it, but do not swap it in yet; some snow must stay in summer; think where it stays"):
  Climate step 2, seasonal snow cover. SnowMap.cs (pure C#, also compiled by tools\SnowPreview) gives every land cell a
  persistence: height, north-facing side, hollows (drift), lee side of [Season] WindFromBearing 270, the map's old SNOW
  fields (+); steep slopes, the shore, ridges (-); a 30 m noise; smoothed 5 m (whole patches, no strips). Snowy share =
  SummerSnowShare 0.15 (user) .. WinterSnowShare 0.93 by CapeMercySeason.Snow; the rest = summer ground (old snow fields -> tundra);
  sea and frozen lakes unchanged. CapeMercySnow.cs: IslandTerrain.Build calls Attach (one line, keeps "soft" = today's look),
  recompute over frames when the snow changes > 0.01, one SetAlphamaps. [Season] SnowCover = false (default) = today's look
  (today's snow fields = 24.8% of the land). Offline: `dotnet run --project tools\SnowPreview` -> rajzok\ho_evszakok.png
  (today | summer | 1/3 | 2/3 | winter | persistence). Game test (user): the change works.
- NEW (to be tested) Climate step 3, 20 cm SNOW LAYER (user: "the shore can be snowy in winter; the snow must cover the pebbles
  and rocks"): SnowMap WinterShare 1.0 ([Season] WinterSnowShare2, renamed), shore penalty smaller. Never snowy (NaN = keeps its
  look): slopes > SteepNoSnow 0.8 (39 deg, cliffs) and a 2 m WaterlineM band only along the OPEN water of the bay (user: "only in
  the bay can the water wash the shore"; open water = IslandIce._bayOpen's 4 points + 30 m, copied into SnowSettings). Stones: RockSnowGeom.cs (pure C#, in tools\SnowPreview
  -> rajzok\ko_hosapka.png): Buried (sticks out < depth), Cap (up-facing faces, normal.y > 0.35, lifted straight up: thickest
  on flat faces, 2 cm at the cap's edge; max 35% of the stone's height), Skirt (14-segment ring: inner edge inside the stone at
  the depth, outer edge 3 cm under the ground). RockSnow.cs: IslandRocks calls Reset/Collect/ChunkMade/Finish (4 small hooks);
  when CapeMercySnow.Version changes (new cover written), stones under snow (CoverAt > 0.5) are re-sorted and the changed
  96 m chunks rebuilt one per frame: rock mesh without the buried stones, child "snow" mesh (terrain snow picture, Standard,
  no shadows, no collider) in the chunk's LODGroup; rock colliders untouched. [Season] RockSnow true, SnowDepthM 0.2,
  RockSnowRing true. Game test (user): the snow on the stones works.
- NEW (to be tested) Climate step 4, SNOW SURFACE you walk in (user: "the snow stayed a texture, I cannot walk into it"):
  SnowSurface.cs = a second Terrain (same heightmap resolution/size/position, snow layers 2 + 7 of the ground, the game's
  terrain material), NO collider, layer 0 (not 14: Crest depth capture, lighthouse ray), no shadows. Heights = the ground
  (read fresh each time: houses lower it) + SnowDepthM * cover - 0.25 * (1 - cover) (under the ground below ~45% cover: the
  edge thins out). Not over TradeHouse.BlocksAny / Lighthouse.Blocks (cleared yards; no snow through floors; mask cached once).
  Rebuilt (one SetHeights) when CapeMercySnow.Version changes; found lazily via Terrain.activeTerrains. [Season] SnowSurface true.
  Game test (user): works.
- NEW (to be tested) Climate step 5, TRODDEN PATHS (user: "a path to the tower"): TrailPaths.cs (pure C#, also in tools\SnowPreview
  -> rajzok\osveny_torony.png): waypoints in island metres, the route between two found by A* on the 2 m map grid (cost x (1 + 30
  slope^2), rock +2, yards (BlocksAny / Lighthouse.Blocks) +12, sea / lakes impassable), smoothed (Chaikin x3); Weight = 1 on
  WidthM, soft 0.8 m edge. [Paths] Enabled, Trails (default "-96,111; -164.2,-57.4" = the trading house's back yard -> the
  lighthouse door; 196 m, climbs 16 m; more paths with |), WidthM 1.4, PackedSnowM 0.04, TroddenSnowTexture Snow006. Computed in
  CapeMercySnow.Attach (IslandTerrain passes L_PATCH + dataDir). Summer: the main terrain gets the Patch layer (bare earth) on
  the path where there is no snow; winter: SnowSurface packs the snow to PackedSnowM and paints a 3rd layer (Snow006, 2 m tile)
  at 1024 alphamap; IslandRocks.Place skips 2.5 m round the paths.
- Map picture: scratchpad mapdraw helper (reflects on the mod's code) -> CapeMercy\cm_terkep*.png.

## Building rules and validator (2026-12-12; user: "first the structure must be right, then we build the rest")
- Versioning (from 2026-12-12): GIT. Git for Windows 2.56 installed (winget); repo in the project folder, branch main,
  first commit ca213fe "Starting point". If `git` is not found in a shell started before the install, reload PATH:
  $env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User').
  Rule: before changing anything check `git status` is clean (commit the last state if not); after a finished step commit with a
  short English message naming the thread (e.g. "Economy: ..."). Several threads (sessions) share this folder: commit ONLY your
  own files (`git add <files>`, never `git add -A` while another thread has uncommitted work). .gitignore: bin/, obj/, .vs/.
  The old robocopy backups (..\backup_*) stay; last one: backup_2026-12-12_14_before_git. Earlier rule (before git): a dated
  copy of the project (without bin/obj): ..\backup_YYYY-MM-DD_NN_<what> (robocopy, exit code 1 = OK). Done: backup_2026-12-12_01_before_validator (before),
  backup_2026-12-12_02_rule_based_inn (after), backup_2026-12-12_03_before_winding_fix, backup_2026-12-12_04_winding_fixed, backup_2026-12-12_05_before_fish_house,
  backup_2026-12-12_06_rule_based_fish_house, backup_2026-12-12_07_before_lit_windows, backup_2026-12-12_08_lit_windows, backup_2026-12-12_11_before_moss003,
  backup_2026-12-12_09_before_window_glow, backup_2026-12-12_10_window_glow_before_trade_house,
  backup_2026-12-12_11_trade_house_before_boathouse, backup_2026-12-12_12_all_four_rule_based.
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
  Rule: every NEW fault type gets a rule in BuildingRules.cs, a check
  in BuildingCheck.cs, a case in the self test, and a line here.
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
  at x 3 / 4.75 / -4.5, z -0.5; trusses every 2.25 m; site lowered to floor - 0.35 over house + porch + 0.5 m. Offline log:
  NO FAULTS (also with the lamps). APPROVED by the user in the game (after the MESH fix).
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
  plank top + lip on 3 sides, 6 legs, apron, stretchers, slatted shelf, colliders; centre house (-6, 0), along x; on it 6 fish +
  2 'slicing knife M', a bucket on the shelf ([FishHouse] BigTable). F9 now also prints island-local x / z (0.1 m).
  Round 3 (user's screenshot: the fish lay on the basket handles): basket fish now lie on the basket floor along its length,
  one each side of the middle ([FishHouse] BasketFloor 0.06 m over the bottom). The user approved the whaleboat ("jó lett").
  Round 4: BARREL PYRAMID at the user's F9 (island -119.7, 121.7) against the fish house's EAST wall: 'barrel water' items on
  their sides (axis along house x, just off the plinth), 4+3+2+1, each upper one in the groove (rise d*sin60), turned about its
  own axis for variety, colliders; level base on the highest ground of the bottom row. [FishHouse] BarrelPyramidRows 4 (0 = off),
  BarrelPyramidZ 0.7 (house z of the middle). The report's props line gives its height.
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
- Rule-based WHALE STATION (WhaleStationPlan.cs; TradeHouse.Harbour.BuildWhaleStation): house frame x = towards the water,
  yaw = SlipwayBearing - 90 (like the boathouse). Ground (map): falls ~0.1 m/m towards the water, shore at x ~9.5, sea floor
  -6 at the slipway's end. Deck 10 x 9 m (x -5..5), top at [WhaleStation] FloorHeight 2.5 (new key), site lowered to floor-0.35
  (else the deck sinks at the back or stands > 1.5 m at the front); 4 beams along x on 16 piles. Slipway 7 m wide, 13 deg from
  the deck edge x 5 to x 22.5 (end -1.54 m = in the sea), PartKind.Jetty on piles every 2.5 m (3 across), curbs both sides,
  18 cleats. Whale-jaw arch at x 4.5: two quarter-ellipse jaw bones (10 convex quads each, span 2.9, height 5.6, meeting at
  z 0), new material "bone". Back steps 3 m. BoathousePlan.Pile is now internal (shared). Offline `-- whale`
  (`-- probe whale` = ground) -> rajzok\balnaallomas_ellenorzes.png: NO FAULTS. Capstan, rope, spade rack, barrels, lamp
  post: later (furniture/lamps).
- DECK SEAMS (user, whale station in the game: the slipway planks did not look like planks, no lines between them):
  Planks023B has 12 evenly spaced boards per picture with very faint seams that the painterly style wipes out. TradeHouse.
  DeckSeams paints a dark seam between the rows after loading: [Textures] DeckBoards 12 (0 = off), DeckSeamWidth 4 (px of
  1024), DeckSeamDarkness 0.35; the deck picture now covers [Textures] DeckTileM 2 m (boards ~17 cm; was 1 m = 8 cm). Applies
  to every "deck" surface (porches, walkways, slipways, whale deck). On flat faces uv =
  (z, x), so the board rows run along house z (across the slipways, parallel to the cleats).
  User (game test): "the texture is good, use it for the other floors too": [Textures] FloorsLikeDeck true = the "floor"
  parts (indoor floors of the rule-based houses) use _mDeck and DeckTileM as well (FloorTexture only when false).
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
- TRADING ROOM FITTINGS (user: "take the ledger out, the Economy thread places it; a bigger table with room behind it for the
  NPC, and shop shelves"; TradeHouse.TradeProps.cs, called after BuildModel in TradeHouse.Build; [TradeHouse] Props true,
  independent of [Buildings] Furniture). House frame of TradeHousePlan: trading room x 1.6..8.8, z -4.3..4.3. Code-built shop
  counter x 2.0..7.6, z -1.2 (depth 0.65, top 1.0, panelled front to the customers, shelf on the trader's side, collider),
  its TOP KEPT FREE for the ledger; a 1.2 m passage at its east end; 2.3 m free floor behind it for the trader. For the
  Economy thread: TradeHouse.CounterTopLocal (middle of the counter top) and TraderLocal (where the NPC stands), house frame
  -> TradeHouse.ToIsland. Two tall shop shelves (2.32 m, 4 boards) on the back wall either side of its window (x 1.7..5.05,
  6.45..8.7), filled with game props (tobacco crates, coffee boxes, candle crates, lamp oil bottles, bottles; lanterns e, lantern m,
  candles); crate generic goods + coffee box + tobacco in the front corner by the partition. Kept free: front door's way in,
  partition door, the passage, the trader's floor, the stove's place (8.0, 1.5). CheckTradeFittings -> the report's trading
  house line "fittings check". Not seen in the game yet.
  Round 2 (user's screenshots: items reached into the shelves' dividers/boards; "a fireplace at F9 right of the door";
  "furnish the warehouse too"): shelves 0.5 m deep, FillRow fills BAY BY BAY (between the dividers, board top .. next board),
  spread evenly; CheckRoomFittings: every item "on shelf" must lie inside one bay (else "reaches out of its bay").
  FIREPLACE (TradeHousePlan, rule-based, validated: offline `-- trade` and `-- trade lamps` NO FAULTS): user's F9 = island
  (-96.7, 124.4) = house (2.3, 2.4) -> brick K.Fireplace (new BuildingKit module = a Stove-kind part) against the partition's
  east face x 1.6..2.2, z 1.75..3.25, h 1.2; glowing firebox ("dark" = lit-window material), mantel shelf, hearth stone,
  K.Chimney through the front roof slope + smoke. [TradeHouse] Fireplace true (independent of [Buildings] Chimneys). The
  corner crate moved to the front-EAST corner. WAREHOUSE FITTINGS (WarehouseFittings, same file; it is the port's warehouse
  area, so the middle x -7.3..0.1, z -2.4..2.4 stays FREE for bought goods): 3 barrel water on the west wall between its
  windows, crate salmon (e) / crate tea (good) in the west corners, barrel + crate grain + salt barrels on the back wall between
  its windows, 2 salt barrels stacked by the partition, salt barrels beside the barn door's open leaves (x -6.67..-5.5,
  -3..-1.83), crate generic goods + crate of firewood in the front-east corner, crate iron along the partition (z -2.85).
  Kept free: barn door way, back door + leaf (x -6.84..-6), partition door + leaf. Report: "warehouse fittings ... check".

## Effects thread (VFX + SFX; from 2026-12-12, user's decision)
- Every effect is handled by ONE separate thread (session) from now on: lights (lighthouse, lamps, lit windows, fire glow),
  smoke, particles, emissive/glow materials, sounds. Other threads only call the effect helpers (e.g. ChimneySmoke) and
  leave changing them to the Effects thread.
- Existing effects (2026-12-12): Lighthouse.cs (point light, beams, far glow/halo, lens); TradeHouse.Smoke.cs (ChimneySmoke +
  SmokeWind, used by BuildModel and the whale tryworks); TradeHouse.LitWindows.cs (emissive panes + glow quads);
  oil lamps (below); fireplace firebox = "dark" lit-window material. NO sound effects yet (no AudioSource anywhere in the mod).
- NEW (to be tested) OIL LAMPS (TradeHouse.Lamps.cs; user: model = the game's 'lantern M big', lit evening to morning, places:
  entrances outside + walkable rooms inside + harbour/paths). MakeLamp = static copy of the lantern's LOOKS + from the game's own
  ShipItemLight (private fields via AccessTools): its flame ParticleSystem (Instantiate of that child, everything but renderers/
  particles stripped), its lit "paper" material on the glass slot, a point Light with the game lantern's colour/intensity (the
  report line "lamps:" gives the values found); a camera-facing additive glow (Lighthouse.GlowTexture). TickLamps (Island.Tick):
  [Lamps] OnHour 18 / OffHour 6, FadeMinutes 20, AlwaysOn false (true for testing), Flicker 0.08, only the nearest MaxLights 8
  real lights within LightDistance 70 m (the rest: flame + glow), Brightness, RangeScale, Glow 0.5, GlowSize 1.1, Model.
  Validator side: BuildingKit.Lantern = one PartKind.Lamp box BuildingRules.LanternW/H/D (0.35 x 0.56 x 0.28), material
  "lantern" (not drawn: the game model goes there); LightSpec has Top/Side/Outdoor; LampDrop 0.16 (0.15 hit the GAP band
  under a bracket arm). All 4 houses `-- <house> lamps` NO FAULTS. Places: trading house 2 over the counter (truss 3.75/6.25,
  z -1.2), warehouse (-3.75, 0.5), wall lamps beside the front door (5.75) and the barn door (-2.5) at 2.75 under the porch;
  inn: hall trusses -2.25 / 2.25, entrance wall lamp in the porch right of the door (1.3, 2.5); the old back-door lamp gone;
  fish house: over the big table (-6, 0) + barn door wall lamp (2.4); boathouse: walkway + workshop (inside), side door wall
  lamp (-3.25) and gate lamp on the gate wall (z 2.85, 3.2 m). Lantern posts: the game's 'lantern post' + a lantern under the
  arm end (PostHook: found from the post's mesh, the report says where): the whale station's post (lit now) and [Lamps] Posts
  "-116.5,134,0; -84,134,0" on the dock (temporary, rocks skip 3 m). Game round 1 (user): dock posts turned 90 deg right ->
  [Lamps] Posts2 "-116.5,134,90; -84,134,90" (renamed key); lit windows were blinding white -> [Buildings] LitWindowsBrightness3
  0.35 (was 1), LitWindowsGlow2 0.35 (was 0.6), renamed keys. User: lamps lit one hour earlier -> [Lamps] OnHour2 17 (renamed key).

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
  [MarketHall] Enabled, X -80.5, Z 118.5, FrontBearing 15, FloorHeight 2.0, Stove true (independent of [Buildings] Chimneys);
  ground = max(terrain, ice 1.15), site lowered to floor - 0.35; rocks skip it (MarketBlocks in BlocksAny). Trading house
  moved: [TradeHouse] X2 -104 (renamed key; offline `-- trade` now at -104: NO FAULTS), woodshed [Village] Woodsheds4
  "-48.1,130.7,315; -97.5,114.4,0; -126.5,113.4,0". NEXT (after the user's game test): the stalls' fittings (counters with
  room for the NPC sellers, shelves/racks, goods; anchor points for the Economy thread like TradeHouse.CounterTopLocal),
  then the dwellings and the path.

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

## Game mechanics we learned
- Region (lights, fog, weather colours): RegionBlender, switches only when a Region trigger is crossed.
- Water: Crest; waves are damped in shallow water (AttenuationInShallows 0.95) by sea floor depth.
- Port.ports is originally Port[34] (Refs.portCount), every slot taken (8 = Tamarack). Slot 7
  "Test Port" is used by Terra Incognita too -> NOT usable. New port: a slot above 34 with the Custom
  Island API (avoid 67, another mod uses it).
- The goods array is 65 long; good index -> item index: i<=30 the same, otherwise +170.
- Price: IslandMarket.GetGoodPriceAtSupply from the base price and the stock; the display comes from PriceReports.
- GoPointerButton (clickable button): RequireComponent(Renderer) -> only on a visible model; on an empty
  object AddComponent returns null. (The Cape Mercy port was created at slot 34, the book on the crate.)
- ShipItem: spawn at the root (not under shiftingWorld), sold=true, then SaveablePrefab.RegisterToSave().
- Tamarack creates a port by adding Port, IslandEconomy, IslandMarket, IslandMarketWarehouseArea to an
  empty object in code (PortMake), with its own clickable trade office (EconomyUI is global).

## Next steps
(Done: ice sheet + channel, floe field, port and market, rocks, mooring posts.)
1. Textures of the dock (wood).
2. Village, lights (lighthouse and trading house built; their textures still to be chosen; keeper's house later).
   NOW: inn, fish house, trading house, boathouse approved in the game; whale station rule-based (offline NO FAULTS),
   waiting for the game test; then furniture / chimneys / lamps back, each validated.
3. Horror wreck.
4. Weather, own map.
5. Seasons (winter/summer) by the game's date: gradually changing snow cover + texture swap
   (details: CAPE_MERCY_design.md 11/b).
6. Refilling lanterns from the barrel (ShipItemLanternFuel).
