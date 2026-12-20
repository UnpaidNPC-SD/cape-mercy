# Cape Mercy – an arctic island for Sailwind

Sail north until the sea turns white. **Cape Mercy** is a small, harsh island locked in sea ice, with a single
winding channel leading to a sheltered village, a working port and a trade of its own: **lamp oil**.

> Version 0.4.0, work in progress. Position: **51° N, 3° W**.

## Features

**The island and the ice**
- A hand-shaped rocky tundra island, about 930 × 960 m
- A solid inner ice sheet with pressure ridges and cracks; the only way in is a channel from the north
- An outer field of thousands of ice floes, up to 5 km out, with a new layout as the seasons pass
- Calmer water in the bay, a dock with mooring bollards and a lighthouse on the western heights

**The village**
- Trading house, fish house, market hall with sellers, whale station, boathouse and village houses
- An inn where you can buy at the bar and rest until morning
- Fish racks, net racks, woodsheds, crab pots, oil lamps, fireplaces, lit windows and chimney smoke

**Trade**
- A real port with its own market, trade ledger and missions
- New trade good: the **lamp oil barrel**
- Exports lamp oil, fish, water and rum; pays well for timber, iron, food, cloth, tools and medicine
- Other ports send missions to Cape Mercy

**Weather and atmosphere**
- Seasons: snow spreads in autumn and retreats in spring
- Snowfall, blizzards, sea fog and northern lights
- Ambient sound: wind, cracking and groaning ice, floes knocking together, whales under water

**Things to find**
- Collectable snow globes
- A few secrets out on the ice

<details>
<summary>Spoilers: the secrets</summary>

- A 19th-century brig frozen deep in the ice
- A black monolith
- Something with too many legs, cut out of a block of ice
- A familiar figure sitting in the snow
- A group of igloos

</details>

## Requirements

- Sailwind 1.0.2
- BepInEx 5
- [Custom Island API](https://thunderstore.io/c/sailwind/) (`com.winter.customislandapi` 1.1.0), needed for the port
- **Start a new save**

## Installation

1. Install BepInEx 5 and Custom Island API.
2. Copy the `LampOilIsland` folder (the DLL together with the `CapeMercy` folder) into `Sailwind\BepInEx\plugins\`.
3. Start a new game and set course for 51° N, 3° W.

Settings are in `BepInEx\config\hu.lampoilisland.hordo.cfg` (edit with the game closed).

## Reporting bugs

Open an issue and attach `BepInEx\LogOutput.log` and `BepInEx\LampOilIsland_report.txt`.
With **DevTools** turned on (`[Developer]` in the settings, F1 menu), **F9** prints your position on the island, which helps a lot.

## Building from source

Set `SailwindDir` in `LampOilIsland.csproj`, then run `dotnet build LampOilIsland.csproj`. The build copies the DLL
and the `CapeMercy` folder to `BepInEx\plugins\LampOilIsland`.

The island's map was made once with the separate generator in `tools\CapeMercyGen`:
`dotnet run --project tools\CapeMercyGen -- CapeMercy --heightmap CapeMercy\forras_heightmap2_forgatott.png --maxh 27 --blur 10`

Design notes: [CAPE_MERCY_design.md](CAPE_MERCY_design.md) and the `docs` folder.

## Credits

- Port, terrain and region methods follow the **Tamarack Island** mod (MIT licence)
- Textures: [ambientCG](https://ambientcg.com) (CC0)
- Custom Island API is used only as a dependency (no code copied)
- Sounds: see [CREDITS.md](CREDITS.md)
