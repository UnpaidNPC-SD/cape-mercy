using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The fish house's fittings from the user's chosen game props ([Props] Chosen; looks only, the big ones collide).
    // Only the open workshop (west, x -10..-2) is walkable, so nearly everything stands there; two groups of barrels
    // wait on the dock ice by the closed part's barn door. House frame: floor top y = 0, +z = the front (the dock),
    // back wall inner face z = -4.3, the partition at x = -2 (its door z -1.75..-0.75 stays free), the west steps
    // come in at x = -10, z -3.25..-0.75, the front steps along x -9.75..-2.25.
    // A light check: every prop must stand on the floor (or on what it is put on), inside the room, and must not
    // overlap another prop or a post; the faults go to the report line.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgFishProps, _cfgFishTableFlip, _cfgFishBigTable;
        private static ConfigEntry<float> _cfgFishRackTurn, _cfgFishBasketFloor, _cfgPyramidZ, _cfgPyramidGap, _cfgPyramidX;
        private static ConfigEntry<string> _cfgPyramidWall;
        private static ConfigEntry<int> _cfgPyramidRows;

        private static void BindFishPropsConfig(ConfigFile cfg)
        {
            _cfgFishProps = cfg.Bind("FishHouse", "Props", true,
                "The chosen game props in the fish house's open workshop and by its barn door (looks only; independent of [Buildings] Furniture).");
            _cfgFishTableFlip = cfg.Bind("FishHouse", "TableFlip", false, "Turn the work table over, if it stands upside down (its upright side is guessed from its mesh).");
            _cfgFishRackTurn = cfg.Bind("FishHouse", "SmokingRackTurn", 270f,
                "Turn of the two smoking racks in degrees (user: they must face the inside of the house; if they still face away, try 90, 0 or 180).");
            _cfgFishBasketFloor = cfg.Bind("FishHouse", "BasketFloor", 0.06f,
                "Height of the fish in the baskets over the basket's bottom in metres (raise it if the fish sink into the basket's floor).");
            _cfgPyramidRows = cfg.Bind("FishHouse", "BarrelPyramidRows", 4,
                "A pyramid of barrels lying on their sides against the house's wall: rows from the bottom (4 = 4+3+2+1 = 10 barrels; 0 = none).");
            _cfgPyramidWall = cfg.Bind("FishHouse", "BarrelPyramidWall", "back",
                "Which wall the barrel pyramid stands against: 'back' = the back wall (the west long side) at the user's F9 point (default); 'gable' = the old place at the south gable.");
            _cfgPyramidX = cfg.Bind("FishHouse", "BarrelPyramidX", -7.2f,
                "For 'back': the pyramid's middle along the back wall, house metres from the house's middle (+ = towards the south gable). The user's F9 (island -135.9, 124.2) = -7.2.");
            _cfgPyramidZ = cfg.Bind("FishHouse", "BarrelPyramidZ", 0.7f,
                "For 'gable' only: middle of the barrel pyramid along the south gable, metres from the house's middle (+ = towards the front / dock).");
            _cfgPyramidGap = cfg.Bind("FishHouse", "BarrelPyramidGap", 0.13f, "Free space between the barrel pyramid and the house's stone plinth in metres.");
            _cfgFishBigTable = cfg.Bind("FishHouse", "BigTable", true,
                "A big fish processing table (3 x 1.1 m, built in code) in the middle of the workshop (the user's F9 point), with fish and knives on it.");
        }

        // the game's item whose name (without the number) is key; null if none
        private static Kind ItemKind(string key)
        {
            GameObject[] dir = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
            if (dir == null) return null;
            key = key.ToLowerInvariant();
            foreach (GameObject g in dir)
            {
                if (g == null || PropKey(g.name) != key) continue;
                Bounds b;
                if (VisualBounds(g, out b)) return new Kind { src = g, b = b, name = g.name };
            }
            return null;
        }

        // the bounds of the item's looks after turning it by rot (building frame, not yet moved)
        private static Bounds RotBounds(Kind k, Quaternion rot)
        {
            var rb = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = k.b.center + Vector3.Scale(k.b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                p = rot * p;
                if (i == 0) rb = new Bounds(p, Vector3.zero); else rb.Encapsulate(p);
            }
            return rb;
        }

        // A table item lies on its side in the item list (its thinnest axis is the height). Turns that axis up; which end is
        // the top is guessed from the mesh: the top end has a big flat outward face, the other end only the leg feet.
        private static Quaternion TableUpright(Kind k, bool flip, out string how)
        {
            Vector3 s = k.b.size;
            int ax = s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
            Vector3 a = ax == 0 ? Vector3.right : ax == 1 ? Vector3.up : Vector3.forward;
            float top = 0f, bot = 0f;
            bool read = false;
            try
            {
                Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
                float hi = Vector3.Dot(k.b.max, a), lo = Vector3.Dot(k.b.min, a), band = (hi - lo) * 0.06f;
                foreach (MeshRenderer r in Looks(k.src))
                {
                    Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                    if (!m.isReadable) continue;
                    read = true;
                    Matrix4x4 mm = inv * r.transform.localToWorldMatrix;
                    Vector3[] v = m.vertices;
                    for (int sub = 0; sub < m.subMeshCount; sub++)
                    {
                        int[] t = m.GetTriangles(sub);
                        for (int i = 0; i + 2 < t.Length; i += 3)
                        {
                            Vector3 p0 = mm.MultiplyPoint3x4(v[t[i]]), p1 = mm.MultiplyPoint3x4(v[t[i + 1]]), p2 = mm.MultiplyPoint3x4(v[t[i + 2]]);
                            Vector3 c = Vector3.Cross(p1 - p0, p2 - p0);
                            float area = c.magnitude * 0.5f;
                            if (area <= 0f) continue;
                            float nd = Vector3.Dot(c / (area * 2f), a), cd = Vector3.Dot((p0 + p1 + p2) / 3f, a);
                            if (nd > 0.85f && cd > hi - band) top += area;
                            else if (nd < -0.85f && cd < lo + band) bot += area;
                        }
                    }
                }
            }
            catch { read = false; }
            bool up = !read || top >= bot;
            if (flip) up = !up;
            how = "axis " + "xyz"[ax] + (up ? "+" : "-") + (read ? " (top " + top.ToString("F2") + " m2, feet " + bot.ToString("F2") + " m2)" : " (mesh not readable: guessed)") + (flip ? ", flipped" : "");
            Quaternion q = Quaternion.FromToRotation(up ? a : -a, Vector3.up);
            // the long side along x
            Bounds rb = RotBounds(k, q);
            if (rb.size.z > rb.size.x) q = Quaternion.Euler(0f, 90f, 0f) * q;
            return q;
        }

        private sealed class Placed { public string name; public Bounds b; public bool inside; public string on; }

        // places the item so that its bottom is at pos.y and its middle at pos.x/z; records it for the check
        private static Bounds PutItem(List<Placed> done, Kind k, Quaternion rot, Vector3 pos, bool solid, bool inside, string on, ref int n, ref string missing, string key)
        {
            if (k == null) { if (!missing.Contains(key)) missing += (missing.Length > 0 ? ", " : "") + key; return new Bounds(pos, Vector3.zero); }
            Bounds rb = RotBounds(k, rot);
            if (PropAt(k, rot, pos, false, solid)) n++;
            var placed = new Bounds(new Vector3(pos.x, pos.y + rb.size.y * 0.5f, pos.z), rb.size);
            done.Add(new Placed { name = PropKey(k.name), b = placed, inside = inside, on = on });
            return placed;
        }

        private static string FishHouseFittings(Terrain ter, Transform island)
        {
            if (_cfgFishProps == null || !_cfgFishProps.Value) return "props: off";
            if (PrefabsDirectory.instance == null) return "props: the game's item list is not ready";
            Gather();   // the two fish kinds (north fish, trout)
            var done = new List<Placed>();
            int n = 0; string missing = "", tableHow = "";
            Kind table = ItemKind("table M large"), potBig = ItemKind("pot big"), pot = ItemKind("pot"), lantern = ItemKind("lantern M big"),
                 axe = ItemKind("axe"), bucket = ItemKind("bucket"), salt = ItemKind("salt barrel"), water = ItemKind("barrel water"),
                 goods = ItemKind("crate generic goods"), fire = ItemKind("crate of firewood"), rack = ItemKind("smoking rack M"),
                 basket = ItemKind("basket A"), broom = ItemKind("broom");
            List<Kind> fish = DryFish();
            Quaternion none = Quaternion.identity, turn = Quaternion.Euler(0f, 90f, 0f);
            const float BackZ = -4.3f;

            // ---- the work table along the back wall, between the two windows' middles
            float topY = 0f, tz = BackZ + 0.6f;
            if (table != null)
            {
                Quaternion tq = TableUpright(table, _cfgFishTableFlip.Value, out tableHow);
                Bounds rb = RotBounds(table, tq);
                tz = BackZ + rb.size.z * 0.5f + 0.08f;
                topY = PutItem(done, table, tq, new Vector3(-5.0f, 0f, tz), true, true, "", ref n, ref missing, "table M large").max.y;
                // on the table: the big pot, the unlit lantern, the axe and the day's fish
                PutItem(done, potBig, Quaternion.Euler(0f, 20f, 0f), new Vector3(-5.55f, topY, tz - 0.1f), false, true, "table", ref n, ref missing, "pot big");
                PutItem(done, lantern, none, new Vector3(-4.35f, topY, tz - 0.3f), false, true, "table", ref n, ref missing, "lantern M big");
                if (axe != null) PutItem(done, axe, Quaternion.Euler(0f, 75f, 0f) * LayFlat(axe.b), new Vector3(-4.35f, topY, tz + 0.2f), false, true, "table", ref n, ref missing, "axe");
                for (int i = 0; i < 3 && fish.Count > 0; i++)
                {
                    Kind f = fish[i % fish.Count];
                    PutItem(done, f, Quaternion.Euler(0f, 8f - i * 11f, 0f) * LayFlat(f.b), new Vector3(-4.95f, topY, tz - 0.28f + i * 0.24f), false, true, "table", ref n, ref missing, "fish");
                }
            }
            else missing += (missing.Length > 0 ? ", " : "") + "table M large";

            // ---- by the table: buckets, the small pot on the floor, the broom against the back wall
            PutItem(done, bucket, none, new Vector3(-6.4f, 0f, BackZ + 0.32f), false, true, "", ref n, ref missing, "bucket");
            PutItem(done, bucket, Quaternion.Euler(0f, 40f, 0f), new Vector3(-3.65f, 0f, BackZ + 0.32f), false, true, "", ref n, ref missing, "bucket");
            PutItem(done, pot, none, new Vector3(-3.6f, 0f, BackZ + 0.85f), false, true, "", ref n, ref missing, "pot");
            if (broom != null) PutItem(done, broom, none, new Vector3(-8.4f, 0f, BackZ + broom.b.size.z * 0.5f + 0.04f), false, true, "", ref n, ref missing, "broom");

            // ---- along the partition (x -2): salt barrels in the back corner, the water barrel and a goods crate in front of the door's side
            PutItem(done, salt, none, new Vector3(-2.3f, 0f, BackZ + 0.26f), true, true, "", ref n, ref missing, "salt barrel");
            PutItem(done, salt, Quaternion.Euler(0f, 30f, 0f), new Vector3(-2.3f, 0f, BackZ + 0.74f), true, true, "", ref n, ref missing, "salt barrel");
            PutItem(done, salt, Quaternion.Euler(0f, 70f, 0f), new Vector3(-2.78f, 0f, BackZ + 0.26f), true, true, "", ref n, ref missing, "salt barrel");
            PutItem(done, water, none, new Vector3(-2.62f, 0f, 0.45f), true, true, "", ref n, ref missing, "barrel water");
            PutItem(done, goods, turn, new Vector3(-2.66f, 0f, 2.05f), true, true, "", ref n, ref missing, "crate generic goods");

            // ---- the smoking corner at the west end (out of the west steps' way), firewood beside it
            // both turned the same way, facing the inside of the house ([FishHouse] SmokingRackTurn)
            Quaternion rq = Quaternion.Euler(0f, _cfgFishRackTurn.Value, 0f);
            PutItem(done, rack, rq, new Vector3(-9.3f, 0f, 0.65f), true, true, "", ref n, ref missing, "smoking rack M");
            PutItem(done, rack, rq, new Vector3(-9.3f, 0f, 1.75f), true, true, "", ref n, ref missing, "smoking rack M");

            // ---- the big processing table in the middle of the workshop (the user's F9 point)
            if (_cfgFishBigTable.Value) BigFishTable(done, fish, ref n, ref missing);
            PutItem(done, fire, turn, new Vector3(-9.3f, 0f, 3.0f), true, true, "", ref n, ref missing, "crate of firewood");

            // ---- fish baskets at the front edge, where the catch comes up the steps; a fish or two in each
            // (round 2, user's screenshot: the fish lay on the handle, high above the basket. The basket's height 0.56 m is mostly
            //  its handle: the fish now lie on its floor, along its length, one on each side of the handle's middle line.)
            for (int i = 0; i < 2; i++)
            {
                float by = i * 12f - 4f;
                Bounds bb = PutItem(done, basket, Quaternion.Euler(0f, by, 0f), new Vector3(-3.25f - i * 1.2f, 0f, 3.7f), true, true, "", ref n, ref missing, "basket A");
                if (basket != null && fish.Count > 0)
                    for (int j = 0; j < 2; j++)
                    {
                        Kind f = fish[(i + j) % fish.Count];
                        Vector3 off = Quaternion.Euler(0f, by, 0f) * new Vector3(j == 0 ? -0.04f : 0.05f, 0f, j == 0 ? -0.14f : 0.14f);
                        PutItem(done, f, Quaternion.Euler(0f, by + (j == 0 ? 4f : 176f), 0f) * LayFlat(f.b),
                                new Vector3(bb.center.x + off.x, bb.min.y + _cfgFishBasketFloor.Value + j * 0.02f, bb.center.z + off.z), false, true, "basket", ref n, ref missing, "fish");
                    }
            }

            // ---- outside by the barn door (the closed part, x 3..6.5): barrels waiting on the dock ice
            foreach (var spot in new[] { new Vector4(2.25f, 5.0f, 0f, 1f), new Vector4(2.72f, 5.0f, 40f, 1f), new Vector4(2.48f, 5.42f, 80f, 1f), new Vector4(7.45f, 5.25f, 0f, 2f) })
            {
                var p = new Vector3(spot.x, 0f, spot.y);
                p.y = GroundRel(ter, island, p, (float)FishHousePlan.IceY);
                bool isWater = spot.w > 1.5f;
                PutItem(done, isWater ? water : salt, Quaternion.Euler(0f, spot.z, 0f), p, true, false, "", ref n, ref missing, isWater ? "barrel water" : "salt barrel");
            }

            // ---- the barrel pyramid against the back wall at the user's F9 (island -135.9, 124.2): barrels on their sides, their
            //      ends towards the viewer, each upper one in the groove between two below (rise = d * sin 60)
            string pyr = BarrelPyramid(ter, island, done, water, ref n, ref missing);

            string faults = CheckFittings(done);
            return "props: " + n + " copies of the chosen game props" + (tableHow.Length > 0 ? " (work table " + tableHow + ")" : "")
                   + (missing.Length > 0 ? "; NOT FOUND: " + missing : "") + (pyr.Length > 0 ? "; " + pyr : "") + "; prop check: " + faults;
        }

        // A big gutting / processing table built in code: a thick plank top with a lip on three sides, six legs, stretchers
        // and a slatted shelf below. On it fish and the game's slicing knives, a bucket on the shelf.
        private const float BigX = -6.0f, BigZ = 0.0f, BigL = 3.0f, BigW = 1.1f, BigTop = 0.92f;
        private static void BigFishTable(List<Placed> done, List<Kind> fish, ref int n, ref string missing)
        {
            const float T = 0.08f, Leg = 0.12f, Shelf = 0.22f;
            Material w = _mTimber;
            // top (two planks with a thin gap, so it reads as boards) and the lip on the back and both ends
            for (int i = 0; i < 2; i++)
                Box(w, new Vector3(BigX, BigTop - T * 0.5f, BigZ - BigW * 0.25f + i * BigW * 0.5f), new Vector3(BigL, T, BigW * 0.5f - 0.01f), true, 1f);
            Box(w, new Vector3(BigX, BigTop + 0.04f, BigZ - BigW * 0.5f + 0.025f), new Vector3(BigL, 0.08f, 0.05f), true, 1f);
            foreach (int e in new[] { -1, 1 })
                Box(w, new Vector3(BigX + e * (BigL * 0.5f - 0.025f), BigTop + 0.04f, BigZ + 0.025f), new Vector3(0.05f, 0.08f, BigW - 0.05f), true, 1f);
            // legs, an apron under the top, stretchers and the shelf
            foreach (float lx in new[] { -BigL * 0.5f + 0.15f, 0f, BigL * 0.5f - 0.15f })
                foreach (int s in new[] { -1, 1 })
                    Box(w, new Vector3(BigX + lx, (BigTop - T) * 0.5f, BigZ + s * (BigW * 0.5f - 0.1f)), new Vector3(Leg, BigTop - T, Leg), true, 1f);
            foreach (int s in new[] { -1, 1 })
            {
                Box(w, new Vector3(BigX, BigTop - T - 0.06f, BigZ + s * (BigW * 0.5f - 0.1f)), new Vector3(BigL - 0.3f - Leg, 0.12f, 0.04f), false, 1f);
                Box(w, new Vector3(BigX, Shelf - 0.04f, BigZ + s * (BigW * 0.5f - 0.1f)), new Vector3(BigL - 0.3f - Leg, 0.08f, 0.05f), false, 1f);
            }
            for (int i = 0; i < 5; i++)
                Box(w, new Vector3(BigX, Shelf + 0.015f, BigZ - 0.32f + i * 0.16f), new Vector3(BigL - 0.3f - Leg, 0.03f, 0.12f), false, 1f);
            _b.Flush(_root);
            done.Add(new Placed { name = "big fish table", b = new Bounds(new Vector3(BigX, (BigTop + 0.08f) * 0.5f, BigZ), new Vector3(BigL, BigTop + 0.08f, BigW)), inside = true, on = "" });

            // on the top: the day's catch in a row, two slicing knives, one more knife by the gutted fish
            Kind knife = ItemKind("slicing knife M"), bucket = ItemKind("bucket");
            for (int i = 0; i < 6 && fish.Count > 0; i++)
            {
                Kind f = fish[i % fish.Count];
                PutItem(done, f, Quaternion.Euler(0f, 90f + (i % 2 == 0 ? 6f : -8f), 0f) * LayFlat(f.b),
                        new Vector3(BigX - 1.1f + i * 0.36f, BigTop, BigZ - 0.15f), false, true, "big table", ref n, ref missing, "fish");
            }
            if (knife != null)
            {
                PutItem(done, knife, Quaternion.Euler(0f, 10f, 0f) * LayFlat(knife.b), new Vector3(BigX - 0.55f, BigTop, BigZ + 0.33f), false, true, "big table", ref n, ref missing, "slicing knife M");
                PutItem(done, knife, Quaternion.Euler(0f, -25f, 0f) * LayFlat(knife.b), new Vector3(BigX + 0.6f, BigTop, BigZ + 0.3f), false, true, "big table", ref n, ref missing, "slicing knife M");
            }
            else missing += (missing.Length > 0 ? ", " : "") + "slicing knife M";
            PutItem(done, bucket, Quaternion.Euler(0f, 15f, 0f), new Vector3(BigX + 0.8f, Shelf + 0.03f, BigZ), false, true, "big table", ref n, ref missing, "bucket");
        }

        private static string BarrelPyramid(Terrain ter, Transform island, List<Placed> done, Kind barrel, ref int n, ref string missing)
        {
            int rows = _cfgPyramidRows.Value;
            if (rows <= 0) return "";
            if (barrel == null) { missing += (missing.Length > 0 ? ", " : "") + "barrel water"; return ""; }
            // "back": against the back wall (house z -, the west side) at the user's F9 point; "gable": the old place at the
            // south gable (house x +). The barrel's own axis (y) runs across the wall: along house z for the back wall, house x for the gable.
            bool back = !string.Equals(_cfgPyramidWall.Value, "gable", StringComparison.OrdinalIgnoreCase);
            Quaternion lie = Quaternion.Euler(0f, 0f, 90f);                      // axis along house x
            if (back) lie = Quaternion.Euler(0f, 90f, 0f) * lie;                 // axis along house z
            Bounds rb = RotBounds(barrel, lie);
            float len = back ? rb.size.z : rb.size.x;                             // the barrel's length: its depth out from the wall
            float d = (back ? Mathf.Max(rb.size.x, rb.size.y) : Mathf.Max(rb.size.y, rb.size.z)) + 0.02f;   // diameter + a hair of space
            float gap = _cfgPyramidGap.Value;                                      // round 2 (user's screenshot): 10 cm off the wall
            float cx, cz;                                                          // the pyramid's middle, house metres
            if (back)
            {
                cx = _cfgPyramidX.Value;
                cz = -(float)(FishHousePlan.Wd * 0.5 + BuildingRules.PlinthLedge) - gap - len * 0.5f;
            }
            else
            {
                float wallX = (float)(FishHousePlan.L * 0.5 + BuildingRules.PlinthLedge);   // the plinth's outer face
                cx = wallX + gap + len * 0.5f;
                cz = _cfgPyramidZ.Value;
            }
            // a row's barrel at offset 'off' along the wall, at height y
            Vector3 At(float off, float y) { return back ? new Vector3(cx + off, y, cz) : new Vector3(cx, y, cz + off); }
            // one level base: the highest ground under the bottom row (the ice never lower than 1.15)
            float g = float.MinValue;
            for (int i = 0; i < rows; i++)
                g = Mathf.Max(g, GroundRel(ter, island, At((i - (rows - 1) * 0.5f) * d, 0f), (float)FishHousePlan.IceY));
            int k = 0;
            for (int r = 0; r < rows; r++)
            {
                int inRow = rows - r;
                float y = g + r * d * 0.8660254f;
                for (int i = 0; i < inRow; i++)
                {
                    // each turned about its own axis for variety, but only by whole quarter turns: placing goes by the turned BOX
                    // round the barrel, and an odd angle (the old 47 deg steps) made that box bigger, so the barrels sat askew,
                    // floating and out of line (user's screenshot)
                    Quaternion q = lie * Quaternion.Euler(0f, (k * 3 % 4) * 90f, 0f);
                    PutItem(done, barrel, q, At((i - (inRow - 1) * 0.5f) * d, y), true, false, r > 0 ? "pyramid" : "", ref n, ref missing, "barrel water");
                    k++;
                }
            }
            return "barrel pyramid: " + k + " barrels in " + rows + " rows against the " + (back ? "back wall (F9)" : "south gable") + ", "
                   + (g + (rows - 1) * d * 0.866f + d).ToString("F1") + " m high over the floor line";
        }

        // every prop inside its room and clear of the others and of the workshop's posts (stacked ones may touch what they stand on)
        private static string CheckFittings(List<Placed> done)
        {
            const float Tol = 0.02f;
            var faults = new List<string>();
            var posts = new[] { new Bounds(new Vector3(-9.9f, 2f, 4.4f), new Vector3(0.2f, 4f, 0.2f)), new Bounds(new Vector3(-6.0f, 2f, 4.4f), new Vector3(0.2f, 4f, 0.2f)),
                                new Bounds(new Vector3(-9.9f, 2f, 0f), new Vector3(0.2f, 4f, 0.2f)) };
            for (int i = 0; i < done.Count; i++)
            {
                Placed a = done[i];
                if (a.inside && (a.b.min.x < -10.001f || a.b.max.x > -1.999f || a.b.min.z < -4.301f || a.b.max.z > 4.501f))
                    faults.Add(a.name + " sticks out of the workshop");
                foreach (Bounds p in posts)
                    if (Overlap(a.b, p, Tol)) faults.Add(a.name + " hits a post");
                for (int j = i + 1; j < done.Count; j++)
                {
                    Placed b = done[j];
                    if (a.on.Length > 0 || b.on.Length > 0) continue;   // things on a table / in a basket
                    if (Overlap(a.b, b.b, Tol)) faults.Add(a.name + " overlaps " + b.name);
                }
            }
            return faults.Count == 0 ? "NO FAULTS" : faults.Count + " fault(s): " + string.Join("; ", faults.ToArray());
        }

        private static bool Overlap(Bounds a, Bounds b, float tol)
        {
            return a.min.x < b.max.x - tol && b.min.x < a.max.x - tol && a.min.y < b.max.y - tol && b.min.y < a.max.y - tol
                   && a.min.z < b.max.z - tol && b.min.z < a.max.z - tol;
        }
    }
}
