# Mercury thermometer (hangs on a lamp hook, sold in the market hall)

BUILT. Confirmed in game: hand distance (0.55 m,
snow globes too), look on the counter, buying, inventory size, hanging on a hook (boat and wall), save + load while hanging, hanging it again after it was laid down. Laying it down (snow, table, deck) too.

## Item
- Two items: 438 "Thermometer (Celsius)", 439 "Thermometer (Fahrenheit)". FIXED slots (saves keep the index); a taken slot -> that
  kind is not made, log "thermometer ERROR". Mass 0.3, value 90 (compass M 120, lamp hanger 65).
- Model: Props/Models/ThermometerModel.cs (pure C#). Drawing: `build-check -CheckArgs thermometer` -> rajzok/homero_c.png, homero_f.png.
  Scale -40..+50 C / -40..+122 F: the same end points, one geometry. Mercury freezes at -38.8 C, the column stops there.
  Numbers are flat strokes, no texture. Unity is left-handed: the viewer of the front has +x on the left (see the file head).
- Game item: Props/Collectables/Thermometer.cs, a copy of 136 "wind chimes bamboo" (ShipItemHangable) without chimes and sounds.
  Mesh made by SnowGlobe.BuildMesh, turned half round: the player sees the -z side of an item in the hand.
- Hanging: the game's HangableItem puts the PIVOT (= the middle of the thing; our postfix then lowers it by LoopUp so the string's loop is there) at hook.position - 0.128 * hook.forward; X and Z locked to 0.
  ThermometerHangPatch then rests the string's arc on the hook's rod (HookSeat; the lamp hanger's mesh is NOT readable, so its fixed place is used; logged as
  "thermometer: hung on ...") and turns the board across the rod: wall hook = scale away from the wall, ceiling hook = the side it was hung.
  The rod is about 2 cm thick: a small loop went right through it, so the string is one wide arc (ThermometerModel.ArcR).
- Put down: ThermometerDropPatch lays it on its back. PITFALL (any flat item): the game gives every loose item a Crest SimpleFloatingObject,
  which turns the item's +y up below ~2 m above sea level, on land too; so its body has frozen rotation
  (ThermometerBodyPatch) and ThermometerLie turns it flat on the ground under it, scale up. Own torques were not enough (it lay on its side). On a boat the body lives in
  the walk collider copy (ForceRigidbodyToWalkCol).
- After a load the item hangs up again when its box touches the hook's trigger: the box must reach over the loop.
- ThermometerMercury: own mesh per item, the column's top corners move once a second, 40 s lag. No exact number in any text.

## Temperature (Environment/AirTemperature.cs, reading only, changes no weather)
- Region of Cape Mercy: CapeMercyWeather.TempC. Outside that region TempC is NOT valid (it falls back to the older seasonal model).
- Elsewhere: Climate mod if installed (Climate.API.WeatherService.GetTemperatureC(globe coords, hour, day), by reflection; untested, the mod
  is not installed), else simple values from latitude, season, hour, rain. Blend between 1 and 1.5 x the region radius.
- Rooms of our buildings (CapeMercyInteriors): AirTemperature.WithRooms. Heated: market hall 17-20 C; inn, trading room,
  dwellings 22-25 C. Unheated: fish house, boathouse, whale station and the trading house's warehouse, a little milder than outside. Rooms and these values confirmed in game. AirTemperature.At stays the OUTSIDE air. ColdBreath uses the same rooms (InRoom).
- Not modelled: a stove nearby, ship's cabins, buildings of other islands.

## Shop
- Stall 2 (light & oil): one of each after the lamp hangers (CounterGoods in TradeHouse.MarketProps.cs, lying on its back by OnCounter).

## Test state
All tests confirmed in game. Not tested: the Climate mod (not installed).
- Verified in game after the guarded patches: hang, take down and put down behave as before.
