using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The trading room's fittings (TradeHousePlan's house frame: floor top y = 0, +z = the front / porch / dock, the trading
    // room is x 1.6..8.8 (partition's inner face .. east wall's inner face), z -4.3..4.3).
    // User: "take the ledger out of the trading house (the Economy thread places it); it needs a bigger table with room
    // behind it for the NPC, and shop shelves". So:
    //  - a long shop counter across the room (x 2.0..7.6, z TradeHousePlan.CounterZ, top 1.0 m): the middle of its top is kept
    //    CLEAR for the ledger, real goods for sale on its ends (tea west, coffee east; the shop parts of TradeHouse.InnShop.cs);
    //    a 1.2 m passage at its east end (by the east wall) to get behind it,
    //  - behind it 1.1 m of free floor for the trader (CounterTopLocal / TraderLocal tell the Economy thread where),
    //  - two tall shop shelves on the back wall, either side of its window: decoration only, small kegs and crates without labels,
    //  - crowded customers' side: stacks of crates, barrels and kegs along the walls, an island of goods.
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
        private const float CtX0 = 2.0f, CtX1 = 7.6f, CtZ = (float)TradeHousePlan.CounterZ, CtD = 0.65f, CtTop = 1.0f;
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
            string paint = WallPainting(done);
            _b.Flush(_root);

            // ---- the game's goods
            string shop = "";
            if (PrefabsDirectory.instance != null)
            {
                Kind keg = Plain("salt barrel"), box = Plain("coffee box");
                ShelfDecoration(done, longShelf, shortShelf, keg, box, ref n, ref missing);
                CustomerSide(done, keg, box, ref n, ref missing);
                shop = TradeShop(done, ref missing);
            }
            else missing = "the game's item list was not ready";

            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the front door's way in", new Bounds(new Vector3(4.75f, 1f, TrZ - 0.75f), new Vector3(1.5f, 2f, 1.5f))),
                new KeyValuePair<string, Bounds>("the partition door", new Bounds(new Vector3(TrX0 + 0.5f, 1f, 0.5f), new Vector3(1.0f, 2f, 1.4f))),
                new KeyValuePair<string, Bounds>("the fireplace and its hearth", new Bounds(new Vector3(TrX0 + 0.6f, 1f, (float)TradeHousePlan.FireZ), new Vector3(1.2f, 2f, (float)TradeHousePlan.FireW + 0.3f))),
                new KeyValuePair<string, Bounds>("the passage behind the counter", new Bounds(new Vector3((CtX1 + TrX1) * 0.5f + 0.03f, 1f, CtZ + 0.45f), new Vector3(TrX1 - CtX1 - 0.1f, 2f, CtD + 1.1f))),
                new KeyValuePair<string, Bounds>("the trader's floor", new Bounds(new Vector3((CtX0 + CtX1) * 0.5f, 1f, (CtZ - CtD * 0.5f - 0.08f + ShFront + 0.05f) * 0.5f), new Vector3(CtX1 - CtX0 - 0.4f, 2f, CtZ - CtD * 0.5f - 0.08f - ShFront - 0.05f))),
                new KeyValuePair<string, Bounds>("the stove's place", new Bounds(new Vector3(8.0f, 1f, 1.5f), new Vector3(1.4f, 2f, 1.4f))),
            };
            return "; fittings: shop counter (its middle free for the ledger), 2 shop shelves (" + bays.Count + " bays), " + n + " game props" + (missing.Length > 0 ? "; NOT FOUND: " + missing : "") + paint + shop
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

        // the item without its paper label (PropAt leaves it off); null if the game has no such item
        private static Kind Plain(string key)
        {
            Kind k = ItemKind(key);
            if (k != null) k.plain = true;
            return k;
        }

        // The shelves behind the counter: decoration only (user: unmarked crates or tiny kegs instead of goods). One word per
        // bay: K = a keg standing, L = a keg lying with its lid to the front, C = a small crate, S = two crates on each other,
        // '.' = an empty place.
        private static void ShelfDecoration(List<Placed> done, List<Bounds>[] longShelf, List<Bounds>[] shortShelf, Kind keg, Kind box, ref int n, ref string missing)
        {
            string[][] longWords = { new[] { "SK", "KK", "KS" }, new[] { "LL", "SK", "C." }, new[] { "KC", ".L", "SK" }, new[] { "C.", "KK", "LC" } };
            string[][] shortWords = { new[] { "KS", "SK" }, new[] { "CL", "KK" }, new[] { "LL", ".S" }, new[] { "K.", "CK" } };
            int seed = 0;
            for (int l = 0; l < longShelf.Length; l++)
            {
                for (int b = 0; b < longShelf[l].Count; b++) FillBay(done, longShelf[l][b], longWords[l][b], keg, box, ref seed, ref n, ref missing);
                for (int b = 0; b < shortShelf[l].Count; b++) FillBay(done, shortShelf[l][b], shortWords[l][b], keg, box, ref seed, ref n, ref missing);
            }
        }

        private static void FillBay(List<Placed> done, Bounds bay, string word, Kind keg, Kind box, ref int seed, ref int n, ref string missing)
        {
            for (int i = 0; i < word.Length; i++)
            {
                char c = word[i];
                if (c == '.') continue;
                seed++;
                float x = bay.min.x + bay.size.x * (i + 0.5f) / word.Length, z = bay.center.z + 0.01f;
                var at = new Vector3(x, bay.min.y, z);
                if (c == 'K') PutItem(done, keg, Quaternion.Euler(0f, 90f * (seed % 4), 0f), at, false, true, "shelf", ref n, ref missing, "salt barrel");
                else if (c == 'L') PutItem(done, keg, Quaternion.Euler(90f, 0f, 0f), at, false, true, "shelf", ref n, ref missing, "salt barrel");
                else
                {
                    float turn = (seed * 5 % 7 - 3) * 1.2f;   // -3.6 .. 3.6 degrees: not lined up like soldiers
                    Bounds low = PutItem(done, box, Quaternion.Euler(0f, turn, 0f), at, false, true, "shelf", ref n, ref missing, "coffee box");
                    if (c == 'S' && box != null)
                        PutItem(done, box, Quaternion.Euler(0f, 180f - turn, 0f), new Vector3(x, low.max.y, z), false, true, "shelf", ref n, ref missing, "coffee box");
                }
            }
        }

        // The user's charcoal picture of the lighthouse in a dark wooden frame on the partition, above the stacked crates (it hung there
        // as an empty sea map before). The boards are drawn by the caller's Flush. Returns a note for the log if the picture is missing.
        private static string WallPainting(List<Placed> done)
        {
            // 3 : 4; user: big, two sea maps (0.9) wide
            return FramedPicture(done, "Painting_Lighthouse.jpg", "lighthouse painting", new Vector3(TrX0, 2.80f, -1.45f), 1, 1.8f, 2.4f, 0.09f);
        }

        // A picture (CapeMercy/textures/<file>) in a dark wooden frame flat on a wall whose face is at x = at.x; side = +1: seen from +x,
        // -1: seen from -x; at.y / at.z = the picture's middle. The boards wait for the caller's Flush. Returns a note if the file is missing.
        private static string FramedPicture(List<Placed> done, string fileName, string name, Vector3 at, int side, float pw, float ph, float fr)
        {
            const float Deep = 0.045f;
            string file = Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(TradeHouse).Assembly.Location), "CapeMercy"), "textures"), fileName);
            if (!File.Exists(file)) return "; NO PAINTING (missing " + file + ")";
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, true);
            tex.LoadImage(File.ReadAllBytes(file));
            tex.name = "cape mercy " + name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 4;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;

            var wood = new Material(_mTimber) { name = "cape mercy picture frame", color = new Color(0.45f, 0.38f, 0.32f) };
            float x = at.x + side * Deep * 0.5f, hw = pw * 0.5f, hh = ph * 0.5f;
            foreach (int s in new[] { -1, 1 })
            {
                Box(wood, new Vector3(x, at.y + s * (hh + fr * 0.5f), at.z), new Vector3(Deep, fr, pw + 2f * fr), false, 1f);
                Box(wood, new Vector3(x, at.y, at.z + s * (hw + fr * 0.5f)), new Vector3(Deep, ph, fr), false, 1f);
            }

            // built as seen from +x (looking to -x the picture's right side is +z); the other side is the same thing turned round
            var mesh = new Mesh { name = name };
            mesh.vertices = new[] { new Vector3(0f, -hh, -hw), new Vector3(0f, hh, -hw), new Vector3(0f, hh, hw), new Vector3(0f, -hh, hw) };
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            mesh.normals = new[] { Vector3.right, Vector3.right, Vector3.right, Vector3.right };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = new Vector3(at.x + side * 0.015f, at.y, at.z);
            if (side < 0) go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            Material m = Lighthouse.Plain("painting", Color.white, 0f, 0.05f);
            m.mainTexture = tex;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;

            done.Add(new Placed { name = name, b = new Bounds(new Vector3(x, at.y, at.z), new Vector3(Deep, ph + 2f * fr, pw + 2f * fr)), inside = true, on = "wall" });
            return "";
        }

        // The customers' side (user: more crowded). Free: the way from the front door to the counter (x about 2.8..5.4), the
        // doors, the hearth, the stove's place, and the way round the counter's east end (nothing south of z -0.85 there).
        private static void CustomerSide(List<Placed> done, Kind keg, Kind box, ref int n, ref string missing)
        {
            Kind barrel = ItemKind("barrel water"), goods = ItemKind("crate generic goods"), hooks = ItemKind("crate of fishing hooks"), fire = ItemKind("crate of firewood"),
                 basket = ItemKind("basket a"), bucket = ItemKind("bucket");
            Quaternion none = Quaternion.identity, turn = Quaternion.Euler(0f, 90f, 0f);

            // west: two flat crates on each other along the partition, kegs on and beside them (the lighthouse picture hangs above: WallPainting)
            Bounds w = AgainstWall(done, hooks, turn, -1, -1.25f, "crate of fishing hooks", ref n, ref missing);
            Bounds w2 = On(done, fire, turn, w, 0f, 0f, "crate of firewood", ref n, ref missing);
            On(done, keg, none, w2, 0f, -0.28f, "salt barrel", ref n, ref missing);
            On(done, box, turn, w2, 0f, 0.25f, "coffee box", ref n, ref missing);
            AgainstWall(done, keg, none, -1, -0.46f, "salt barrel", ref n, ref missing);

            // the corner between the fireplace and the front wall, under window 3's sill (1.0)
            Bounds f = AgainstFront(done, hooks, none, 2.17f, "crate of fishing hooks", ref n, ref missing);
            On(done, keg, none, f, -0.2f, 0f, "salt barrel", ref n, ref missing);
            On(done, box, turn, f, 0.27f, 0f, "coffee box", ref n, ref missing);
            AgainstFront(done, keg, turn, 2.95f, "salt barrel", ref n, ref missing);

            // the front wall east of the door, under window 4's sill: a row of crates, a basket, the big crate in the corner
            Bounds e = AgainstFront(done, fire, none, 6.15f, "crate of firewood", ref n, ref missing);
            On(done, bucket, none, e, -0.3f, 0f, "bucket", ref n, ref missing);
            On(done, box, none, e, 0.2f, 0f, "coffee box", ref n, ref missing);
            AgainstFront(done, basket, turn, 7.08f, "basket a", ref n, ref missing);
            Bounds g = AgainstFront(done, goods, none, 8.12f, "crate generic goods", ref n, ref missing);
            On(done, box, none, g, -0.3f, 0f, "coffee box", ref n, ref missing);
            On(done, box, none, g, 0.28f, 0.1f, "coffee box", ref n, ref missing);

            // the east wall: kegs between the corner and the stove's place, a barrel and stacked kegs north of it
            AgainstWall(done, keg, none, +1, 2.95f, "salt barrel", ref n, ref missing);
            AgainstWall(done, keg, turn, +1, 2.5f, "salt barrel", ref n, ref missing);
            Bounds b = AgainstWall(done, barrel, none, +1, -0.32f, "barrel water", ref n, ref missing);
            On(done, keg, none, b, 0.1f, 0f, "salt barrel", ref n, ref missing);
            Bounds k = AgainstWall(done, keg, none, +1, 0.45f, "salt barrel", ref n, ref missing);
            On(done, keg, turn, k, 0f, 0f, "salt barrel", ref n, ref missing);

            // the island of goods in the east half
            Bounds c = PutItem(done, goods, none, new Vector3(6.1f, 0f, 0.1f), true, true, "", ref n, ref missing, "crate generic goods");
            On(done, keg, none, c, -0.38f, 0.2f, "salt barrel", ref n, ref missing);
            On(done, keg, turn, c, -0.38f, -0.24f, "salt barrel", ref n, ref missing);
            Bounds c1 = On(done, box, none, c, 0.28f, 0.1f, "coffee box", ref n, ref missing);
            On(done, box, none, c1, 0f, 0f, "coffee box", ref n, ref missing);
            PutItem(done, keg, none, new Vector3(5.75f, 0f, 0.87f), true, true, "", ref n, ref missing, "salt barrel");
            PutItem(done, keg, turn, new Vector3(6.22f, 0f, 0.87f), true, true, "", ref n, ref missing, "salt barrel");

        }

        // on the floor against the partition (side -1) or the east wall (+1), its middle at z
        private static Bounds AgainstWall(List<Placed> done, Kind k, Quaternion q, int side, float z, string key, ref int n, ref string missing)
        {
            float half = k != null ? RotBounds(k, q).size.x * 0.5f + 0.04f : 0f;
            return PutItem(done, k, q, new Vector3(side < 0 ? TrX0 + half : TrX1 - half, 0f, z), true, true, "", ref n, ref missing, key);
        }

        // on the floor against the front wall, its middle at x
        private static Bounds AgainstFront(List<Placed> done, Kind k, Quaternion q, float x, string key, ref int n, ref string missing)
        {
            float half = k != null ? RotBounds(k, q).size.z * 0.5f + 0.04f : 0f;
            return PutItem(done, k, q, new Vector3(x, 0f, TrZ - half), true, true, "", ref n, ref missing, key);
        }

        // on top of another thing, dx / dz from its middle; left out if that thing is missing
        private static Bounds On(List<Placed> done, Kind k, Quaternion q, Bounds under, float dx, float dz, string key, ref int n, ref string missing)
        {
            if (under.size == Vector3.zero) return under;
            return PutItem(done, k, q, new Vector3(under.center.x + dx, under.max.y, under.center.z + dz), true, true, "stack", ref n, ref missing, key);
        }

        // ------------------------------------------------------------ the goods for sale on the counter
        // Black tea on the west end (6 boxes, two rows of three), coffee on the east end; the ledger and the scrolls lie
        // between (LedgerX0..LedgerX1). Same shop parts as the inn's bar and the market hall; the area = the whole room.
        private static readonly List<ShopItemSpawner> _trSale = new List<ShopItemSpawner>();
        private const float LedgerX0 = 3.6f, LedgerX1 = 6.0f;

        private static string TradeShop(List<Placed> done, ref string missing)
        {
            try
            {
                _trSale.Clear();
                string notes = "";
                string[] tea = { "tea box black", "tea box black", "tea box black" };
                SaleRows(done, tea, 2, CtX0 - 0.03f, LedgerX0, ref missing, ref notes);
                SaleRows(done, new[] { "coffee box", "coffee box" }, 1, LedgerX1, CtX1 + 0.03f, ref missing, ref notes);
                if (_trSale.Count == 0) return "; shop: nothing for sale" + notes;
                var area = new Bounds(); area.SetMinMax(new Vector3(TrX0, 0f, -TrZ), new Vector3(TrX1, 2.4f, TrZ));
                var keeper = new Bounds(); keeper.SetMinMax(new Vector3(CtX0, 0.9f, ShFront + 0.05f), new Vector3(CtX1, 2f, CtZ + CtD * 0.5f + 0.1f));
                ShopCounter("trading house", "Trading house shop", area, keeper, TraderLocal, _trSale);
                AddNpc("trader", "Kemy_FA_Custom_Shopkeeper", TraderLocal, 0f);   // decoration (the shop is the trigger above)
                return "; shop: " + _trSale.Count + " items for sale" + notes;
            }
            catch (System.Exception e)
            {
                Plugin.Note("ERROR: the trading house shop was not created: " + e);
                return "; shop: FAILED (" + e.Message + ")";
            }
        }

        // The game's boxes have their label side to -z (the seller's side of the counter): turned half a circle, the label looks to
        // +z, the customers (user, 2026-12-18; the mesh-based search for the label side found nothing on these boxes).
        private static readonly Quaternion FaceCustomers = Quaternion.Euler(0f, 180f, 0f);

        // the keys side by side between x0 and x1, in 'rows' rows from the customers' edge to the trader's; what does not fit is noted
        private static void SaleRows(List<Placed> done, string[] keys, int rows, float x0, float x1, ref string missing, ref string notes)
        {
            const float Gap = 0.02f, Depth = CtD + 0.12f;
            float cell = (x1 - x0) / keys.Length, zc = CtZ + 0.04f;
            for (int i = 0; i < keys.Length; i++)
            {
                Kind k = ItemKind(keys[i]);
                if (k == null) { if (!missing.Contains(keys[i])) missing += (missing.Length > 0 ? ", " : "") + keys[i]; continue; }
                Quaternion q = FaceCustomers;
                Bounds rb = RotBounds(k, q);
                int fit = Mathf.Min(rows, Mathf.FloorToInt((Depth + Gap) / (rb.size.z + Gap)));
                if (rb.size.x > cell || fit < 1) { notes += " (" + keys[i] + " does not fit: " + rb.size.ToString("F2") + ")"; continue; }
                if (fit < rows) notes += " (" + keys[i] + ": only " + fit + " row)";
                if (!SafeToSell(k)) { notes += " (" + keys[i] + " cannot be sold)"; continue; }
                float step = rb.size.z + Gap;
                for (int r = 0; r < fit; r++)
                {
                    var mid = new Vector3(x0 + cell * (i + 0.5f), CtTop + rb.size.y * 0.5f, zc + ((fit - 1) * 0.5f - r) * step);
                    _trSale.Add(SaleSlot(k, keys[i], mid - rb.center, q));
                    done.Add(new Placed { name = keys[i] + " (for sale)", b = new Bounds(mid, rb.size), inside = true, on = "counter" });
                }
            }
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
        // barrels on the front wall beside the barn door. Kept free: the barn door's way in, the back door, the
        // partition door's swing, the floor in the middle.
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
            // back wall: between the back door (x -6..-5) and window 2 (x -3.75..-2.75, frame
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
                PutItem(done, salt, turn, new Vector3(1.1f, s1.max.y, s1.center.z), false, true, "salt barrel", ref n, ref missing, "salt barrel");
                // front wall: one in the gap between window 1 (frame to -7.17) and the barn door (from -5.5),
                // one between the barn door (to -3.0) and window 2 (frame from -1.08)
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
            // along the partition, south of its door: an iron crate turned along the wall
            if (iron != null) { Bounds ib = RotBounds(iron, turn); PutItem(done, iron, turn, new Vector3(WhX1 - ib.size.x * 0.5f - 0.04f, 0f, -2.85f), true, true, "", ref n, ref missing, "crate iron"); }
            else missing += (missing.Length > 0 ? ", " : "") + "crate iron";

            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the barn door's way in", new Bounds(new Vector3(-4.25f, 1f, zf - 1.0f), new Vector3(2.7f, 2f, 2.0f))),
                new KeyValuePair<string, Bounds>("the back door's swing", new Bounds(new Vector3(-6.0f, 1f, zb + 0.6f), new Vector3(2.2f, 2f, 1.2f))),
                new KeyValuePair<string, Bounds>("the partition door's swing", new Bounds(new Vector3(WhX1 - 0.6f, 1f, 0.0f), new Vector3(1.2f, 2f, 2.2f))),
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
