# Port, economy, lamp oil barrel

- Lamp oil barrel (Plugin.cs): item slot directory[215], good slot 45, base price 12000, weight 61.
  In the trade list at slot 63; a Transpiler rewrites the 63 cut-off.
  Price reports (markets, player, trader boats) recomputed after loading.
- Investigated (2026-12-11): a full own ECONOMIC region (5th currency/reputation/ledger page) is not worth
  it: reputation, currency, rates, day logs are fixed [4] arrays saved in the save, and other mods
  assume 4. Done instead: SharedLedgerPage.cs, a shared 5th LEDGER page "Far Isles" for modded ports (clone of the
  last region tab, GameObject "SharedIslandsPage"; other mods join by that name, see the file header). The port stays
  Aestrin (crowns); the ledger opens on its page (OpenUI postfix). Fallback: Aestrin page. Verified in game (user). Tab
  position/label: log line "Far Isles ledger page made" lists the tab positions.
- CapeMercyPort.cs: port with the Tamarack method (MIT): Port/IslandEconomy/IslandMarket/WarehouseArea
  from code, FIXED slot 40 (`PortIndex`, announced on Discord; known others: Terra Incognita 7, Tamarack 8,
  unknown mod 67). Taken by another port -> not created, log says which. Old saves (slot 34) move to 40 in Restore. Aestrin region, lamp oil
  production 9.4 Legacy / 3 Vanilla (game unit), warehouse area 10x8 m at the dock (island-local -112, 128), crate +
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

## Missions TO Cape Mercy (CapeMercyRoutes.cs) - goods deliveries seen in other ports' lists (verified in game);
  loading a save while carrying one is not yet tested
- Every game port with a mission office (all regions) gets Cape Mercy added (port + mission office arrays) and our price report daily.
- Pitfall: LoadGame builds saved missions (and reads modData last) before our port exists. Stand-in ports go in at
  LoadNeeds (Priority.First: Postal Expansion drops missions with a missing port there) and out at MissionLog.LoadLog;
  Relink swaps in the real port. Keep them out of Port.ports otherwise. Without the mod such a save breaks (README warns).
  A stand-in for another mod's port is called "Unknown port" and goes when that port stands (RelinkOthers).
  Verified in game: a save with a Cape Mercy mission loads and keeps Cape Mercy as its destination.
- Pitfall: trader boats must never be saved with our port's number (LoadData throws without the mod, the whole load stops): TraderBoatPlaces.Repair,
  used on save (GetData) and on load.
- Reputation limits mission distance, so far ports show these only later.

## Why lamp oil vanished and the mission board was empty (IL read 2026-12-14, fixed, to be tested)
- Mission goods are handed in at the counter (2.2 m sphere) and in the whole warehouse room (box child of the port dude; not tested in game). Own goods are sold from the ledger while they lie in the warehouse room.
- IslandMissionOffice.MarketCycle BUYS goods from its market into goodsInWarehouse (all slots, one unit each,
  needs HasGood = stock >= 1). With the stock lost at every load, 160 slots swallowed all lamp oil;
  now the warehouse is saved, so it fills only once. Destinations beyond the top reputation limit (Chronos) are left out.
- GenerateMissions skips a destination unless market.knownPrices[dest.portIndex] is non-null AND approved. A new port knows
  none: CapeMercyPort.SeedReports feeds ReceivePriceReports from every Aestrin market (daily, first time at load).
- The day log line shows "destination price reports N/M" and the stock: N should be M, stock should grow.

## Two economy models (F1 menu, [Port] EconomyModel; to be tested in the game)
- Both (since 2026-12-23): `ApplyModel` fills market.production and the game's own EconCycle does the rest (random, slow, a surplus over the
  stop is never used up). Exports = our table; soft cap = the small Aestrin ports' (50, stock stops at 16.5); start stock = 250 cycles (`StartStock`).
- Legacy (default): uses the table's 22 goods, quickly (1.5 to 0.6 a day). Vanilla: uses the middle value of the small ports (47 goods, slowly).
- Switching is live and keeps the present stock; a stock beyond 16.5 only moves by trade.
- The older Legacy (own daily amounts `DailyFlow`, stop at 33, rum cap 12) is in git before this change (c253952).
- Pitfall: port slots 7 and 8 are not the game's (Terra Incognita, Tamarack); Tamarack counted as a small port brought the big
  soft cap 100 along (seen in game: "8 small Aestrin ports, 42 goods, stops at 33"). `GameSlot` leaves them out; right is 7 / 47 / 16.5.
- Legacy only: ports of every region offer goods missions to Cape Mercy whatever the reputation there (`FarDeliveryPatch`, a transpiler on
  GenerateMissions: only the goods distance check, not mail; a good's own rep level still counts). To be tested: log line "missions offered here by".
- Legacy only, the other way: Cape Mercy's office sends goods to every game port (`SyncDestinations`, all regions' price reports seeded), no
  distance limit. `ShareOut`: a quarter of each good (min 1) goes to the best mission of each far region first, else the near ports,
  better paid per km, take it all; `Resize` pays only for the goods left. To be tested: log "missions may go to 32 ports", "offers goods missions to".
- Same in both: prices, the other mission rules, trader boats.
- Read from the game's files (level24, 2026-12-23): 25 small ports: soft cap 50, purchase limit 1, no currency conversion;
  7 main ports (0, 6, 9, 12, 15, 20, 21): conversion, purchase limit -5..-15; 0, 9, 15 have soft cap 100. All: cycle 1, wealth 0.001.
  finalMarketSpeed 0.0003 = one cycle per ~33 game hours, so production 1 = ~0.15 a day at an empty shelf. The cycle timer is
  not saved: every load starts it again.

## Island economy table
`CapeMercyPort.Economy` holds the good NAME (resolved at runtime; see the "Economy good" log lines) and the amount in the game's own unit (1 = ~0.15 a day at an
empty shelf). Exports, both models: lamp oil (slot 45; Vanilla 3, Legacy 9.4 = ~1.5 a day by config; the game's 31 ports want ~2.4 a day together), trout, north fish, salmon, water 4, rum 2. Imports, Legacy only: lumber, logs -9.8, iron -6.5,
drinks -3.9, the rest -5.2. Config `[Port] ExportMultiplier` / `ImportMultiplier` scale them. Saves restore the stored stock: use a NEW save to see the start stock.
- Matching is by good name, never by a fixed number: the numbers differ from the trade book's list order. The log shows `Economy ERROR` if a name is missing.
- NO export floor (removed: refilled every frame it gave endless goods at a fixed price).
- Mission warehouse: the game saves it but loads it before our port exists, so our own save string holds it (5th field, `RestoreOffice`). The office fills ALL its slots from the stock (first half: only goods with rep level 0) and later swaps them. To be tested.
- Pitfall: `docs/weather-plan.md` may show as uncommitted (another plan, not economy); the deploy then reports `-dirty`, which does not affect the economy build.

## Trader boats (CapeMercyRoutes.LinkBoats) - to be tested in the game
- Every TraderBoat (invisible, timer-driven) whose route has one of Cape Mercy's destination ports gets Cape Mercy appended
  (carriedPriceReports lengthened to our slot; the game's FindNextDestination "hotfixes" the missing report). Log: "N trader boats now call here".
- Pitfall: a save may hold a boat at/heading to our slot before our port exists -> TraderBoatLoadPatch (ref struct) parks it at a port of its route.
- Stock save: written every 10 s AND in a prefix of SaveLoadManager.SaveModData (the game calls it right before copying GameState.modData), so a quick save after trading keeps the right stock (buy, save at once, load: verified in game).
- The daily "missions offered here" log runs one linked port per frame (StepMissionLog); a port error pauses the port for 60 s. The log line still appears with this (verified in game); no stutter at the day change (verified in game).
- Our price report goes to the linked ports only once (where none is known); later ones travel with the trader boats, so its age grows like other ports'.
- No missions to/from far ports is the game's rule: PlayerReputation.GetMaxDistance(origin region) by rep level 0..7 =
  96, 514, 964, 1286, 1447, 1768, 1929, 2250 (Mission.GetDistance = metres/100); farther destinations (also mail) are skipped.
- Daily log "Cape Mercy missions offered here by: port n (page p)": runs each linked office's GenerateMissions (local + world, 12 pages).
- Same line: "goods N"; with 0 goods missions it adds "fee F, best <good> G (report day D)": a goods mission needs G > F.
- The office gives its warehouse goods to missions by pay/km (PruneNoSupplyMissions), so far Cape Mercy got mail only. CapeMercyDelivery.cs gives the best Cape Mercy goods mission its goods first, in the Legacy model only (no switch of its own; Vanilla = the game's order). To be tested.
- Cape Mercy's own office follows the game's rules (Vanilla model; Legacy see above) (to be tested): sizes of a small game port (80 slots, 5 per mission, doubled on ocean trips; only Fort Aestrin, Gold Rock City and Dragon Cliffs have 160 / 6), best pay per km first, no region priority. The list of destinations is Fort Aestrin's. New slots start full (6th save field = known size). Log: "Cape Mercy mission warehouse" and "offers goods missions to" with count, good and pay.

## Recovery point (CapeMercyRecovery.cs) - verified in game: both ropes, boat left alone outside a recovery
- Passing out after a visit (within 1 km): the player wakes at x -105, z 136, facing 353, the boat's middle at x -104 (both the user's F9 marks), 3 m off the ice edge; tied by the GAME to
  the bollards next behind and ahead of it (CapeMercyDock.Bollards). Made with the port; log line "Cape Mercy recovery point: ...", with a WARNING if ice is at the boat's place.
- Pitfall: the game saves the last port's NUMBER; 40 would make the save unloadable without the mods. HoldForSave gives it "none", ours is modData "CapeMercy.LastPort".
- Late ice not built yet: Island.TickIce builds the rest at once while GameState.recovering.

- The game moves and ties the boat itself (Recovery.RecoverBoat). It silently skips a held bollard (seen: another boat's rope), so ChooseBollards() offers free ones when a recovery starts.
- Pitfall: never touch boats or ropes on GameState.recovering: other things (teleports) flip it too; the old TieBoat() retied the player's boat then. F9 = position line in LogOutput.log, works without DevTools.
- Pitfall: the game's tea and coffee boxes are tagged "Good" without a Good component, so PortDude.OnTriggerEnter threw on them. PortDudeTriggerPatch leaves them alone (verified in game, delivery still works).
