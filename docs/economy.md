# Port, economy, lamp oil barrel

- Lamp oil barrel (Plugin.cs): item slot directory[215], good slot 45, base price 12000, weight 61.
  In the trade list at slot 63; a Transpiler rewrites the 63 cut-off.
  Price reports (markets, player, trader boats) recomputed after loading.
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

## Lantern refill from the barrel (LanternRefill.cs) - built, NOT tested in the game
- Game facts (IL read 2026-12-14): oil bottle 132 = ShipItemLanternFuel (oilBottle true), oil in ShipItem.health, full = initialHealth.
  Holding a bottle and clicking a lantern -> ShipItemLight.LoadFuel -> bottle.RequestOil. Only oil bottles fit oil lanterns.
- Our barrel (215) is a plain ShipItem; its USED oil is a FRACTION in ShipItem.health (0 = full, the game resets health to 0 on new barrels).
- Harmony (PatchAll picks them up): ShipItem.OnItemClick prefix (barrel + held oil bottle -> move oil, pour sound),
  ShipItemLanternFuel.AllowOnItemClick postfix (bottle may click the barrel), ShipItem.UpdateLookText postfix ("NN % oil").
- BottlesPerBarrel = 40 is a guess: tune in the game. To check: does a half-empty barrel sell cheaper / weigh less (price, mass)?

## Why lamp oil vanished and the mission board was empty (IL read 2026-12-14, fixed, to be tested)
- IslandMissionOffice.MarketCycle BUYS goods from its market into goodsInWarehouse (slots below capacity/2, one unit each,
  needs HasGood = stock >= 1). Copied capacity 160 -> the office swallowed all lamp oil. Now [Port] MissionWarehouse = 12.
- GenerateMissions skips a destination unless market.knownPrices[dest.portIndex] is non-null AND approved. A new port knows
  none: CapeMercyPort.SeedReports feeds ReceivePriceReports from every Aestrin market (daily, first time at load).
- The day log line shows "destination price reports N/M" and the stock: N should be M, stock should grow.

## Island economy table (step 2, to be tuned after play)
`CapeMercyPort.Economy` holds the good NAME (resolved at runtime; see the "Economy good" log lines), per day (+made / -used) and new-game start stock. Export: lamp oil (slot 45, config), trout, north fish, salmon (+4/day, start 25; salmon added 2026-12-18). Import (negative, start -10..-20 = high price): lumber, logs, iron, fruit (dates, coconuts, bananas, oranges, apples), grain, rice, cheese, beer/wine/rum, tea/coffee, salt, leather, wool, tools, nails, medicine. Config `[Port] ExportMultiplier` / `ImportMultiplier` scale the rates. Saves restore the stored stock, so use a NEW save to see the start stock.
- Matching is by good name, never by a fixed number: the numbers differ from the trade book's list order (the old number table sold tea where trout was meant). `ResolveSlots` runs once; the log shows `Economy good 'x' -> good index N` per name, and `Economy ERROR` if a name is missing.
- Export floor: `ExportFloor` (2 units) in `KeepExportsStocked`, applied for lamp oil and every export (per day > 0). The game's production scales with stock, so an empty shelf barely restocks; without the floor exports can stop for good. Change the constant to tune.
- Pitfall: `docs/weather-plan.md` may show as uncommitted (another plan, not economy); the deploy then reports `-dirty`, which does not affect the economy build.
