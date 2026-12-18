# Cape Mercy (Lamp Oil Island) – a Sailwind mod

An arctic island with its own port and trade, at **51° N, 3° W** (previous location: 50.75° N, 3° E). The design is in
[CAPE_MERCY_design.md](CAPE_MERCY_design.md).

Requirements: Sailwind 1.0.2, BepInEx 5, and the **Custom Island API** (`com.winter.customislandapi`
1.1.0, for the port). Test with a **new save**.

## What is in it

- **Lamp oil barrel** (Plugin.cs): a new trade good (item slot 215, good slot 45, base price 12000,
  weight about 61). It is added to the trade list (a Harmony transpiler lifts the game's 63-entry cut-off).
  Old price reports are recomputed after loading. **F8** spawns a barrel in front of the player (test).
- **The island** (Island.cs, IslandTerrain.cs): built from the fixed map `CapeMercy\cm_ground.bin`
  as a Unity Terrain with ambientCG (CC0) textures from `CapeMercy\textures`. About 930 × 960 m,
  highest point about 22 m, the bay faces north. **F9** tells where the island is and logs your position.
- **Inner ice sheet** (IslandIce.cs): a floating ice mesh round the island with one winding channel in
  the north, pressure ridges, cracks and bluish bare ice.
- **Outer ice floe field** (IceFloes.cs): about 4100 static, floating floes out to 5 km.
- **Environment** (CapeMercyEnv.cs): wave damping round the island (Crest depth cache) and an own
  region (a copy of the Aestrin region).
- **Port and market** (CapeMercyPort.cs): Cape Mercy is a real port (first free slot above 34), produces
  lamp oil, has a warehouse area and a clickable trade ledger on a crate at the dock.
- **Rocks** (IslandRocks.cs): about 2100 stones and boulders built in code.
- **Dock** (CapeMercyDock.cs): wooden posts along the bay's ice edge with the game's mooring bollards on top.

## Building

`dotnet build LampOilIsland.csproj` – the build copies the DLL and the `CapeMercy` folder (map and
textures) to `<game>\BepInEx\plugins\LampOilIsland`. The game folder is set in `SailwindDir` in the csproj.

## The map generator

`tools\CapeMercyGen` is a separate .NET program (not part of the mod). It makes the fixed map once:

`dotnet run --project tools\CapeMercyGen -- CapeMercy --heightmap CapeMercy\forras_heightmap2_forgatott.png --maxh 27 --blur 10`

Switches: `--mpp` metres per pixel, `--maxh` highest point, `--blur` smoothing, `--sea` sea level
threshold, `--crop x,y` cut-out. Without `--heightmap` it builds the older hand-designed 3.6 km island.

## Settings

`<game>\BepInEx\config\hu.lampoilisland.hordo.cfg` (edit it only while the game is closed). Sections:
`[Barrel]`, `[Test]`, `[Island]`, `[Textures]`, `[Ice]`, `[IceFloes]`, `[Environment]`, `[Port]`,
`[Rocks]`, `[Dock]`.

## Logs

`BepInEx\LogOutput.log` and `BepInEx\LampOilIsland_report.txt`.

## Credits

The port, terrain and region methods follow the Tamarack Island mod (MIT licence). Textures: ambientCG (CC0).
The Custom Island API is used only as a dependency (it has no licence, so no code is copied from it).
