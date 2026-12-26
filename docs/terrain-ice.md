# Ground, ice, floes, region look, rocks, dock

- Island shape source: the user's height map (CapeMercy\forras_heightmap2.webp, rotated 90 degrees left): about 930 x 960 m,
  peak ~22 m, the bay faces north. The user wants gentle terrain (they rejected the first, too steep map).
- Ground textures: ambientCG (CC0), CapeMercy\textures. Tundra Ground036 (mixed at 2 sizes against repetition), rock Rock031,
  snow Snow010A, shore Gravel024, patches Ground110, rare moss Moss003 (was Snow015; Rock057 also extracted, unused).
  Moss keeps its own colour ([Textures] MossSaturation 0.85, no LandBrightness), patches ~[Textures] MossPatchSize 14 m,
  MossShare2 0.08 = real share (threshold measured on the tundra; the report gives the real %).
  The user dislikes a lot of moss and visible repetition. Land saturation 0.4, brightness 0.7.
- Cape Mercy ground with textures (Island.cs + IslandTerrain.cs). Land raised +1 m (Island.RaiseLand,
  [Island] LandRaiseM; 4 m was too much).
- Inner ice sheet (IslandIce.cs): a FLOATING mesh in 128 m chunks (top with the game's terrain shader +
  a 2 m blend map per chunk; PITFALL since the 2026-12-18 game update: the save unloads "unused" assets, and this terrain shader
  does not declare _Control/_Splat (GetTexture returns null, HasProperty only after a set), so the top's textures counted as
  unused -> black top after saving. Fix: IslandIce.Keep() pins every top texture/material (DontUnloadUnusedAsset + static list)), the edge cut smoothly with marching squares + a vertical wall down to the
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
- SEASONAL floe field (F11 rebuild with a new layout per step verified in game; the rest not yet): IceFloes "seasonal state". Save key GameState.modData
  "CapeMercy.Floes" = "1|seed|iceYear|step|steps|melting" = the BUILT state (written at every build and every 10 s). On load the saved
  state is rebuilt EXACTLY (user's decision); no key = new random seed + the date's state, boats (BoatRefs collider bounds +
  BoatClearance 15 m) and the player kept clear (FloeParams.Keep). Runtime: when the date asks for another step / ice year and
  player + camera are RebuildDistance 8 km+ away, Place + AddFloe run on a worker thread, ChunksPerFrame 2 chunks of Unity
  meshes per frame into an inactive "(building)" parent, then the old field and its meshes are destroyed (IceTide re-finds the
  new parent by name; it is born at IceTide.Offset). Steps (SeasonSteps 5) from CapeMercySeason.IceClock (game date + TestDayOffset
  + ForceSnow, NOT the F8 timelapse; hysteresis 0.6 step): radius SummerRadius 2700 .. FieldRadius 5000 via Extent, density
  x SummerDensity 0.5 .. x1. Ice year starts mid-summer. FloeLayout seed 0 = original layout (FixedSeed -1 = per save);
  the seed moves the noise fields (+-150 km offset) and the candidate hashes. The layout seed mixes save seed, ice year, melting half (after mid-winter; changes only with the step) AND
  step: every step has its own layout (user), autumn and spring differ. F11 (TestKey): winter -> summer steps, then by
  the date, rebuilt at once (the test step is written to the save too). Sounds / WaveCalm use IceFloes.CurrentReach.
  The depth capture (CapeMercyEnv) sees the floes (layer 14: shore foam round them), so every field swap renews it
  (RefreshWaveShelter destroys and rebuilds the cache object); not yet game-tested.
  Loading another save while the island stays: caught by the currentlyLoading edge / modData reference change.
  Preview: `dotnet run --project tools\FloePreview -- seed 12345 step 0` -> rajzok\jegtablak_seed12345_step0.png
  (seed 12345: winter 5733 floes 8.6 km2, summer 659 floes 1.4 km2).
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
- NEW (to be tested, 2026-12-13) floe BOTTOMS: broken/ridged plates (FloeLayout.Slab) had top + walls but no bottom (see-through from
  underwater; user screenshot). Slab now adds a down-facing render-only bottom. tools\FloePreview prints "bottom check ... OK" (every
  floe with geometry needs down-facing ice triangles); 18 tiny floes have no geometry at all (harmless).
- CapeMercyEnv.cs: wave damping with Crest.OceanDepthCache (reflection, layer 14, 3.2 km) and an own
  region (a copy of "Region Medi", Tamarack method, 8 km), because after a teleport the game keeps the
  old region's colours (e.g. Al'Ankh). The copy keeps the name "Region Medi" (Simple Tides and Tamarack
  look regions up by that name) and portRegion medi.
  Leaving: SwitchRegion alone is not enough (RegionBlender blends only within 45 km of the TARGET's centre), so
  OwnBlend (postfix of UpdateBlend) writes our look every frame inside the radius and fades to the nearest original
  region over 2 km beyond it. Needed also because BorderExpander (replaces UpdateBlend) writes nothing once a
  blend is complete (teleport to the middle of a region).
  Day hours: DayHoursPatch (Sun.Update) keeps the day palette from 8 h to 16 h around the island.
  PITFALL: VolufogSet day / dawn saturation must stay 1 (VolufogManager.SetSaturation keeps the strongest sun channel:
  below 1 the haze flips between cold and warm in one frame). No jump at dawn / dusk, the 8-16 h day and the day haze colour verified in game.
  Teleport away and back verified in game; the 8-10 km fade while sailing is not yet verified.
- Arctic region look (CapeMercyEnv.MakeArctic / Tinted; 2026-12-14, tested OK by the user). Our region has its OWN WeatherSet /
  VolufogSet copies and sky materials (Aestrin untouched). CONCEPT (user): steel-blue base, grey-white secondary, warm amber
  contrast (lamps), pale grey-blue sky, deep petrol-turquoise sea (#0F5E68, internal ArcticSeaSlate; the slate-blue #4A5E76 was tried first and was too grey-blue), cold slightly blue fog, warm
  low-intensity lights, melancholic; night dark but not black. Day: dawn = pale pink + blue, morning = cold diffused light,
  afternoon = stronger but low sun, dusk = deep blue + amber, night = dark blue (the game's global night palette).
  Implementation: the game has ONE dawn palette for sunrise AND sunset (Sun.GetDawnLerp, WeatherSet.GetPalette) and a global
  night palette blended on top (Weather.UpdateWeather). We keep a morning and an evening copy of each dawn palette and swap them
  at localTime 12 / 0 (UpdateDawnVariant, invisible: day / night fully rules there). Tones (DayTone / MorningTone / EveningTone)
  give only the HUE (Hue(): keeps the game's own brightness, so rain/storm stay darker). Not covered yet: summer-night twilight,
  the temperature (colour grading) values are first guesses. Internal (Dev.File): [Environment] ArcticDesaturation (colour strength),
  ArcticCoolness (grading shift), ArcticFogMultiplier, ArcticSunlight, ArcticWaterAmount. The log prints the sky shader used.
- NEW (to be tested): stronger wave damping (storm waves still flooded the bay): only during the Crest
  depth capture (PopulateCache is synchronous) a hidden "false sea floor" disc at -2 m inside the ice ring
  (+60 m, fading to -45 m over 450 m) is put on layer 14, then destroyed. [Environment] CalmInsideIce,
  CalmDepthM. Floes share IslandIce.WallMaterial / WallTile (same side colour as the ice sheet wall).
- Waves (state 2026-12-13): Crest never damps to zero (~15% of open-sea waves stay even over land), and the false
  sea floor is near its maximum. Tests showed: the bay (dock) still reaches 1-3 m crests, the ice sheet W side too.
  Plan left: 3 outer depth cache for the 5 km floe field (the 3.2 km cache misses it), 4 Crest clip surface under the ice.
- Perf meter (only with DevMode on; PerfMeter.cs, [Environment] PerfMeter, PerfMeterSeconds 10): measures only. Log line "perf: N fps (worst frame), mod X ms/frame [biggest parts], memory MB, gen0 collections, lights". If "mod" is small the fps drop is not ours. The old wave meter was removed.
- Ice tide (IceTide.cs, [Ice] FollowTide, TideStepM 0.03): only "Cape Mercy ice floes" follow Crest SeaLevel in steps. The
  inner sheet "Cape Mercy ice (uszo)", the wreck and the beacon towers stay (the sheet top is 1.0-1.2 m above the still sea,
  more than the +0.35 m high tide, so no lift is needed). Tested in game: OK (floes follow, inner sheet stays).
  PITFALL if nothing moves: the sea level stays +0.00 m (Simple Tides may not drive Crest SeaLevel).
- Dock strip shore-fast (IslandIce.cs): "Cape Mercy ice (shore-fast)", rectangle x -264..44, z 0..180 (4 m grid). Walls
  ("tidal cracks") on the edge where it meets the floating ice. E/W sides meant to be on land; not yet checked in game.
- Wave calm (WaveCalm.cs, [Environment] CalmWaves, CalmSwellMult 0.15, CalmWindWavesMult 0.4, full calm to the inner ice sheet edge
  (Ice Radius x 1.1), fading out to the floe field edge (IceFloes FieldRadius); CalmInnerM/CalmOuterM are only fallbacks): scales OceanUpdaterCrest windWaves and inertiaWaves _weight near the island. A Harmony prefix on
  OceanUpdaterCrest.Update restores the game's value, the postfix scales it, so nothing compounds (the game lerps the
  weights every frame). Tamarack also writes the swell weight; check the wave meter line after a test.
- IslandRocks.cs: about 2100 flat-sided stones/boulders built in code (fixed layout, the terrain's Rock031
  picture, triplanar projection), 96 m chunks, stones above 0.6 m collide, layer 14. Denser on rocky parts
  and the shore, rare groups on the tundra, none at the dock. [Rocks] Density, Size, TextureSize.
- CapeMercyDock.cs: the user wants NO deck/quay. Wooden posts (r 0.24 m, down to the bottom) on the
  northern edge of the ice strip (found with IslandIce.OpenAt), x -150..-74, every 12 m, tops at 2.1 m;
  on top a copy of the game's mooring bollard ([Dock] BollardTemplate, default "dock_mooring M"; the user
  wants the WOODEN cylindrical one, not the metal "back"; the log lists the kinds). Built AFTER the ice.
  Textures (wood) to be revisited later.
- Map picture: scratchpad mapdraw helper (reflects on the mod's code) -> CapeMercy\cm_terkep*.png.

## Distance streaming (IslandRange.cs, verified in game)
- Pitfall: the dock (posts + bollards) is built with the island, NOT with the late ice (IslandIce.Prepare gives it the ice edge). The game ties a saved boat to the bollards while loading; no bollard then = the ropes come off and the boat drifts into the ice.
- Pitfall: a saved rope stores only its bollard's index in Moorings.instance.moorings. A copied bollard keeps its original's index, so after a load the rope went to the far original (rope gone, boat pulled, no button). Our copies get mooringIndex 0: the game (seen after its update of 2026-12-23) ties index 0 to the nearest bollard of its own list, tens of km away (ForceMoorToClosest). MooringLoadPatch stops that for ropes saved within 100 m of our dock; TieSavedRopes ties them when the dock stands; Tamarack's shared dock hold keeps the boat still meanwhile. Ropes of older saves tied >100 m from their boat are let go when the dock is built (FreeFarRopes). Verified in game.
- Pitfall: FreeFarRopes looks only at boats within 200 m of our dock. Until 0.7.0 it checked every boat in the world and let go ropes in other ports (log: 12 and 20 ropes at a load). Fix verified in game: moored boats stay tied after a load.
- Late ice (Island.TickIce, verified in game): the ice, dock, floes and what stands on the ice are built only within 6 km, or at once if a bought boat/item is within 3 km (a new game far away starts without them). Built one step per frame (`QueueIce`, a 0.4 s pause after a step over 60 ms; the log names slow steps): the ice sheet in ~12 ms slices (`IslandIce.BuildSteps`, an iterator, no land lifting), the floe field computed on a worker thread and made a few chunks per frame (`IceFloes.BuildLate`/`Pump`), then dock, beacons, wreck, monolith, Thing, igloo, tree, skeleton, props, bone posts, wave shelter. Pitfall: whatever stands on the dock ice (tree and presents, skeleton, props, bone lamp posts) must be built AFTER the ice, or its ray finds the sea floor and it sinks. Only bare land things (houses, lighthouse, rocks, Point Randy) stay in the first build.
  Close or loaded in (camera within 2.5 km, or a save with the boat/items within 3 km): all of it is built at once (a freeze of some seconds) so nobody falls into the water or is hit by ice that appears later; only a far approach (6 km) spreads the steps over frames.
- Only renderers are switched (colliders, port, scripts stay). Past 1800 m: houses, rocks, props, lamps off; terrain and lighthouse stay. Past 10 km: nothing.
- Land sinks by the game's curvature (from 1800 m, full from 4000 m). Ice, dock, wreck, monolith, beacons do NOT move.
- New land objects must be built inside `IslandRange.Land(...)` in Island.Build, or they float when the island sinks (Point Randy was left out until after 0.7.1).
- Pitfall: nothing with loose physics may sink with the land. The curvature drop has no limit (60 km at 250 km) and buoyancy grows with depth cubed. The shops' unsold goods
  (chip log float) are removed past 1800 m by TradeHouse.ClearFarShops and come back within 500 m; FarShopSpawnPatch stops the spawn at game start from afar.
- Objects made LATER over a land piece (e.g. the snow surface) go through `IslandRange.Follow(t, like)`. Pitfall: a new save starts far away with the land sunk; the snow surface copied the sunk ground height and stayed underground when the land rose (load near the island was fine). `Terrain.SampleHeight` ignores the terrain's own y, so such an offset does not show in a height difference.
## Preparation in the main menu (Core/MenuPrep.cs, internal setting [Loading] PrepareInMenu)
- While the menu is up, background threads work out what does not depend on the save: heights and layer weights, snow cover sums and
  trodden paths, places and shapes of the stones, the snow surface's cleared cells, and all pictures (decoded on the main thread, one a frame).
- Nothing is put into the scene in the menu: `Island.Build` runs at the same time and in the same order as before (docking a saved boat
  depends on that). It takes the finished results; what is not ready is waited for or worked out on the spot by the same function.
- The steps run in order on one thread: snow cover (finds the paths) before the stones and the snow surface.
- A new picture (`LoadColor` / `LoadNormal` call): add the same arguments to the `Prepare` / `PreparePictures` beside it, else it is
  made at the start of the game; the log lists it ("N worked out now: ...").
- Log: "Menu preparation ready: ..." (how long it took) and "parts: ... ms" in the terrain, rocks and snow surface lines.
