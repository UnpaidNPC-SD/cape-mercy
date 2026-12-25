# Cape Mercy – an arctic island for Sailwind

Sail north until the sea turns white. **Cape Mercy** is a small, harsh island locked in sea ice, hiding a sheltered village, a working port and a trade of its own: **lamp oil**.

> Version 0.8.1, work in progress. Position: **51° N, 3° W**.

## Features

**The island and the ice**
- A hand-shaped rocky tundra island, about 930 × 960 m
- A solid inner ice sheet with pressure ridges and cracks; finding the way in is up to you
- An outer field of thousands of ice floes, up to 5 km out, with a new layout as the seasons pass
- Calmer water in the bay, a dock with mooring bollards and a lighthouse on the western heights

**The village**
- Trading house, fish house, market hall with sellers, whale station, boathouse and village houses
- An inn where you can buy at the bar and rest until morning
- Fish racks, net racks, woodsheds, crab pots, oil lamps, fireplaces, lit windows and chimney smoke
- A mercury thermometer (°C and °F) sold in the market hall; hang it on a lamp hook
- Islanders in their own looks and Inuit winter clothes; with the Player Model mod you can wear and colour them too

**Trade**
- A real port with its own market, trade ledger and missions
- Pass out after a visit and you wake on the dock ice, your boat moored beside you
- A "Far Isles" page in the trade ledger for modded ports
- New trade good: the **lamp oil barrel**
- Exports lamp oil, fish, water and rum; pays well for timber, iron, food, cloth, tools and medicine
- Other ports send missions to Cape Mercy

**Weather and atmosphere**
- Seasons: snow spreads in autumn and retreats in spring
- Snowfall, blizzards, sea fog, diamond dust and northern lights
- Ambient sound: wind, cracking and groaning ice, floes knocking together, whales under water
- Custom wind pattern: mostly from SW, W and NW, rarely from NE
- Its own weather in every save and year, with gusts and gradual wind turns
- Visible breath in cold air; heated and unheated buildings have their own temperature

**Things to find**
- Collectable snow globes (shake them with the right mouse button, lock them in place with the hammer)
- A snowman in the village, standing with the season's snow and melting in summer
- A few secrets out on the ice

<details>
<summary>Spoilers: the secrets</summary>

- A 19th-century brig frozen deep in the ice
- A black monolith (visiting it forces an aurora at night)
- Something with too many legs, cut out of a block of ice
- A familiar figure sitting in the snow
- A group of igloos

</details>

## How it works

### Seasons

Sailwind has no seasons of its own, so Cape Mercy keeps a season clock based on the game date. A year is **92 days**,
23 for each of winter, spring, summer and autumn. If you use the Climate mod, its year length is followed instead.

| | Summer | Winter |
|---|---|---|
| Snow-covered land | about 15% | everything except steep cliffs |
| Snow depth | about 20 cm | about 60 cm |
| Floe field | sparse | dense |
| Paths | bare earth | trodden snow |

Snow melts during the second half of spring and returns during the first half of autumn. It also settles on roofs
and rocks. The floe field grows and shrinks too (see *The ice*).

### Weather

The island has its own climate, modelled on **Gjoa Haven** in the Canadian Arctic. It only applies inside Cape
Mercy's area: the rest of the world keeps the game's weather, and it blends back as you sail away.

- **Temperature** follows the season and the time of day, and decides whether you get rain, sleet or snow
- **Wind** and **cloud cover** change from day to day; the village is sheltered, the open ice is not
- **Snow** is frequent in the cold months, up to whiteout, with drifting snow and storm wind you can hear
- **Storms**: when one of the game's wandering storms reaches the island, it turns into a blizzard
- **Sea smoke** can rise from open water on very cold, calm winter mornings (December to February, 04:00 to 10:00)
- **Fog**: thaw fog, freeze-up mist and summer sea fog
- **Diamond dust**: on very cold (about -18 °C or below), clear and calm mornings, from 04:00 to 11:00, tiny ice
  crystals drift down over the ice and land, glittering most when you look towards the sun
- **Shelter**: indoors, snow and wind noise fade away

Rain barrels and wetness work as in the base game. The climate model can be switched off (`[Weather] ClimateModel`).
It is the newest and least tested part of the mod, so feedback is especially welcome.

### Northern lights

On some nights, between about 21:00 and 05:00, the sky clears and an aurora appears, with a soft green glow on
the snow. They are most common in winter (roughly a 30% chance per night) and rare in summer. Colours and glow
can be adjusted in the settings.

### The ice

There are two very different kinds of ice around Cape Mercy.

**The inner ice sheet** is a continuous, floating field about 2.5 km across, with the island in the middle. Its top
stands about 1 m above the water and its edge is a solid wall: you cannot sail through it. The surface has wind-blown
snow, patches of bare bluish ice, cracks and pressure ridges up to about 4.5 m, highest on the west and north-west
side. You can walk on it. Its shape is always the same.

<details>
<summary>Spoiler: the way into the harbour</summary>

The only way in is a **channel on the north side**, about 25 m wide, winding gently from the outer edge to the
harbour, with piled-up ice on both sides.

</details>

**The outer floe field** is the pack ice you sail through, reaching about 5 km from the island in winter. It is
made of thousands of floes standing about half a metre above the water:

| Kind | Share of the ice | What it looks like |
|---|---|---|
| Large floes | about 40% | smooth, rounded, gently wavy |
| Broken floes | about 35% | plates split by narrow cracks, some tilted |
| Ridged floes | about 25% | plates pushed over each other, with a ridge of rubble |

- Packed areas, loose ice and long open **leads** alternate, so there is usually a way through if you look for it.
  Lanes between floes range from 2.5 m to 30 m.
- The ice is more ridged towards the west-north-west; the south has large, calm floes.
- The floes are **solid and do not drift**. Your boat will hit them.
- They rise and fall with the sea level, so they follow the tide if you use a tide mod. The inner sheet stays put.

**The floe field changes with the seasons.** In winter it reaches its full size; in summer it shrinks to about
2.7 km and holds about half as much ice, going through five steps in between. Each step has its own layout, as if
the ice had drifted, and every save gets its own. The change only happens while you are at least 8 km away, so
the ice never shifts around you. Loading a save brings back exactly the field you left, and a newly built field
leaves clear water around boats.

Waves are calmer close to the island.

### Sound

The soundscape depends on where you are: wind and distant cracks on the ice sheet, splashing water at its edge,
knocking and breaking floes out at sea, and storm wind in a whiteout. Dive under the surface for bubbles and
**whale song**.

### Trade

- Cape Mercy **produces** lamp oil, trout, north fish, salmon, water and rum for the long journeys.
- It **pays well** for timber, iron, fruit, grain, rice, cheese, beer, wine, tea, coffee, salt, leather, wool,
  tools, nails, medicine and general goods.
- The lamp oil barrel is a heavy, valuable cargo (base price 12,000) to sell elsewhere.
- The trade ledger has its own "Far Isles" page, shared with other modded ports that use it.
- Passing out after a visit brings you and your boat back to the dock at Cape Mercy.
- Other ports offer missions to Cape Mercy. How far away depends on the economy model (see below).

#### Two economy models

Choose one in the F1 menu: **Port → EconomyModel**. You can switch at any time; the current stock is kept.

- **Legacy** (default): Cape Mercy is a busy trading stop. It makes the same goods as in Vanilla, with three times the lamp oil, uses up 22 kinds of imports quickly, so their prices recover fast, and it trades by mission with every region.
- **Vanilla**: Cape Mercy behaves like one of the game's own small ports. It wants almost everything, but only a little of each, and missions are limited by your reputation.

**Market**

| | Small port in the base game | Cape Mercy: Vanilla | Cape Mercy: Legacy |
|---|---|---|---|
| How stock changes | the game's market cycle, about every 33 game hours, partly random | the same | the same |
| Stock limit (surplus / shortage) | ±16.5 | ±16.5 | the same |
| Import price at full shortage | about 1.6 × base price | about 1.6 × | about 1.6 × |
| Import price in a new game | varies | about 1.3 to 1.6 × | about 1.6 × |
| Goods it uses | about 41 to 56 kinds | 47 kinds | 22 kinds |
| Total use | about 5 to 10 units a day | about 6 a day | about 18 a day |
| Lamp oil made | none | about 0.5 barrels a day | about 1.5 barrels a day |
| Fish made (each kind) | about 0.2 to 1 a day in fishing ports | about 0.6 a day | the same |
| Water / rum made | varies | about 0.6 / 0.3 a day | the same |
| Surplus of imported goods | used up slowly or not at all | the same | the same |

Daily amounts are averages near an empty shelf; they slow down as the stock approaches its limit. The starting stock
of the chosen model only applies to a new game.

**Missions to Cape Mercy**

| | Vanilla | Legacy |
|---|---|---|
| Goods can come from | ports your reputation allows, as in the base game | all 32 ports of the game, whatever your reputation, if there is a profit |
| Goods worth sending | many kinds, as the island lacks almost everything | mainly the 22 kinds it uses |
| Pay | lower; stays low for a while once you have stocked the island | recovers faster, as the island uses its 22 goods quickly |
| Who gets the goods there | the best pay per distance first, as in the base game | every port keeps goods back for its best mission to Cape Mercy |
| Mail | limited by reputation | the same |

**Missions from Cape Mercy**

| | Vanilla | Legacy |
|---|---|---|
| Destinations | up to 14 ports, limited by your reputation | all 32 ports of the game, whatever your reputation, if there is a profit |
| Who gets the goods | the best pay per distance first, so mostly near ports | a quarter of each good is kept for each far region, the rest as in Vanilla |
| Goods per mission | up to 5, or 10 on ocean trips; only 3 without reputation | the same |
| Mission warehouse | 80 places | the same |
| Restocking | slow | the same, but lamp oil is faster |

In both models some goods still need reputation before a port offers them.

### Settings and test keys

Player settings (economy model, sound volumes, seasons, weather, aurora, breath) are in the
F1 configuration menu (click a **[+]** row to open it) or in the config file.

**F9** shows your position on the island.

The other hotkeys are testing tools, **off by default**. Turn them on in the F1 menu: open the **Developer tools** foldout
and tick **DevMode**:

| Key | What it does |
|---|---|
| F6 | Step through weather scenes (Shift+F6: aurora) |
| F7 | Write a season and weather report to the log |
| F8 | Time lapse through a whole year |
| F11 | Step the floe field through the seasons |

## Requirements

- Border Expander
- BepInEx 5
- [Custom Island API](https://thunderstore.io/c/sailwind/) (`com.winter.customislandapi` 1.1.0), needed for the port
- **A new save is recommended.** It might work with old saves, but I can't confirm it yet.
- **Do not remove the mod from a running save.** Make a copy of the save first. A save that still holds a mission to or from Cape Mercy,
  or any item of the mod (lamp oil barrel, snow globe, thermometer, chart), will not load without it. Keep Custom Island API installed too.

## Installation

1. Install BepInEx 5 and Custom Island API.
2. Download `CapeMercy-0.8.1.zip` and extract it into `Sailwind\BepInEx\plugins\`, so that you get
   `plugins\LampOilIsland\LampOilIsland.dll`.
3. Start a new game and set course for 51° N, 3° W.

Settings are in `BepInEx\config\hu.lampoilisland.hordo.cfg` (edit with the game closed).

## Reporting bugs

Open an issue and attach `BepInEx\LogOutput.log` and `BepInEx\LampOilIsland_report.txt`.
**F9** prints your position on the island, which helps a lot.

## Building from source

Set `SailwindDir` in `LampOilIsland.csproj`, then run `dotnet build LampOilIsland.csproj`. The build copies the DLL
and the `CapeMercy` folder to `BepInEx\plugins\LampOilIsland`.

The island's map was made once with the separate generator in `tools\CapeMercyGen`:
`dotnet run --project tools\CapeMercyGen -- CapeMercy --heightmap CapeMercy\forras_heightmap2_forgatott.png --maxh 27 --blur 10`

Design notes (spoilers): [CAPE_MERCY_design.md](CAPE_MERCY_design.md) and the `docs` folder.

## Credits

- Port, terrain and region methods follow the **Tamarack Island** mod (MIT licence)
- Textures: [ambientCG](https://ambientcg.com) (CC0)
- Custom Island API is used only as a dependency (no code copied)
- Sounds: see [CREDITS.md](CREDITS.md)

## Licence

The mod is released under the [MIT licence](LICENSE): you may use, change and share it, keeping the copyright notice.
Textures are CC0. Data taken from the game (`CapeMercy/wreck/model.bin`) belongs to the Sailwind developer and is not
covered by this licence.
