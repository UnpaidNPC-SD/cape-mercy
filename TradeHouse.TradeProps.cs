using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The trading room's fittings (TradeHousePlan's house frame: floor top y = 0, +z = the front / porch / dock, the trading
    // room is x 1.6..8.8 (partition's inner face .. east wall's inner face), z -4.3..4.3).
    // User: "take the ledger out of the trading house (the Economy thread places it); it needs a bigger table with room
    // behind it for the NPC, and shop shelves". So:
    //  - a long shop counter across the room (x 2.0..7.6, z about -1.2, top 1.0 m), its top kept CLEAR for the ledger;
    //    a 1.2 m passage at its east end (by the east wall) to get behind it,
    //  - behind it 2.3 m of free floor for the trader (CounterTopLocal / TraderLocal tell the Economy thread where),
    //  - two tall shop shelves on the back wall, either side of its window, full of the game's small goods,
    //  - a few crates of goods in the front corner by the partition (under the front window's sill).
    // Kept free: the front door's way in, the partition door, the passage, the trader's floor, the stove's place.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgTradeProps;

        private static void BindTradePropsConfig(ConfigFile cfg)
        {
            _cfgTradeProps = cfg.Bind("TradeHouse", "Props", true,
                "The trading room's fittings: a long shop counter (its top free for the trade ledger), room behind it for the trader, two shop shelves with goods (independent of [Buildings] Furniture).");
        }

        // the trading room's inner faces and the counter (house frame)
        private const float TrX0 = 1.6f, TrX1 = 8.8f, TrZ = 4.3f;
        private const float CtX0 = 2.0f, CtX1 = 7.6f, CtZ = -1.2f, CtD = 0.65f, CtTop = 1.0f;
        private const float ShD = 0.5f, ShFront = -TrZ + ShD;

        // for the Economy thread: the middle of the counter top, and where the trader stands (house frame; TradeHouse.ToIsland
        // turns them into island-local points)
        internal static Vector3 CounterTopLocal { get { return new Vector3((CtX0 + CtX1) * 0.5f, CtTop, CtZ); } }
        internal static Vector3 TraderLocal { get { return new Vector3((CtX0 + CtX1) * 0.5f, 0f, (CtZ - CtD * 0.5f + ShFront) * 0.5f); } }

        private static string TradeRoomFittings()
        {
            if (_cfgTradeProps == null || !_cfgTradeProps.Value) return "";
            var done = new List<Placed>();
            int n = 0; string missing = "";

            // ---- the shop counter: front panel towards the customers, ends, a shelf and the bottom on the trader's side
            float cx = (CtX0 + CtX1) * 0.5f, cl = CtX1 - CtX0, zf = CtZ + CtD * 0.5f;
            Box(_mTimber, new Vector3(cx, CtTop - 0.025f, CtZ + 0.04f), new Vector3(cl + 0.1f, 0.05f, CtD + 0.12f), false, 1f);    // top, overhangs the front
            Box(_mTimber, new Vector3(cx, (CtTop - 0.05f) * 0.5f, zf - 0.02f), new Vector3(cl, CtTop - 0.05f, 0.04f), false, 1f);   // front panel
            Box(_mTimber, new Vector3(cx, 0.06f, zf + 0.01f), new Vector3(cl + 0.04f, 0.12f, 0.06f), false, 1f);                     // kick board
            foreach (float ex in new[] { CtX0 + 0.02f, CtX1 - 0.02f, cx - cl / 6f, cx + cl / 6f })
                Box(_mTimber, new Vector3(ex, (CtTop - 0.05f) * 0.5f, CtZ), new Vector3(0.04f, CtTop - 0.05f, CtD), false, 1f);       // ends + 2 dividers
            Box(_mTimber, new Vector3(cx, 0.06f, CtZ), new Vector3(cl - 0.04f, 0.03f, CtD - 0.04f), false, 1f);                      // bottom
            Box(_mTimber, new Vector3(cx, 0.5f, CtZ), new Vector3(cl - 0.04f, 0.03f, CtD - 0.04f), false, 1f);                       // shelf
            // trims on the front panel: two rails and posts, so it reads as panelling
            Box(_mTimber, new Vector3(cx, CtTop - 0.12f, zf + 0.01f), new Vector3(cl, 0.08f, 0.03f), false, 1f);
            for (int k = 0; k <= 6; k++)
                Box(_mTimber, new Vector3(CtX0 + 0.04f + k * (cl - 0.08f) / 6f, (CtTop - 0.16f + 0.12f) * 0.5f, zf + 0.01f), new Vector3(0.07f, CtTop - 0.28f, 0.03f), false, 1f);
            Solid(Matrix4x4.identity, new Vector3(cx, CtTop * 0.5f, CtZ + 0.04f), new Vector3(cl + 0.1f, CtTop, CtD + 0.12f));
            done.Add(new Placed { name = "counter", b = new Bounds(new Vector3(cx, CtTop * 0.5f, CtZ + 0.04f), new Vector3(cl + 0.1f, CtTop, CtD + 0.12f)), inside = true, on = "" });

            // ---- the two shop shelves on the back wall, either side of its window (x 5.25..6.25 + frame)
            float[] levels = { 0.12f, 0.67f, 1.22f, 1.77f };
            const float ShTop = 2.32f;
            var bays = new List<Bounds>();
            List<Bounds>[] longShelf = ShopShelf(1.7f, 5.05f, 3, levels, ShTop, done, bays);
            List<Bounds>[] shortShelf = ShopShelf(6.45f, 8.7f, 2, levels, ShTop, done, bays);
            _b.Flush(_root);

            // ---- the game's goods
            if (PrefabsDirectory.instance != null)
            {
                Kind oil = ItemKind("lantern oil bottle"), candles = ItemKind("lantern candle crate"), candle = ItemKind("lantern candle"),
                     coffee = ItemKind("coffee box"), bottle = ItemKind("empty bottle"), water = ItemKind("water bottle"),
                     tobW = ItemKind("crate of tobacco white"), tobG = ItemKind("crate of tobacco green"), tobB = ItemKind("crate of tobacco brown"),
                     lanY = ItemKind("lantern e yellow"), lanR = ItemKind("lantern e red"), lanG = ItemKind("lantern e green"), lanM = ItemKind("lantern m"),
                     goods = ItemKind("crate generic goods");
                // the long shelf: tobacco crates at the bottom, coffee + candle crates, lamp oil bottles, empty bottles on top
                FillRow(done, longShelf[0], new[] { tobW, tobG, tobB }, new[] { "crate of tobacco white", "crate of tobacco green", "crate of tobacco brown" }, ref n, ref missing);
                FillRow(done, longShelf[1], new[] { coffee, candles }, new[] { "coffee box", "lantern candle crate" }, ref n, ref missing);
                FillRow(done, longShelf[2], new[] { oil }, new[] { "lantern oil bottle" }, ref n, ref missing);
                FillRow(done, longShelf[3], new[] { bottle, water }, new[] { "empty bottle", "water bottle" }, ref n, ref missing);
                // the short shelf: candle crates, candles, lanterns for sale
                FillRow(done, shortShelf[0], new[] { candles }, new[] { "lantern candle crate" }, ref n, ref missing);
                FillRow(done, shortShelf[1], new[] { candle }, new[] { "lantern candle" }, ref n, ref missing);
                FillRow(done, shortShelf[2], new[] { lanY, lanR, lanG }, new[] { "lantern e yellow", "lantern e red", "lantern e green" }, ref n, ref missing);
                FillRow(done, shortShelf[3], new[] { lanM, lanY }, new[] { "lantern m", "lantern e yellow" }, ref n, ref missing);
                // the front corner by the east wall (the partition side has the fireplace now): a crate of goods, a coffee box
                // and tobacco on it, under the front window's sill
                if (goods != null)
                {
                    Bounds gb = RotBounds(goods, Quaternion.identity);
                    Bounds g = PutItem(done, goods, Quaternion.identity, new Vector3(TrX1 - gb.size.x * 0.5f - 0.05f, 0f, TrZ - gb.size.z * 0.5f - 0.05f), true, true, "", ref n, ref missing, "crate generic goods");
                    PutItem(done, coffee, Quaternion.Euler(0f, 8f, 0f), new Vector3(g.center.x - 0.3f, g.max.y, g.center.z), false, true, "crate", ref n, ref missing, "coffee box");
                    PutItem(done, tobG, Quaternion.Euler(0f, -6f, 0f), new Vector3(g.center.x + 0.3f, g.max.y, g.center.z + 0.05f), false, true, "crate", ref n, ref missing, "crate of tobacco green");
                }
                else missing += (missing.Length > 0 ? ", " : "") + "crate generic goods";
            }
            else missing = "the game's item list was not ready";

            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the front door's way in", new Bounds(new Vector3(4.75f, 1f, TrZ - 0.75f), new Vector3(1.5f, 2f, 1.5f))),
                new KeyValuePair<string, Bounds>("the front door's open leaf", new Bounds(new Vector3(3.75f, 1f, TrZ - 0.1f), new Vector3(1.1f, 2f, 0.2f))),
                new KeyValuePair<string, Bounds>("the partition door", new Bounds(new Vector3(TrX0 + 0.5f, 1f, 0.5f), new Vector3(1.0f, 2f, 1.4f))),
                new KeyValuePair<string, Bounds>("the fireplace and its hearth", new Bounds(new Vector3(TrX0 + 0.6f, 1f, (float)TradeHousePlan.FireZ), new Vector3(1.2f, 2f, (float)TradeHousePlan.FireW + 0.3f))),
                new KeyValuePair<string, Bounds>("the passage behind the counter", new Bounds(new Vector3((CtX1 + TrX1) * 0.5f + 0.03f, 1f, CtZ), new Vector3(TrX1 - CtX1 - 0.1f, 2f, CtD + 0.2f))),
                new KeyValuePair<string, Bounds>("the trader's floor", new Bounds(new Vector3((CtX0 + CtX1) * 0.5f, 1f, (CtZ - CtD * 0.5f - 0.08f + ShFront + 0.05f) * 0.5f), new Vector3(CtX1 - CtX0 - 0.4f, 2f, CtZ - CtD * 0.5f - 0.08f - ShFront - 0.05f))),
                new KeyValuePair<string, Bounds>("the stove's place", new Bounds(new Vector3(8.0f, 1f, 1.5f), new Vector3(1.4f, 2f, 1.4f))),
            };
            return "; fittings: shop counter (top free for the ledger), 2 shop shelves (" + bays.Count + " bays), " + n + " game props" + (missing.Length > 0 ? "; NOT FOUND: " + missing : "")
                   + "; fittings check: " + CheckRoomFittings(done, TrX0, TrX1, TrZ, keepFree, bays)
                   + WarehouseFittings();
        }

        // A tall open shelf against the back wall: sides + dividers, boards at the levels, a back panel, a top board.
        // Returns per level the free space of every bay (between the dividers, from the board's top to the next board's
        // bottom, from the back panel to the front edge); all bays are added to 'bays' for the check.
        private static List<Bounds>[] ShopShelf(float x0, float x1, int nBays, float[] levels, float top, List<Placed> done, List<Bounds> bays)
        {
            const float Side = 0.04f, Board = 0.03f, Back = 0.02f;
            float zc = -TrZ + ShD * 0.5f, xc = (x0 + x1) * 0.5f, w = x1 - x0;
            Box(_mTimber, new Vector3(xc, top * 0.5f, -TrZ + Back * 0.5f), new Vector3(w, top, Back), false, 1f);                     // back panel
            float pitch = (w - Side) / nBays;
            for (int k = 0; k <= nBays; k++)
                Box(_mTimber, new Vector3(x0 + Side * 0.5f + k * pitch, top * 0.5f, zc), new Vector3(Side, top, ShD), false, 1f);       // sides + dividers
            foreach (float y in levels)
                Box(_mTimber, new Vector3(xc, y, zc), new Vector3(w - Side, Board, ShD - 0.02f), false, 1f);                           // boards
            Box(_mTimber, new Vector3(xc, top + 0.02f, zc + 0.02f), new Vector3(w + 0.06f, 0.04f, ShD + 0.04f), false, 1f);          // top board
            Box(_mTimber, new Vector3(xc, 0.05f, ShD - TrZ - 0.01f), new Vector3(w - Side, 0.1f, 0.02f), false, 1f);                 // kick board
            Solid(Matrix4x4.identity, new Vector3(xc, top * 0.5f, zc), new Vector3(w, top, ShD));
            done.Add(new Placed { name = "shop shelf", b = new Bounds(new Vector3(xc, (top + 0.04f) * 0.5f, zc), new Vector3(w, top + 0.04f, ShD)), inside = true, on = "" });

            var rows = new List<Bounds>[levels.Length];
            for (int l = 0; l < levels.Length; l++)
            {
                rows[l] = new List<Bounds>();
                float yb = levels[l] + Board * 0.5f, yt = (l + 1 < levels.Length ? levels[l + 1] : top) - Board * 0.5f;
                for (int k = 0; k < nBays; k++)
                {
                    float bx0 = x0 + Side + k * pitch, bx1 = x0 + (k + 1) * pitch;
                    var b = new Bounds(new Vector3((bx0 + bx1) * 0.5f, (yb + yt) * 0.5f, (-TrZ + Back + ShFront) * 0.5f), new Vector3(bx1 - bx0, yt - yb, ShFront + TrZ - Back));
                    rows[l].Add(b);
                    bays.Add(b);
                }
            }
            return rows;
        }

        // Fills every bay of one shelf row with the kinds in turn: each stands upright, its long side along the shelf (turned
        // if that makes it fit the depth); one too tall or too deep for the bay is left out. The row is spread evenly over the
        // bay with a little air at the ends and between the items.
        private static void FillRow(List<Placed> done, List<Bounds> row, Kind[] kinds, string[] keys, ref int n, ref string missing)
        {
            const float Air = 0.03f;
            for (int i = 0; i < kinds.Length; i++)
                if (kinds[i] == null && !missing.Contains(keys[i])) missing += (missing.Length > 0 ? ", " : "") + keys[i];
            int next = 0;
            foreach (Bounds bay in row)
            {
                var pick = new List<int>();
                var rots = new List<Quaternion>();
                var sizes = new List<Vector3>();
                float used = 0f;
                for (int tries = 0; tries < 80; tries++)
                {
                    int i = next % kinds.Length;
                    Kind k = kinds[i];
                    if (k == null) { next++; if (tries >= kinds.Length && pick.Count == 0) break; continue; }
                    Quaternion rot = Quaternion.identity;
                    Bounds rb = RotBounds(k, rot);
                    if (rb.size.z > bay.size.z - Air * 2f) { rot = Quaternion.Euler(0f, 90f, 0f); rb = RotBounds(k, rot); }
                    if (rb.size.y > bay.size.y - Air || rb.size.z > bay.size.z - Air * 2f)
                    {
                        next++;
                        if (tries >= kinds.Length * 2 && pick.Count == 0) break;
                        continue;
                    }
                    if (used + rb.size.x + Air * (pick.Count + 2) > bay.size.x) break;
                    pick.Add(i); rots.Add(rot); sizes.Add(rb.size);
                    used += rb.size.x;
                    next++;
                }
                if (pick.Count == 0) continue;
                float gap = (bay.size.x - used) / (pick.Count + 1);
                float x = bay.min.x + gap;
                for (int j = 0; j < pick.Count; j++)
                {
                    PutItem(done, kinds[pick[j]], rots[j], new Vector3(x + sizes[j].x * 0.5f, bay.min.y, bay.center.z + 0.01f), false, true, "shelf", ref n, ref missing, keys[pick[j]]);
                    x += sizes[j].x + gap;
                }
            }
        }

        // inside the room (x0..x1, z +-zIn), clear of each other and of the ways through; every item on a shelf inside one
        // shelf bay (it must not reach into a board, a divider, the back panel, or out over the front edge)
        private static string CheckRoomFittings(List<Placed> done, float x0, float x1, float zIn, KeyValuePair<string, Bounds>[] keepFree, List<Bounds> bays)
        {
            const float Tol = 0.02f, BayTol = 0.005f;
            var faults = new List<string>();
            for (int i = 0; i < done.Count; i++)
            {
                Placed a = done[i];
                if (a.b.min.x < x0 - 0.001f || a.b.max.x > x1 + 0.001f || a.b.min.z < -zIn - 0.001f || a.b.max.z > zIn + 0.001f)
                    faults.Add(a.name + " sticks into a wall");
                if (a.on == "shelf")
                {
                    bool inBay = false;
                    if (bays != null)
                        foreach (Bounds bay in bays)
                            if (a.b.min.x >= bay.min.x - BayTol && a.b.max.x <= bay.max.x + BayTol && a.b.min.y >= bay.min.y - BayTol
                                && a.b.max.y <= bay.max.y + BayTol && a.b.min.z >= bay.min.z - BayTol && a.b.max.z <= bay.max.z + BayTol) { inBay = true; break; }
                    if (!inBay) faults.Add(a.name + " on a shelf reaches out of its bay (into a board, divider, back panel or over the edge)");
                    continue;
                }
                if (a.on.Length > 0) continue;
                foreach (var kf in keepFree)
                    if (Overlap(a.b, kf.Value, Tol)) faults.Add(a.name + " stands in " + kf.Key);
                for (int j = i + 1; j < done.Count; j++)
                {
                    Placed b = done[j];
                    if (b.on.Length > 0) continue;
                    if (Overlap(a.b, b.b, Tol)) faults.Add(a.name + " overlaps " + b.name);
                }
            }
            return faults.Count == 0 ? "NO FAULTS" : faults.Count + " fault(s): " + string.Join("; ", faults.ToArray());
        }

        // ------------------------------------------------------------ the warehouse room
        // TradeHousePlan frame: the warehouse is x -8.8..1.4 (west wall's inner face .. partition), z -4.3..4.3. It is the port's
        // warehouse area: the game puts bought goods on its floor, so the MIDDLE stays free; goods of the house stand along
        // the walls between the openings: barrels on the west wall between its windows, low crates in the west corners (under
        // the window sills), a barrel + a big grain crate + salt barrels on the back wall between its windows, crates and salt
        // barrels on the front wall beside the barn door's open leaves. Kept free: the barn door's way in, the back door, the
        // partition door with its open leaf, the floor in the middle.
        private const float WhX0 = -8.8f, WhX1 = 1.4f;

        private static string WarehouseFittings()
        {
            if (PrefabsDirectory.instance == null) return "; warehouse: the game's item list was not ready";
            var done = new List<Placed>();
            int n = 0; string missing = "";
            Kind barrel = ItemKind("barrel water"), salt = ItemKind("salt barrel"), grain = ItemKind("crate grain"), fish = ItemKind("crate salmon (e)"),
                 tea = ItemKind("crate tea (good)"), iron = ItemKind("crate iron"), goods = ItemKind("crate generic goods"), fire = ItemKind("crate of firewood");
            Quaternion none = Quaternion.identity, turn = Quaternion.Euler(0f, 90f, 0f);
            float zb = -TrZ, zf = TrZ;

            // west wall, between its two windows (z -1.75..1.75 minus the frames): three barrels
            if (barrel != null)
            {
                Bounds bb = RotBounds(barrel, none);
                for (int k = -1; k <= 1; k++)
                    PutItem(done, barrel, Quaternion.Euler(0f, k * 90f, 0f), new Vector3(WhX0 + bb.size.x * 0.5f + 0.04f, 0f, k * (bb.size.z + 0.06f)), true, true, "", ref n, ref missing, "barrel water");
            }
            else missing += (missing.Length > 0 ? ", " : "") + "barrel water";
            // the two west corners: one low crate each (under the sills of the front / back windows)
            Corner(done, fish, none, WhX0, zb, +1, +1, "crate salmon (e)", ref n, ref missing);
            Corner(done, tea, none, WhX0, zf, +1, -1, "crate tea (good)", ref n, ref missing);
            // back wall: between the back door (x -6..-5; its leaf opens to x -7..-6) and window 2 (x -3.75..-2.75, frame
            // from -3.83) a barrel; between windows 2 and 3 a big grain crate and a salt barrel; east of
            // window 3 by the partition two salt barrels stacked
            if (barrel != null) { Bounds bb = RotBounds(barrel, none); PutItem(done, barrel, none, new Vector3(-4.4f, 0f, zb + bb.size.z * 0.5f + 0.04f), true, true, "", ref n, ref missing, "barrel water"); }
            if (grain != null) { Bounds gb = RotBounds(grain, none); PutItem(done, grain, none, new Vector3(-1.95f, 0f, zb + gb.size.z * 0.5f + 0.04f), true, true, "", ref n, ref missing, "crate grain"); }
            else missing += (missing.Length > 0 ? ", " : "") + "crate grain";
            if (salt != null)
            {
                Bounds sb = RotBounds(salt, none);
                PutItem(done, salt, none, new Vector3(-0.98f, 0f, zb + sb.size.z * 0.5f + 0.05f), true, true, "", ref n, ref missing, "salt barrel");
                Bounds s1 = PutItem(done, salt, none, new Vector3(1.1f, 0f, zb + sb.size.z * 0.5f + 0.05f), true, true, "", ref n, ref missing, "salt barrel");
                PutItem(done, salt, Quaternion.Euler(0f, 40f, 0f), new Vector3(1.1f, s1.max.y, s1.center.z), false, true, "salt barrel", ref n, ref missing, "salt barrel");
                // front wall: one in the gap between window 1 (frame to -7.17) and the barn door's west leaf (from -6.75),
                // one between the east leaf (to -1.75) and window 2 (frame from -1.08)
                PutItem(done, salt, none, new Vector3(-6.96f, 0f, zf - sb.size.z * 0.5f - 0.05f), true, true, "", ref n, ref missing, "salt barrel");
                PutItem(done, salt, none, new Vector3(-1.42f, 0f, zf - sb.size.z * 0.5f - 0.05f), true, true, "", ref n, ref missing, "salt barrel");
            }
            else missing += (missing.Length > 0 ? ", " : "") + "salt barrel";
            // front wall east of window 2, in the corner by the partition: a crate of goods with a crate of firewood on it
            if (goods != null)
            {
                Bounds gb = RotBounds(goods, none);
                Bounds g = PutItem(done, goods, none, new Vector3(WhX1 - gb.size.x * 0.5f - 0.04f, 0f, zf - gb.size.z * 0.5f - 0.04f), true, true, "", ref n, ref missing, "crate generic goods");
                PutItem(done, fire, Quaternion.Euler(0f, 4f, 0f), new Vector3(g.center.x, g.max.y, g.center.z), false, true, "crate", ref n, ref missing, "crate of firewood");
            }
            else missing += (missing.Length > 0 ? ", " : "") + "crate generic goods";
            // along the partition, south of its door's open leaf (z -1..0): an iron crate turned along the wall
            if (iron != null) { Bounds ib = RotBounds(iron, turn); PutItem(done, iron, turn, new Vector3(WhX1 - ib.size.x * 0.5f - 0.04f, 0f, -2.85f), true, true, "", ref n, ref missing, "crate iron"); }
            else missing += (missing.Length > 0 ? ", " : "") + "crate iron";

            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the barn door's way in", new Bounds(new Vector3(-4.25f, 1f, zf - 1.0f), new Vector3(2.7f, 2f, 2.0f))),
                new KeyValuePair<string, Bounds>("the barn door's open leaves", new Bounds(new Vector3(-4.25f, 1f, zf - 0.1f), new Vector3(5.0f, 2f, 0.2f))),
                new KeyValuePair<string, Bounds>("the back door and its open leaf", new Bounds(new Vector3(-6.0f, 1f, zb + 0.6f), new Vector3(2.2f, 2f, 1.2f))),
                new KeyValuePair<string, Bounds>("the partition door and its open leaf", new Bounds(new Vector3(WhX1 - 0.6f, 1f, 0.0f), new Vector3(1.2f, 2f, 2.2f))),
                new KeyValuePair<string, Bounds>("the free floor for the port's goods", new Bounds(new Vector3(-3.6f, 1f, 0f), new Vector3(7.4f, 2f, 4.8f))),
            };
            return "; warehouse fittings: " + n + " game props" + (missing.Length > 0 ? "; NOT FOUND: " + missing : "")
                   + "; check: " + CheckRoomFittings(done, WhX0, WhX1, TrZ, keepFree, null);
        }

        // a crate in a corner: sx/sz = +1 / -1 = which way from the walls (x0, z0) the room lies
        private static void Corner(List<Placed> done, Kind k, Quaternion rot, float x0, float z0, int sx, int sz, string key, ref int n, ref string missing)
        {
            if (k == null) { missing += (missing.Length > 0 ? ", " : "") + key; return; }
            Bounds b = RotBounds(k, rot);
            PutItem(done, k, rot, new Vector3(x0 + sx * (b.size.x * 0.5f + 0.04f), 0f, z0 + sz * (b.size.z * 0.5f + 0.04f)), true, true, "", ref n, ref missing, key);
        }
    }
}
