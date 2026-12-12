using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The other harbour buildings, built with the trading house's kit (TradeHouse.cs):
    //  - The fish house ("Feldolgozóépület", the user's 1:100 drawing): 20 x 9 m, eaves 4.5 / ridge 7.2 m from the
    //    ground. Closed part 12 m (east: tryworks 4 m + salting room 8 m) - NOT walkable, doors shut, dark windows;
    //    open covered workshop 8 m (west, open to the front and the west end) - walkable: floor, work table with fish,
    //    a rail with hanging fish, barrels. Seen from the dock (north) the closed part is on the left, as drawn.
    //  - The whale station: an outdoor flensing deck of planks at the bay's western shore, a slipway down into the
    //    water (whales were hauled up on it), a capstan, a whale-jaw arch over the slipway's head, a tool rack, barrels.
    // Fish, barrels and crates are static copies of the game's item looks.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgFishOn, _cfgWhaleOn, _cfgFishChimney;
        private static ConfigEntry<float> _cfgFishX, _cfgFishZ, _cfgFishBearing, _cfgFishFloor, _cfgWhaleX, _cfgWhaleZ, _cfgWhaleBearing;

        private const float FL = 20f, FOpenX = -2f;   // fish house length; the open workshop is west of x = -2

        private static void BindHarbourConfig(ConfigFile cfg)
        {
            _cfgFishOn = cfg.Bind("FishHouse", "Enabled", true, "The fish house next to the trading house (only its open, roofed workshop can be walked into).");
            _cfgFishX = cfg.Bind("FishHouse", "X", -135f, "Middle of the fish house: metres east of the island's centre.");
            _cfgFishZ = cfg.Bind("FishHouse", "Z", 121f, "Middle of the fish house: metres north of the island's centre.");
            _cfgFishBearing = cfg.Bind("FishHouse", "FrontBearing", 0f, "The long front side faces this direction (0 = north, the dock).");
            _cfgFishFloor = cfg.Bind("FishHouse", "FloorHeight", 2.2f, "Height of the floor above the sea; the ground under the house is lowered to 0.45 m below it.");
            _cfgFishChimney = cfg.Bind("FishHouse", "Chimney", true, "The chimney over the tryworks stove (the closed part cannot be entered, so it is only decoration; independent of [Buildings] Chimneys).");
            _cfgWhaleOn = cfg.Bind("WhaleStation", "Enabled", true, "The outdoor whale flensing deck with a slipway on the bay's western shore.");
            _cfgWhaleX = cfg.Bind("WhaleStation", "X", -171f, "Middle of the deck: metres east of the island's centre.");
            _cfgWhaleZ = cfg.Bind("WhaleStation", "Z", 153f, "Middle of the deck: metres north of the island's centre.");
            _cfgWhaleBearing = cfg.Bind("WhaleStation", "SlipwayBearing", 53f, "The slipway runs down into the water in this direction (degrees, 0 = north).");
            BindInnConfig(cfg);
            BindBoathouseConfig(cfg);
            BindVillageConfig(cfg);
            BindPropsConfig(cfg);
            BindTextureConfig(cfg);
            _cfgFurniture = cfg.Bind("Buildings", "Furniture", false, "Furniture, fittings and the game's barrels/crates/fish inside and round the buildings (off while the structure is being fixed).");
            _cfgChimneys = cfg.Bind("Buildings", "Chimneys", false, "The chimneys of the trading house and the fish house.");
            _cfgLamps = cfg.Bind("Buildings", "Lamps", false, "The oil lamps (lanterns and their lights) of the buildings.");
            BindValidatorConfig(cfg);
            BindLitWindowsConfig(cfg);
        }

        // no stones on any of the harbour buildings (IslandRocks asks this)
        internal static bool BlocksAny(float x, float z)
        {
            if (Blocks(x, z)) return true;
            if (_cfgFishOn != null && _cfgFishOn.Value && InRect(x, z, _cfgFishX.Value, _cfgFishZ.Value, _cfgFishBearing.Value, FL * 0.5f + 8f, -W * 0.5f - 9f, W * 0.5f + 8f))
                return true;
            if (_cfgWhaleOn != null && _cfgWhaleOn.Value && InRect(x, z, _cfgWhaleX.Value, _cfgWhaleZ.Value, _cfgWhaleBearing.Value, 9f, -9f, 30f))
                return true;
            if (InnBlocks(x, z) || BoatBlocks(x, z) || VillageBlocks(x, z) || PropsBlocks(x, z)) return true;
            return false;
        }

        private static bool InRect(float x, float z, float cx, float cz, float bearing, float hx, float z0, float z1)
        {
            Vector3 d = Quaternion.Inverse(Quaternion.Euler(0f, bearing, 0f)) * new Vector3(x - cx, 0f, z - cz);
            return Mathf.Abs(d.x) < hx && d.z > z0 && d.z < z1;
        }

        private static ConfigEntry<bool> _cfgFurniture, _cfgChimneys, _cfgLamps;
        internal static bool Furniture { get { return _cfgFurniture != null && _cfgFurniture.Value; } }
        internal static bool Chimneys { get { return _cfgChimneys != null && _cfgChimneys.Value; } }
        internal static bool Lamps { get { return _cfgLamps != null && _cfgLamps.Value; } }

        // ------------------------------------------------------------ the fish house

        // The fish house is rule-based now (FishHousePlan.cs, validated by BuildingCheck.cs); the old hand-placed version is
        // in ..\backup_2026-12-12_05_before_fish_house. Its furniture (table, fish rail, the game's fish/barrels) and the
        // hoist arm come back later, validated too.
        internal static string BuildFishHouse(Transform island)
        {
            if (_cfgFishOn == null || !_cfgFishOn.Value) return "fish house: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = island.GetComponentInChildren<Terrain>();
            float x = _cfgFishX.Value, z = _cfgFishZ.Value, yaw = _cfgFishBearing.Value, floor = _cfgFishFloor.Value;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float scx = (float)((FishHousePlan.SiteX0 + FishHousePlan.SiteX1) / 2), scz = (float)((FishHousePlan.SiteZ0 + FishHousePlan.SiteZ1) / 2);
            Vector3 sc = new Vector3(x, 0f, z) + rot * new Vector3(scx, 0f, scz);
            string low = ter != null ? LowerRect(ter, island, sc, rot, (float)((FishHousePlan.SiteX1 - FishHousePlan.SiteX0) / 2), (float)((FishHousePlan.SiteZ1 - FishHousePlan.SiteZ0) / 2),
                                                 floor - (float)BuildingRules.SiteDrop, (float)BuildingRules.SiteBlend) : "no terrain";
            Func<double, double, double> terrain = GroundSampler(ter, island);
            Func<double, double, double> ground = (gx, gz) => Math.Max(terrain(gx, gz), FishHousePlan.IceY);   // the dock's ice in front
            Model m = FishHousePlan.Build(x, z, yaw, floor, ground, Lamps, Chimneys || _cfgFishChimney.Value);
            Begin(island, "Cape Mercy fish house", new Vector3(x, floor, z), yaw, false);
            int tris = BuildModel(m);
            string check = CheckModel(m, island);
            return "fish house (rule-based): at x " + x.ToString("F0") + ", z " + z.ToString("F0") + ", front bearing " + yaw.ToString("F0") + ", floor " + floor.ToString("F2")
                   + " m (" + low + "); " + m.Parts.Count + " parts, " + tris + " triangles; " + string.Join("; ", m.Notes.ToArray()) + "; " + check + "; " + sw.ElapsedMilliseconds + " ms";
        }
        // a post from the floor to the plate, with knee braces towards -x/+x (bx) and -z/+z (bz)
        private static void Post(Vector3 p, int bx0, int bx1, int bz0, int bz1)
        {
            float h = _e - 0.22f;
            Box(_mTimber, p + new Vector3(0f, h * 0.5f, 0f), new Vector3(0.2f, h, 0.2f), true, 1f);
            foreach (int s in new[] { bx0, bx1 })
                if (s != 0) Box(_mTimber, Matrix4x4.TRS(p + new Vector3(s * 0.38f, h - 0.4f, 0f), Quaternion.Euler(0f, 0f, -s * 45f), Vector3.one), Vector3.zero, new Vector3(0.12f, 0.95f, 0.1f), false, 1f);
            foreach (int s in new[] { bz0, bz1 })
                if (s != 0) Box(_mTimber, Matrix4x4.TRS(p + new Vector3(0f, h - 0.4f, s * 0.38f), Quaternion.Euler(s * 45f, 0f, 0f), Vector3.one), Vector3.zero, new Vector3(0.1f, 0.95f, 0.12f), false, 1f);
        }

        // a tie beam with a king post and two struts across the building at x
        private static void OpenTruss(float x)
        {
            Box(_mTimber, new Vector3(x, _e - 0.11f, 0f), new Vector3(0.2f, 0.22f, W - 0.1f), false, 1f);
            Box(_mTimber, new Vector3(x, (_e + _r) * 0.5f, 0f), new Vector3(0.18f, _r - _e, 0.18f), false, 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                // struts from the king post's foot up to the middle of the rafters
                Vector3 a = new Vector3(x, _e + 0.1f, 0f), b = new Vector3(x, _e + (_r - _e) * 0.5f - 0.15f, s * W * 0.25f);
                Vector3 mid = (a + b) * 0.5f, d = b - a;
                Box(_mTimber, Matrix4x4.TRS(mid, Quaternion.LookRotation(d, Vector3.right), Vector3.one), Vector3.zero, new Vector3(0.12f, 0.14f, d.magnitude), false, 1f);
                // the rafter pair under the roof
                Vector3 e = new Vector3(x, _e, s * (W * 0.5f)), r = new Vector3(x, _r, 0f);
                Box(_mTimber, Matrix4x4.TRS((e + r) * 0.5f + new Vector3(0f, -0.12f, 0f), Quaternion.LookRotation(r - e, Vector3.right), Vector3.one), Vector3.zero, new Vector3(0.14f, 0.18f, (r - e).magnitude), false, 1f);
            }
        }

        // the gable triangle at x (outside face towards "side"), and its solid steps
        private static void GableAt(float x, float side)
        {
            float xo = x, xi = x - side * WallT, hz = W * 0.5f;
            var mb = _b.Get(_mWall);
            Vector3 n = new Vector3(side, 0f, 0f);
            mb.Tri(new Vector3(xo, _e, -hz), new Vector3(xo, _e, hz), new Vector3(xo, _r, 0f), n, 2f, true);
            mb.Tri(new Vector3(xi, _e, -hz), new Vector3(xi, _e, hz), new Vector3(xi, _r, 0f), -n, 2f, true);
            for (int k = 0; k < 4; k++)
            {
                float y0 = _e + k * (_r - _e) / 4f, y1 = y0 + (_r - _e) / 4f;
                float half = hz * (1f - (k + 0.5f) / 4f);
                Solid(Matrix4x4.identity, new Vector3(x - side * WallT * 0.5f, (y0 + y1) * 0.5f, 0f), new Vector3(WallT, y1 - y0, half * 2f));
            }
        }

        // the roof over a building of length len (like the trading house's, without the inner trusses)
        private static void RoofOver(float len)
        {
            float pitch = Mathf.Atan2(_r - _e, W * 0.5f);
            float over = 0.6f, gableOver = 0.4f, th = 0.16f;
            float run = W * 0.5f + over, slopeL = run / Mathf.Cos(pitch) + 0.12f;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 d = new Vector3(0f, -Mathf.Sin(pitch), s * Mathf.Cos(pitch));
                Vector3 n = new Vector3(0f, Mathf.Cos(pitch), s * Mathf.Sin(pitch));
                Vector3 cc = new Vector3(0f, _r, 0f) + d * (slopeL * 0.5f - 0.12f) + n * (th * 0.5f);
                Matrix4x4 f = Matrix4x4.TRS(cc, Quaternion.LookRotation(d, n), Vector3.one);
                Box(_mRoof, f, Vector3.zero, new Vector3(len + 2f * gableOver, th, slopeL), true, 2f);
                Box(_mTimber, f, new Vector3(0f, -0.05f, slopeL * 0.5f + 0.03f), new Vector3(len + 2f * gableOver, 0.24f, 0.05f), false, 1f);
                for (int g = -1; g <= 1; g += 2)
                    Box(_mTimber, f, new Vector3(g * (len * 0.5f + gableOver + 0.02f), -0.05f, 0f), new Vector3(0.05f, 0.26f, slopeL), false, 1f);
            }
            Box(_mTimber, new Vector3(0f, _r + th + 0.04f, 0f), new Vector3(len + 2f * gableOver, 0.12f, 0.3f), false, 1f);
            Box(_mTimber, new Vector3(0f, _r - 0.12f, 0f), new Vector3(len - 0.4f, 0.2f, 0.18f), false, 1f);
        }

        // a shut double barn door in the opening (solid), X-braced on the outside
        private static void ShutBarnDoor(Matrix4x4 f, Hole o)
        {
            float t = WallT * 0.5f, lw = o.w * 0.5f;
            Box(_mTimber, f, new Vector3(o.u, o.y1 * 0.5f, 0f), new Vector3(o.w, o.y1, 0.08f), true, 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                Matrix4x4 lf = f * Matrix4x4.TRS(new Vector3(o.u + s * lw * 0.5f, o.y1 * 0.5f, t * 0.4f), Quaternion.identity, Vector3.one);
                Box(_mTimber, lf, new Vector3(0f, (o.y1 - 0.15f) * 0.5f, 0f), new Vector3(lw - 0.04f, 0.14f, 0.05f), false, 1f);
                Box(_mTimber, lf, new Vector3(0f, -(o.y1 - 0.15f) * 0.5f, 0f), new Vector3(lw - 0.04f, 0.14f, 0.05f), false, 1f);
                float dh = o.y1 - 0.3f, dw = lw - 0.2f, diag = Mathf.Atan2(dh, dw) * Mathf.Rad2Deg, dl = Mathf.Sqrt(dw * dw + dh * dh) - 0.1f;
                Box(_mTimber, lf * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, diag)), Vector3.zero, new Vector3(dl, 0.12f, 0.05f), false, 1f);
                Box(_mTimber, lf * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -diag)), Vector3.zero, new Vector3(dl, 0.12f, 0.05f), false, 1f);
                Box(_mIron, lf, new Vector3(-s * (lw * 0.5f - 0.15f), 0.1f, 0.04f), new Vector3(0.05f, 0.25f, 0.05f), false);
            }
            Box(_mTimber, f, new Vector3(o.u, o.y1 + 0.08f, t + 0.03f), new Vector3(o.w + 0.3f, 0.16f, 0.08f), false, 1f);
        }

        // a shut ordinary door (solid) with its frame
        private static void ShutDoor(Matrix4x4 f, Hole o)
        {
            DoorFrame(f, o);
            Box(_mTimber, f, new Vector3(o.u, o.y1 * 0.5f, 0f), new Vector3(o.w, o.y1, 0.06f), true, 1f);
            Box(_mTimber, f, new Vector3(o.u, o.y1 * 0.5f, WallT * 0.5f - 0.04f), new Vector3(o.w * 0.85f, 0.12f, 0.03f), false, 1f);
            Box(_mIron, f, new Vector3(o.u + o.w * 0.35f, 1.0f, WallT * 0.5f - 0.02f), new Vector3(0.05f, 0.12f, 0.06f), false);
        }

        private static void Table(Vector3 p, float w, float d, float h)
        {
            Box(_mTimber, p + new Vector3(0f, h - 0.04f, 0f), new Vector3(w, 0.08f, d), true, 1f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(_mTimber, p + new Vector3(sx * (w * 0.5f - 0.1f), (h - 0.08f) * 0.5f, sz * (d * 0.5f - 0.1f)), new Vector3(0.1f, h - 0.08f, 0.1f), false, 1f);
            Box(_mTimber, p + new Vector3(0f, 0.25f, 0f), new Vector3(w - 0.3f, 0.04f, d - 0.25f), false, 1f);
        }

        // steps from the floor's edge at "edge" down to y (building-local), going out in direction "yaw" (0 = +z), "width" wide
        private static void Steps(Vector3 edge, float yaw, float width, float toY)
        {
            if (toY > -0.1f) return;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 dir = q * Vector3.forward;
            int n = Mathf.Max(2, Mathf.CeilToInt(-toY / 0.19f));
            float rise = -toY / n, tread = 0.3f;
            for (int k = 0; k < n - 1; k++)
            {
                float top = -rise * (k + 1);
                Box(_mTimber, Matrix4x4.TRS(edge + dir * (tread * (k + 0.5f)) + new Vector3(0f, top - 0.3f, 0f), q, Vector3.one), Vector3.zero, new Vector3(width, 0.6f, tread), false, 1f);
            }
            float len = n * tread, hyp = Mathf.Sqrt(len * len + toY * toY);
            float ang = Mathf.Atan2(-toY, len) * Mathf.Rad2Deg;
            Vector3 mid = edge + dir * (len * 0.5f) + new Vector3(0f, toY * 0.5f - 0.06f, 0f);
            Solid(Matrix4x4.TRS(mid, q * Quaternion.Euler(ang, 0f, 0f), Vector3.one), Vector3.zero, new Vector3(width, 0.12f, hyp + 0.1f));
        }

        // ground height relative to the current building's floor at a building-local point (terrain or the dock ice)
        private static float GroundRel(Terrain ter, Transform island, Vector3 local, float iceY)
        {
            Vector3 il = _root.localPosition + _root.localRotation * MX(local, _mirror);
            float y = iceY;
            if (ter != null)
            {
                Vector3 wp = island.TransformPoint(new Vector3(il.x, 0f, il.z));
                y = Mathf.Max(y, ter.SampleHeight(wp) + ter.transform.position.y - island.position.y);
            }
            return y - _root.localPosition.y;
        }

        // Lowers the terrain inside a rotated rectangle (island-local centre c) to at most maxY, blending back over "blend" metres.
        private static string LowerRect(Terrain ter, Transform island, Vector3 c, Quaternion rot, float hx, float hz, float maxY, float blend)
        {
            try
            {
                TerrainData td = ter.terrainData;
                int res = td.heightmapResolution;
                Vector3 tpos = ter.transform.position;
                Vector3 wc = island.TransformPoint(new Vector3(c.x, 0f, c.z));
                float reach = Mathf.Sqrt(hx * hx + hz * hz) + blend;
                float cellX = td.size.x / (res - 1), cellZ = td.size.z / (res - 1);
                int i0 = Mathf.Clamp(Mathf.FloorToInt((wc.x - reach - tpos.x) / cellX), 0, res - 1), i1 = Mathf.Clamp(Mathf.CeilToInt((wc.x + reach - tpos.x) / cellX), 0, res - 1);
                int j0 = Mathf.Clamp(Mathf.FloorToInt((wc.z - reach - tpos.z) / cellZ), 0, res - 1), j1 = Mathf.Clamp(Mathf.CeilToInt((wc.z + reach - tpos.z) / cellZ), 0, res - 1);
                int w = i1 - i0 + 1, d = j1 - j0 + 1;
                if (w < 2 || d < 2) return "ground not lowered";
                float[,] hs = td.GetHeights(i0, j0, w, d);
                float target = (island.TransformPoint(new Vector3(0f, maxY, 0f)).y - tpos.y) / td.size.y;
                Quaternion inv = Quaternion.Inverse(rot);
                int changed = 0;
                for (int j = 0; j < d; j++)
                    for (int i = 0; i < w; i++)
                    {
                        Vector3 p = inv * new Vector3(tpos.x + (i0 + i) * cellX - wc.x, 0f, tpos.z + (j0 + j) * cellZ - wc.z);
                        float ex = Mathf.Max(0f, Mathf.Abs(p.x) - hx), ez = Mathf.Max(0f, Mathf.Abs(p.z) - hz);
                        float dist = Mathf.Sqrt(ex * ex + ez * ez);
                        if (dist >= blend) continue;
                        float t = Mathf.Clamp01(dist / blend); t = t * t * (3f - 2f * t);
                        float nh = Mathf.Min(hs[j, i], Mathf.Lerp(target, hs[j, i], t));
                        if (nh < hs[j, i] - 1e-6f) { hs[j, i] = nh; changed++; }
                    }
                if (changed > 0) td.SetHeights(i0, j0, hs);
                return "ground lowered at " + changed + " terrain points";
            }
            catch (Exception e) { return "lowering the ground failed: " + e.Message; }
        }

        private static void AddLamp(Vector3 p, float range)
        {
            if (!Lamps) return;
            var lg = new GameObject("lamp");
            lg.transform.SetParent(_root, false);
            lg.transform.localPosition = MX(p, _mirror);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.74f, 0.45f);
            l.range = range;
            l.intensity = 0.9f;
            l.shadows = LightShadows.None;
            if (_lantern != null) CopyVisual(_lantern, _root, p + new Vector3(0f, -0.25f, 0f), 0f, false);
        }

        // ------------------------------------------------------------ the game's models: barrels, crates, fish

        private static List<Kind> _kBarrels, _kCrates, _kFish;
        private static Kind _hatchet;   // the game's hatchet (looks only), for the woodsheds

        private static void Gather()
        {
            if (_kBarrels != null) return;
            _kBarrels = new List<Kind>(); _kCrates = new List<Kind>(); _kFish = new List<Kind>();
            GameObject[] dir = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
            if (dir == null) { _kBarrels = null; return; }
            // only these two kinds of fish are used anywhere (the user's wish)
            string[] fishWords = { "north fish", "trout" };
            string[] notFish = { "crate", "barrel", "rod", "bait", "net", "hook", "lure", "pole", "basket", "box", "jar", "bag", "sack", "charcoal", "chart", "wheel", "steel", "reel", "carpet", "peel" };
            var names = new HashSet<string>();
            foreach (GameObject g in dir)
            {
                if (g == null) continue;
                string n = g.name.ToLowerInvariant();
                Bounds b;
                bool barrel = n.Contains("barrel") || n.Contains("cask") || n.Contains("keg");
                bool crate = n.Contains("crate") || (n.Contains("box") && !n.Contains("tinder") && !n.Contains("match"));
                bool fish = false;
                foreach (string fw in fishWords) if (n.Contains(fw)) { fish = true; break; }
                if (fish) foreach (string nf in notFish) if (n.Contains(nf)) { fish = false; break; }
                if (n.Contains("slice") || n.Contains("fillet")) fish = false;   // whole fish only
                if (_hatchet == null && (n.Contains("hatchet") || (n.Contains("axe") && !n.Contains("wax"))))
                {
                    Bounds hb;
                    if (VisualBounds(g, out hb)) _hatchet = new Kind { src = g, b = hb, name = g.name };
                    continue;
                }
                if (!barrel && !crate && !fish) continue;
                if (!VisualBounds(g, out b) || !names.Add(n)) continue;
                var k = new Kind { src = g, b = b, name = g.name };
                float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (fish && big > 0.15f && big < 2.2f && _kFish.Count < 8) _kFish.Add(k);
                else if (barrel && b.size.y > 0.35f && b.size.y < 1.6f && b.size.x < 1.4f && _kBarrels.Count < 6) _kBarrels.Add(k);
                else if (crate && b.size.y > 0.2f && b.size.y < 1.4f && b.size.x < 1.6f && b.size.z < 1.6f && _kCrates.Count < 6) _kCrates.Add(k);
            }
        }

        private static string KindNames(List<Kind> l)
        {
            if (l == null || l.Count == 0) return "none";
            string s = "";
            foreach (Kind k in l) s += (s.Length > 0 ? ", " : "") + k.name + " (" + k.b.size.x.ToString("F2") + "x" + k.b.size.y.ToString("F2") + "x" + k.b.size.z.ToString("F2") + ")";
            return s;
        }

        // a copy of the item's look with any rotation; "top" = the target is where its top goes (hanging), else its bottom
        private static bool PropAt(Kind k, Quaternion rot, Vector3 target, bool top, bool solid)
        {
            try
            {
                Bounds rb = new Bounds();
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = k.b.center + Vector3.Scale(k.b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    p = rot * p;
                    if (i == 0) rb = new Bounds(p, Vector3.zero); else rb.Encapsulate(p);
                }
                Vector3 pos = target - new Vector3(rb.center.x, top ? rb.max.y : rb.min.y, rb.center.z);
                var go = new GameObject("prop " + k.src.name);
                go.transform.SetParent(_root, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = rot;
                Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
                foreach (MeshRenderer r in Looks(k.src))
                {
                    Matrix4x4 m = inv * r.transform.localToWorldMatrix;
                    var part = new GameObject(r.name);
                    part.transform.SetParent(go.transform, false);
                    part.transform.localPosition = m.MultiplyPoint3x4(Vector3.zero);
                    part.transform.localRotation = m.rotation;
                    part.transform.localScale = m.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var mr = part.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = r.sharedMaterials;
                }
                if (solid)
                {
                    go.layer = 14;
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = k.b.center; bc.size = k.b.size;
                }
                return true;
            }
            catch (Exception e) { _notes += "; a prop failed: " + e.Message; return false; }
        }

        // the rotation that lays a fish on its side (its thinnest side down, its length along x)
        private static Quaternion LayFlat(Bounds b)
        {
            Vector3 s = b.size;
            if (s.y <= s.x && s.y <= s.z) return s.z > s.x ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            if (s.x <= s.z) return Quaternion.Euler(0f, 90f, 90f);   // thinnest along x: roll it over, length (z) along x
            return Quaternion.Euler(90f, 0f, 0f);                    // thinnest along z
        }

        // the rotation that hangs a fish by one end (its length pointing down)
        private static Quaternion HangDown(Bounds b)
        {
            Vector3 s = b.size;
            if (s.y >= s.x && s.y >= s.z) return Quaternion.identity;
            return s.z >= s.x ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.Euler(0f, 0f, 90f);
        }

        private static string FishHouseProps(Terrain ter, Transform island, float railY, float railZ, float front)
        {
            Gather();
            if (_kBarrels == null) return "props: the game's item list is not ready";
            int n = 0;
            // fish on the work table and hanging from the rail
            for (int i = 0; i < 4 && _kFish.Count > 0; i++)
            {
                Kind k = _kFish[i % _kFish.Count];
                if (PropAt(k, Quaternion.Euler(0f, (i % 2) * 180f + (i - 1.5f) * 6f, 0f) * LayFlat(k.b), new Vector3(-7.1f + i * 0.72f, 0.9f, 0.3f + ((i % 2) - 0.5f) * 0.25f), false, false)) n++;
            }
            int hung = 0;
            for (float x = -9.2f; x <= FOpenX - 0.7f && _kFish.Count > 0; x += 0.7f, hung++)
            {
                Kind k = _kFish[hung % _kFish.Count];
                if (PropAt(k, Quaternion.Euler(0f, hung * 23f, 0f) * HangDown(k.b), new Vector3(x, railY - 0.22f, railZ), true, false)) n++;
            }
            // barrels and crates by the partition and in the corners of the workshop
            for (int i = 0; i < 4 && _kBarrels.Count > 0; i++)
            {
                Kind k = _kBarrels[i % Mathf.Min(3, _kBarrels.Count)];
                float r = Mathf.Max(k.b.size.x, k.b.size.z) * 0.5f;
                if (PropAt(k, Quaternion.Euler(0f, i * 41f, 0f), new Vector3(FOpenX - r - 0.05f, 0f, 3.7f - r - i * (2f * r + 0.05f)), false, true)) n++;
            }
            for (int i = 0; i < 3 && _kCrates.Count > 0; i++)
            {
                Kind k = _kCrates[(i + 1) % _kCrates.Count];
                if (PropAt(k, Quaternion.Euler(0f, i * 7f, 0f), new Vector3(-9.3f + i * (k.b.size.x + 0.08f), 0f, -2.6f), false, true)) n++;
            }
            // outside by the barn door, on the dock's ice
            for (int i = 0; i < 3 && _kBarrels.Count > 0; i++)
            {
                Kind k = _kBarrels[(i + 2) % _kBarrels.Count];
                Vector3 bp = new Vector3(2.4f - i * 0.75f, 0f, W * 0.5f + 0.6f + (i % 2) * 0.5f);
                bp.y = GroundRel(ter, island, bp, 1.15f);
                if (PropAt(k, Quaternion.Euler(0f, i * 57f, 0f), bp, false, true)) n++;
            }
            return "props: " + n + " (fish: " + KindNames(_kFish) + ")";
        }

        // ------------------------------------------------------------ the whale station

        internal static string BuildWhaleStation(Transform island)
        {
            if (_cfgWhaleOn == null || !_cfgWhaleOn.Value) return "whale station: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = island.GetComponentInChildren<Terrain>();
            const float DX = 5f, DZ = 4.5f;   // the deck: 10 x 9 m
            float x = _cfgWhaleX.Value, z = _cfgWhaleZ.Value, yaw = _cfgWhaleBearing.Value;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            // the deck lies a little above the highest ground under it
            float top = 1.2f;
            if (ter != null)
                for (float a = -DX; a <= DX + 0.01f; a += 2.5f)
                    for (float b = -DZ; b <= DZ + 0.01f; b += 2.25f)
                    {
                        Vector3 il = new Vector3(x, 0f, z) + rot * new Vector3(a, 0f, b);
                        Vector3 wp = island.TransformPoint(il);
                        top = Mathf.Max(top, ter.SampleHeight(wp) + ter.transform.position.y - island.position.y + 0.25f);
                    }
            Begin(island, "Cape Mercy whale station", new Vector3(x, top, z), yaw, false);
            Material bone = Lighthouse.Plain("whale bone", new Color(0.78f, 0.74f, 0.64f), 0f, 0.2f);

            // deck, edge beams, posts down to the ground
            Box(_mDeck, new Vector3(0f, -0.07f, 0f), new Vector3(2f * DX, 0.14f, 2f * DZ), true);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(_mTimber, new Vector3(s * (DX - 0.1f), -0.25f, 0f), new Vector3(0.2f, 0.25f, 2f * DZ), false, 1f);
                Box(_mTimber, new Vector3(0f, -0.25f, s * (DZ - 0.1f)), new Vector3(2f * DX, 0.25f, 0.2f), false, 1f);
            }
            for (float a = -DX + 0.25f; a <= DX; a += (2f * DX - 0.5f) / 3f)
                for (float b = -DZ + 0.25f; b <= DZ; b += (2f * DZ - 0.5f) / 2f)
                    Pile(ter, island, new Vector3(a, -0.14f, b), 0.13f);

            // the slipway: from the deck's water side down into the sea, cleats across it for footing
            float endY = -1.8f - top;
            float slope = 13f * Mathf.Deg2Rad;
            float len = -endY / Mathf.Tan(slope), hyp = -endY / Mathf.Sin(slope);
            const float SW = 7f;
            Quaternion down = Quaternion.Euler(13f, 0f, 0f);
            Vector3 smid = new Vector3(0f, endY * 0.5f - 0.07f, DZ + len * 0.5f);
            Matrix4x4 sf = Matrix4x4.TRS(smid, down, Vector3.one);
            Box(_mDeck, sf, Vector3.zero, new Vector3(SW, 0.14f, hyp + 0.05f), true);
            for (float u = -hyp * 0.5f + 0.4f; u < hyp * 0.5f; u += 0.9f)
                Box(_mTimber, sf, new Vector3(0f, 0.11f, u), new Vector3(SW - 0.3f, 0.08f, 0.1f), false, 1f);
            for (int s = -1; s <= 1; s += 2)
                Box(_mTimber, sf, new Vector3(s * (SW * 0.5f + 0.1f), 0.02f, 0f), new Vector3(0.2f, 0.3f, hyp), false, 1f);
            for (float u = 1.5f; u < len; u += 3f)
                for (int s = -1; s <= 1; s += 2)
                    Pile(ter, island, new Vector3(s * (SW * 0.5f - 0.2f), -u * Mathf.Tan(slope) - 0.2f, DZ + u), 0.12f);

            // the whale-jaw arch over the slipway's head
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 prev = new Vector3(s * 2.9f, -0.3f, DZ - 0.3f);
                const int Seg = 12;
                for (int k = 1; k <= Seg; k++)
                {
                    float t = k / (float)Seg;
                    Vector3 p = new Vector3(s * (0.12f + 2.78f * Mathf.Cos(t * Mathf.PI * 0.5f)), -0.3f + 5.6f * Mathf.Pow(Mathf.Sin(t * Mathf.PI * 0.5f), 0.85f), DZ - 0.3f);
                    Vector3 d = p - prev;
                    float th = Mathf.Lerp(0.32f, 0.12f, t);
                    Box(bone, Matrix4x4.TRS((p + prev) * 0.5f, Quaternion.LookRotation(d, Vector3.forward), Vector3.one), Vector3.zero, new Vector3(th, th * 1.4f, d.magnitude + 0.06f), k <= 2);
                    prev = p;
                }
            }

            // the capstan at the back, its bars, and a rope coil; the spade rack (fittings: only with furniture)
            if (Furniture)
            {
            var mb = _b.Get(_mTimber);
            mb.Cyl(Matrix4x4.identity, new Vector3(0f, 0f, -DZ + 1.6f), 0.5f, 0.38f, 0.95f, 14, 1f);
            mb.Cyl(Matrix4x4.identity, new Vector3(0f, 0.95f, -DZ + 1.6f), 0.58f, 0.58f, 0.14f, 14, 1f);
            Solid(Matrix4x4.identity, new Vector3(0f, 0.55f, -DZ + 1.6f), new Vector3(1.1f, 1.1f, 1.1f));
            for (int k = 0; k < 2; k++)
                Box(_mTimber, Matrix4x4.TRS(new Vector3(0f, 1.0f, -DZ + 1.6f), Quaternion.Euler(0f, 45f + k * 90f, 0f), Vector3.one), Vector3.zero, new Vector3(3.2f, 0.09f, 0.09f), false, 1f);
            Material rope = _mRope ?? Lighthouse.Plain("rope", new Color(0.42f, 0.36f, 0.26f), 0f, 0.05f);
            _b.Get(rope).Cyl(Matrix4x4.identity, new Vector3(3.2f, 0f, -DZ + 1.2f), 0.45f, 0.45f, 0.22f, 14, 1f);

            // a rack of flensing spades on the east side
            Box(_mTimber, new Vector3(DX - 0.5f, 0.75f, -1.6f), new Vector3(0.12f, 1.5f, 0.12f), true, 1f);
            Box(_mTimber, new Vector3(DX - 0.5f, 0.75f, 1.0f), new Vector3(0.12f, 1.5f, 0.12f), true, 1f);
            Box(_mTimber, new Vector3(DX - 0.5f, 1.45f, -0.3f), new Vector3(0.1f, 0.1f, 2.8f), false, 1f);
            for (int k = 0; k < 4; k++)
            {
                float zz = -1.2f + k * 0.62f;
                Matrix4x4 tf = Matrix4x4.TRS(new Vector3(DX - 0.72f, 1.25f, zz), Quaternion.Euler(0f, 0f, -12f), Vector3.one);
                Box(_mTimber, tf, Vector3.zero, new Vector3(0.05f, 2.5f, 0.05f), false, 1f);
                Box(_mIron, tf, new Vector3(0f, -1.3f, 0f), new Vector3(0.03f, 0.3f, 0.2f), false);
            }
            }

            // the way up from the land behind the deck
            float back = GroundRel(ter, island, new Vector3(0f, 0f, -DZ - 1.2f), -5f);
            if (back < -0.15f) Steps(new Vector3(0f, 0f, -DZ - 0.05f), 180f, 3f, back);

            int tris = _b.Flush(_root);
            // barrels along the west side, a couple of crates
            Gather();
            int n = 0;
            if (Furniture && _kBarrels != null)
            {
                for (int i = 0; i < 6 && _kBarrels.Count > 0; i++)
                {
                    Kind k = _kBarrels[i % Mathf.Min(2, _kBarrels.Count)];
                    float r = Mathf.Max(k.b.size.x, k.b.size.z) * 0.5f + 0.03f;
                    if (PropAt(k, Quaternion.Euler(0f, i * 33f, 0f), new Vector3(-DX + 0.5f + r * (i / 3), 0f, -DZ + 0.6f + (i % 3) * (2f * r)), false, true)) n++;
                }
                for (int i = 0; i < 2 && _kCrates.Count > 0; i++)
                {
                    Kind k = _kCrates[i % _kCrates.Count];
                    if (PropAt(k, Quaternion.Euler(0f, 90f + i * 9f, 0f), new Vector3(-DX + 0.7f, 0f, 1.2f + i * (k.b.size.x + 0.1f)), false, true)) n++;
                }
            }
            if (Lamps) AddLampPost(new Vector3(DX - 0.4f, 0f, -DZ + 0.4f));
            return "whale station: at x " + x.ToString("F0") + ", z " + z.ToString("F0") + ", slipway bearing " + yaw.ToString("F0") + ", deck at "
                   + top.ToString("F2") + " m, slipway " + len.ToString("F1") + " m down to -1.8 m; " + tris + " triangles, " + _cols.childCount
                   + " colliders; " + n + " barrels/crates" + _notes + "; " + sw.ElapsedMilliseconds + " ms";
        }

        // a round wooden pile from "topLocal" down into the ground (or the sea floor)
        private static void Pile(Terrain ter, Transform island, Vector3 topLocal, float r)
        {
            float g = GroundRel(ter, island, topLocal, -6f) - 0.6f;
            float h = topLocal.y - g;
            if (h < 0.1f) return;
            _b.Get(_mPile).Cyl(Matrix4x4.identity, new Vector3(topLocal.x, g, topLocal.z), r, r, h, 8, 1f);
        }

        // a post with a lantern on an arm, and its light
        private static void AddLampPost(Vector3 p)
        {
            var b = new Builder();
            Builder keep = _b; _b = b;
            Box(_mTimber, p + new Vector3(0f, 1.4f, 0f), new Vector3(0.14f, 2.8f, 0.14f), true, 1f);
            Box(_mTimber, p + new Vector3(-0.3f, 2.7f, 0f), new Vector3(0.6f, 0.08f, 0.08f), false, 1f);
            b.Flush(_root);
            _b = keep;
            AddLamp(p + new Vector3(-0.55f, 2.6f, 0f), 6f);
        }
    }
}
