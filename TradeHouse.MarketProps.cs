using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The market hall's fittings (user: "furnish the market hall; use the king crab model too"). Frame = MarketHallPlan's house
    // frame: floor top y = 0, +z = the front (porch, the customers' aisle), the back wall's inner face z = -4.8, the end walls'
    // inner faces x = +-8.8, the stalls' low partitions at x -3 and +3 (faces +-0.1), counter line z -1.55..-0.9 (pushed back to the partitions' front end).
    // Three stalls, each with a long counter (top 1.0 m, the top kept mostly free for the trade), a 1 m gap at its OUTER end
    // for the NPC seller to walk through, 3.4 m of seller floor behind the counter and shelves / racks on the back wall:
    //   0  FISH MARKET (west):     two ice trays on the counter: crowded red king crabs (KingCrabModel, decoration) and crowded fish
    //                              (the goods to buy later, MarketFishSlotsLocal), a
    //                              gutting table at the back wall with a rail of hanging fish over it, salt barrels, a basket of
    //                              fish, crates of salmon + eel in the corner
    //   1  TOOLS & GEAR (middle):  hammer, axe, oakum, hooks, a rope coil and a lantern on the counter; two shelves of lanterns,
    //                              candles, oakum and buckets; three oars leaning between them; an iron crate, a gear basket
    //   2  FIREWOOD & OIL (east):  lamp oil bottles in rows on the counter, a shelf of oil / candles, a lamp oil barrel, stacks of
    //                              firewood crates and a chopping block with an axe
    // Shelves stop at 2.3 m (the high back windows start at 2.5). Kept free: the three seller gaps, the seller strips behind the
    // counters, and the whole customers' aisle (nothing in front of the counters except the counters' own overhang).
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
        private static readonly float[] MkLevels = { 0.12f, 0.67f, 1.22f, 1.77f };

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

            FishStall();
            ToolStall();
            OilStall();
            _b.Flush(_root);

            // the seller gaps (z -2.3..-0.1), and the strip behind each counter where the seller works
            var keepFree = new List<KeyValuePair<string, Bounds>>();
            string[] names = { "fish market", "tools & gear stall", "firewood & oil stall" };
            float[] gx0 = { -MkInX, MkC1[1], MkC1[2] }, gx1 = { MkC0[0], 2.9f, MkInX };
            for (int s = 0; s < 3; s++)
            {
                keepFree.Add(new KeyValuePair<string, Bounds>("the " + names[s] + " seller's way in",
                    new Bounds(new Vector3((gx0[s] + gx1[s]) * 0.5f, 1f, -1.2f), new Vector3(gx1[s] - gx0[s], 2f, 2.2f))));
                keepFree.Add(new KeyValuePair<string, Bounds>("the seller's floor behind the " + names[s] + " counter",
                    new Bounds(new Vector3((MkC0[s] + MkC1[s]) * 0.5f, 1f, -1.45f), new Vector3(MkC1[s] - MkC0[s] - 0.1f, 2f, 1.0f))));
            }
            string missing = _mkMissing.Length > 0 ? "; NOT FOUND: " + _mkMissing : "";
            return "; fittings: 3 stall counters (sellers' gaps at the outer ends), 3 shelves, " + _mkN + " game props, " + _mkCrabs + " king crab(s)" + missing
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
            Quaternion none = Quaternion.identity, turn = Quaternion.Euler(0f, 90f, 0f);
            MarketCounter(MkC0[0], MkC1[0], "fish counter");

            // ---- two ice trays on the counter: crabs (west, decoration only) and fish (east, the goods to buy later)
            List<Kind> fish = DryFish();
            IceTray(CrabTrayX, TrayL, "crab ice tray");
            IceTray(FishTrayX, TrayL, "fish ice tray");
            CrowdCrabs();
            CrowdFish(fish);

            // ---- the gutting table along the back wall (x -7.5..-4.3), fish and knives on it
            const float TX = -5.9f, TL = 3.2f, TW = 0.6f, TH = 0.86f, TZ = -4.45f;
            Box(_mTimber, new Vector3(TX, TH - 0.04f, TZ), new Vector3(TL, 0.08f, TW), false, 1f);
            foreach (float lx in new[] { -TL * 0.5f + 0.12f, 0f, TL * 0.5f - 0.12f })
                foreach (int s in new[] { -1, 1 })
                    Box(_mTimber, new Vector3(TX + lx, (TH - 0.08f) * 0.5f, TZ + s * (TW * 0.5f - 0.08f)), new Vector3(0.1f, TH - 0.08f, 0.1f), false, 1f);
            Box(_mTimber, new Vector3(TX, 0.22f, TZ), new Vector3(TL - 0.2f, 0.04f, TW - 0.1f), false, 1f);                                // low shelf
            Box(_mTimber, new Vector3(TX, TH + 0.03f, TZ - TW * 0.5f + 0.02f), new Vector3(TL, 0.06f, 0.04f), false, 1f);                  // lip on the wall side
            Solid(Matrix4x4.identity, new Vector3(TX, TH * 0.5f, TZ), new Vector3(TL, TH, TW));
            _mkDone.Add(new Placed { name = "gutting table", b = new Bounds(new Vector3(TX, TH * 0.5f, TZ), new Vector3(TL, TH, TW)), inside = true, on = "" });
            for (int i = 0; i < 3 && fish.Count > 0; i++)
            {
                Kind f = fish[(i + 1) % fish.Count];
                PutItem(_mkDone, f, Quaternion.Euler(0f, 6f - i * 9f, 0f) * LayFlat(f.b), new Vector3(-6.9f + i * 0.85f, TH, TZ + 0.04f), false, true, "table", ref _mkN, ref _mkMissing, "fish");
            }
            Kind knife = MkKind("slicing knife M");
            if (knife != null)
            {
                Put("slicing knife M", Quaternion.Euler(0f, 12f, 0f) * LayFlat(knife.b), new Vector3(-4.75f, TH, TZ + 0.12f), false, "table");
                Put("slicing knife M", Quaternion.Euler(0f, -20f, 0f) * LayFlat(knife.b), new Vector3(-7.25f, TH, TZ + 0.1f), false, "table");
            }
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "slicing knife M";

            // ---- the rail of hanging fish over the table (brackets to the wall), a bucket on the floor by it
            const float RailY = 2.15f, RailZ = -4.45f;
            Box(_mTimber, new Vector3(-5.95f, RailY, RailZ), new Vector3(4.3f, 0.06f, 0.06f), false, 1f);
            float[] brackets = { -7.9f, -5.95f, -4.0f };
            foreach (float bx in brackets)
                Box(_mTimber, new Vector3(bx, RailY, (-MkInZ + RailZ) * 0.5f), new Vector3(0.06f, 0.06f, RailZ + MkInZ + 0.03f), false, 1f);
            int hi = 0;
            for (float x = -7.75f; x <= -4.15f && fish.Count > 0; x += 0.34f, hi++)
            {
                bool nearBracket = false;
                foreach (float bx in brackets) if (Mathf.Abs(x - bx) < 0.14f) nearBracket = true;
                if (nearBracket) continue;
                Kind k = fish[(int)(Hash(hi, 41) * 997f) % fish.Count];
                Quaternion q = Quaternion.Euler((Hash(hi, 3) - 0.5f) * 10f, Hash(hi, 5) * 360f, (Hash(hi, 9) - 0.5f) * 10f) * HangDown(k.b);
                if (PropAt(k, q, new Vector3(x, RailY - 0.03f, RailZ), true, false)) _mkN++;
            }
            Put("bucket", Quaternion.Euler(0f, 30f, 0f), new Vector3(-4.05f, 0f, -4.55f), false, "");

            // ---- the east end by the partition: three salt barrels in a column
            foreach (float bz in new[] { -4.55f, -4.1f, -3.65f })
                Put("salt barrel", Quaternion.Euler(0f, bz * 50f, 0f), new Vector3(-3.5f, 0f, bz), true, "");

            // ---- the west corner (the seller's gap lies in front of it): a crate of salmon with a crate of eel on it
            Kind salmon = MkKind("crate salmon (e)");
            if (salmon != null)
            {
                Bounds sb = RotBounds(salmon, turn);
                Bounds c = Put("crate salmon (e)", turn, new Vector3(-MkInX + sb.size.x * 0.5f + 0.04f, 0f, -MkInZ + sb.size.z * 0.5f + 0.04f), true, "");
                Put("crate eel (e)", Quaternion.Euler(0f, 94f, 0f), new Vector3(c.center.x, c.max.y, c.center.z), false, "crate");
            }
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "crate salmon (e)";

            // ---- a basket of fish on the floor in front of the table (the catch, as in the fish house)
            Kind basket = MkKind("basket A");
            Bounds bb = Put("basket A", Quaternion.Euler(0f, -6f, 0f), new Vector3(-5.9f, 0f, -3.4f), true, "");
            if (basket != null)
                for (int j = 0; j < 2 && fish.Count > 0; j++)
                {
                    Kind f = fish[j % fish.Count];
                    Vector3 off = Quaternion.Euler(0f, -6f, 0f) * new Vector3(j == 0 ? -0.04f : 0.05f, 0f, j == 0 ? -0.14f : 0.14f);
                    PutItem(_mkDone, f, Quaternion.Euler(0f, -6f + (j == 0 ? 4f : 176f), 0f) * LayFlat(f.b),
                            new Vector3(bb.center.x + off.x, bb.min.y + _cfgFishBasketFloor.Value + j * 0.02f, bb.center.z + off.z), false, true, "basket", ref _mkN, ref _mkMissing, "fish");
                }
        }

        // ---- the two ice trays (counter x -7.75..-3.1): crabs west, fish east, a 0.2 m gap between them
        private const float TrayL = 2.1f, TrayD = 0.68f, CrabTrayX = -6.6f, FishTrayX = -4.2f;
        private static float TrayZ { get { return MkCz + 0.06f; } }
        private static float IceTop { get { return MkTop + 0.08f; } }

        // Hall-frame spots of the fish lying on the fish tray's ice (middle of each fish). Placeholders for the goods the player
        // will buy here later (Economy thread): one spot per fish, in the order they were laid, the top layer last.
        internal static readonly List<Vector3> MarketFishSlotsLocal = new List<Vector3>();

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
        }

        // Decoration only: nine red king crabs on the west tray in two staggered lanes (a zigzag, not one line). The size is
        // capped so that every crab, legs included, stays on the ice: the ice is +-0.30 m across and +-1.01 m along.
        private static void CrowdCrabs()
        {
            if (!_cfgMarketCrabs.Value) return;
            SmallModelMaterials();
            List<BoatTri> crab = KingCrabModel.Build(1.0);                 // built at size 1, scaled below
            float reach = 0f;                                                // the crab's footprint radius at size 1 (legs included)
            foreach (BoatTri t in crab)
                foreach (V3 p in new[] { t.A, t.B, t.C })
                    reach = Mathf.Max(reach, Mathf.Sqrt((float)(p.x * p.x + p.z * p.z)));
            const float lane = 0.07f;                                        // the two lanes: z = -lane and +lane
            float halfW = TrayD * 0.5f - 0.04f, halfL = TrayL * 0.5f - 0.04f;
            float s = Mathf.Min(Mathf.Max(0.2f, _cfgMarketCrabScale.Value), (halfW - lane) / reach);
            float xr = halfL - reach * s;                                    // the crabs' centres run from -xr to +xr
            // yaw (-90 = looks at the customers), size (times s): each crab a little different
            float[] yaw = { -100f, -70f, -115f, -80f, -55f, -95f, -60f, -120f, -90f };
            float[] size = { 0.92f, 1.00f, 0.95f, 1.00f, 0.90f, 0.85f, 0.88f, 0.86f, 0.82f };
            for (int i = 0; i < yaw.Length; i++)
            {
                float x = -xr + 2f * xr * i / (yaw.Length - 1);
                float z = (i % 2 == 0) ? -lane : lane;
                GameObject g = TriModel(_root, "market king crab " + (i + 1), crab, new Vector3(CrabTrayX + x, IceTop, TrayZ + z),
                                        Quaternion.Euler(0f, yaw[i], 0f), SmallMat, SmallTile, true);
                g.transform.localScale = Vector3.one * (s * size[i]);
                _mkCrabs++;
            }
        }

        // The fish tray: at most MaxTrayFish fish (user: "too many fish, 10 is enough") in THREE rows across the tray
        // (user: "put the fish in 3 rows"). Fish go round-robin into the rows, each row with its own length cursor.
        // Every fish is also a slot in MarketFishSlotsLocal.
        private const int MaxTrayFish = 10, FishRows = 3;
        private const float FishRowGap = 0.2f;

        private static void CrowdFish(List<Kind> fish)
        {
            MarketFishSlotsLocal.Clear();
            if (fish.Count == 0) { _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "fish"; return; }
            float innerL = TrayL - 0.16f;
            float[] rowX = new float[FishRows];
            for (int r = 0; r < FishRows; r++) rowX[r] = -innerL * 0.5f;
            int placed = 0;
            for (int n = 0; placed < MaxTrayFish && n < MaxTrayFish * 4; n++)
            {
                int row = n % FishRows;
                Kind f = fish[(int)(Hash(n, 71) * 997f) % fish.Count];
                Quaternion q = Quaternion.Euler(0f, (Hash(n, 73) - 0.5f) * 36f + (Hash(n, 75) < 0.5f ? 0f : 180f), 0f) * LayFlat(f.b);
                Bounds rb = RotBounds(f, q);
                float len = Mathf.Max(0.2f, rb.size.x);
                if (rowX[row] + len > innerL * 0.5f + 0.04f) continue;      // this row is full, try the next fish
                float px = FishTrayX + rowX[row] + len * 0.5f + (Hash(n, 77) - 0.5f) * 0.04f;
                float z = TrayZ + (row - (FishRows - 1) * 0.5f) * FishRowGap + (Hash(n, 79) - 0.5f) * 0.03f;
                float py = IceTop - 0.01f;
                PutItem(_mkDone, f, q, new Vector3(px, py, z), false, true, "tray", ref _mkN, ref _mkMissing, "fish");
                MarketFishSlotsLocal.Add(new Vector3(px, py + rb.size.y * 0.5f, z));
                rowX[row] += len * 0.8f;
                placed++;
            }
        }

        // ------------------------------------------------------------ 1  tools & gear (middle)

        private static void ToolStall()
        {
            Quaternion none = Quaternion.identity;
            MarketCounter(MkC0[1], MkC1[1], "tools counter");
            float top = MkTop;

            // ---- on the counter, left to right: oakum, axe, hammer, a crate of hooks, a rope coil, a bucket, a lantern
            Put("oakum", Quaternion.Euler(0f, 20f, 0f), new Vector3(-2.45f, top, MkCz), false, "counter");
            Kind axe = MkKind("axe"), hammer = MkKind("hammer");
            if (axe != null) Put("axe", Quaternion.Euler(0f, -20f, 0f) * LayFlat(axe.b), new Vector3(-1.95f, top, MkCz + 0.02f), false, "counter");
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "axe";
            if (hammer != null) Put("hammer", Quaternion.Euler(0f, 15f, 0f) * LayFlat(hammer.b), new Vector3(-1.5f, top, MkCz - 0.02f), false, "counter");
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "hammer";
            Put("crate of fishing hooks", none, new Vector3(-0.5f, top, MkCz), false, "counter");
            Material rope = _mRope ?? Lighthouse.Plain("rope", new Color(0.42f, 0.36f, 0.26f), 0f, 0.05f);
            RopeCoil(rope, new Vector3(0.75f, top, MkCz), 0.28f, 0.1f, 2);
            Put("bucket", Quaternion.Euler(0f, 40f, 0f), new Vector3(1.4f, top, MkCz), false, "counter");
            Put("lantern e yellow", none, new Vector3(1.78f, top, MkCz), false, "counter");

            // ---- two shelves on the back wall either side of the high window (x -0.5..0.5), oars leaning between them
            List<Bounds>[] a = MarketShelf(-2.8f, -0.7f, 3);
            List<Bounds>[] b = MarketShelf(0.7f, 2.8f, 3);
            Row(a[0], "oakum", "bucket");
            Row(a[1], "lantern candle crate", "empty bottle");
            Row(a[2], "lantern e yellow", "lantern e red", "lantern e green");
            Row(a[3], "lantern candle", "lantern oil bottle");
            Row(b[0], "bucket", "oakum");
            Row(b[1], "lantern candle crate", "water bottle");
            Row(b[2], "lantern e red", "lantern e yellow");
            Row(b[3], "lantern candle", "lantern e green");
            Kind oar = MkKind("oar");
            if (oar != null)
            {
                Quaternion lean = Quaternion.Euler(-9f, 0f, 0f);       // the top towards the back wall (-z)
                Bounds ob = RotBounds(oar, lean);
                for (int k = -1; k <= 1; k++)
                    Put("oar", lean, new Vector3(k * (ob.size.x + 0.03f), 0f, -MkInZ + ob.size.z * 0.5f + 0.02f), false, "");
            }
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "oar";

            // ---- the floor: an iron crate against the west partition, a gear basket by the east one
            Put("crate iron", Quaternion.Euler(0f, 90f, 0f), new Vector3(-2.3f, 0f, -3.6f), true, "");
            Put("basket A", Quaternion.Euler(0f, 5f, 0f), new Vector3(2.2f, 0f, -3.4f), true, "");
        }

        // ------------------------------------------------------------ 2  firewood & oil (east)

        private static void OilStall()
        {
            Quaternion none = Quaternion.identity;
            MarketCounter(MkC0[2], MkC1[2], "oil counter");
            float top = MkTop;

            // ---- on the counter: two rows of lamp oil bottles, lanterns, a candle crate
            for (int i = 0; i < 6; i++)
            {
                Put("lantern oil bottle", none, new Vector3(3.5f + i * 0.3f, top, -0.37f), false, "counter");
                Put("lantern oil bottle", Quaternion.Euler(0f, 20f, 0f), new Vector3(3.5f + i * 0.3f, top, -0.72f), false, "counter");
            }
            Put("lantern e yellow", none, new Vector3(5.55f, top, MkCz), false, "counter");
            Put("lantern e red", none, new Vector3(5.9f, top, MkCz), false, "counter");
            Put("lantern candle crate", Quaternion.Euler(0f, 6f, 0f), new Vector3(6.45f, top, MkCz), false, "counter");
            Put("lantern m", none, new Vector3(7.05f, top, MkCz), false, "counter");

            // ---- the shelf of oil, candles and lanterns, the lamp oil barrel under the high window
            List<Bounds>[] s = MarketShelf(3.2f, 5.3f, 3);
            Row(s[0], "lantern oil bottle", "lantern candle crate");
            Row(s[1], "lantern oil bottle");
            Row(s[2], "lantern oil bottle", "lantern candle");
            Row(s[3], "lantern e yellow", "lantern candle");
            Kind barrel = MkKind("barrel water");     // the lamp oil barrel's model
            if (barrel != null)
            {
                Bounds bb = RotBounds(barrel, none);
                Bounds c = Put("barrel water", none, new Vector3(5.9f, 0f, -MkInZ + bb.size.z * 0.5f + 0.04f), true, "");
                Put("bucket", Quaternion.Euler(0f, 25f, 0f), new Vector3(c.center.x, c.max.y, c.center.z), false, "barrel");
            }
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "barrel water";

            // ---- the firewood: crates of firewood stacked against the back wall (three high) and in a second row (two high)
            Kind fire = MkKind("crate of firewood");
            if (fire != null)
            {
                Bounds fb = RotBounds(fire, none);
                float z1 = -MkInZ + fb.size.z * 0.5f + 0.04f, z2 = z1 + fb.size.z + 0.04f;
                foreach (float fx in new[] { 7.15f, 8.2f })
                {
                    Bounds c = Put("crate of firewood", none, new Vector3(fx, 0f, z1), true, "");
                    for (int h = 1; h < 3; h++)
                        c = Put("crate of firewood", Quaternion.Euler(0f, h * 3f - 2f, 0f), new Vector3(fx, c.max.y, z1), false, "crate");
                    Bounds d = Put("crate of firewood", none, new Vector3(fx, 0f, z2), true, "");
                    Put("crate of firewood", Quaternion.Euler(0f, 4f, 0f), new Vector3(fx, d.max.y, z2), false, "crate");
                }
            }
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "crate of firewood";

            // ---- a chopping block (built) with an axe lying on it, by the second row
            const float BX = 7.2f, BZ = -2.55f, BH = 0.45f, BS = 0.42f;
            Box(_mTimber, new Vector3(BX, BH * 0.5f, BZ), new Vector3(BS, BH, BS), true, 1f);
            _mkDone.Add(new Placed { name = "chopping block", b = new Bounds(new Vector3(BX, BH * 0.5f, BZ), new Vector3(BS, BH, BS)), inside = true, on = "" });
            Kind axe = MkKind("axe");
            if (axe != null) Put("axe", Quaternion.Euler(0f, 35f, 0f) * LayFlat(axe.b), new Vector3(BX, BH, BZ), false, "block");
            else _mkMissing += (_mkMissing.Length > 0 ? ", " : "") + "axe";
        }
    }
}
