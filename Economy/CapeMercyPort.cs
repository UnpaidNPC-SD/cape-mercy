using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Cape Mercy's port and market.
    //
    // The method comes from the Tamarack Island mod (MIT): on an empty object we add, in code, the game's
    // Port, IslandEconomy, IslandMarket and IslandMarketWarehouseArea components. The game originally
    // knows 34 port slots; the Custom Island API stretches these lists to 100. Cape Mercy always uses the FIXED
    // slot 40 (PortIndex), so other island mods can avoid it (known: Terra Incognita 7, Tamarack 8, another mod 67).
    // A save that knew the port under another number (older versions took the first free slot, usually 34) is
    // moved to 40 by Restore (old price report dropped, missions relinked via CapeMercyRoutes stand-ins).
    //
    //  - The market produces lamp oil (and uses the Aestrin region's money, the crown).
    //  - Warehouse area at the dock (the bay's ice strip): bought goods appear here, goods are sold from here.
    //  - On the dock a crate with the trade ledger: clicking it opens the game's trade window.
    //  - The stock is written into the save's own notes (GameState.modData, "CapeMercy.Port").
    internal static class CapeMercyPort
    {
        private const string SaveKey = "CapeMercy.Port";
        // the dock's place relative to the island's centre (the bay's southern ice strip)
        private static readonly Vector3 DockLocal = new Vector3(-112f, 0f, 128f);

        // Legacy: the mod's own daily amounts (DailyFlow). Vanilla: the game's own market cycle (IslandMarket.EconCycle).
        internal enum EconomyModel { Legacy, Vanilla }

        internal static ConfigEntry<EconomyModel> CfgModel;
        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgOilMade, CfgOilStart, CfgDockY, CfgLedgerTurn, CfgLedgerSpread, CfgMadeMult, CfgUsedMult;
        internal static ConfigEntry<bool> CfgGameLedger, CfgMissions, CfgReserveDelivery;

        private static GameObject _holder, _go, _ledger;
        private static Port _port;
        private static IslandEconomy _eco;
        internal static IslandEconomy EconomyOrNull { get { return _eco != null ? _eco : null; } }
        private static IslandMarket _market;
        private static PortDude _dude;
        private static int _idx = -1, _madeFrame, _addedTab = -1, _day;
        private static bool _started, _restored, _noIndexSaid;
        private static float _retryAt, _writeAt, _errorUntil;
        private static float[] _supplyRef;
        private static int _diagDay = -1;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Port", "Enabled", true, "Cape Mercy's port and market (needs the Custom Island API).");
            CfgOilMade = cfg.Bind("Port", "LampOilProduction", 1.5f, "Legacy model: how many lamp oil barrels the island makes per day (at an empty shelf; slower as the stock grows, none at 33).");
            CfgMadeMult = cfg.Bind("Port", "ExportMultiplier", 1f, new ConfigDescription("Multiplier on what the island makes per day (fish, water, rum).", new AcceptableValueRange<float>(0f, 5f)));
            CfgUsedMult = cfg.Bind("Port", "ImportMultiplier", 1f, new ConfigDescription("Multiplier on what the island uses per day (logs, lumber, iron, fruit, ...).", new AcceptableValueRange<float>(0f, 5f)));
            CfgOilStart = cfg.Bind("Port", "LampOilStartingStock", 15f, "Legacy model: number of barrels in stock in a new game.");
            CfgDockY = cfg.Bind("Port", "DockHeight", 1.15f, "Height of the warehouse area's floor above the water (the top of the ice strip).");
            CfgGameLedger = cfg.Bind("Port", "GameLedger", true,
                "On the trading house counter: copies of the game's own trade ledger book and missions scrolls (as in the other ports). "
                + "false = a plain book that opens the trade ledger.");
            CfgMissions = cfg.Bind("Port", "Missions", true,
                "Cape Mercy gives missions (a mission office copied from an Aestrin port, with the same destinations).");
            CfgModel = SettingsMenu.Bind("Port", "EconomyModel", EconomyModel.Legacy,
                "Legacy: Cape Mercy makes and uses a fixed amount of goods every day, and goods missions run to and from far ports too. Vanilla: its market works like the game's own small ports "
                + "(much slower, with some chance). Can be changed at any time; the present stock stays.");
            CfgReserveDelivery = SettingsMenu.Bind("Port", "ReserveDelivery", true,
                "Every port keeps goods back for one delivery mission to Cape Mercy (if profitable); else the far port gets only mail.");
            CfgLedgerSpread = cfg.Bind("Port", "LedgerSpread", 2.2f,
                "How far apart the book and the scrolls lie along the counter (1 = as in the game's own port, about 0.8 m; 2.2 = about 1.7 m).");
            CfgLedgerTurn = cfg.Bind("Port", "LedgerTurn", 0f,
                "Extra turn of the book + scrolls on the counter (degrees), if they face the wrong way.");
        }

        internal static string Status()
        {
            return _port == null ? "no port" : ("port " + _idx + " '" + _port.GetPortName() + "'");
        }

        // ------------------------------------------------------------ every frame

        internal static void Tick(Transform root)
        {
            if (CfgOn == null || !CfgOn.Value || root == null) return;
            if (GameState.currentlyLoading) return;
            try
            {
                if (_go == null)
                {
                    if ((object)_port != null) Forget();
                    if (Port.ports == null || Refs.shiftingWorld == null || FloatingOriginManager.instance == null
                        || PrefabsDirectory.instance == null || Time.unscaledTime < _retryAt) return;
                    Make(root);
                    return;
                }
                if (!_started)
                {
                    if (Time.frameCount < _madeFrame + 4) return;
                    _started = true;
                    _go.transform.SetParent(Refs.shiftingWorld, true);
                    if (_holder != null) UnityEngine.Object.Destroy(_holder);
                    _holder = null;
                }
                Port[] ports = Port.ports;
                if (ports == null || _idx >= ports.Length) { TakeDown("the game's port list disappeared"); return; }
                if ((object)ports[_idx] != _port)
                {
                    if (ports[_idx] != null) { TakeDown("slot " + _idx + " was taken by another: " + ports[_idx].GetPortName()); _retryAt = Time.unscaledTime + 5f; return; }
                    ports[_idx] = _port;
                }
                if (!GameState.playing || Time.unscaledTime < _errorUntil) return;
                if (!_restored) { Restore(); return; }
                DailyFlow();
                SyncDestinations();
                CapeMercyRecovery.Tick(root, _port);
                DiagDay();
                CapeMercyRoutes.StepMissionLog();
                ListSync();
                LedgerRetry();
                if (Time.unscaledTime >= _writeAt) { _writeAt = Time.unscaledTime + 10f; Write(); CapeMercyRoutes.RelinkOthers(_port); }
            }
            catch (Exception e)
            {
                // pause the port's work for a minute: an error that comes back every frame must not flood the log
                Plugin.Note("ERROR in the port (paused for 60 s): " + e.GetType().Name + ": " + e.Message);
                _retryAt = Time.unscaledTime + 60f;
                _errorUntil = Time.unscaledTime + 60f;
            }
        }

        // Missions need our market's approved price reports of the destination ports (IslandMissionOffice.GenerateMissions
        // skips a destination without one). A new port knows none, so we take the other Aestrin markets' reports (the
        // game's own ReceivePriceReports keeps the newest). Returns how many destinations have an approved report.
        private static int SeedReports(out int total)
        {
            total = 0;
            if (_market == null || _market.knownPrices == null || _port == null) return 0;
            foreach (Port p in Port.ports)
            {
                IslandMarket m = p != null && (object)p != _port && (_farDest || p.region == PortRegion.medi) ? p.GetComponent<IslandMarket>() : null;
                if (m == null || m.knownPrices == null) continue;
                try { _market.ReceivePriceReports(m.knownPrices); } catch (Exception) { }
            }
            int ok = 0;
            Port[] dest = _port.GetDestinationPorts();
            if (dest != null)
                foreach (Port d in dest)
                {
                    if (d == null) continue;
                    total++;
                    PriceReport r = d.portIndex >= 0 && d.portIndex < _market.knownPrices.Length ? _market.knownPrices[d.portIndex] : null;
                    if (r != null && r.approved) ok++;
                }
            return ok;
        }

        // once per game day: seed the price reports, log the lamp oil stock and the mission office's lists
        private static void DiagDay()
        {
            if (GameState.day == _diagDay || _market == null || _go == null) return;
            _diagDay = GameState.day;
            try
            {
                int destTotal;
                int destOk = SeedReports(out destTotal);
                CapeMercyRoutes.LogMissionsHere(_port);
                float[] s = _market.currentSupply;
                float oil = s != null && s.Length > Plugin.BarrelGoodIndex ? s[Plugin.BarrelGoodIndex] : float.NaN;
                var sb = new StringBuilder();
                var office = _go.GetComponent<IslandMissionOffice>();
                if (office == null) sb.Append(" mission office MISSING");
                else
                    foreach (FieldInfo f in office.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (f.Name.IndexOf("mission", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        object v = f.GetValue(office);
                        var coll = v as System.Collections.ICollection;
                        sb.Append(" ").Append(f.Name).Append("=").Append(coll != null ? coll.Count.ToString(CultureInfo.InvariantCulture) : (v == null ? "null" : "set"));
                    }
                Array produced = GetField(_port, "producedGoodPrefabs") as Array;
                Plugin.Note("Cape Mercy day " + GameState.day + ": economy " + CfgModel.Value + ", lamp oil stock " + oil.ToString("F2", CultureInfo.InvariantCulture)
                            + ", production " + OilMade.ToString("0.##", CultureInfo.InvariantCulture) + " per day"
                            + ", produced goods " + (produced != null ? produced.Length.ToString(CultureInfo.InvariantCulture) : "?")
                            + ", destination price reports " + destOk + "/" + destTotal
                            + "," + (sb.Length > 0 ? sb.ToString() : " mission office: no list fields"));
                if (s != null)
                {
                    var st = new StringBuilder("Cape Mercy stocks:");
                    foreach (EconEntry e in Economy)
                        if (e.Slot >= 0 && e.Slot < s.Length) st.Append(' ').Append(e.Name).Append(' ').Append(s[e.Slot].ToString("F1", CultureInfo.InvariantCulture)).Append(',');
                    Plugin.Note(st.ToString().TrimEnd(','));
                }
                if (office != null && office.GetData() != null)
                {
                    var count = new SortedDictionary<int, int>();
                    foreach (int g in office.GetData()) { int c; count.TryGetValue(g, out c); count[g] = c + 1; }
                    var wh = new StringBuilder("Cape Mercy mission warehouse:");
                    foreach (var kv in count)
                    {
                        ShipItem it = kv.Key > 0 ? PrefabsDirectory.instance.GetGood(kv.Key) : null;
                        wh.Append(' ').Append(kv.Key == 0 ? "empty" : it != null ? it.name : "good " + kv.Key).Append(' ').Append(kv.Value).Append(',');
                    }
                    Plugin.Note(wh.ToString().TrimEnd(','));
                }
            }
            catch (Exception e) { Plugin.Note("ERROR in the day report: " + e.Message); }
        }

        // ------------------------------------------------------------ creation

        private static bool HaveCiapi()
        {
            try { return Chainloader.PluginInfos.ContainsKey("com.winter.customislandapi"); }
            catch (Exception) { return false; }
        }

        // Cape Mercy's fixed slot in the game's port list (announced to other island mods: do not change)
        internal const int PortIndex = 40;

        private static int PickIndex(out string why)
        {
            why = null;
            Port[] ports = Port.ports;
            if (ports.Length <= PortIndex || !HaveCiapi())
            {
                why = "the game's port list is " + ports.Length + " long (the Custom Island API is needed)";
                return -1;
            }
            Port other = ports[PortIndex];
            if (other != null && (object)other != _port)
            {
                why = "its fixed slot " + PortIndex + " is taken by another mod's port '" + other.GetPortName() + "'";
                return -1;
            }
            why = "fixed slot";
            return PortIndex;
        }

        private static void Make(Transform root)
        {
            string why;
            int idx = PickIndex(out why);
            if (idx < 0)
            {
                if (!_noIndexSaid) { _noIndexSaid = true; Plugin.Note("Cape Mercy port was NOT created: " + why + "."); }
                _retryAt = Time.unscaledTime + 30f;
                return;
            }
            _noIndexSaid = false;
            try
            {
                // with the trading house: the warehouse area is its warehouse room, the ledger lies on its counter
                bool house = TradeHouse.Active;
                Vector3 areaLocal = house ? TradeHouse.ToIsland(TradeHouse.WarehouseLocal) : DockLocal;
                Vector3 pos = root.TransformPoint(new Vector3(areaLocal.x, 0f, areaLocal.z));
                pos.y = root.position.y;

                // IslandEconomy looks for an IslandHorizon on its parent at start: a temporary holder
                _holder = new GameObject("Cape Mercy port holder");
                _holder.SetActive(false);
                _holder.transform.SetParent(Refs.shiftingWorld, true);
                _holder.transform.position = pos;
                var hz = _holder.AddComponent<IslandHorizon>();
                hz.enabled = false;
                hz.islandIndex = -1;
                _holder.SetActive(true);

                _go = new GameObject("port M " + idx + " Cape Mercy");
                _go.SetActive(false);
                _go.transform.SetParent(_holder.transform, false);
                _go.transform.localPosition = new Vector3(0f, house ? TradeHouse.FloorY : CfgDockY.Value, 0f);
                _go.transform.localRotation = house ? TradeHouse.Rot : Quaternion.identity;
                _go.layer = 2;

                _port = _go.AddComponent<Port>();
                _port.portIndex = idx;
                _port.region = PortRegion.medi;
                _port.localMap = LocalMap.none;
                _port.alwaysUseWorldMap = true;
                _port.hubPort = false;
                SetField(_port, "portName", "Cape Mercy");
                SetField(_port, "producedGoodPrefabs", new GameObject[0]);
                SetField(_port, "destinationPorts", new Port[0]);

                _eco = _go.AddComponent<IslandEconomy>();
                _eco.baseDemand = new int[240];
                SetField(_eco, "currentDemand", new int[240]);
                _port.island = _eco;

                _market = _go.AddComponent<IslandMarket>();
                _market.production = new float[65];
                _vanillaOn = false;   // the production is filled at the restore or after it (ApplyModel)
                MarketSettings(_market);
                _legacyCap = _market.goodsSoftCapOverride;
                MissionOffice();

                // warehouse area: the game sees the goods in it (selling) and puts bought goods here
                var box = _go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = house ? TradeHouse.WarehouseSize : new Vector3(10f, 2.6f, 8f);
                box.center = new Vector3(0f, house ? box.size.y * 0.5f + 0.02f : 1.2f, 0f);
                var rb = _go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                _go.AddComponent<IslandMarketWarehouseArea>();

                _idx = idx;
                _madeFrame = Time.frameCount;
                _started = false;
                _restored = false;
                _go.SetActive(true);
                _supplyRef = _market.currentSupply;
                Port.ports[idx] = _port;
                LongerBooks(idx);
                if (_market.knownPrices[idx] == null) _market.knownPrices[idx] = new PriceReport();

                try { MakeLedger(); }
                catch (Exception le) { Plugin.Note("ERROR: the Cape Mercy ledger/crate was not created (the port works without it): " + le); }
                Plugin.Note("Cape Mercy port created: the game's port " + idx + " (" + why + "), Aestrin region, lamp oil production "
                            + OilMade.ToString("0.##", CultureInfo.InvariantCulture) + ".");
            }
            catch (Exception e)
            {
                Plugin.Note("ERROR: the Cape Mercy port was not created: " + e);
                if (_go != null) UnityEngine.Object.Destroy(_go);
                if (_holder != null) UnityEngine.Object.Destroy(_holder);
                Forget();
                _retryAt = Time.unscaledTime + 60f;
            }
        }

        private static void MarketSettings(IslandMarket m)
        {
            IslandMarket like = null;
            foreach (Port p in Port.ports)
            {
                if (p == null || p.region != PortRegion.medi || p.portIndex >= 34) continue;
                like = p.GetComponent<IslandMarket>();
                if (like != null) break;
            }
            if (like != null)
            {
                m.econCycleDuration = like.econCycleDuration;
                m.wealthMult = like.wealthMult;
                m.pricePerGoodMult = like.pricePerGoodMult;
                m.goodsSoftCapOverride = like.goodsSoftCapOverride;
            }
            m.supplyPurchaseLimit = 1f;
            m.allowCurrencyConversion = false;
        }

        private static Port[] _baseDest;   // our office's own destinations, copied from the game's port
        private static bool _farDest;      // Legacy: the office sends to every game port

        // Legacy: Cape Mercy's missions may go to every port of the game (the limits: CapeMercyDelivery.cs). Vanilla: the copied list.
        private static void SyncDestinations()
        {
            if (_baseDest == null || _farDest != Vanilla) return;
            var office = _go.GetComponent<IslandMissionOffice>();
            if (office == null) { _baseDest = null; return; }
            _farDest = !Vanilla;
            var list = new List<Port>(_baseDest);
            if (_farDest)
                foreach (Port p in Port.ports)
                    if (p != null && GameSlot(p.portIndex) && p.GetComponent<IslandMarket>() != null && !list.Contains(p)) list.Add(p);
            CapeMercyRoutes.SetDestinations(_port, office, list.ToArray());
            int total, ok = SeedReports(out total);
            Plugin.Note("Cape Mercy missions may go to " + list.Count + " ports (" + CfgModel.Value + "), prices known of " + ok + "/" + total + ".");
        }

        // The missions scroll needs a mission office: Port.GetMissions asks the port's IslandMissionOffice, and the office
        // (in its Awake) takes its destinations from Port.destinationPorts. We copy both from an Aestrin port of the game.
        // (The missions TO Cape Mercy: CapeMercyRoutes.cs.)
        private static void MissionOffice()
        {
            if (CfgMissions == null || !CfgMissions.Value) return;
            Port like = null;
            IslandMissionOffice likeOffice = null;
            foreach (Port p in Port.ports)
            {
                if (p == null || p.region != PortRegion.medi || p.portIndex >= 34) continue;
                var o = p.GetComponent<IslandMissionOffice>();
                Port[] d = p.GetDestinationPorts();
                if (o == null || d == null || d.Length == 0) continue;
                like = p; likeOffice = o;
                break;
            }
            if (like == null) { Plugin.Note("Cape Mercy: no Aestrin mission office found to copy: no missions here."); return; }
            var dest = new List<Port>();
            foreach (Port p in like.GetDestinationPorts())
                if (p != null && p.portIndex != _port.portIndex) dest.Add(p);
            dest.Add(like);
            // beyond the game's top reputation limit a mission is never offered (Chronos)
            dest.RemoveAll(p => Mission.GetDistance(_port, p) > CapeMercyRoutes.MaxMissionDistance);
            SetField(_port, "destinationPorts", dest.ToArray());
            _baseDest = dest.ToArray();
            _farDest = false;
            var office = _go.AddComponent<IslandMissionOffice>();
            // the sizes of a SMALL game port (80 slots, 5 per mission; only the three region capitals have 160 and 6)
            IslandMissionOffice small = likeOffice;
            int cap = Convert.ToInt32(GetField(likeOffice, "warehouseCapacity"));
            foreach (Port p in Port.ports)
            {
                var o = p != null && p.region == PortRegion.medi && p.portIndex < 34 ? p.GetComponent<IslandMissionOffice>() : null;
                if (o == null) continue;
                int c = Convert.ToInt32(GetField(o, "warehouseCapacity"));
                if (c > 0 && c < cap) { cap = c; small = o; }
            }
            SetField(office, "warehouseCapacity", cap);
            SetField(office, "maxGoodsPerMission", GetField(small, "maxGoodsPerMission"));
            // the office's Awake may have run with its default size already
            var made = office.GetData();
            if (made != null && made.Length != cap) office.LoadData(new int[cap]);
            var names = new StringBuilder();
            foreach (Port p in dest) names.Append(names.Length > 0 ? ", " : "").Append(p.GetPortName());
            Plugin.Note("Cape Mercy mission office: copied from " + like.GetPortName() + " (warehouse " + GetField(office, "warehouseCapacity")
                        + ", max goods " + GetField(office, "maxGoodsPerMission") + "); destinations: " + names + ".");
        }

        // The island's economy: good name, made (+) or used (-) per day (DailyFlow), stock in a new game. Negative stock = shortage
        // = high price, so the player sells imports here at a premium; positive stock = cheap exports. Tuned 2026-12-23:
        // slower exports, quicker demand, so that supplying the island pays too. Matched by the game's good NAME, never by a fixed number (the numbers differ from the trade
        // book's list order). Slot is filled in by ResolveSlots() on first use. 45 is our lamp oil (Plugin.BarrelGoodIndex).
        private sealed class EconEntry
        {
            // PerDay, Start, Cap (0 = no limit): Legacy. Vanilla: what the Vanilla model makes, in the game's own unit (exports only).
            public string Name; public float PerDay; public float Start; public float Cap; public float Vanilla; public int Slot = -1;
            public EconEntry(string name, float perDay, float start, float cap = 0f, float vanilla = 0f)
            { Name = name; PerDay = perDay; Start = start; Cap = cap; Vanilla = vanilla; }
        }

        private static readonly EconEntry[] Economy =
        {
            new EconEntry("trout",       2.5f, 15f, 0f, 4f),   // export
            new EconEntry("north fish",  2.5f, 15f, 0f, 4f),   // export
            new EconEntry("salmon",      2.5f, 15f, 0f, 4f),   // export (user, 2026-12-18)
            new EconEntry("water",       4f, 25f, 0f, 4f),   // export (user, 2026-12-20)
            new EconEntry("rum",         1f, 10f, 12f, 2f),   // export, small stock: a tiny place (user, 2026-12-20)
            new EconEntry("lumber",     -1.5f, -20f),   // import
            new EconEntry("logs",       -1.5f, -20f),
            new EconEntry("iron",       -1f,   -15f),
            new EconEntry("dates",      -0.8f, -12f),
            new EconEntry("coconuts",   -0.8f, -12f),
            new EconEntry("bananas",    -0.8f, -12f),
            new EconEntry("oranges",    -0.8f, -12f),
            new EconEntry("apples",     -0.8f, -12f),
            new EconEntry("grain",      -0.8f, -15f),
            new EconEntry("rice",       -0.8f, -10f),
            new EconEntry("cheese",     -0.8f, -10f),
            new EconEntry("beer",       -0.6f, -10f),
            new EconEntry("wine",       -0.6f, -10f),
            new EconEntry("tea",        -0.6f, -10f),
            new EconEntry("coffee",     -0.6f, -10f),
            new EconEntry("salt",       -0.8f, -10f),
            new EconEntry("leather",    -0.8f, -10f),
            new EconEntry("wool",       -0.8f, -10f),
            new EconEntry("tools",      -0.8f, -10f),
            new EconEntry("nails",      -0.8f, -10f),
            new EconEntry("medicine",   -0.8f, -10f),
            new EconEntry("goods",      -0.8f, -12f),
        };

        private static bool _slotsResolved;

        // Finds each table name among the game's goods: good index g -> PrefabsDirectory.GetGood(g).name. Runs once.
        private static void ResolveSlots(int count)
        {
            if (_slotsResolved) return;
            var found = new Dictionary<string, int>();
            for (int g = 0; g < count; g++)
            {
                ShipItem it = null;
                try { it = PrefabsDirectory.instance.GetGood(g); } catch (Exception) { }
                if (it != null && !found.ContainsKey(it.name)) found[it.name] = g;
            }
            var bad = new StringBuilder();
            foreach (EconEntry e in Economy)
            {
                int g;
                if (found.TryGetValue(e.Name, out g)) e.Slot = g;
                else bad.Append(" NOT FOUND: ").Append(e.Name).Append(';');
                Plugin.Note("Economy good '" + e.Name + "' -> good index " + e.Slot);
            }
            if (bad.Length > 0) Plugin.Note("Economy ERROR:" + bad);
            _slotsResolved = true;
        }

        private static bool _vanillaOn;   // the market's production is filled in: the game's own cycle does the work

        private static bool Vanilla { get { return CfgModel.Value == EconomyModel.Vanilla; } }

        private const float VanillaOilMade = 3f;   // the Vanilla model's lamp oil, in the game's own unit

        private static float OilMade { get { return Vanilla ? VanillaOilMade : CfgOilMade.Value; } }

        private static float _legacyCap;   // the soft cap MarketSettings copied (a big port's, 100 = stops at 33)

        // Vanilla: the market runs as one of the game's small Aestrin ports. Our exports stay (EconEntry.Vanilla, in the
        // game's own unit); what the island uses is the middle value of those ports, read from them. Legacy: all back to 0.
        private static void ApplyModel(bool on)
        {
            _vanillaOn = on;
            float[] prod = _market.production;
            Array.Clear(prod, 0, prod.Length);
            _market.goodsSoftCapOverride = _legacyCap;
            int used = 0;
            List<IslandMarket> small = null;
            if (on)
            {
                ResolveSlots(prod.Length);
                small = SmallPorts();
                if (small.Count > 0)
                {
                    _market.goodsSoftCapOverride = small[0].goodsSoftCapOverride;
                    for (int g = 1; g < prod.Length; g++) prod[g] = TypicalUse(small, g) * CfgUsedMult.Value;
                }
                foreach (EconEntry e in Economy)
                    if (e.Slot >= 0 && e.Slot < prod.Length && (e.PerDay > 0f || small.Count == 0))
                        prod[e.Slot] = e.PerDay > 0f ? e.Vanilla * CfgMadeMult.Value : e.PerDay * CfgUsedMult.Value;
                prod[Plugin.BarrelGoodIndex] = OilMade;
                foreach (float x in prod) if (x < 0f) used++;
            }
            Plugin.Note("Cape Mercy economy model: " + CfgModel.Value
                        + (on ? ", like " + small.Count + " small Aestrin ports, uses " + used + " goods" : "")
                        + ", stock stops at " + FullStock().ToString("0.#", CultureInfo.InvariantCulture) + ".");
        }

        // the game's own ports hold 0-33 without 7 and 8: those are free, and mods use them (Terra Incognita 7, Tamarack 8)
        private static bool GameSlot(int port) { return port >= 0 && port < 34 && port != 7 && port != 8; }

        // The game's own small ports of Aestrin. The main ports differ: they sell below an empty shelf (negative limit).
        private static List<IslandMarket> SmallPorts()
        {
            var list = new List<IslandMarket>();
            foreach (Port p in Port.ports)
            {
                if (p == null || p.region != PortRegion.medi || !GameSlot(p.portIndex)) continue;
                IslandMarket m = p.GetComponent<IslandMarket>();
                if (m != null && m.production != null && m.supplyPurchaseLimit > 0f) list.Add(m);
            }
            return list;
        }

        // the middle value of the ports' production of a good; 0 if most of them do not use it
        private static float TypicalUse(List<IslandMarket> ports, int good)
        {
            var v = new List<float>();
            foreach (IslandMarket m in ports) v.Add(good < m.production.Length ? m.production[good] : 0f);
            v.Sort();
            return Mathf.Min(0f, v[v.Count / 2]);
        }

        // New game, Vanilla: the stock the game's ports have after their warm-up. 250 cycles is measured: production -0.5
        // has about -13.4 in the game's small ports (stop at 16.5) and -17.7 in the big ones (stop at 33) on day 0.
        private const int WarmUpCycles = 250;

        private static void VanillaStartStock(float[] sup)
        {
            float[] prod = _market.production;
            float full = FullStock();
            for (int c = 0; c < WarmUpCycles; c++)
                for (int i = 0; i < sup.Length && i < prod.Length; i++)
                    if (prod[i] != 0f)
                        sup[i] += prod[i] * UnityEngine.Random.Range(0f, 0.42f) * Mathf.InverseLerp(full, 0f, Mathf.Abs(sup[i]))
                                  * (prod[i] > 0f ? DebugMarketTracker.marketProductionMult : 1f);
        }

        // as in the game: full speed at an empty shelf, nothing at a third of the soft cap (Legacy 33, Vanilla 16.5)
        private static float FullStock()
        {
            return (_market.goodsSoftCapOverride != 0f ? _market.goodsSoftCapOverride : DebugMarketTracker.goodsAmountSoftCap) * 0.33f;
        }

        // Legacy model. Real daily amounts by game time. The game's own cycle (market.production) is so slow at normal market speed that
        // the shelves never filled again, so our market's production stays 0 there and this does the work.
        private static float _flowAt, _flowNext;

        private static float GameHours() { return GameState.day * 24f + Sun.sun.globalTime; }

        private static void DailyFlow()
        {
            if (Time.unscaledTime < _flowNext || Sun.sun == null) return;
            _flowNext = Time.unscaledTime + 1f;
            float now = GameHours();
            float days = Mathf.Clamp((now - _flowAt) / 24f, 0f, 2f);
            _flowAt = now;
            float[] sup = _market.currentSupply;
            if (Vanilla != _vanillaOn) ApplyModel(Vanilla);
            if (_vanillaOn) return;   // _flowAt is kept up to date above, so a switch back does not catch up on days
            if (days <= 0f || sup == null) return;
            float full = FullStock();
            if (full <= 0f) return;
            Flow(sup, Plugin.BarrelGoodIndex, CfgOilMade.Value * days, full);
            foreach (EconEntry e in Economy)
            {
                Flow(sup, e.Slot, e.PerDay * (e.PerDay > 0f ? CfgMadeMult.Value : CfgUsedMult.Value) * days, full);
                // small stocks (a tiny place)
                if (e.Cap > 0f && e.Slot >= 0 && e.Slot < sup.Length && sup[e.Slot] > e.Cap) sup[e.Slot] = e.Cap;
            }
            // the ledger sells at the REPORT's price (0 = was out of stock), so it must follow every stock change
            _market.UpdateSelfPriceReportForPlayer();
        }

        private static void Flow(float[] sup, int slot, float amount, float full)
        {
            if (slot < 0 || slot >= sup.Length) return;
            float s = sup[slot];
            // using up a surplus always goes at full speed, however large it is
            sup[slot] = s + amount * (s * amount < 0f ? 1f : Mathf.InverseLerp(full, 0f, Mathf.Abs(s)));
        }

        private static void StartStock(float[] sup)
        {
            ResolveSlots(sup.Length);
            foreach (EconEntry e in Economy)
            {
                if (e.Slot >= 0 && e.Slot < sup.Length) sup[e.Slot] = e.Start;
            }
        }

        // the other markets' price report lists must reach our slot too
        private static void LongerBooks(int idx)
        {
            foreach (Port p in Port.ports)
            {
                IslandMarket m = p != null ? p.GetComponent<IslandMarket>() : null;
                if (m == null || m.knownPrices == null || m.knownPrices.Length > idx) continue;
                var a = new PriceReport[Mathf.Max(idx + 1, Port.ports.Length)];
                Array.Copy(m.knownPrices, a, m.knownPrices.Length);
                m.knownPrices = a;
            }
        }

        // ------------------------------------------------------------ the ledger on the dock

        // With the trading house: on its shop counter (TradeHouse.CounterTopLocal, house frame) copies of the game's own
        // trade ledger book and missions scrolls (GPButtonPortMissions of another port, openEconomyUI true / false), pointed
        // at our harbour master. If the game's objects are not found yet, a plain book lies there and we retry.
        // Without the house: the old crate + plain book at the dock.
        private static GameObject _plainBook, _copies;
        private static float _ledgerRetryAt;
        private static int _ledgerTries;
        private static float _counterTop;

        private static void MakeLedger()
        {
            if (_ledger != null) UnityEngine.Object.Destroy(_ledger);
            _plainBook = null; _copies = null; _ledgerTries = 0; _ledgerRetryAt = 0f;
            bool house = TradeHouse.Active;
            _ledger = new GameObject("Cape Mercy trade ledger");
            _ledger.transform.SetParent(_go.transform, false);
            float top;
            if (house)
            {
                // _go stands at the middle of the warehouse room (house x), on the floor, turned like the house
                Vector3 c = TradeHouse.CounterTopLocal - TradeHouse.WarehouseLocal;
                _ledger.transform.localPosition = new Vector3(c.x, 0f, c.z);
                top = TradeHouse.CounterTopLocal.y;
            }
            else
            {
                top = 0.9f;   // height of what the book lies on
                _ledger.transform.localPosition = new Vector3(0f, 0f, -5f);   // at the southern edge of the warehouse area
                Shader std = Shader.Find("Standard");
                var wood = new Material(std) { name = "cape mercy crate wood", color = new Color(0.42f, 0.30f, 0.20f) };
                GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "crate";
                crate.transform.SetParent(_ledger.transform, false);
                crate.transform.localScale = new Vector3(1.0f, 0.9f, 0.7f);
                crate.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                crate.GetComponent<Renderer>().sharedMaterial = wood;
            }
            _counterTop = top;

            // harbour master: the game opens the ledger / missions through him, and mission goods are handed in to him
            // (his trigger: goods brought into it are delivered). With the house: in front of the counter, the customers' side.
            var dudeGo = new GameObject("port dude (Cape Mercy)");
            dudeGo.SetActive(false);
            dudeGo.layer = 2;
            dudeGo.transform.SetParent(_ledger.transform, false);
            dudeGo.transform.localPosition = house ? new Vector3(0f, 0.9f, 0.9f) : new Vector3(0f, 0.9f, 0f);
            var sc = dudeGo.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = house ? 2.2f : 1.8f;
            var rb = dudeGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            _dude = dudeGo.AddComponent<PortDude>();
            SetField(_dude, "port", _port);
            SetField(_dude, "missionTable", dudeGo.transform);
            dudeGo.SetActive(true);

            if (house && CfgGameLedger.Value && TryGameLedger()) return;

            // GoPointerButton needs a Renderer (RequireComponent), so the button is the book itself
            var cover = new Material(Shader.Find("Standard")) { name = "cape mercy ledger", color = new Color(0.36f, 0.17f, 0.13f) };
            GameObject book = GameObject.CreatePrimitive(PrimitiveType.Cube);
            book.name = "book";
            book.layer = ButtonLayer();
            book.transform.SetParent(_ledger.transform, false);
            book.transform.localScale = new Vector3(0.4f, 0.07f, 0.3f);
            book.transform.localPosition = new Vector3(0f, top + 0.035f, 0f);
            book.transform.localRotation = Quaternion.Euler(0f, 12f, 0f);
            book.GetComponent<Renderer>().sharedMaterial = cover;
            var bc = book.GetComponent<BoxCollider>();
            if (bc != null) bc.size = new Vector3(1.5f, 3f, 1.7f);   // about 0.6 x 0.2 x 0.5 m: easier to hit
            var btn = book.AddComponent<LedgerButton>();
            if (btn == null) throw new InvalidOperationException("the ledger's button was not created");
            btn.description = "Cape Mercy trade ledger";
            _plainBook = book;
            if (house && CfgGameLedger.Value) _ledgerRetryAt = Time.unscaledTime + 15f;
        }

        // every frame (from Tick): retry the game's book + scrolls while only the plain book lies on the counter
        private static void LedgerRetry()
        {
            if (_ledgerRetryAt <= 0f || Time.unscaledTime < _ledgerRetryAt || _ledger == null) return;
            if (TryGameLedger())
            {
                if (_plainBook != null) UnityEngine.Object.Destroy(_plainBook);
                _plainBook = null;
                _ledgerRetryAt = 0f;
                return;
            }
            _ledgerTries++;
            _ledgerRetryAt = _ledgerTries < 40 ? Time.unscaledTime + 15f : 0f;
            if (_ledgerRetryAt <= 0f) Plugin.Note("Cape Mercy: the game's ledger book / missions scrolls were not found in 10 minutes: the plain book stays.");
        }

        private static bool TryGameLedger()
        {
            // the game's ledger buttons, grouped by their harbour master (also inactive ones of loaded scenes)
            var pairs = new Dictionary<PortDude, GPButtonPortMissions[]>();
            foreach (GPButtonPortMissions b in Resources.FindObjectsOfTypeAll<GPButtonPortMissions>())
            {
                if (b == null || !b.gameObject.scene.IsValid()) continue;
                var d = GetField(b, "portDude") as PortDude;
                if (d == null || d == _dude || DudePort(d) == null) continue;
                object eco = GetField(b, "openEconomyUI");
                int k = eco is bool && (bool)eco ? 0 : 1;
                GPButtonPortMissions[] pair;
                if (!pairs.TryGetValue(d, out pair)) { pair = new GPButtonPortMissions[2]; pairs[d] = pair; }
                if (pair[k] == null) pair[k] = b;
            }
            PortDude src = null;
            int best = -1;
            foreach (var kv in pairs)
            {
                if (kv.Value[0] == null || kv.Value[1] == null) continue;
                int score = DudePort(kv.Key).region == PortRegion.medi ? 1 : 0;   // Aestrin look preferred
                if (score > best) { best = score; src = kv.Key; }
            }
            if (_ledgerTries == 0)
                Plugin.Note("Cape Mercy ledger: the game's ledger buttons found at " + pairs.Count + " harbour masters"
                            + (src != null ? "; copying " + DudePort(src).GetPortName() + "'s" : "; no book + scrolls pair yet") + ".");
            if (src == null) return false;

            Transform book = pairs[src][0].transform, scroll = pairs[src][1].transform;
            Transform table = GetField(src, "missionTable") as Transform;
            if (table == null) table = src.transform;

            // the source's frame: origin at the book, +z from the harbour master towards the customers
            Vector3 fwd = book.position - src.transform.position;
            fwd.y = 0f;
            string how = "harbour master -> book";
            if (fwd.sqrMagnitude < 0.09f)
            {
                fwd = Vector3.ProjectOnPlane(book.forward, Vector3.up);
                how = "the book's forward";
            }
            Quaternion inv = Quaternion.Inverse(Quaternion.LookRotation(fwd.normalized, Vector3.up));
            Vector3 o = book.position;
            Vector3 rBook = inv * (book.position - o), rScroll = inv * (scroll.position - o), rTable = inv * (table.position - o);
            float bookBottom = MinY(book.gameObject, o, inv), scrollBottom = MinY(scroll.gameObject, o, inv);
            // user: the book hung over the counter's front edge (the source lays them diagonally on a deeper table):
            // each one keeps its x, but its depth (z) is centred on the counter top (top board: CtZ + 0.04, 0.77 deep)
            float bookDz = CounterMidZ - MidZ(book.gameObject, o, inv), scrollDz = CounterMidZ - MidZ(scroll.gameObject, o, inv);
            Vector3 mid = (rBook + rScroll) * 0.5f;
            mid.y = 0f;
            float top = _counterTop + 0.003f;

            if (_copies != null) UnityEngine.Object.Destroy(_copies);
            _copies = new GameObject("game ledger copies");
            _copies.SetActive(false);   // no Awake on the copies until they point at our harbour master
            _copies.transform.SetParent(_ledger.transform, false);
            _copies.transform.localRotation = Quaternion.Euler(0f, CfgLedgerTurn.Value, 0f);

            CopyButton(book, _copies.transform, new Vector3((rBook.x - mid.x) * CfgLedgerSpread.Value, rBook.y + top - bookBottom, rBook.z + bookDz), inv * book.rotation);
            CopyButton(scroll, _copies.transform, new Vector3((rScroll.x - mid.x) * CfgLedgerSpread.Value, rScroll.y + top - scrollBottom, rScroll.z + scrollDz), inv * scroll.rotation);

            // the mission list UI is hung on this (MissionListUI puts itself at its origin, unturned)
            var mt = new GameObject("mission table");
            mt.transform.SetParent(_copies.transform, false);
            mt.transform.localPosition = new Vector3((rTable.x - mid.x) * CfgLedgerSpread.Value, rTable.y + top - bookBottom, rTable.z + bookDz);
            mt.transform.localRotation = inv * table.rotation;
            mt.transform.localScale = table.lossyScale;
            SetField(_dude, "missionTable", mt.transform);
            _copies.SetActive(true);

            Func<Vector3, string> f = v => v.x.ToString("0.00", CultureInfo.InvariantCulture) + ", " + v.y.ToString("0.00", CultureInfo.InvariantCulture)
                                            + ", " + v.z.ToString("0.00", CultureInfo.InvariantCulture);
            Plugin.Note("Cape Mercy ledger: copied '" + book.name + "' (trade) and '" + scroll.name + "' (missions) from "
                        + DudePort(src).GetPortName() + " onto the trading house counter (frame from " + how + "; book at " + f(new Vector3(rBook.x - mid.x, 0f, rBook.z + bookDz))
                        + ", scrolls at " + f(new Vector3(rScroll.x - mid.x, 0f, rScroll.z + scrollDz)) + ", mission table at " + f(new Vector3(rTable.x - mid.x, rTable.y, rTable.z + bookDz)) + ", m, +z = customers).");
            return true;
        }

        // a copy of one of the game's ledger buttons: looks, colliders and the button itself, nothing else
        private static void CopyButton(Transform src, Transform parent, Vector3 pos, Quaternion rot)
        {
            GameObject c = UnityEngine.Object.Instantiate(src.gameObject, parent, false);
            c.name = src.name + " (Cape Mercy)";
            c.transform.localPosition = pos;
            c.transform.localRotation = rot;
            c.transform.localScale = src.lossyScale;
            for (int pass = 0; pass < 2; pass++)   // twice: a component another one needs can only go after it
                foreach (Component k in c.GetComponentsInChildren<Component>(true))
                {
                    if (k == null || k is Transform || k is MeshFilter || k is Renderer || k is Collider || k is LODGroup
                        || k is GPButtonPortMissions) continue;
                    try { UnityEngine.Object.DestroyImmediate(k); } catch (Exception) { }
                }
            foreach (GPButtonPortMissions b in c.GetComponentsInChildren<GPButtonPortMissions>(true))
                SetField(b, "portDude", _dude);
        }

        // middle of the counter top's depth in the ledger frame (the ledger stands at the counter's CtZ; the top board
        // overhangs the customers' side: centre CtZ + 0.04, see TradeHouse.TradeProps)
        private const float CounterMidZ = 0.04f;

        // middle (z) of an object's meshes in a frame (origin o, world -> frame turn inv)
        private static float MidZ(GameObject g, Vector3 o, Quaternion inv)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    float z = (inv * (m.MultiplyPoint3x4(p) - o)).z;
                    min = Mathf.Min(min, z); max = Mathf.Max(max, z);
                }
            }
            return min == float.MaxValue ? 0f : (min + max) * 0.5f;
        }

        // lowest point of an object's meshes in a frame (origin o, world -> frame turn inv)
        private static float MinY(GameObject g, Vector3 o, Quaternion inv)
        {
            float min = float.MaxValue;
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    min = Mathf.Min(min, (inv * (m.MultiplyPoint3x4(p) - o)).y);
                }
            }
            return min == float.MaxValue ? 0f : min;
        }

        private static Port DudePort(PortDude d) { return GetField(d, "port") as Port; }

        private static object GetField(object o, string name)
        {
            for (Type t = o.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        internal static void OpenBook()
        {
            if (!GameState.playing || GameState.currentlyLoading || EconomyUI.instance == null || EconomyUI.instance.uiActive) return;
            if (_dude == null) { Plugin.Note("Cape Mercy: the ledger cannot be opened (no harbour master)."); return; }
            ListSync();
            _dude.ActivateMissionListUI(true);
        }

        // the button's layer: the layer of one of the game's world buttons (as in Tamarack)
        private static int _btnLayer = -1;
        private static int ButtonLayer()
        {
            if (_btnLayer >= 0) return _btnLayer;
            Func<int, bool> ok = l => l != 5 && (-604165 & (1 << l)) != 0;
            try
            {
                var moor = UnityEngine.Object.FindObjectOfType<GPButtonDockMooring>();
                if (moor != null && ok(moor.gameObject.layer)) return _btnLayer = moor.gameObject.layer;
                foreach (GoPointerButton b in UnityEngine.Object.FindObjectsOfType<GoPointerButton>())
                    if (b != null && ok(b.gameObject.layer) && b.GetComponent<RectTransform>() == null) return _btnLayer = b.gameObject.layer;
            }
            catch (Exception) { }
            return 0;
        }

        // ------------------------------------------------------------ trade ledger: the shared "Far Isles" page
        // (SharedLedgerPage); only if that page cannot be made, the Aestrin page as before

        private static void ListSync()
        {
            EconomyUI ui = EconomyUI.instance;
            if (ui == null || _port == null) return;
            if (SharedLedgerPage.Add(ui, _idx)) { _addedTab = -1; return; }
            FieldInfo f = typeof(EconomyUI).GetField("bookmarkIslands", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var pages = f != null ? f.GetValue(ui) as int[][] : null;
            if (pages == null || pages.Length <= 2 || pages[2] == null) return;
            if (Array.IndexOf(pages[2], _idx) >= 0) { _addedTab = _idx; return; }
            var list = new List<int>(pages[2]);
            if (_addedTab >= 0 && _addedTab != _idx) list.Remove(_addedTab);
            list.Add(_idx);
            pages[2] = list.ToArray();
            _addedTab = _idx;
            try { ui.RefreshPage(); } catch (Exception) { }
            Plugin.Note("Cape Mercy: on the trade ledger's Aestrin page (" + list.Count + " ports).");
        }

        // ------------------------------------------------------------ saving / loading the stock

        /// <summary>Our port's number in a save's notes; -1 = not known.</summary>
        internal static int SavedIndex(Dictionary<string, string> notes)
        {
            string v; int idx;
            if (notes == null || !notes.TryGetValue(SaveKey, out v) || string.IsNullOrEmpty(v)) return -1;
            string[] a = v.Split('|');
            return a.Length > 1 && int.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) ? idx : -1;
        }

        private static void Restore()
        {
            if (_market == null || GameState.modData == null) return;
            var stored = new Dictionary<int, float>();
            int savedIdx = -1, savedDay = GameState.day;
            bool have = false;
            string v, storedOffice = null;
            int officeSize = 0;   // slots the save already knew (0 = new game or an old save without them)
            if (GameState.modData.TryGetValue(SaveKey, out v) && !string.IsNullOrEmpty(v))
            {
                try
                {
                    string[] a = v.Split('|');
                    if (a.Length >= 4 && a[0] == "1" && int.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out savedIdx)
                        && int.TryParse(a[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out savedDay))
                    {
                        foreach (string kv in a[3].Split(','))
                        {
                            int c = kv.IndexOf(':');
                            int g; float s;
                            if (c > 0 && int.TryParse(kv.Substring(0, c), NumberStyles.Integer, CultureInfo.InvariantCulture, out g)
                                && float.TryParse(kv.Substring(c + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out s)
                                && g > 0 && !float.IsNaN(s) && !float.IsInfinity(s))
                                stored[g] = s;
                        }
                        if (a.Length >= 5) { storedOffice = a[4]; officeSize = 24; }   // 24 = the size before it was saved
                        if (a.Length >= 6) int.TryParse(a[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out officeSize);
                        have = true;
                    }
                }
                catch (Exception) { stored.Clear(); have = false; }
            }
            float[] sup = _market.currentSupply;
            if (sup == null || sup.Length < _market.production.Length)
            {
                var n = new float[_market.production.Length];
                if (sup != null) Array.Copy(sup, n, sup.Length);
                sup = n;
                _market.currentSupply = sup;
            }
            string how;
            Array.Clear(sup, 0, sup.Length);
            if (have)
            {
                foreach (var kv in stored) if (kv.Key < sup.Length) sup[kv.Key] = kv.Value;
                how = "from the save (day " + savedDay + ")";
            }
            else
            {
                if (Vanilla)
                {
                    ApplyModel(true);
                    VanillaStartStock(sup);
                }
                else
                {
                    StartStock(sup);
                    sup[Plugin.BarrelGoodIndex] = CfgOilStart.Value;
                }
                how = "new start (" + CfgModel.Value + ")";
            }
            int inOffice = RestoreOffice(storedOffice, officeSize, sup);
            // if the save knew the port under another number, the player's old price report belongs to another port
            try
            {
                PriceReport[] pk = GameState.playerKnownPrices;
                if (have && savedIdx >= 0 && savedIdx != _idx && pk != null && savedIdx < pk.Length) pk[savedIdx] = null;
            }
            catch (Exception) { }
            if (_market.knownPrices == null || _market.knownPrices.Length <= _idx) LongerBooks(_idx);
            if (_market.knownPrices[_idx] == null) _market.knownPrices[_idx] = new PriceReport();
            _day = GameState.day;
            _supplyRef = _market.currentSupply;
            ResolveSlots(sup.Length);
            _flowAt = GameHours();
            _restored = true;
            try
            {
                CapeMercyRoutes.Relink(_port, savedIdx);
                CapeMercyRoutes.Link(_port);
                CapeMercyRoutes.SendReports(_market, _idx);
            }
            catch (Exception e) { Plugin.Note("ERROR in the routes to Cape Mercy: " + e); }
            try { _market.UpdateSelfPriceReportForPlayer(); } catch (Exception) { }
            Write();
            Plugin.Note("Cape Mercy port stock: " + how + ", lamp oil " + sup[Plugin.BarrelGoodIndex].ToString("F1", CultureInfo.InvariantCulture) + " barrels, mission warehouse " + inOffice + " goods.");
        }

        // The mission office's goods. The game saves them, but loads them before our port exists, so they were lost and
        // the office took new ones from the market at every load. Goods without a place go back to the stock.
        private static int RestoreOffice(string saved, int savedSize, float[] sup)
        {
            var office = _go.GetComponent<IslandMissionOffice>();
            int[] now = office != null ? office.GetData() : null;
            var goods = new int[now != null ? now.Length : 0];   // also drops what the office bought before the restore
            int n = 0;
            if (!string.IsNullOrEmpty(saved))
                foreach (string part in saved.Split(','))
                {
                    int g;
                    if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out g) || g <= 0 || g >= sup.Length) continue;
                    if (n < goods.Length) goods[n++] = g;
                    else sup[g] += 1f;
                }
            // new slots (new game, bigger warehouse) start full, as in the game's ports, without emptying our market;
            // slots emptied by accepted missions stay empty until the office buys again
            int add = Mathf.Min(goods.Length - savedSize, goods.Length - n);
            if (add > 0)
            {
                ResolveSlots(sup.Length);
                var any = new List<int> { Plugin.BarrelGoodIndex };
                foreach (EconEntry e in Economy) if (e.PerDay > 0f && e.Slot > 0) any.Add(e.Slot);
                // the game's rule: the first half of the slots only holds goods that need no reputation
                var easy = any.FindAll(g =>
                {
                    ShipItem it = PrefabsDirectory.instance.GetGood(g);
                    Good good = it != null ? it.GetComponent<Good>() : null;
                    return good != null && good.requiredRepLevel == 0;
                });
                for (int k = 0; k < add; k++, n++)
                {
                    List<int> from = n < goods.Length / 2f ? easy : any;
                    if (from.Count > 0) goods[n] = from[k % from.Count];
                }
            }
            if (now != null) office.LoadData(goods);
            return n;
        }

        // the game's save calls SaveLoadManager.SaveModData right before it copies GameState.modData (CapeMercyPortSavePatch)
        internal static void WriteForSave() { Write(); }

        private static void Write()
        {
            if (!_restored || _market == null || _market.currentSupply == null || GameState.modData == null) return;
            try
            {
                var sb = new StringBuilder("1|");
                sb.Append(_idx.ToString(CultureInfo.InvariantCulture)).Append('|').Append(GameState.day.ToString(CultureInfo.InvariantCulture)).Append('|');
                float[] s = _market.currentSupply;
                bool first = true;
                for (int i = 1; i < s.Length; i++)
                {
                    if (s[i] == 0f) continue;
                    sb.Append(first ? "" : ",").Append(i.ToString(CultureInfo.InvariantCulture)).Append(':').Append(s[i].ToString("R", CultureInfo.InvariantCulture));
                    first = false;
                }
                var office = _go != null ? _go.GetComponent<IslandMissionOffice>() : null;
                int[] goods = office != null ? office.GetData() : null;
                sb.Append('|');
                first = true;
                if (goods != null)
                    foreach (int g in goods)
                    {
                        if (g <= 0) continue;
                        sb.Append(first ? "" : ",").Append(g.ToString(CultureInfo.InvariantCulture));
                        first = false;
                    }
                sb.Append('|').Append((goods != null ? goods.Length : 0).ToString(CultureInfo.InvariantCulture));
                GameState.modData[SaveKey] = sb.ToString();
            }
            catch (Exception e) { Plugin.Note("ERROR: the port's stock cannot be written to the save: " + e.Message); }
        }

        // ------------------------------------------------------------ taking down

        private static void TakeDown(string why)
        {
            Write();
            try
            {
                if (EconomyUI.instance != null && EconomyUI.instance.uiActive) EconomyUI.instance.CloseUI();
            }
            catch (Exception) { }
            if (_go != null) UnityEngine.Object.Destroy(_go);
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            Port[] ports = Port.ports;
            if (ports != null && _idx >= 0 && _idx < ports.Length && (object)ports[_idx] == _port) ports[_idx] = null;
            Plugin.Note("Cape Mercy port taken down: " + why + ".");
            Forget();
        }

        private static void Forget()
        {
            CapeMercyRecovery.TakeDown();
            if ((object)_port != null) CapeMercyRoutes.Unlink(_port);
            _go = null; _holder = null; _ledger = null; _plainBook = null; _copies = null; _ledgerRetryAt = 0f; _port = null; _eco = null; _market = null; _dude = null;
            _idx = -1; _started = false; _restored = false; _supplyRef = null;
        }

        private static void SetField(object o, string name, object value)
        {
            for (Type t = o.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) { f.SetValue(o, value); return; }
            }
            throw new MissingFieldException(o.GetType().Name, name);
        }
    }

    // the port's stock goes into the save at the moment of saving, not only every 10 s (no lost / doubled barrels)
    [HarmonyLib.HarmonyPatch(typeof(SaveLoadManager), "SaveModData")]
    internal static class CapeMercyPortSavePatch
    {
        private static void Prefix()
        {
            try { CapeMercyPort.WriteForSave(); }
            catch (Exception e) { Plugin.Note("ERROR: the port's stock was not saved: " + e.Message); }
            try { CapeMercyRecovery.WriteForSave(); }
            catch (Exception e) { Plugin.Note("ERROR: the last visited port was not saved: " + e.Message); }
        }
    }

    // clickable button on the dock (modelled on the game's own world buttons)
    internal sealed class LedgerButton : GoPointerButton
    {
        private int _fired = -1;

        public override void OnActivate() { Fire(); }

        public override void OnActivate(GoPointer activatingPointer) { Fire(); }

        private void Fire()
        {
            if (_fired == Time.frameCount) return;
            _fired = Time.frameCount;
            try
            {
                if (UISoundPlayer.instance != null) UISoundPlayer.instance.PlayUIClickSound();
                CapeMercyPort.OpenBook();
            }
            catch (Exception e) { Plugin.Note("ERROR while opening the trade ledger: " + e.Message); }
        }
    }
}
