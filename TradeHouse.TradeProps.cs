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
        private const float ShD = 0.42f, ShFront = -TrZ + ShD;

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
            float cx = (CtX0 + CtX1) * 0.5f, cl = CtX1 - CtX0, zf = CtZ + CtD * 0.5f, zb = CtZ - CtD * 0.5f;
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
            ShopShelf(1.7f, 5.05f, 3, levels, ShTop, done);
            ShopShelf(6.45f, 8.7f, 2, levels, ShTop, done);
            _b.Flush(_root);

            // ---- the game's goods
            if (PrefabsDirectory.instance != null)
            {
                Kind oil = ItemKind("lantern oil bottle"), candles = ItemKind("lantern candle crate"), candle = ItemKind("lantern candle"),
                     coffee = ItemKind("coffee box"), bottle = ItemKind("empty bottle"), water = ItemKind("water bottle"),
                     tobW = ItemKind("crate of tobacco white"), tobG = ItemKind("crate of tobacco green"), tobB = ItemKind("crate of tobacco brown"),
                     lanY = ItemKind("lantern e yellow"), lanR = ItemKind("lantern e red"), lanG = ItemKind("lantern e green"), lanM = ItemKind("lantern m"),
                     goods = ItemKind("crate generic goods");
                const float ShZ = -TrZ + ShD * 0.5f + 0.01f, Gap = 0.52f;
                // the long shelf: tobacco crates at the bottom, coffee + candle crates, lamp oil bottles, empty bottles on top
                FillShelf(done, new[] { tobW, tobG, tobB }, new[] { "crate of tobacco white", "crate of tobacco green", "crate of tobacco brown" }, 1.76f, 4.99f, levels[0] + 0.015f, ShZ, Gap, ref n, ref missing);
                FillShelf(done, new[] { coffee, candles }, new[] { "coffee box", "lantern candle crate" }, 1.76f, 4.99f, levels[1] + 0.015f, ShZ, Gap, ref n, ref missing);
                FillShelf(done, new[] { oil }, new[] { "lantern oil bottle" }, 1.76f, 4.99f, levels[2] + 0.015f, ShZ, Gap, ref n, ref missing);
                FillShelf(done, new[] { bottle, water }, new[] { "empty bottle", "water bottle" }, 1.76f, 4.99f, levels[3] + 0.015f, ShZ, ShTop - levels[3] - 0.05f, ref n, ref missing);
                // the short shelf: lanterns for sale, candles
                FillShelf(done, new[] { candles }, new[] { "lantern candle crate" }, 6.51f, 8.64f, levels[0] + 0.015f, ShZ, Gap, ref n, ref missing);
                FillShelf(done, new[] { candle }, new[] { "lantern candle" }, 6.51f, 8.64f, levels[1] + 0.015f, ShZ, Gap, ref n, ref missing);
                FillShelf(done, new[] { lanY, lanR, lanG }, new[] { "lantern e yellow", "lantern e red", "lantern e green" }, 6.51f, 8.64f, levels[2] + 0.015f, ShZ, Gap, ref n, ref missing);
                FillShelf(done, new[] { lanM }, new[] { "lantern m" }, 6.51f, 8.64f, levels[3] + 0.015f, ShZ, ShTop - levels[3] - 0.05f, ref n, ref missing);
                // the front corner by the partition, under the front window: a crate of goods, a coffee box and tobacco on it
                if (goods != null)
                {
                    Bounds gb = RotBounds(goods, Quaternion.identity);
                    Bounds g = PutItem(done, goods, Quaternion.identity, new Vector3(TrX0 + gb.size.x * 0.5f + 0.05f, 0f, TrZ - gb.size.z * 0.5f - 0.05f), true, true, "", ref n, ref missing, "crate generic goods");
                    PutItem(done, coffee, Quaternion.Euler(0f, 8f, 0f), new Vector3(g.center.x - 0.3f, g.max.y, g.center.z), false, true, "crate", ref n, ref missing, "coffee box");
                    PutItem(done, tobG, Quaternion.Euler(0f, -6f, 0f), new Vector3(g.center.x + 0.3f, g.max.y, g.center.z + 0.05f), false, true, "crate", ref n, ref missing, "crate of tobacco green");
                }
                else missing += (missing.Length > 0 ? ", " : "") + "crate generic goods";
            }
            else missing = "the game's item list was not ready";

            return "; fittings: shop counter (top free for the ledger), 2 shop shelves, " + n + " game props" + (missing.Length > 0 ? "; NOT FOUND: " + missing : "")
                   + "; fittings check: " + CheckTradeFittings(done);
        }

        // a tall open shelf against the back wall: sides + dividers, boards at the levels, a back panel, a top board
        private static void ShopShelf(float x0, float x1, int bays, float[] levels, float top, List<Placed> done)
        {
            float zc = -TrZ + ShD * 0.5f, xc = (x0 + x1) * 0.5f, w = x1 - x0;
            Box(_mTimber, new Vector3(xc, top * 0.5f, -TrZ + 0.01f), new Vector3(w, top, 0.02f), false, 1f);                          // back panel
            for (int k = 0; k <= bays; k++)
                Box(_mTimber, new Vector3(x0 + 0.02f + k * (w - 0.04f) / bays, top * 0.5f, zc), new Vector3(0.04f, top, ShD), false, 1f);   // sides + dividers
            foreach (float y in levels)
                Box(_mTimber, new Vector3(xc, y, zc), new Vector3(w - 0.04f, 0.03f, ShD - 0.02f), false, 1f);                           // boards
            Box(_mTimber, new Vector3(xc, top + 0.02f, zc + 0.02f), new Vector3(w + 0.06f, 0.04f, ShD + 0.04f), false, 1f);          // top board
            Box(_mTimber, new Vector3(xc, 0.05f, ShD - TrZ - 0.01f), new Vector3(w - 0.04f, 0.1f, 0.02f), false, 1f);                 // kick board
            Solid(Matrix4x4.identity, new Vector3(xc, top * 0.5f, zc), new Vector3(w, top, ShD));
            done.Add(new Placed { name = "shop shelf", b = new Bounds(new Vector3(xc, (top + 0.04f) * 0.5f, zc), new Vector3(w, top + 0.04f, ShD)), inside = true, on = "" });
        }

        // fills one shelf board from x0 to x1 with the kinds in turn (each its long side along the board; one that is too tall
        // or too deep for the shelf is left out)
        private static void FillShelf(List<Placed> done, Kind[] kinds, string[] keys, float x0, float x1, float y, float z, float maxH, ref int n, ref string missing)
        {
            const float Space = 0.035f;
            float x = x0;
            bool any = false;
            for (int i = 0; i < kinds.Length; i++)
                if (kinds[i] == null && !missing.Contains(keys[i])) missing += (missing.Length > 0 ? ", " : "") + keys[i];
            for (int guard = 0; guard < 60; guard++)
            {
                int i = guard % kinds.Length;
                Kind k = kinds[i];
                if (k == null) { if (guard >= kinds.Length && !any) return; continue; }
                Quaternion rot = Quaternion.identity;
                Bounds rb = RotBounds(k, rot);
                if (rb.size.z > rb.size.x && rb.size.x <= ShD - 0.04f) { rot = Quaternion.Euler(0f, 90f, 0f); rb = RotBounds(k, rot); }
                if (rb.size.y > maxH || rb.size.z > ShD - 0.02f) { if (!any && guard >= kinds.Length) return; continue; }
                if (x + rb.size.x > x1) return;
                PutItem(done, k, rot, new Vector3(x + rb.size.x * 0.5f, y, z), false, true, "shelf", ref n, ref missing, keys[i]);
                x += rb.size.x + Space;
                any = true;
            }
        }

        // inside the room, clear of each other and of the ways through
        private static string CheckTradeFittings(List<Placed> done)
        {
            const float Tol = 0.02f;
            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the front door's way in", new Bounds(new Vector3(4.75f, 1f, TrZ - 0.75f), new Vector3(1.5f, 2f, 1.5f))),
                new KeyValuePair<string, Bounds>("the partition door", new Bounds(new Vector3(TrX0 + 0.5f, 1f, 0.5f), new Vector3(1.0f, 2f, 1.4f))),
                new KeyValuePair<string, Bounds>("the passage behind the counter", new Bounds(new Vector3((CtX1 + TrX1) * 0.5f + 0.03f, 1f, CtZ), new Vector3(TrX1 - CtX1 - 0.1f, 2f, CtD + 0.2f))),
                new KeyValuePair<string, Bounds>("the trader's floor", new Bounds(new Vector3((CtX0 + CtX1) * 0.5f, 1f, (CtZ - CtD * 0.5f - 0.08f + ShFront + 0.05f) * 0.5f), new Vector3(CtX1 - CtX0 - 0.4f, 2f, CtZ - CtD * 0.5f - 0.08f - ShFront - 0.05f))),
                new KeyValuePair<string, Bounds>("the stove's place", new Bounds(new Vector3(8.0f, 1f, 1.5f), new Vector3(1.4f, 2f, 1.4f))),
            };
            var faults = new List<string>();
            for (int i = 0; i < done.Count; i++)
            {
                Placed a = done[i];
                if (a.b.min.x < TrX0 - 0.001f || a.b.max.x > TrX1 + 0.001f || a.b.min.z < -TrZ - 0.001f || a.b.max.z > TrZ + 0.001f)
                    faults.Add(a.name + " sticks into a wall");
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
    }
}
