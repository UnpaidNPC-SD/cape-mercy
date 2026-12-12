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
    // knows 34 port slots; the Custom Island API stretches these lists to 100, so we use a free slot
    // above 34 (not 67: another mod takes that one).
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

        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgOilMade, CfgOilStart, CfgDockY;

        private static GameObject _holder, _go, _ledger;
        private static Port _port;
        private static IslandEconomy _eco;
        private static IslandMarket _market;
        private static PortDude _dude;
        private static int _idx = -1, _madeFrame, _addedTab = -1, _day;
        private static bool _started, _restored, _noIndexSaid;
        private static float _retryAt, _writeAt;
        private static float[] _supplyRef;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Port", "Enabled", true, "Cape Mercy's port and market (needs the Custom Island API).");
            CfgOilMade = cfg.Bind("Port", "LampOilProduction", 3f, "How many lamp oil barrels the market produces (in game units, like the other ports).");
            CfgOilStart = cfg.Bind("Port", "LampOilStartingStock", 30f, "Number of barrels in stock in a new game.");
            CfgDockY = cfg.Bind("Port", "DockHeight", 1.15f, "Height of the warehouse area's floor above the water (the top of the ice strip).");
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
                if (!GameState.playing) return;
                if (!_restored) { Restore(); return; }
                SetProduction();
                ListSync();
                if (Time.unscaledTime >= _writeAt) { _writeAt = Time.unscaledTime + 10f; Write(); }
            }
            catch (Exception e)
            {
                Plugin.Note("ERROR in the port: " + e.Message);
                _retryAt = Time.unscaledTime + 60f;
            }
        }

        // ------------------------------------------------------------ creation

        private static bool HaveCiapi()
        {
            try { return Chainloader.PluginInfos.ContainsKey("com.winter.customislandapi"); }
            catch (Exception) { return false; }
        }

        private static int StoredIndex()
        {
            string v;
            if (GameState.modData != null && GameState.modData.TryGetValue(SaveKey, out v) && !string.IsNullOrEmpty(v))
            {
                string[] a = v.Split('|');
                int r;
                if (a.Length >= 2 && a[0] == "1" && int.TryParse(a[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out r)) return r;
            }
            return -1;
        }

        private static int PickIndex(out string why)
        {
            why = null;
            Port[] ports = Port.ports;
            if (ports.Length <= 34 || !HaveCiapi())
            {
                why = "the game's port list is " + ports.Length + " long (the Custom Island API is needed)";
                return -1;
            }
            Func<int, bool> free = i => i >= 34 && i < ports.Length && i != 67 && (ports[i] == null || (object)ports[i] == _port);
            int s = StoredIndex();
            if (s >= 0 && free(s)) { why = "the slot stored in the save"; return s; }
            // we search from the front (Tamarack starts from the back, so we do not collide)
            for (int i = 34; i < ports.Length; i++)
                if (free(i)) { why = "first free slot above 34"; return i; }
            why = "no free slot above 34";
            return -1;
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
                MarketSettings(_market);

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
                SetProduction();
                _go.SetActive(true);
                _supplyRef = _market.currentSupply;
                Port.ports[idx] = _port;
                LongerBooks(idx);
                if (_market.knownPrices[idx] == null) _market.knownPrices[idx] = new PriceReport();

                try { MakeLedger(); }
                catch (Exception le) { Plugin.Note("ERROR: the Cape Mercy ledger/crate was not created (the port works without it): " + le); }
                Plugin.Note("Cape Mercy port created: the game's port " + idx + " (" + why + "), Aestrin region, lamp oil production "
                            + CfgOilMade.Value.ToString("0.##", CultureInfo.InvariantCulture) + ".");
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

        private static void SetProduction()
        {
            if (_market == null || _market.production == null || _market.production.Length <= Plugin.BarrelGoodIndex) return;
            _market.production[Plugin.BarrelGoodIndex] = CfgOilMade.Value;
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

        private static void MakeLedger()
        {
            if (_ledger != null) UnityEngine.Object.Destroy(_ledger);
            _ledger = new GameObject("Cape Mercy trade ledger");
            _ledger.transform.SetParent(_go.transform, false);
            bool house = TradeHouse.Active;
            float top = 0.9f;   // height of what the book lies on
            if (house)
            {
                // on the trading house's counter (the offset from the warehouse area, in the building's frame)
                Vector3 off = TradeHouse.LedgerLocal - TradeHouse.WarehouseLocal;
                // with the furniture off there is no counter: the book lies on a crate standing on the floor
                _ledger.transform.localPosition = new Vector3(off.x, off.y - (TradeHouse.Furniture ? 0.9f : 1.0f), off.z);
            }
            else _ledger.transform.localPosition = new Vector3(0f, 0f, -5f);   // at the southern edge of the warehouse area

            Shader std = Shader.Find("Standard");
            var wood = new Material(std) { name = "cape mercy crate wood", color = new Color(0.42f, 0.30f, 0.20f) };
            var cover = new Material(std) { name = "cape mercy ledger", color = new Color(0.36f, 0.17f, 0.13f) };

            if (!house || !TradeHouse.Furniture)
            {
                GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "crate";
                crate.transform.SetParent(_ledger.transform, false);
                crate.transform.localScale = new Vector3(1.0f, 0.9f, 0.7f);
                crate.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                crate.GetComponent<Renderer>().sharedMaterial = wood;
            }

            // GoPointerButton needs a Renderer (RequireComponent), so the button is the book itself
            GameObject book = GameObject.CreatePrimitive(PrimitiveType.Cube);
            book.name = "book";
            book.layer = ButtonLayer();
            book.transform.SetParent(_ledger.transform, false);
            book.transform.localScale = new Vector3(0.4f, 0.07f, 0.3f);
            book.transform.localPosition = new Vector3(0f, top + 0.04f, 0f);
            book.transform.localRotation = Quaternion.Euler(0f, 12f, 0f);
            book.GetComponent<Renderer>().sharedMaterial = cover;
            var bc = book.GetComponent<BoxCollider>();
            if (bc != null) bc.size = new Vector3(1.5f, 3f, 1.7f);   // about 0.6 x 0.2 x 0.5 m: easier to hit
            var btn = book.AddComponent<LedgerButton>();
            if (btn == null) throw new InvalidOperationException("the ledger's button was not created");
            btn.description = "Cape Mercy trade ledger";

            // harbour master: the game opens the ledger through him, and deliveries are handed in to him
            var dudeGo = new GameObject("port dude (Cape Mercy)");
            dudeGo.SetActive(false);
            dudeGo.layer = 2;
            dudeGo.transform.SetParent(_ledger.transform, false);
            dudeGo.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            var sc = dudeGo.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 1.8f;
            var rb = dudeGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            _dude = dudeGo.AddComponent<PortDude>();
            SetField(_dude, "port", _port);
            SetField(_dude, "missionTable", dudeGo.transform);
            dudeGo.SetActive(true);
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

        // ------------------------------------------------------------ trade ledger: Aestrin page

        private static void ListSync()
        {
            EconomyUI ui = EconomyUI.instance;
            if (ui == null || _port == null) return;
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

        private static void Restore()
        {
            if (_market == null || GameState.modData == null) return;
            var stored = new Dictionary<int, float>();
            int savedIdx = -1, savedDay = GameState.day;
            bool have = false;
            string v;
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
                sup[Plugin.BarrelGoodIndex] = CfgOilStart.Value;
                how = "new start";
            }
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
            _restored = true;
            try { _market.UpdateSelfPriceReportForPlayer(); } catch (Exception) { }
            Write();
            Plugin.Note("Cape Mercy port stock: " + how + ", lamp oil " + sup[Plugin.BarrelGoodIndex].ToString("F1", CultureInfo.InvariantCulture) + " barrels.");
        }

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
            _go = null; _holder = null; _ledger = null; _port = null; _eco = null; _market = null; _dude = null;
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
