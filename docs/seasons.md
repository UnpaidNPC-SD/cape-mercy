# Climate, seasons, snow, paths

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
