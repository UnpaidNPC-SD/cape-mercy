using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The market hall's fittings (user: "furnish the market hall; use the king crab model too"). Frame = MarketHallPlan's house
    // frame: floor top y = 0, +z = the front (porch, the customers' aisle), the back wall's inner face z = -4.8, the end walls'
    // inner faces x = +-8.8, the stalls' low partitions at x -3 and +3 (faces +-0.1), counter line z -1.55..-0.9 (pushed back to the partitions' front end).
    // Three stalls, each with a long counter (top 1.0 m, the top kept mostly free for the trade), a 1 m gap at its OUTER end
    // for the NPC seller to walk through, 3.4 m of seller floor behind the counter and shelves / racks on the back wall:
    //   0  FISH MARKET (west):     two ice trays on the counter: a heap of red king crabs (KingCrabModel, decoration) and nine fish;
    //                              behind them salting corner, gutting table, hanging fish, crates, crab pot (FishStallGeom.cs).
    //                              Against the front wall opposite (user's F9): crates
    //                              of north fish and trout and a table with salt barrels. The fish on the tray, these
    //                              crates and the table's salt barrels are REAL items for sale (Sell / MarketShop, InnShop.cs).
    //   1  TOOLS & NAVIGATION (middle): oakum, buckets, knife, hammer, axe, a spyglass, compasses, a quadrant, a chronometer;
    //                              behind them the clothes corner (ClothesCorner, InuitStallGeom.cs)
    //   2  LIGHT & OIL (east):     lamp oil bottles, small and big oil lanterns, two crates of candles, lamp hangers, thermometers;
    //                              behind them the lantern workshop (LampWorkshop, LampStallGeom.cs)
    // THE RULE (user, 2026-12-15): what stands BEHIND the counters is decoration only; what lies ON the counters (but the crabs) and
    // the crates and barrels in the customers' aisle are real items for sale. No lights but oil lanterns, not even as decoration;
    // candles only by the crate, on the oil counter.
    // Shelves stop at 2.3 m (the high back windows start at 2.5). Kept free: the three seller gaps, the seller strips behind the
    // counters, the middle of the customers' aisle, the doors and the fireplace's front (the aisle's goods stand along the walls).
    // For the Economy thread (NPC sellers, anchors in the hall frame; MarketToIsland turns them into island-local points):
    // MarketCounterTopLocal(stall), MarketSellerLocal(stall), stall 0 fish / 1 tools / 2 firewood & oil.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgMarketProps, _cfgMarketCrabs;
        private static ConfigEntry<float> _cfgMarketCrabScale;

        private static void BindMarketPropsConfig(ConfigFile cfg)
        {
            _cfgMarketProps = cfg.Bind("MarketHall", "Props", true,
                "The stalls' fittings: counters with room behind them for the sellers, shelves, racks, goods (independent of [Buildings] Furniture).");
            _cfgMarketCrabs = cfg.Bind("MarketHall", "KingCrabs", true, "Three red king crabs on an ice tray on the fish stall's counter.");
            _cfgMarketCrabScale = cfg.Bind("MarketHall", "KingCrabScale", 0.6f,
                "Size of the market king crabs (1 = a big male: shell ~24 cm, legs ~1.1 m across; 0.6 fits the counter's tray).");
        }

        // the hall's inner faces (house frame) and the counter line
        private const float MkInX = 8.8f, MkInZ = 4.8f;
        private const float MkCz = -1.225f, MkCD = 0.65f, MkTop = 1.0f;   // counter centre z: front edge -0.9 (= the partitions' front end)
        private const float MkShD = 0.5f, MkShTop = 2.3f;
        // the three counters (x from .. to); the seller's gap lies at the stall's OUTER end, the other end meets the partition
        private static readonly float[] MkC0 = { -7.75f, -2.9f, 3.1f };
        private static readonly float[] MkC1 = { -3.1f, 1.95f, 7.75f };
        // the top level is the high one: the oil lanterns (0.51 and 0.56 m) stand there
        private static readonly float[] MkLevels = { 0.12f, 0.62f, 1.12f, 1.64f };

        internal static Vector3 MarketCounterTopLocal(int stall)
        {
            stall = Mathf.Clamp(stall, 0, 2);
            return new Vector3((MkC0[stall] + MkC1[stall]) * 0.5f, MkTop, MkCz);
        }

        internal static Vector3 MarketSellerLocal(int stall)
        {
            stall = Mathf.Clamp(stall, 0, 2);
            return new Vector3((MkC0[stall] + MkC1[stall]) * 0.5f, 0f, MkCz - MkCD * 0.5f - 0.6f);
        }

        internal static Vector3 MarketToIsland(Vector3 local)
        {
            return new Vector3(_cfgMarketX.Value, _cfgMarketFloor.Value, _cfgMarketZ.Value) + Quaternion.Euler(0f, _cfgMarketBearing.Value, 0f) * local;
        }

        // ---- state of one build (the helpers below share it)
        private static List<Placed> _mkDone;
        private static List<Bounds> _mkBays;
        private static int _mkN, _mkCrabs;
        private static string _mkMissing;
        private static Dictionary<string, Kind> _mkKinds;
        private static Material _mMarketIce;

        private static Kind MkKind(string key)
        {
            Kind k;
            if (!_mkKinds.TryGetValue(key, out k)) { k = ItemKind(key); _mkKinds[key] = k; }
            return k;
        }

        private static Bounds Put(string key, Quaternion q, Vector3 p, bool solid, string on)
        {
            return PutItem(_mkDone, MkKind(key), q, p, solid, true, on, ref _mkN, ref _mkMissing, key);
        }

        private static string MarketFittings()
        {
            if (_cfgMarketProps == null || !_cfgMarketProps.Value) return "";
            if (PrefabsDirectory.instance == null) return "; fittings: the game's item list was not ready";
            Gather();   // the two fish kinds (north fish, trout)
            _mkDone = new List<Placed>(); _mkBays = new List<Bounds>(); _mkKinds = new Dictionary<string, Kind>();
            _mkN = 0; _mkCrabs = 0; _mkMissing = "";

            _mkSale.Clear();
            FishStall();
            FishAisle();
            ToolStall();
            OilStall();
            AisleGoods();
            _b.Flush(_root);
            string shop = MarketShop();

            // the seller gaps (z -2.3..-0.1), and the strip behind each counter where the seller works
            var keepFree = new List<KeyValuePair<string, Bounds>>();
            string[] names = { "fish market", "tools & gear stall", "firewood & oil stall" };
            float[] gx0 = { -MkInX, MkC1[1], MkC1[2] }, gx1 = { MkC0[0], 2.9f, MkInX };
            for (int s = 0; s < 3; s++)
            {
                keepFree.Add(new KeyValuePair<string, Bounds>("the " + names[s] + " seller's way in",
                    new Bounds(new Vector3((gx0[s] + gx1[s]) * 0.5f, 1f, -1.2f), new Vector3(gx1[s] - gx0[s] - 0.1f, 2f, 2.2f))));
                keepFree.Add(new KeyValuePair<string, Bounds>("the seller's floor behind the " + names[s] + " counter",
                    new Bounds(new Vector3((MkC0[s] + MkC1[s]) * 0.5f, 1f, MkCz - MkCD * 0.5f - 0.35f), new Vector3(MkC1[s] - MkC0[s] - 0.1f, 2f, 0.6f))));
            }
            keepFree.Add(new KeyValuePair<string, Bounds>("the front door's way", new Bounds(new Vector3(0f, 1f, 3.9f), new Vector3(2f, 2f, 1.8f))));
            foreach (int sx in new[] { -1, 1 })
                keepFree.Add(new KeyValuePair<string, Bounds>(sx < 0 ? "the west door's way" : "the east door's way", new Bounds(new Vector3(sx * 7.9f, 1f, 2.5f), new Vector3(1.8f, 2f, 1f))));
            keepFree.Add(new KeyValuePair<string, Bounds>("the fireplace and its hearth", new Bounds(new Vector3((float)MarketHallPlan.FireX, 1f, 3.9f), new Vector3((float)MarketHallPlan.FireW + 0.3f, 2f, 1.8f))));
            string missing = _mkMissing.Length > 0 ? "; NOT FOUND: " + _mkMissing : "";
            return "; fittings: 3 stall counters (sellers' gaps at the outer ends), clothes corner, lantern workshop, " + _mkN + " game props, " + _mkCrabs + " king crab(s)" + shop + missing
                   + "; fittings check: " + CheckRoomFittings(_mkDone, -MkInX, MkInX, MkInZ, keepFree.ToArray(), _mkBays);
        }

        // ------------------------------------------------------------ the parts every stall shares

        // A shop counter x0..x1 (panelled front to the customers, ends + two dividers, a shelf and the bottom on the seller's
        // side, collider). Top 1.0 m, 0.12 m overhang to the customers.
        private static void MarketCounter(float x0, float x1, string name)
        {
            float cx = (x0 + x1) * 0.5f, cl = x1 - x0, zf = MkCz + MkCD * 0.5f;
            Box(_mTimber, new Vector3(cx, MkTop - 0.025f, MkCz + 0.06f), new Vector3(cl + 0.04f, 0.05f, MkCD + 0.12f), false, 1f);       // top
            Box(_mTimber, new Vector3(cx, (MkTop - 0.05f) * 0.5f, zf - 0.02f), new Vector3(cl, MkTop - 0.05f, 0.04f), false, 1f);       // front panel
            Box(_mTimber, new Vector3(cx, 0.06f, zf + 0.01f), new Vector3(cl + 0.04f, 0.12f, 0.06f), false, 1f);                         // kick board
            foreach (float ex in new[] { x0 + 0.02f, x1 - 0.02f, cx - cl / 6f, cx + cl / 6f })
                Box(_mTimber, new Vector3(ex, (MkTop - 0.05f) * 0.5f, MkCz), new Vector3(0.04f, MkTop - 0.05f, MkCD), false, 1f);       // ends + 2 dividers
            Box(_mTimber, new Vector3(cx, 0.06f, MkCz), new Vector3(cl - 0.04f, 0.03f, MkCD - 0.04f), false, 1f);                        // bottom
            Box(_mTimber, new Vector3(cx, 0.5f, MkCz), new Vector3(cl - 0.04f, 0.03f, MkCD - 0.04f), false, 1f);                         // shelf
            Box(_mTimber, new Vector3(cx, MkTop - 0.12f, zf + 0.01f), new Vector3(cl, 0.08f, 0.03f), false, 1f);                         // rail on the front
            for (int k = 0; k <= 6; k++)
                Box(_mTimber, new Vector3(x0 + 0.04f + k * (cl - 0.08f) / 6f, (MkTop - 0.16f + 0.12f) * 0.5f, zf + 0.01f), new Vector3(0.07f, MkTop - 0.28f, 0.03f), false, 1f);
            Vector3 size = new Vector3(cl + 0.04f, MkTop, MkCD + 0.12f), mid = new Vector3(cx, MkTop * 0.5f, MkCz + 0.06f);
            Solid(Matrix4x4.identity, mid, size);
            _mkDone.Add(new Placed { name = name, b = new Bounds(mid, size), inside = true, on = "" });
        }

        // A tall open shelf on the back wall: sides + dividers, boards at MkLevels, a back panel, a top board. Returns per level
        // the free space of every bay (from the board's top to the next board's bottom, from the back panel to the front edge).
        private static List<Bounds>[] MarketShelf(float x0, float x1, int nBays)
        {
            const float Side = 0.04f, Board = 0.03f, Back = 0.02f;
            float zc = -MkInZ + MkShD * 0.5f, xc = (x0 + x1) * 0.5f, w = x1 - x0, top = MkShTop;
            Box(_mTimber, new Vector3(xc, top * 0.5f, -MkInZ + Back * 0.5f), new Vector3(w, top, Back), false, 1f);                       // back panel
            float pitch = (w - Side) / nBays;
            for (int k = 0; k <= nBays; k++)
                Box(_mTimber, new Vector3(x0 + Side * 0.5f + k * pitch, top * 0.5f, zc), new Vector3(Side, top, MkShD), false, 1f);      // sides + dividers
            foreach (float y in MkLevels)
                Box(_mTimber, new Vector3(xc, y, zc), new Vector3(w - Side, Board, MkShD - 0.02f), false, 1f);                           // boards
            Box(_mTimber, new Vector3(xc, top + 0.02f, zc + 0.02f), new Vector3(w + 0.06f, 0.04f, MkShD + 0.04f), false, 1f);           // top board
            Box(_mTimber, new Vector3(xc, 0.05f, -MkInZ + MkShD - 0.01f), new Vector3(w - Side, 0.1f, 0.02f), false, 1f);                // kick board
            Solid(Matrix4x4.identity, new Vector3(xc, top * 0.5f, zc), new Vector3(w, top, MkShD));
            _mkDone.Add(new Placed { name = "stall shelf", b = new Bounds(new Vector3(xc, (top + 0.04f) * 0.5f, zc), new Vector3(w, top + 0.04f, MkShD)), inside = true, on = "" });

            var rows = new List<Bounds>[MkLevels.Length];
            for (int l = 0; l < MkLevels.Length; l++)
            {
                rows[l] = new List<Bounds>();
                float yb = MkLevels[l] + Board * 0.5f, yt = (l + 1 < MkLevels.Length ? MkLevels[l + 1] : top) - Board * 0.5f;
                for (int k = 0; k < nBays; k++)
                {
                    float bx0 = x0 + Side + k * pitch, bx1 = x0 + (k + 1) * pitch;
                    var b = new Bounds(new Vector3((bx0 + bx1) * 0.5f, (yb + yt) * 0.5f, (-MkInZ + Back - MkInZ + MkShD) * 0.5f), new Vector3(bx1 - bx0, yt - yb, MkShD - Back));
                    rows[l].Add(b);
                    _mkBays.Add(b);
                }
            }
            return rows;
        }

        private static void Row(List<Bounds> row, params string[] keys)
        {
            var kinds = new Kind[keys.Length];
            for (int i = 0; i < keys.Length; i++) kinds[i] = MkKind(keys[i]);
            FillRow(_mkDone, row, kinds, keys, ref _mkN, ref _mkMissing);
        }

        // ------------------------------------------------------------ 0  fish market (west)

        private static void FishStall()
        {
            MarketCounter(MkC0[0], MkC1[0], "fish counter");

            // ---- two ice trays on the counter: crabs (west, decoration only) and fish (east, for sale)
            List<Kind> fish = DryFish();
            IceTray(CrabTrayX, TrayL, "crab ice tray");
            IceTray(FishTrayX, TrayL, "fish ice tray");
            CrowdCrabs();
            InuitOutfit.Still(_root, "broken ice", InuitOutfitGeom.BuildFishIce(), true);

            // ---- behind it (decoration) and the fish on the ice (for sale): laid out by hand in FishStallGeom.cs
            Boards(InuitOutfitGeom.FishBoards());
            float x0 = InuitOutfitGeom.FtX0, x1 = InuitOutfitGeom.FtX1;
            MkBlock("gutting table", new Vector3((x0 + x1) * 0.5f, InuitOutfitGeom.FtH * 0.5f, InuitOutfitGeom.FtZ), new Vector3(x1 - x0, InuitOutfitGeom.FtH, InuitOutfitGeom.FtD), "");
            MkBlock("salt tub", new Vector3(InuitOutfitGeom.TubX, InuitOutfitGeom.TubH * 0.5f, InuitOutfitGeom.TubZ), new Vector3(InuitOutfitGeom.TubR * 2f, InuitOutfitGeom.TubH, InuitOutfitGeom.TubR * 2f), "");
            Bounds bb = PlaceProps(InuitOutfitGeom.FishStallProps(), null);
            InuitOutfit.Still(_root, "fish stall", InuitOutfitGeom.BuildFishStall());

            // an old crab pot with its rope and buoy in the outer corner (its bounds: the pot itself, the rope lies on the floor)
            SmallModelMaterials();
            TriModel(_root, "market crab pot", CrabTrapModel.Build(new TrapOptions()), new Vector3(InuitOutfitGeom.PotX, 0f, InuitOutfitGeom.PotZ), Quaternion.Euler(0f, 90f, 0f), SmallMat, SmallTile, true);
            MkBlock("crab pot", new Vector3(InuitOutfitGeom.PotX, (float)CrabTrapModel.H * 0.5f, InuitOutfitGeom.PotZ), new Vector3((float)CrabTrapModel.W, (float)CrabTrapModel.H, (float)CrabTrapModel.L), "");

            // ---- two fish in the basket (the last of the props) on the corner crates
            if (MkKind("basket a") != null)
                for (int j = 0; j < 2 && fish.Count > 0; j++)
                {
                    Kind f = fish[j % fish.Count];
                    Vector3 off = Quaternion.Euler(0f, -6f, 0f) * new Vector3(j == 0 ? -0.04f : 0.05f, 0f, j == 0 ? -0.14f : 0.14f);
                    PutItem(_mkDone, f, Quaternion.Euler(0f, -6f + (j == 0 ? 4f : 176f), 0f) * LayFlat(f.b),
                            new Vector3(bb.center.x + off.x, bb.min.y + _cfgFishBasketFloor.Value + j * 0.02f, bb.center.z + off.z), false, true, "basket", ref _mkN, ref _mkMissing, "fish");
                }
        }

        // places a hand-made list of game props (small = the key used for the small oil lantern); returns the last one's bounds
        private static Bounds PlaceProps(List<InuitOutfitGeom.StallProp> list, string small)
        {
            var last = new Bounds();
            foreach (InuitOutfitGeom.StallProp p in list)
            {
                string key = small != null && p.key == "lantern m" ? small : p.key;
                Kind k = MkKind(key);
                if (k == null) { MkMiss(key); continue; }
                Quaternion q = Quaternion.Euler(0f, p.yaw, 0f);
                bool top = false;
                switch (p.pose)
                {
                    case InuitOutfitGeom.Pose.Flat: q = q * LayFlat(k.b); break;
                    case InuitOutfitGeom.Pose.Barrel: q = q * Quaternion.Euler(90f, 0f, 0f); break;
                    case InuitOutfitGeom.Pose.Hang: top = true; break;
                    case InuitOutfitGeom.Pose.Tail: q = q * Quaternion.Euler(0f, 0f, -90f); top = true; break;
                    // user 2026-12-18: the belly to the customers
                    case InuitOutfitGeom.Pose.Tray: q = q * Quaternion.Euler(InuitOutfitGeom.TrayTilt, 0f, 0f) * Quaternion.Euler(0f, 180f, 0f) * LayFlat(k.b); break;
                }
                var at = new Vector3(p.at.x, top ? p.at.y - RotBounds(k, q).size.y : p.at.y, p.at.z);
                last = p.on == "sale" ? Sell(k, q, at, false, "tray") : Put(key, q, at, p.on.Length == 0 && key != "bucket" || key == "crate of firewood", p.on);
            }
            return last;
        }

        // ---- the two ice trays (counter x -7.75..-3.1): crabs west, fish east, a 0.2 m gap between them
        private const float TrayL = 2.1f, TrayD = 0.68f, CrabTrayX = -6.6f, FishTrayX = -4.2f;
        private static float TrayZ { get { return MkCz + 0.06f; } }
        private static float IceTop { get { return MkTop + 0.08f; } }

        private static void IceTray(float x, float len, string name)
        {
            float tz = TrayZ, top = MkTop;
            if (_mMarketIce == null) _mMarketIce = Lighthouse.Plain("market ice", new Color(0.78f, 0.88f, 0.93f), 0f, 0.6f);
            Box(_mTimber, new Vector3(x, top + 0.02f, tz), new Vector3(len, 0.04f, TrayD), false, 1f);                                      // base
            foreach (int s in new[] { -1, 1 })
            {
                Box(_mTimber, new Vector3(x + s * (len * 0.5f - 0.02f), top + 0.06f, tz), new Vector3(0.04f, 0.1f, TrayD), false, 1f);       // ends
                Box(_mTimber, new Vector3(x, top + 0.06f, tz + s * (TrayD * 0.5f - 0.02f)), new Vector3(len, 0.1f, 0.04f), false, 1f);       // sides
            }
            Box(_mMarketIce, new Vector3(x, top + 0.06f, tz), new Vector3(len - 0.08f, 0.04f, TrayD - 0.08f), false, 1f);                  // the ice
            Solid(Matrix4x4.identity, new Vector3(x, top + 0.04f, tz), new Vector3(len, 0.08f, TrayD));   // a bought fish put back lies on the ice
        }

        // Decoration only: a loose heap of red king crabs on the west tray (places: InuitOutfitGeom.Crabs).
        private static void CrowdCrabs()
        {
            if (!_cfgMarketCrabs.Value) return;
            SmallModelMaterials();
            List<BoatTri> crab = KingCrabModel.Build(1.0);                 // built at size 1, scaled below
            float s = Mathf.Clamp(_cfgMarketCrabScale.Value, 0.2f, 0.8f) * InuitOutfitGeom.CrabFit;
            foreach (InuitOutfitGeom.Crab c in InuitOutfitGeom.Crabs)
            {
                GameObject g = TriModel(_root, "market king crab " + (_mkCrabs + 1), crab, new Vector3(CrabTrayX + c.x, IceTop + c.y, TrayZ + c.z),
                                        Quaternion.Euler(0f, c.yaw, 0f) * Quaternion.Euler(0f, 0f, -c.tilt), SmallMat, SmallTile, true);
                g.transform.localScale = Vector3.one * (s * c.size);
                _mkCrabs++;
            }
        }

        // ------------------------------------------------------------ the fish market's goods for sale (real items, like the inn's bar)

        private const string NorthKey = "north fish (m)", TroutKey = "trout (m)", SalmonKey = "salmon (e)";
        private static readonly List<ShopItemSpawner> _mkSale = new List<ShopItemSpawner>();

        // The game prices bulk goods (and books everything with a Good component) in the port's market by good index: the item index, minus
        // 170 above 200. Real goods are the items 1..30 and 201..234; a bulk item without such a slot would throw on every look at it.
        private static bool SafeToSell(Kind k)
        {
            var it = k.src.GetComponent<ShipItem>();
            var sp = k.src.GetComponent<SaveablePrefab>();
            if (it == null || sp == null) return false;
            int i = sp.prefabIndex;
            return (i >= 1 && i <= 30) || (i >= 201 && i <= 234) || !(it.IsBulk() || k.src.GetComponent<Good>() != null);
        }

        // Goods on a counter x0..x1, in columns from x0 on. A column = rows from the seller's side to the customers' side, a row = item
        // keys side by side. Real sizes decide: the spare length goes between the columns (at most MaxGap), a column that no longer
        // fits is left out and noted. OnCounter says how a thing lies.
        private static void CounterGoods(float x0, float x1, params string[][][] cols)
        {
            const float Gap = 0.04f, MinGap = 0.05f, MaxGap = 0.3f, Edge = 0.03f, Depth = 0.74f;
            float zc = MkCz + 0.06f, room = x1 - x0 - 2f * Edge, used = 0f;
            var w = new List<float>(); var d = new List<float>(); var take = new List<string[][]>();
            foreach (string[][] col in cols)
            {
                float cw = 0f, cd = -Gap;
                foreach (string[] row in col)
                {
                    float rw = -Gap, rd = 0f;
                    foreach (string key in row)
                    {
                        Kind k = MkKind(key);
                        if (k == null) { MkMiss(key); continue; }
                        Vector3 size = RotBounds(k, OnCounter(key, k)).size;
                        rw += size.x + Gap; rd = Mathf.Max(rd, size.z);
                    }
                    cw = Mathf.Max(cw, rw); cd += rd + Gap;
                }
                if (cw <= 0f) continue;
                if (cd > Depth || used + cw + take.Count * MinGap > room)
                {
                    Plugin.Note("Market shop: no room on the counter for '" + string.Join(", ", col[0]) + "' (" + cw.ToString("F2") + " x " + cd.ToString("F2") + " m).");
                    continue;
                }
                take.Add(col); w.Add(cw); d.Add(cd); used += cw;
            }
            if (take.Count == 0) return;
            float gap = take.Count > 1 ? Mathf.Min(MaxGap, (room - used) / (take.Count - 1)) : 0f;
            float x = (x0 + x1) * 0.5f - (used + gap * (take.Count - 1)) * 0.5f;
            for (int c = 0; c < take.Count; c++)
            {
                float z = zc - d[c] * 0.5f;
                foreach (string[] row in take[c])
                {
                    var kinds = new List<Kind>(); var rots = new List<Quaternion>(); var sizes = new List<Vector3>();
                    float rw = 0f, rd = 0f;
                    foreach (string key in row)
                    {
                        Kind k = MkKind(key);
                        if (k == null) continue;
                        Quaternion q = OnCounter(key, k);
                        Vector3 size = RotBounds(k, q).size;
                        kinds.Add(k); rots.Add(q); sizes.Add(size); rw += size.x; rd = Mathf.Max(rd, size.z);
                    }
                    float air = (w[c] - rw) / (kinds.Count + 1), ix = x;
                    if (kinds.Count > 1 && air < Gap) air = (w[c] - rw) / (kinds.Count - 1); else ix += air;
                    for (int i = 0; i < kinds.Count; i++)
                    {
                        Sell(kinds[i], rots[i], new Vector3(ix + sizes[i].x * 0.5f, MkTop, z + rd * 0.5f), false, "counter");
                        ix += sizes[i].x + air;
                    }
                    z += rd + Gap;
                }
                x += w[c] + gap;
            }
        }

        // how an item lies on a counter
        private static Quaternion OnCounter(string key, Kind k)
        {
            switch (key)
            {
                case "axe": case "hammer": case "slicing knife m": case "spyglass tiny": case "lamp hanger generic": return LayFlat(k.b);
                case "quadrant": return Quaternion.Euler(0f, 90f, 0f) * LayFlat(k.b);   // its short side along the counter
                case Thermometer.KeyC: case Thermometer.KeyF: return Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(90f, 0f, 0f);   // on its back, readable for the customers
                default: return Quaternion.Euler(0f, 180f, 0f);   // the front (label) side of the item looks to +z, the customers
            }
        }

        // a real item for sale: its bottom (or its top, when hanging) at pos.y, its middle at pos.x/z
        private static Bounds Sell(Kind k, Quaternion q, Vector3 pos, bool hang, string on)
        {
            Bounds rb = RotBounds(k, q);
            Vector3 at = pos - new Vector3(rb.center.x, hang ? rb.max.y : rb.min.y, rb.center.z);
            if (!SafeToSell(k))
            {
                Plugin.Note("Market shop: '" + k.name + "' has no price in the port's market, it stays decoration.");
                PropAt(k, q, pos, hang, on.Length == 0);
            }
            else _mkSale.Add(SaleSlot(k, PropKey(k.name), at, q));
            var b = new Bounds(at + rb.center, rb.size);
            _mkDone.Add(new Placed { name = PropKey(k.name) + " (for sale)", b = b, inside = true, on = on });
            return b;
        }

        // The user's F9 (hall -5.8, 3.4): against the front wall by windows 1 and 2, across the aisle from the fish counter: a table
        // with salt barrels on the pier between the windows, two crates of north fish west of it, two of trout east of it. The
        // crates stand one high (0.71 m), under the window sills (1.0 m); the end door's way (z 2..3) stays free.
        private static void FishAisle()
        {
            const float TX = -5.63f, TL = 1.7f, TW = 0.7f, TH = 0.75f;
            float tz = MkInZ - TW * 0.5f - 0.03f;
            Box(_mTimber, new Vector3(TX, TH - 0.03f, tz), new Vector3(TL, 0.06f, TW), false, 1f);                                          // top
            foreach (int sx in new[] { -1, 1 })
            {
                foreach (int sz in new[] { -1, 1 })
                    Box(_mTimber, new Vector3(TX + sx * (TL * 0.5f - 0.1f), (TH - 0.06f) * 0.5f, tz + sz * (TW * 0.5f - 0.1f)), new Vector3(0.09f, TH - 0.06f, 0.09f), false, 1f);
                Box(_mTimber, new Vector3(TX + sx * (TL * 0.5f - 0.1f), 0.2f, tz), new Vector3(0.06f, 0.08f, TW - 0.2f), false, 1f);       // foot rails
            }
            foreach (int sz in new[] { -1, 1 })
                Box(_mTimber, new Vector3(TX, TH - 0.12f, tz + sz * (TW * 0.5f - 0.08f)), new Vector3(TL - 0.2f, 0.12f, 0.03f), false, 1f); // aprons
            Solid(Matrix4x4.identity, new Vector3(TX, TH * 0.5f, tz), new Vector3(TL, TH, TW));
            _mkDone.Add(new Placed { name = "salt table", b = new Bounds(new Vector3(TX, TH * 0.5f, tz), new Vector3(TL, TH, TW)), inside = true, on = "" });

            Kind salt = MkKind("salt barrel");
            if (salt == null) MkMiss("salt barrel");
            else for (int i = -1; i <= 1; i++) Sell(salt, Quaternion.identity, new Vector3(TX + i * 0.52f, TH, tz), false, "table");

            Quaternion turn = Quaternion.Euler(0f, 90f, 0f);                 // the crate's short side along the wall
            AisleCrates("crate north fish (m)", turn, TX - TL * 0.5f - 0.1f, -1, 1);
            AisleCrates("crate salmon (e)", turn, TX - TL * 0.5f - 0.1f - 1.03f - 0.06f, -1, 1);
            AisleCrates("crate trout (m)", turn, TX + TL * 0.5f + 0.1f, 1, 2);
        }

        // two crates side by side along the front wall, from x outwards in direction dir
        private static void AisleCrates(string key, Quaternion q, float x, int dir, int count)
        {
            Kind k = MkKind(key);
            if (k == null) { MkMiss(key); return; }
            Bounds rb = RotBounds(k, q);
            for (int i = 0; i < count; i++)
                Sell(k, q, new Vector3(x + dir * (rb.size.x * 0.5f + i * (rb.size.x + 0.06f)), 0f, MkInZ - rb.size.z * 0.5f - 0.05f), false, "");
        }

        private static void MkMiss(string key)
        {
            if (!_mkMissing.Contains(key)) _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + key;
        }

        // The aisle's other goods (user's plan, 2026-12-15), along the walls. The open door leaves lie flat against the walls (the front
        // door's x +-1..1.95, the end doors' z 1.05..2): the goods stand clear of them or a hand in front of them.
        private static void AisleGoods()
        {
            Quaternion none = Quaternion.identity, lean = Quaternion.Euler(9f, 0f, 0f);   // the top towards the front wall (+z)
            const float Off = 0.09f;
            AisleOne("barrel rum", none, -1.97f, MkInZ, Off);
            // the end walls, between the seller's gap and the open leaf: water by the fish, the island's lamp oil by the oil counter
            foreach (int sx in new[] { -1, 1 })
            {
                string key = sx < 0 ? "barrel water" : "(45) lamp oil barrel";
                Kind k = MkKind(key);
                if (k == null) { MkMiss(key); continue; }
                Sell(k, none, new Vector3(sx * (MkInX - RotBounds(k, none).size.x * 0.5f - 0.03f), 0f, 0.47f), false, "");
            }
            // between the front door and the fireplace
            AisleOne("oar", lean, 1.42f, MkInZ, Off);
            AisleOne("oar", lean, 1.78f, MkInZ, Off);
            AisleOne("chip log e", lean, 2.2f, MkInZ, 0.02f);
            AisleOne("barrel beer", none, 2.93f, MkInZ, 0.04f);
            AisleOne("barrel beer", none, 2.93f, MkInZ, 1.1f);      // a second one in front of it (user, 2026-12-20: one sells out)
            AisleStack("crate of fishing hooks", 4.07f);
            // beside the fireplace, under window 4
            AisleStack("crate of firewood", 7.09f);
            AisleStack("crate of firewood", 8.2f);
        }

        private static void AisleOne(string key, Quaternion q, float x, float wall, float off)
        {
            Kind k = MkKind(key);
            if (k == null) { MkMiss(key); return; }
            Sell(k, q, new Vector3(x, 0f, wall - RotBounds(k, q).size.z * 0.5f - off), false, "");
        }

        // two crates on each other against the front wall
        private static void AisleStack(string key, float x)
        {
            Kind k = MkKind(key);
            if (k == null) { MkMiss(key); return; }
            Vector3 size = RotBounds(k, Quaternion.identity).size;
            for (int h = 0; h < 2; h++)
                Sell(k, Quaternion.identity, new Vector3(x, h * size.y, MkInZ - size.z * 0.5f - 0.05f), false, h == 0 ? "" : "crate");
        }

        // the shop: one area and one keeper per stall (the hall split at the partitions), so the buy / sell window opens at the
        // stall's own seller. An unsold item carried out of its stall's area flies back.
        private static string MarketShop()
        {
            if (_mkSale.Count == 0) return "";
            try
            {
                float[] edge = { -MkInX, -3f, 3f, MkInX };
                string[] names = { "fish", "tools", "light" };
                string[] sellers = { "zw_merch_dc3", "BOAT NPC dhow small", "rs_merchant_fa" };
                for (int i = 0; i < 3; i++)
                {
                    float x0 = i == 0 ? edge[i] : edge[i] + 0.02f, x1 = i == 2 ? edge[i + 1] : edge[i + 1] - 0.02f;
                    var spawners = _mkSale.FindAll(sp => sp.transform.localPosition.x >= edge[i] && sp.transform.localPosition.x < edge[i + 1]);
                    var area = new Bounds(); area.SetMinMax(new Vector3(x0, 0f, -MkInZ), new Vector3(x1, 2.4f, MkInZ));
                    // over the counter top, so a customer can hold an item to the seller
                    var keeper = new Bounds(); keeper.SetMinMax(new Vector3(MkC0[i], 0.9f, -2.6f), new Vector3(MkC1[i], 2f, MkCz + MkCD * 0.5f + 0.1f));
                    GameObject stall = ShopCounter("market " + names[i], "Market shop (" + names[i] + ")", area, keeper, MarketSellerLocal(i), spawners);
                    ShopHours(stall, AddNpc("market " + names[i], sellers[i], MarketSellerLocal(i), 0f));   // a heated hall: no breath
                }
                return "; shop: " + _mkSale.Count + " items for sale";
            }
            catch (System.Exception e)
            {
                Plugin.Note("ERROR: the market hall shop was not created: " + e);
                return "; shop: FAILED (" + e.Message + ")";
            }
        }

        // ------------------------------------------------------------ 1  tools & gear (middle)

        private static void ToolStall()
        {
            Quaternion none = Quaternion.identity;
            MarketCounter(MkC0[1], MkC1[1], "tools counter");
            // ---- on the counter, for sale: tools, then navigation (the chronometer last: it goes first when there is no room)
            CounterGoods(MkC0[1], MkC1[1],
                new[] { new[] { "oakum" } }, new[] { new[] { "oakum" } },
                new[] { new[] { "bucket" }, new[] { "bucket" } },
                new[] { new[] { "axe" }, new[] { "hammer" }, new[] { "slicing knife m" } },
                new[] { new[] { "spyglass tiny" }, new[] { "compass m", "compass m", "compass m", "sun compass a" } },
                new[] { new[] { "quadrant" } },
                new[] { new[] { "chronometer m" } });

            ClothesCorner();
        }

        // Behind the middle counter (decoration): the clothes corner, laid out by hand in InuitStallGeom.cs (no even rows: the user found
        // them artificial, 2026-12-22). Here its timber, colliders and the few game props that stand in it.
        private static void ClothesCorner()
        {
            Boards(InuitOutfitGeom.StallBoards());

            float sx0 = InuitOutfitGeom.ShX0, sx1 = InuitOutfitGeom.ShX1, sd = InuitOutfitGeom.ShD, top = InuitOutfitGeom.ShTop + 0.04f;
            MkBlock("clothes shelf", new Vector3((sx0 + sx1) * 0.5f, top * 0.5f, -MkInZ + sd * 0.5f), new Vector3(sx1 - sx0, top, sd), "");
            float rx0 = InuitOutfitGeom.RailX0, rx1 = InuitOutfitGeom.RailX1;
            MkBlock("clothes rail", new Vector3((rx0 + rx1) * 0.5f, 0.95f, InuitOutfitGeom.RailZ), new Vector3(rx1 - rx0 + 0.06f, 1.9f, 0.62f), "");

            // the lowest shelf: oakum in the middle bay, a bucket in the narrow one
            StallBays(InuitOutfitGeom.ShDivs);
            float y0 = InuitOutfitGeom.ShLevels[0] + 0.015f, zm = -MkInZ + 0.02f + (sd - 0.02f) * 0.5f;
            Put("oakum", Quaternion.identity, new Vector3(1.86f, y0, zm), false, "shelf");
            Put("bucket", Quaternion.Euler(0f, 90f, 0f), new Vector3(2.47f, y0, zm + 0.03f), false, "shelf");

            // between them, under the window: a bin with rolls standing in it, two oars leaning at the wall, a coil of rope before them
            MkBlock("bin of rolls", new Vector3(InuitOutfitGeom.BinX, InuitOutfitGeom.BinH * 0.5f, InuitOutfitGeom.BinZ), new Vector3(InuitOutfitGeom.BinW + 0.04f, InuitOutfitGeom.BinH, InuitOutfitGeom.BinD), "");
            Kind oar = MkKind("oar");
            if (oar == null) MkMiss("oar");
            else
                for (int k = 0; k < 2; k++)
                {
                    Quaternion lean = Quaternion.Euler(-9f, 0f, k == 0 ? -3f : -1.5f);       // the top towards the back wall (-z)
                    Put("oar", lean, new Vector3(k == 0 ? 0.47f : 0.15f, 0f, -MkInZ + RotBounds(oar, lean).size.z * 0.5f + 0.02f), false, "wall");
                }
            RopeCoil(_mRope ?? Lighthouse.Plain("rope", new Color(0.42f, 0.36f, 0.26f), 0f, 0.05f), new Vector3(0.36f, 0f, -4.08f), 0.22f, 0.1f, 2);

            InuitOutfit.Still(_root, "market clothes", InuitOutfitGeom.BuildStall());
        }

        private static void Boards(List<InuitOutfitGeom.Board> boards)
        {
            foreach (InuitOutfitGeom.Board b in boards)
                Box(_mTimber, new Vector3(b.at.x, b.at.y, b.at.z), new Vector3(b.size.x, b.size.y, b.size.z), false, 1f);
        }

        // the free room of every bay of a hand-filled shelf, for the check
        private static void StallBays(float[] div)
        {
            float[] lv = InuitOutfitGeom.ShLevels;
            float back = -MkInZ + 0.02f, front = -MkInZ + InuitOutfitGeom.ShD;
            for (int l = 0; l < lv.Length; l++)
                for (int k = 0; k + 1 < div.Length; k++)
                {
                    var b = new Bounds();
                    b.SetMinMax(new Vector3(div[k] + 0.02f, lv[l] + 0.015f, back), new Vector3(div[k + 1] - 0.02f, (l + 1 < lv.Length ? lv[l + 1] - 0.015f : InuitOutfitGeom.ShTop), front));
                    _mkBays.Add(b);
                }
        }

        // a solid block recorded for the check
        private static void MkBlock(string name, Vector3 mid, Vector3 size, string on)
        {
            Solid(Matrix4x4.identity, mid, size);
            _mkDone.Add(new Placed { name = name, b = new Bounds(mid, size), inside = true, on = on });
        }

        // ------------------------------------------------------------ 2  firewood & oil (east)

        // the small oil lantern; the big one should the game's small one burn candles (user: oil lanterns only)
        private static string SmallLantern()
        {
            Kind k = MkKind("lantern m");
            ShipItemLight l = k != null ? k.src.GetComponent<ShipItemLight>() : null;
            if (l != null && (bool)AccessTools.Field(typeof(ShipItemLight), "usesOil").GetValue(l)) return "lantern m";
            Plugin.NoteOnce("Market shop: 'lantern m' does not burn oil, only the big oil lantern is used.");
            return "lantern m big";
        }

        private static void OilStall()
        {
            Quaternion none = Quaternion.identity;
            MarketCounter(MkC0[2], MkC1[2], "oil counter");
            // ---- on the counter, for sale
            string small = SmallLantern(); const string Big = "lantern m big", Oil = "lantern oil bottle", Hook = "lamp hanger generic", Candles = "lantern candle crate";
            CounterGoods(MkC0[2], MkC1[2],
                new[] { new[] { Oil, Oil }, new[] { Oil, Oil } },
                new[] { new[] { small, small }, new[] { small, small } },
                new[] { new[] { Big, Big }, new[] { Big, Big } },
                new[] { new[] { Hook, Hook, Hook }, new[] { Hook, Hook, Hook } },
                new[] { new[] { Thermometer.KeyC, Thermometer.KeyF } },
                new[] { new[] { Candles } }, new[] { new[] { Candles } });

            LampWorkshop(small);
        }

        // Behind the light & oil counter (decoration): the lantern workshop, laid out by hand in LampStallGeom.cs.
        private static void LampWorkshop(string small)
        {
            Boards(InuitOutfitGeom.LampBoards());
            float x0 = InuitOutfitGeom.LsX0, x1 = InuitOutfitGeom.LsX1, sd = InuitOutfitGeom.ShD, top = InuitOutfitGeom.ShTop + 0.04f;
            MkBlock("lamp shelf", new Vector3((x0 + x1) * 0.5f, top * 0.5f, -MkInZ + sd * 0.5f), new Vector3(x1 - x0, top, sd), "");
            MkBlock("oil barrel on its cradle", new Vector3(InuitOutfitGeom.BarX, 0.63f, InuitOutfitGeom.BarZ), new Vector3(1.0f, 1.26f, 1.07f), "");
            x0 = InuitOutfitGeom.BenchX0; x1 = InuitOutfitGeom.BenchX1;
            MkBlock("lamp bench", new Vector3((x0 + x1) * 0.5f, InuitOutfitGeom.BenchH * 0.5f, InuitOutfitGeom.BenchZ), new Vector3(x1 - x0, InuitOutfitGeom.BenchH, InuitOutfitGeom.BenchD), "");
            x0 = InuitOutfitGeom.LogX0 - 0.06f; x1 = InuitOutfitGeom.LogX1 + 0.06f;
            MkBlock("firewood stack", new Vector3((x0 + x1) * 0.5f, InuitOutfitGeom.LogH * 0.5f, InuitOutfitGeom.LogZ), new Vector3(x1 - x0, InuitOutfitGeom.LogH, 0.48f), "");
            StallBays(InuitOutfitGeom.LsDivs);

            PlaceProps(InuitOutfitGeom.LampProps(), small);
            InuitOutfit.Still(_root, "lantern workshop", InuitOutfitGeom.BuildLampStall());
        }
    }
}
