# Mercury thermometer (hangs on a lamp hook, sold in the market hall)

Step 1 (model + picture) is built, the rest is a PLAN. Facts marked (read) come from the decompiled game code; the rest is to be checked while building.

## Item
- Two items: "Thermometer (Celsius)" and "Thermometer (Fahrenheit)". Proposed fixed slots 438 / 439 (440-449 belong to the globes).
  A taken slot -> that kind is not made, log ERROR (like the globes).
- Looks: wooden back board about 8 x 24 x 1.2 cm, painted scale, glass tube with a bulb, a string from two holes to one loop.
- Scale -40..+50 C / -40..+122 F: the same two end points, so ONE geometry, only the painted numbers differ.
- Mercury freezes at -39 C: the column stops there.
- No exact number in the look-at text: it must be read off the scale.
- Mass 0.3, value 90 (compass M 120, lamp hanger 65). Tune later.

## Code
- Props/Models/ThermometerModel.cs: DONE. Pure C# model; `build-check -CheckArgs thermometer` -> rajzok/homero_c.png, homero_f.png.
  Numbers are flat strokes (no texture). Unity is left-handed: the viewer of the front has +x on the left (see the file head).
  The game moves only the "mercury" corners above ColumnFoot to ColumnTop(tempC).
- Props/Collectables/Thermometer.cs: Register (PrefabsDirectory.Start prefix, Core/Plugin.cs), materials, reading component.
- Template: item 136 "wind chimes bamboo" (ShipItemHangable, read in the shop survey). Remove Windchimes, its sounds and children.
  ShipItemHangable + HangableItem already do click on hook, take off, and hang again after a load (read).
- HangableItem puts the item's PIVOT at hook.position - 0.128 * hook.forward every LateUpdate (read) -> pivot = the string's loop.
  It can lock X and Z to rotX / rotZ (private fields): set them for our mesh so it stays upright.
- Mercury: each item gets its own mesh copy and moves the column's top vertices, once a second, eased (about 1 min).
  No child object, so inventory layers and LOD groups have nothing to miss.

## Temperature
- Within 8 km of Cape Mercy: CapeMercyWeather.TempC (already follows season, hour, fronts, F5 model, F6 scenes).
- Elsewhere: Climate mod if installed (Climate.API.WeatherService.GetTemperatureC(coords, time, day), by reflection, optional);
  otherwise a simple own value from latitude and hour. Blend from 8 to 12 km, so nothing jumps at the border.
  TempC itself is NOT valid outside: it goes on computing the island's own weather.
- Only a reading: changes no weather. Warmer indoors / by a stove: not in the first version.

## Shop
- Stall 2 (light & oil), one C and one F in a column right after the lamp hangers: CounterGoods in TradeHouse.MarketProps.cs,
  plus LayFlat in OnCounter. Buying, price and restock come from the existing SaleSlot code.
- If the counter gets too full, CounterGoods drops the LAST column (a candle crate): look for "no room on the counter" in the log.

## Risks to check
- Pivot at the loop, not in the middle: the globes spun when put down with an off-centre pivot. Compare the wind chimes' collider first.
- Yaw is not locked: the scale may turn away from the player. If so, turn it with the hook in our own component.
- HooksHangMore patches ShipItemLampHook.OnItemClick: test together.
- Items in the save need the mod (same as the globes).

## Steps
1. Model + picture (rajzok), user looks at it. 2. Item, hanging, test spawn key. 3. Reading + temperature. 4. Stall.
5. Game test: buy both, hang on land and on a boat, save + load, inventory, put on a table, F6 scenes move the column, sail past 12 km.
