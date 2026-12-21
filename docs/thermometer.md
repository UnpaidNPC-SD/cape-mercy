# Mercury thermometer (hangs on a lamp hook, sold in the market hall)

BUILT. Buying works in the game; hand and inventory position fixed 2026-12-22, to be checked.

## Item
- Two items: 438 "Thermometer (Celsius)", 439 "Thermometer (Fahrenheit)". FIXED slots (saves keep the index); a taken slot -> that
  kind is not made, log "thermometer ERROR". Mass 0.3, value 90 (compass M 120, lamp hanger 65).
- Model: Props/Models/ThermometerModel.cs (pure C#). Drawing: `build-check -CheckArgs thermometer` -> rajzok/homero_c.png, homero_f.png.
  Scale -40..+50 C / -40..+122 F: the same end points, one geometry. Mercury freezes at -38.8 C, the column stops there.
  Numbers are flat strokes, no texture. Unity is left-handed: the viewer of the front has +x on the left (see the file head).
- Game item: Props/Collectables/Thermometer.cs, a copy of 136 "wind chimes bamboo" (ShipItemHangable) without chimes and sounds.
  Mesh made by SnowGlobe.BuildMesh, turned half round: the player sees the -z side of an item in the hand.
- Hanging: the game's HangableItem puts the PIVOT (= the middle of the thing; our postfix then lowers it by LoopUp so the string's loop is there) at hook.position - 0.128 * hook.forward; X and Z locked to 0.
  ThermometerHangPatch turns the scale away from the wall (yaw of the hook).
- After a load the item hangs up again when its box touches the hook's trigger: the box must reach over the loop.
- ThermometerMercury: own mesh per item, the column's top corners move once a second, 40 s lag. No exact number in any text.

## Temperature (Environment/AirTemperature.cs, reading only, changes no weather)
- Region of Cape Mercy: CapeMercyWeather.TempC. Outside that region TempC is NOT valid (it falls back to the older seasonal model).
- Elsewhere: Climate mod if installed (Climate.API.WeatherService.GetTemperatureC(globe coords, hour, day), by reflection; untested, the mod
  is not installed), else simple values from latitude, season, hour, rain. Blend between 1 and 1.5 x the region radius.
- Not modelled: warmer indoors or by a stove.

## Shop
- Stall 2 (light & oil): one of each after the lamp hangers (CounterGoods in TradeHouse.MarketProps.cs, lying on its back by OnCounter).

## To test in the game
- Look on the counter and in the hand (front towards the player), buy both, inventory size, hang on land and on a boat, save + load,
  dropped on the ground (does it spin?), F6 scenes move the column, HooksHangMore mod, sail 12 km away.
