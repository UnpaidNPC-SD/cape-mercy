using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // Step 1: THE LAMP OIL BARREL AS A NEW TRADE GOOD.
    //
    //  - Creates a new barrel item in the empty slot 215 of the game's item list
    //    (this is the game's trade good 45), from an olive oil barrel, with the model of the
    //    large (beer/wine/rum) barrel.
    //  - Adds it to the trade UI's goods list.
    //  - For testing, can give one more port production of it ([Test] ProducerPortIndex2, off by default).
    //  - F8 (rebindable): spawns a barrel in front of the player, so the barrel can be tried
    //    out on its own.
    //
    // Writes a report: BepInEx\LampOilIsland_report.txt
    // (The plugin GUID is kept unchanged on purpose: changing it would orphan the config file.)
    [BepInPlugin("hu.lampoilisland.hordo", "Cape Mercy (Lamp Oil Island)", "0.7.1")]
    [BepInDependency(InuitWearable.PlayerModelGuid, BepInDependency.DependencyFlags.SoftDependency)]   // only loaded after it, not needed
    public class Plugin : BaseUnityPlugin
    {
        internal const int BarrelItemIndex = 215; // the empty slot in the item list
        internal const int BarrelGoodIndex = 45;  // the game's empty trade good slot
        internal const float OilDensity = 0.88f;  // lamp oil density relative to water

        private const BindingFlags AllInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static Plugin Instance;
        internal static ConfigEntry<int> CfgValue;
        internal static ConfigEntry<float> CfgMass;
        internal static ConfigEntry<int> CfgTestPort;
        internal static ConfigEntry<float> CfgTestProduction;
        internal static ConfigEntry<float> CfgTestSupply;
        internal static ConfigEntry<KeyCode> CfgSpawnKey, CfgSpawnGlobeKey;

        internal static readonly List<string> Notes = new List<string>();
        internal static GameObject BarrelObject;
        private static GameObject _holder;

        internal static void Note(string s)
        {
            Notes.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + s);
            // bounded (the full log is in LogOutput.log): the first 1000 lines (start-up) stay, the oldest later ones go
            if (Notes.Count > 2000) Notes.RemoveRange(1000, 500);
            if (Instance != null) Instance.Logger.LogInfo(s);
        }

        // Camera.main searches the scene on every call in Unity 2019.1: cached, looked up again only when it is gone or off
        private static Camera _cam;
        private static int _camFrame = -1;
        internal static Camera MainCam
        {
            get
            {
                if (_cam != null && _cam.isActiveAndEnabled) return _cam;
                if (_camFrame == Time.frameCount) return _cam;   // at most one search per frame
                _camFrame = Time.frameCount;
                _cam = Camera.main;
                return _cam;
            }
        }

        private static readonly HashSet<string> _onceSet = new HashSet<string>();
        internal static void NoteOnce(string s)
        {
            string key = s.Length > 200 ? s.Substring(0, 200) : s;
            if (_onceSet.Add(key)) Note(s);
        }

        private void Awake()
        {
            Instance = this;
            Dev.BindUser(Config);

            CfgValue = Dev.File.Bind("Barrel", "Value", 12000,
                "Base price of the lamp oil barrel. (For comparison: beer 200, rum 220, wine 300, mead 400, the small olive oil barrel 2400; "
                + "the lamp oil barrel holds about ten times as much, so by volume it costs half as much.)");
            CfgMass = Dev.File.Bind("Barrel", "Weight", 0f,
                "Weight of the full barrel. 0 = automatic: empty barrel + as much oil as there is water in the water barrel (oil is 12% lighter).");
            // Key renamed from ProducerPortIndex (default 2 = Neverdin) so the old cfg value is dropped:
            // the test production is OFF by default, only Cape Mercy produces lamp oil.
            CfgTestPort = Dev.File.Bind("Test", "ProducerPortIndex2", -1,
                "Extra port that produces lamp oil, for testing only (0-33). -1 = none (default: only Cape Mercy produces it). "
                + "2 = Neverdin (the starting island), 0 = Gold Rock City.");
            CfgTestProduction = Dev.File.Bind("Test", "Production", 3f,
                "Production of the test port (positive = it produces; other ports work with values around 1-6).");
            CfgTestSupply = Dev.File.Bind("Test", "StartingStock", 20f,
                "Number of barrels in the test port at the start (only if it has none yet).");
            CfgSpawnKey = Dev.File.Bind("Test", "SpawnBarrelKey", KeyCode.U,
                "This key spawns a lamp oil barrel in front of the player (for testing).");
            CfgSpawnGlobeKey = Dev.File.Bind("Test", "SpawnSnowGlobeKey", KeyCode.J,
                "This key spawns an empty snow globe in front of the player (for testing).");

            MenuPrep.BindConfig(Dev.File);
            Island.BindConfig(Dev.File);
            CapeMercySeason.BindConfig(Dev.User);
            ShopSurvey.BindConfig(Dev.File);

            try
            {
                new Harmony("hu.lampoilisland.hordo").PatchAll(typeof(Plugin).Assembly);
            }
            catch (Exception e)
            {
                Note("ERROR in the Harmony patches: " + e);
            }

            InuitWearable.TryPatch();
            TradeHouse.WatchForTavern();   // the inn's rest sign is copied from a tavern of the main menu's islands
            Note("Lamp oil barrel plugin loaded.");
            StartCoroutine(EconomyRoutine());
        }

        private void Update()
        {
            if (Dev.KeyDown(CfgSpawnKey.Value))
            {
                try { SpawnBarrelInFront(); }
                catch (Exception e) { Note("ERROR while spawning the barrel: " + e); }
            }
            if (Dev.KeyDown(CfgSpawnGlobeKey.Value))
            {
                try { SnowGlobe.SpawnInFront(); }
                catch (Exception e) { Note("ERROR while spawning the snow globe: " + e); }
            }
            // each system guarded on its own: one failing never stops the others
            try { MenuPrep.Tick(); } catch (Exception e) { NoteOnce("ERROR in the menu preparation: " + e); }
            try { Island.Tick(); } catch (Exception e) { NoteOnce("ERROR in the island tick: " + e); }
            try { CapeMercySeason.Tick(); } catch (Exception e) { NoteOnce("ERROR in the season tick: " + e); }
            try { ShopSurvey.Tick(); } catch (Exception e) { NoteOnce("ERROR in the shop survey: " + e); }
        }

        // ------------------------------------------------------------ reflection helpers

        private static FieldInfo FindField(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, AllInstance | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        internal static void SetField(object o, string name, object value)
        {
            FieldInfo f = FindField(o.GetType(), name);
            if (f == null) { Note("WARNING: no such field: " + o.GetType().Name + "." + name); return; }
            if (f.FieldType.IsEnum && value is string)
            {
                value = Enum.Parse(f.FieldType, (string)value);
            }
            f.SetValue(o, value);
        }

        private static void CopyField(object dst, object src, string name)
        {
            FieldInfo from = FindField(src.GetType(), name);
            FieldInfo to = FindField(dst.GetType(), name);
            if (from == null || to == null) { Note("WARNING: field cannot be copied: " + name); return; }
            to.SetValue(dst, from.GetValue(src));
        }

        // ------------------------------------------------------------ building the barrel

        // oilPrefab: the olive oil barrel (a plain ShipItem), barrelPrefab: a large barrel (water).
        // We use the behaviour of the first and the model of the second.
        internal static GameObject BuildBarrel(GameObject oilPrefab, GameObject barrelPrefab)
        {
            if (BarrelObject != null) return BarrelObject;

            if (_holder == null)
            {
                _holder = new GameObject("LampOilIsland holder");
                _holder.SetActive(false); // while inactive, the copy starts nothing
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }

            GameObject go = UnityEngine.Object.Instantiate(oilPrefab, _holder.transform);
            go.name = BarrelItemIndex + " (" + BarrelGoodIndex + ") lamp oil barrel";
            go.transform.localScale = barrelPrefab.transform.localScale;

            // model, collision, material from the large barrel
            MeshFilter mf = go.GetComponent<MeshFilter>();
            MeshFilter mfSrc = barrelPrefab.GetComponent<MeshFilter>();
            if (mf != null && mfSrc != null) mf.sharedMesh = mfSrc.sharedMesh;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            MeshRenderer mrSrc = barrelPrefab.GetComponent<MeshRenderer>();
            if (mr != null && mrSrc != null) mr.sharedMaterials = mrSrc.sharedMaterials;

            MeshCollider mc = go.GetComponent<MeshCollider>();
            MeshCollider mcSrc = barrelPrefab.GetComponent<MeshCollider>();
            if (mc != null && mcSrc != null)
            {
                mc.sharedMesh = mcSrc.sharedMesh;
                mc.convex = mcSrc.convex;
            }

            BoxCollider bc = go.GetComponent<BoxCollider>();
            BoxCollider bcSrc = barrelPrefab.GetComponent<BoxCollider>();
            if (bc != null && bcSrc != null)
            {
                bc.center = bcSrc.center;
                bc.size = bcSrc.size;
                bc.isTrigger = bcSrc.isTrigger;
            }

            Rigidbody rb = go.GetComponent<Rigidbody>();
            Rigidbody rbSrc = barrelPrefab.GetComponent<Rigidbody>();
            if (rb != null && rbSrc != null)
            {
                rb.mass = rbSrc.mass;
                rb.drag = rbSrc.drag;
                rb.angularDrag = rbSrc.angularDrag;
            }

            // game data
            ShipItem si = go.GetComponent<ShipItem>();
            ShipItem siSrc = barrelPrefab.GetComponent<ShipItem>();
            if (si == null || siSrc == null) throw new Exception("The barrel template has no ShipItem.");

            foreach (string f in new string[] { "mass", "buoyancy", "floaterHeight", "floaterMin",
                "inventoryScale", "inventoryRotation", "inventoryRotationX",
                "big", "holdDistance", "furniturePlaceHeight", "holdHeight", "itemClickDistance", "heldRotationOffset" })
            {
                CopyField(si, siSrc, f);
            }
            // The water barrel is a liquid container (ShipItemBottle): its "mass" is only the empty barrel (8),
            // the game adds the amount of liquid (health) separately. Our barrel is a plain good,
            // so the full barrel's weight goes into mass (the rigidbody uses it too).
            float fullMass = CfgMass.Value;
            if (fullMass <= 0f)
            {
                fullMass = siSrc.mass;
                ShipItemBottle bottle = siSrc as ShipItemBottle;
                if (bottle != null)
                {
                    float liquid = bottle.health;
                    if (liquid <= 0f)
                    {
                        FieldInfo cap = FindField(typeof(ShipItemBottle), "capacity");
                        if (cap != null) liquid = (float)cap.GetValue(bottle);
                    }
                    fullMass += liquid * OilDensity; // oil is about 12% lighter than water
                }
                fullMass = Mathf.Round(fullMass);
            }
            si.mass = fullMass;
            if (rb != null) rb.mass = fullMass;
            Note("Barrel weight: " + fullMass + " (template empty weight: " + siSrc.mass + ", full water barrel health: " + siSrc.health + ").");

            ShipItem siOil = oilPrefab.GetComponent<ShipItem>();
            if (siOil != null) Note("For comparison - olive oil: value " + siOil.value + ", weight " + siOil.mass
                + "; water barrel: value " + siSrc.value + ".");

            SetField(si, "name", "lamp oil");
            SetField(si, "value", CfgValue.Value);
            SetField(si, "firewoodAmount", 0);
            SetField(si, "category", "bulkGood");

            Good g = go.GetComponent<Good>();
            if (g == null) throw new Exception("The olive oil template has no Good.");
            SetField(g, "sizeDescription", "standard barrel");
            SetField(g, "nativeRegion", "none");
            SetField(g, "requiredRepLevel", 0);
            SetField(g, "uniqueOriginPort", -1);
            SetField(g, "priceVariationMult", 1f);

            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp == null) throw new Exception("The olive oil template has no SaveablePrefab.");
            sp.prefabIndex = BarrelItemIndex;

            BarrelObject = go;
            Note("The barrel is built (template: " + oilPrefab.name + " + model: " + barrelPrefab.name + ").");
            return go;
        }

        // Puts it into slot 215 of the item list. Runs BEFORE PrefabsDirectory.Start.
        internal static void RegisterInDirectory(PrefabsDirectory dir)
        {
            GameObject[] d = dir.directory;
            if (d == null || d.Length <= BarrelItemIndex)
            {
                Note("ERROR: the item list is too short (" + (d == null ? "null" : d.Length.ToString()) + ").");
                return;
            }
            if (d[BarrelItemIndex] != null && d[BarrelItemIndex] != BarrelObject)
            {
                Note("ERROR: item slot 215 is already taken (" + d[BarrelItemIndex].name + "), the barrel was NOT created.");
                return;
            }
            if (BarrelObject == null)
            {
                if (d.Length <= 223 || d[223] == null || d[10] == null)
                {
                    Note("ERROR: the templates (223 olive oil, 10 water) are not in the item list.");
                    return;
                }
                BuildBarrel(d[223], d[10]);
            }
            d[BarrelItemIndex] = BarrelObject;
            Note("The barrel was added to the item list: directory[" + BarrelItemIndex + "].");
        }

        // Adds it to the trade UI's goods list. This runs in Awake, which may come BEFORE
        // the item list starts - so the barrel can be built from here too.
        internal static int ButtonCount = 11;

        // Upper limit of the list (the game cuts it at 63; we allow it up to the array length).
        // looked up once (ListCap runs inside the game's list loop)
        internal static readonly FieldInfo FGoodsOrder = typeof(EconomyUI).GetField("goodsOrder", AllInstance);
        internal static readonly FieldInfo FGoodsButtons = typeof(EconomyUI).GetField("goodsListButtons", AllInstance);
        private static readonly FieldInfo FGoods = FindField(typeof(EconomyUIGoodsOrder), "goods");

        internal static int ListCap()
        {
            try
            {
                EconomyUI ui = EconomyUI.instance;
                if (ui == null) return 63;
                EconomyUIGoodsOrder order = FGoodsOrder != null ? FGoodsOrder.GetValue(ui) as EconomyUIGoodsOrder : null;
                ShipItem[] goods = order != null && FGoods != null ? FGoods.GetValue(order) as ShipItem[] : null;
                return goods != null ? goods.Length : 63;
            }
            catch { return 63; }
        }

        internal static void RegisterInGoodsOrder(EconomyUIGoodsOrder order)
        {
            ShipItem[] goods = FGoods != null ? FGoods.GetValue(order) as ShipItem[] : null;
            if (goods == null) { Note("ERROR: the goods list (goodsOrder.goods) cannot be read."); return; }

            if (BarrelObject == null)
            {
                GameObject oil = null, barrel = null;
                foreach (ShipItem s in goods)
                {
                    if (s == null) continue;
                    SaveablePrefab sp = s.GetComponent<SaveablePrefab>();
                    if (sp == null) continue;
                    if (sp.prefabIndex == 223) oil = s.gameObject;
                    if (sp.prefabIndex == 10) barrel = s.gameObject;
                }
                if (oil == null || barrel == null)
                {
                    Note("ERROR: the templates (223, 10) are not in the goods list.");
                    return;
                }
                BuildBarrel(oil, barrel);
            }

            ShipItem mine = BarrelObject.GetComponent<ShipItem>();
            for (int i = 0; i < goods.Length; i++)
            {
                if (goods[i] == mine) return; // already in it
            }

            StringBuilder nulls = new StringBuilder();
            for (int i = 0; i < goods.Length; i++)
            {
                if (goods[i] == null) nulls.Append(i + " ");
            }
            Note("Goods list length " + goods.Length + ", empty slots: " + nulls);

            // The UI lists on 6 pages, ButtonCount buttons per page, and does not show slot 0.
            // Our rewritten ListCap() allows the whole array, so we search 1..(6*buttons).
            int visibleMax = Math.Min(goods.Length - 1, 6 * ButtonCount);
            int slot = -1;
            for (int i = 1; i <= visibleMax; i++)
            {
                if (goods[i] == null) { slot = i; break; }
            }

            StringBuilder dump = new StringBuilder();
            for (int i = 0; i < goods.Length; i++)
            {
                dump.Append(i).Append('=').Append(goods[i] == null ? "-" : goods[i].name).Append("; ");
            }
            Note("Goods list order (slot=name): " + dump);

            if (slot >= 0)
            {
                goods[slot] = mine;
                Note("The barrel went into slot " + slot + " of the goods list.");
            }
            else
            {
                Note("WARNING: no empty slot in the visible part of the goods list; the barrel does not appear in the list.");
            }
        }

        // ------------------------------------------------------------ test economy

        private static bool GameIsReady()
        {
            if (PrefabsDirectory.instance == null) return false;
            if (Port.ports == null) return false;
            for (int i = 0; i < Port.ports.Length; i++)
            {
                if (Port.ports[i] != null) return true;
            }
            return false;
        }

        private IEnumerator EconomyRoutine()
        {
            float waited = 0f;
            while (waited < 3600f)
            {
                yield return new WaitForSeconds(3f);
                waited += 3f;
                if (GameIsReady()) break;
            }
            if (!GameIsReady()) yield break;

            yield return new WaitForSeconds(10f);

            try { ApplyTestEconomy(); }
            catch (Exception e) { Note("ERROR in the test economy: " + e); }

            try { RefreshStalePriceReports(); }
            catch (Exception e) { Note("ERROR while refreshing the price reports: " + e); }

            try { WriteReport(); }
            catch (Exception e) { Logger.LogError("Error in the report: " + e); }
            if (Dev.Tools) ShopSurvey.Run("game start");

            // Second round: if a trader boat loaded later, fix that one too.
            yield return new WaitForSeconds(60f);
            try { RefreshStalePriceReports(); }
            catch (Exception e) { Note("ERROR while refreshing the price reports: " + e); }
            try { WriteReport(); }
            catch (Exception e) { Logger.LogError("Error in the report: " + e); }
        }

        // The ports' reports on each other's prices (PriceReport) are in the save and keep
        // lamp oil prices computed with the old base price. We recompute them with the current base price
        // (only good 45; the report's day is unchanged, so it gives no new information).
        private static void RefreshStalePriceReports()
        {
            IslandMarket[] byPort = new IslandMarket[64];
            IslandMarket[] all = UnityEngine.Object.FindObjectsOfType<IslandMarket>();
            foreach (IslandMarket m in all)
            {
                int p = m != null ? m.GetPortIndex() : -1;
                if (p >= 0 && p < byPort.Length) byPort[p] = m;
            }

            int fixedCount = 0;
            foreach (IslandMarket m in all)
            {
                if (m != null) fixedCount += RefreshReports(m.knownPrices, byPort);
            }
            fixedCount += RefreshReports(GameState.playerKnownPrices, byPort);

            // Trader boats carry reports too (loaded from the save, with old prices),
            // and on reaching a port they overwrite the local ones if theirs are from a later day.
            int boats = 0;
            foreach (TraderBoat b in UnityEngine.Object.FindObjectsOfType<TraderBoat>())
            {
                if (b == null) continue;
                fixedCount += RefreshReports(b.carriedPriceReports, byPort);
                boats++;
            }
            Note("Lamp oil price reports recomputed: " + fixedCount + " (including " + boats + " trader boats).");
        }

        private static int RefreshReports(PriceReport[] reports, IslandMarket[] byPort)
        {
            if (reports == null) return 0;
            int n = 0;
            for (int i = 0; i < reports.Length && i < byPort.Length; i++)
            {
                PriceReport r = reports[i];
                IslandMarket src = byPort[i];
                if (r == null || src == null) continue;
                if (src.currentSupply == null || src.currentSupply.Length <= BarrelGoodIndex) continue;
                if (r.buyPrices != null && r.buyPrices.Length > BarrelGoodIndex)
                    r.buyPrices[BarrelGoodIndex] = src.HasGood(BarrelGoodIndex) ? src.GetBuyPrice(BarrelGoodIndex) : 0;
                if (r.sellPrices != null && r.sellPrices.Length > BarrelGoodIndex)
                    r.sellPrices[BarrelGoodIndex] = src.GetSellPrice(BarrelGoodIndex);
                n++;
            }
            return n;
        }

        private static void ApplyTestEconomy()
        {
            int idx = CfgTestPort.Value;
            if (idx < 0) { Note("Test production is off ([Test] ProducerPortIndex2 = -1): only Cape Mercy produces lamp oil."); return; }
            if (BarrelObject == null) { Note("The barrel was not built, the test production is skipped."); return; }

            foreach (IslandMarket m in UnityEngine.Object.FindObjectsOfType<IslandMarket>())
            {
                if (m == null || m.GetPortIndex() != idx) continue;
                if (m.production == null || m.production.Length <= BarrelGoodIndex)
                {
                    Note("ERROR: the market of port " + idx + " is too short (" + (m.production == null ? -1 : m.production.Length) + ").");
                    return;
                }
                float before = m.production[BarrelGoodIndex];
                m.production[BarrelGoodIndex] = CfgTestProduction.Value;
                if (m.currentSupply != null && m.currentSupply.Length > BarrelGoodIndex && m.currentSupply[BarrelGoodIndex] <= 0f)
                {
                    m.currentSupply[BarrelGoodIndex] = CfgTestSupply.Value;
                }
                Note("Test production set: " + m.GetPortName() + " [" + idx + "], production " + before + " -> "
                    + CfgTestProduction.Value + ", stock " + (m.currentSupply != null ? m.currentSupply[BarrelGoodIndex].ToString() : "?"));
                return;
            }
            Note("ERROR: the market of port " + idx + " was not found.");
        }

        // ------------------------------------------------------------ spawning a barrel (test)

        private static void SpawnBarrelInFront()
        {
            if (BarrelObject == null || PrefabsDirectory.instance == null)
            {
                Note("The barrel is not available yet.");
                return;
            }
            Camera cam = MainCam;
            if (cam == null) { Note("The player's camera was not found."); return; }

            Vector3 pos = cam.transform.position + cam.transform.forward * 1.6f + Vector3.up * 0.3f;
            // The same way the Tamarack mod spawns its own items: at the root (not under shiftingWorld),
            // in the "bought" (sold) state, and registered for saving.
            GameObject spawned = UnityEngine.Object.Instantiate(
                PrefabsDirectory.instance.directory[BarrelItemIndex], pos, Quaternion.identity);
            spawned.name = PrefabsDirectory.instance.directory[BarrelItemIndex].name;
            ShipItem item = spawned.GetComponent<ShipItem>();
            if (item != null) item.sold = true;
            SaveablePrefab sp = spawned.GetComponent<SaveablePrefab>();
            if (sp != null) sp.RegisterToSave();
            Note("A lamp oil barrel was spawned (sold=" + (item != null && item.sold) + ", registered for saving=" + (sp != null) + ").");
        }

        // ------------------------------------------------------------ report

        private static void WriteReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Lamp Oil Island - report");
            sb.AppendLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();
            sb.AppendLine("== NOTES");
            foreach (string n in Notes) sb.AppendLine("  " + n);
            sb.AppendLine();

            sb.AppendLine("== STATE");
            PrefabsDirectory pd = PrefabsDirectory.instance;
            GameObject[] d = pd != null ? pd.directory : null;
            sb.AppendLine("  directory[215]: " + (d != null && d.Length > 215 && d[215] != null ? d[215].name : "empty"));
            sb.AppendLine("  shipItems[215]: " + (pd != null && pd.shipItems != null && pd.shipItems.Length > 215 && pd.shipItems[215] != null ? "present" : "MISSING"));
            sb.AppendLine("  GoodToItemIndex(45) = " + PrefabsDirectory.GoodToItemIndex(BarrelGoodIndex));
            if (BarrelObject != null)
            {
                ShipItem si = BarrelObject.GetComponent<ShipItem>();
                sb.AppendLine("  barrel: " + BarrelObject.name + "  ShipItem.name=" + si.name + "  value=" + si.value + "  mass=" + si.mass);
            }
            foreach (IslandMarket m in UnityEngine.Object.FindObjectsOfType<IslandMarket>())
            {
                if (m == null || m.production == null || m.production.Length <= BarrelGoodIndex) continue;
                int p = m.GetPortIndex();
                PriceReport known = GameState.playerKnownPrices != null && p >= 0 && p < GameState.playerKnownPrices.Length
                    ? GameState.playerKnownPrices[p] : null;
                sb.AppendLine("  market [" + p + "] " + m.GetPortName() + ": production[45]=" + m.production[BarrelGoodIndex]
                    + "  stock[45]=" + (m.currentSupply != null && m.currentSupply.Length > BarrelGoodIndex ? m.currentSupply[BarrelGoodIndex].ToString() : "?")
                    + "  | live price (no conversion): buy " + m.GetBuyPrice(BarrelGoodIndex) + ", sell " + m.GetSellPrice(BarrelGoodIndex)
                    + "  | player's report: " + (known != null && known.sellPrices != null && known.sellPrices.Length > BarrelGoodIndex
                        ? "buy " + known.buyPrices[BarrelGoodIndex] + ", sell " + known.sellPrices[BarrelGoodIndex] + ", day " + known.day
                        : "none"));
            }
            DebugMarketTracker dmt = DebugMarketTracker.instance;
            if (dmt != null)
            {
                sb.AppendLine("  market multipliers: softCap=" + DebugMarketTracker.goodsAmountSoftCap + "  positivePriceMult=" + dmt.positivePriceMult
                    + "  negativePriceMult=" + dmt.negativePriceMult + "  day=" + GameState.day);
            }

            string path = Path.Combine(Paths.BepInExRootPath, "LampOilIsland_report.txt");
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            Instance.Logger.LogInfo("DONE: the report is here: " + path);
        }
    }

    // We add the barrel BEFORE the item list starts, so it also gets into the cache.
    [HarmonyPatch(typeof(PrefabsDirectory), "Start")]
    internal static class PrefabsDirectoryStartPatch
    {
        private static void Prefix(PrefabsDirectory __instance)
        {
            try { Plugin.RegisterInDirectory(__instance); }
            catch (Exception e) { Plugin.Note("ERROR while extending the item list: " + e); }
            try { WreckChart.Register(__instance); }
            catch (Exception e) { Plugin.Note("chart ERROR while making the item: " + e); }
            try { SnowGlobe.Register(__instance); }
            catch (Exception e) { Plugin.Note("snow globe ERROR while making the item: " + e); }
            try { Thermometer.Register(__instance); }
            catch (Exception e) { Plugin.Note("thermometer ERROR while making the item: " + e); }
        }
    }

    // The trade UI's goods list. Awake only runs when the UI first opens,
    // so we ALSO check before the list is drawn (repeatable, never does anything twice).
    [HarmonyPatch(typeof(EconomyUIGoodsOrder), "Awake")]
    internal static class GoodsOrderAwakePatch
    {
        private static void Prefix(EconomyUIGoodsOrder __instance)
        {
            try { Plugin.RegisterInGoodsOrder(__instance); }
            catch (Exception e) { Plugin.Note("ERROR while extending the goods list: " + e); }
        }
    }

    [HarmonyPatch(typeof(EconomyUI), "RefreshGoodsList")]
    internal static class RefreshGoodsListPatch
    {
        private static void Prefix(EconomyUI __instance)
        {
            try
            {
                EconomyUIGoodsOrder order = Plugin.FGoodsOrder != null ? Plugin.FGoodsOrder.GetValue(__instance) as EconomyUIGoodsOrder : null;
                Array buttons = Plugin.FGoodsButtons != null ? Plugin.FGoodsButtons.GetValue(__instance) as Array : null;
                if (buttons != null && buttons.Length > 0) Plugin.ButtonCount = buttons.Length;
                if (order != null) Plugin.RegisterInGoodsOrder(order);
            }
            catch (Exception e) { Plugin.Note("ERROR while checking the goods list: " + e); }
        }

        // When drawing the list, the game cuts it at slot 63; we replace that number.
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int replaced = 0;
            MethodInfo cap = typeof(Plugin).GetMethod("ListCap", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.opcode == OpCodes.Ldc_I4_S && ins.operand != null && Convert.ToInt32(ins.operand) == 63)
                {
                    replaced++;
                    yield return new CodeInstruction(OpCodes.Call, cap);
                }
                else yield return ins;
            }
            Plugin.Note("The goods list cut-off was rewritten in " + replaced + " place(s) (1 is right).");
        }

        // If drawing the list fails for any reason, this writes what happened to the log.
        [HarmonyFinalizer]
        private static Exception Finalizer(Exception __exception)
        {
            if (__exception != null) Plugin.NoteOnce("ERROR while drawing the trade list: " + __exception);
            return __exception;
        }
    }
}
