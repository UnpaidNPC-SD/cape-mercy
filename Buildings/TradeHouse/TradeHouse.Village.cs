using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Small village things for authenticity (the user's wish; places are temporary, "we'll arrange them later"):
    //  - fish drying racks (stockfish racks: A-frames with poles, the game's fish looks hanging in rows),
    //  - net drying racks (posts and a pole, a net drawn in code draped over it, cork floats),
    //  - woodsheds (open-front lean-to full of stacked logs, chopping block with an axe),
    //  - a well: a copy of the LOOKS of the game's own well model (found by name in the loaded scenes, e.g.
    //    "building_arab_well"); if none can be copied, a stone well with a windlass built in code.
    // Each kind's places are a list "x,z,bearing; x,z,bearing" in the config ([Village]), island-local metres.
    internal static partial class TradeHouse
    {
        private struct Spot { public float x, z, yaw; }

        private static ConfigEntry<bool> _cfgVillageOn;
        private static ConfigEntry<string> _cfgFishRacks, _cfgNetRacks, _cfgWoodsheds, _cfgWell, _cfgWellTemplate;
        private static List<Spot> _fishRacks = new List<Spot>(), _netRacks = new List<Spot>(), _woodsheds = new List<Spot>(), _wells = new List<Spot>();
        private static Material _mNet, _mLogs, _mCork;
        private static float _netScale = 0.45f;

        private static void BindVillageConfig(ConfigFile cfg)
        {
            _cfgVillageOn = cfg.Bind("Village", "Enabled", true, "Fish drying racks, net drying racks, woodsheds and the well.");
            _cfgFishRacks = cfg.Bind("Village", "FishRacks3", "-149,107.5,42; -156.5,104.5,48; -158.5,112,45; -147.5,99.5,51",
                "Fish drying racks: 'x,z,yaw' separated by ';' (metres east/north of the island's centre; yaw 0 = the rack runs east-west, turning clockwise). Default (user: the row on the dock ice looked artificial): a loose, staggered group on the open, windy slope 8-20 m behind (south-west of) the fish house, each rack along the slope's contour (NW-SE) so it stands level, angles 42..51.");
            _cfgNetRacks = cfg.Bind("Village", "NetRacks4", "-153.8,123,20; -159.8,126.8,44; -163.8,132.6,68; -165,139.6,92",
                "Net drying racks: 'x,z,bearing; ...' (bearing = the way the net faces). Default (user: a half-arc, the group facing the bay): 4 racks on an arc of radius 17 m round (-148, 139) (a point on the dock ice), on the west shore between the fish house and the whale station, each net facing the arc's centre (the bay).");
            _cfgWoodsheds = cfg.Bind("Village", "Woodsheds5", "-70.2,122.5,270; -115,105,0; -137.6,108.5,90",
                "Woodsheds: 'x,z,bearing; ...' (bearing = the open front faces this way, 0 = north). Default (the harbour master plan): one by each house with a stove, its open front and chopping block facing the house: the inn (behind its kitchen at the water end), the trading house (at its south gable, by the trading room), the fish house (behind it, in the work yard by the racks)");
            _cfgWell = cfg.Bind("Village", "Well2", "", "Wells: 'x,z,bearing; ...' (empty = none; the user did not want one).");
            _cfgWellTemplate = cfg.Bind("Village", "WellTemplate", "auto",
                "Name of the game object whose looks the well copies (the report lists the candidates); 'auto' = the first usable; 'code' = always the stone well built in code.");
            _fishRacks = ParseSpots(_cfgFishRacks.Value);
            _netRacks = ParseSpots(_cfgNetRacks.Value);
            _woodsheds = ParseSpots(_cfgWoodsheds.Value);
            _wells = ParseSpots(_cfgWell.Value);
        }

        private static List<Spot> ParseSpots(string s)
        {
            var list = new List<Spot>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (string part in s.Split(';'))
            {
                string[] f = part.Split(',');
                if (f.Length < 2) continue;
                float x, z, y = 0f;
                if (!float.TryParse(f[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                if (!float.TryParse(f[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out z)) continue;
                if (f.Length > 2) float.TryParse(f[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y);
                list.Add(new Spot { x = x, z = z, yaw = y });
            }
            return list;
        }

        private static bool VillageBlocks(float x, float z)
        {
            if (_lampPosts != null && LampsOn)
                foreach (Spot s in _lampPosts)
                    if ((x - s.x) * (x - s.x) + (z - s.z) * (z - s.z) < 9f) return true;   // the dock's lantern posts (Lamps.cs)
            if (_cfgVillageOn == null || !_cfgVillageOn.Value) return false;
            if (SmallModelsBlock(x, z)) return true;
            foreach (List<Spot> l in new[] { _fishRacks, _netRacks, _woodsheds, _wells, _upturned })
                foreach (Spot s in l)
                    if ((x - s.x) * (x - s.x) + (z - s.z) * (z - s.z) < 36f) return true;
            return false;
        }

        internal static float GroundAt(Terrain ter, Transform island, float x, float z)
        {
            if (ter == null) return 1.5f;
            // never below the bay's ice (1.15 m): things placed on the dock ice stand on it
            return Mathf.Max(1.15f, ter.SampleHeight(island.TransformPoint(new Vector3(x, 0f, z))) + ter.transform.position.y - island.position.y);
        }

        // a round pole from a to b (building-local)
        private static void Pole(Material m, Vector3 a, Vector3 b, float r, int sides = 8)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            _b.Get(m).Cyl(Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d / len), Vector3.one), Vector3.zero, r, r, len, sides, 1f);
        }

        private static void BeginAt(Terrain ter, Transform island, string name, Spot s)
        {
            Begin(island, name, new Vector3(s.x, GroundAt(ter, island, s.x, s.z), s.z), s.yaw, false);
        }

        internal static string BuildVillage(Transform island)
        {
            if (_cfgVillageOn == null || !_cfgVillageOn.Value) return "village things: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = island.GetComponentInChildren<Terrain>();
            if (_mWall == null) MakeMaterials();
            MakeVillageMaterials();
            Gather();
            string rep = "village things:";
            int fish = 0;
            for (int i = 0; i < _fishRacks.Count; i++) fish += FishRack(ter, island, _fishRacks[i], i);
            rep += " " + _fishRacks.Count + " fish racks (" + fish + " fish)";
            foreach (Spot s in _netRacks) NetRack(ter, island, s);
            rep += ", " + _netRacks.Count + " net racks";
            foreach (Spot s in _woodsheds) Woodshed(ter, island, s);
            rep += ", " + _woodsheds.Count + " woodsheds (hatchet: " + (_hatchet != null ? "the game's '" + _hatchet.name + "'" : "built in code") + ")";
            string well = "";
            foreach (Spot s in _wells) well = Well(ter, island, s);
            rep += ", " + _wells.Count + " well(s): " + well;
            rep += ", " + UpturnedBoats(ter, island);
            rep += ", " + CrabDecor(ter, island);
            rep += ", " + DockShovels(ter, island);
            return rep + "; " + sw.ElapsedMilliseconds + " ms";
        }

        // ------------------------------------------------------------ materials

        private static void MakeVillageMaterials()
        {
            if (_mNet != null) return;
            // the net: diamond meshes of brown cord, the rest see-through (Standard shader in cutout mode)
            const int N = 128;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int a = (x + y) & 31, b = (x - y + 1024) & 31;
                    bool cord = a < 3 || b < 3;
                    float sh = 0.85f + 0.15f * Hash(x / 8, y / 8);
                    px[y * N + x] = cord ? new Color32((byte)(84 * sh), (byte)(70 * sh), (byte)(50 * sh), 255) : new Color32(84, 70, 50, 0);
                }
            string netFrom;
            _mNet = NetPack(out netFrom);
            _netScale = netFrom != null ? 1.0f : 0.45f;   // the real net picture covers about 1 m
            if (_mNet == null)
            {
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy net", wrapMode = TextureWrapMode.Repeat, mipMapBias = -0.7f };
                tex.SetPixels32(px); tex.Apply(true, false);
                _mNet = new Material(Shader.Find("Standard")) { name = "cape mercy net", mainTexture = tex };
            }
            _mNet.SetFloat("_Mode", 1f);
            _mNet.SetFloat("_Cutoff", 0.4f);
            _mNet.SetFloat("_Glossiness", 0.05f);
            _mNet.EnableKeyword("_ALPHATEST_ON");
            _mNet.SetOverrideTag("RenderType", "TransparentCutout");
            _mNet.renderQueue = 2450;
            _mCork = Lighthouse.Plain("cork float", new Color(0.62f, 0.45f, 0.28f), 0f, 0.1f);

            // log ends: rows of round logs (one picture = 1 m), pale end grain, darker rings, bark rims, dark gaps
            const int L = 256;
            var lp = new Color32[L * L];
            var hg = new float[L * L];
            const float row = 30f;
            for (int y = 0; y < L; y++)
                for (int x = 0; x < L; x++)
                {
                    int r0 = (int)(y / row);
                    float best = 9f; float bestR = 1f; int bi = 0, bj = 0;
                    for (int r = r0 - 1; r <= r0 + 1; r++)
                    {
                        float off = (r & 1) * row * 0.5f;
                        int c0 = (int)((x - off) / row);
                        for (int c = c0 - 1; c <= c0 + 1; c++)
                        {
                            int rr = ((r % 9) + 9) % 9, cc = ((c % 9) + 9) % 9;   // repeats with the picture (256 / 30 ~ 8.5: close enough at the seams)
                            float cx = off + (c + 0.5f) * row + (Hash(rr, cc) - 0.5f) * 5f, cy = (r + 0.5f) * row + (Hash(cc, rr + 40) - 0.5f) * 5f;
                            float rad = row * (0.40f + 0.13f * Hash(rr + 7, cc + 3));
                            float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / rad;
                            if (d < best) { best = d; bestR = rad; bi = rr; bj = cc; }
                        }
                    }
                    Color col; float h;
                    if (best > 1f) { col = new Color(0.10f, 0.08f, 0.06f); h = 0f; }
                    else if (best > 0.86f) { col = new Color(0.33f, 0.24f, 0.17f) * (0.85f + 0.3f * Hash(x, y)); h = 0.7f; }
                    else
                    {
                        float ring = 0.5f + 0.5f * Mathf.Sin(best * bestR * 1.6f);
                        float tone = 0.85f + 0.25f * Hash(bi + 11, bj + 5);
                        col = Color.Lerp(new Color(0.80f, 0.68f, 0.50f), new Color(0.66f, 0.53f, 0.37f), ring * 0.6f) * tone;
                        if (Hash(bi * 5 + bj, 77) > 0.8f) col *= 0.8f;   // some older, greyer logs
                        h = 1f;
                    }
                    col.a = 1f;
                    lp[y * L + x] = col;
                    hg[y * L + x] = h;
                }
            var lt = new Texture2D(L, L, TextureFormat.RGBA32, true) { name = "cape mercy log ends", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            lt.SetPixels32(lp); lt.Apply(true, false);
            _mLogs = WoodPack(_cfgTexLogs != null ? _cfgTexLogs.Value : "", false, "firewood");
            if (_mLogs == null) _mLogs = Mat("log ends", lt, NormalMap(hg, L, L, 3f, "log ends"));
        }

        // ------------------------------------------------------------ fish drying rack

        // one look per species, in a fixed order (north fish, salmon, trout), so every place that cycles the list shows salmon
        private static List<Kind> DryFish()
        {
            var l = new List<Kind>();
            if (_kFish == null) return l;
            foreach (string w in new[] { "north fish", "salmon", "trout" })
                foreach (Kind k in _kFish)
                    if (k.name.ToLowerInvariant().Contains(w)) { l.Add(k); break; }
            return l;
        }

        // How each rack is filled (by its place in the list, repeating): 0 nearly full, mixed; 1 mostly salmon;
        // 2 half taken down (a whole stretch of the rails empty); 3 thinly hung, in small groups.
        private static readonly float[] RackGap = { 0.25f, 0.45f, 0.55f, 0.85f };   // chance of a gap after a group

        private static Kind RackFish(List<Kind> fish, int profile, float r)
        {
            if (profile == 1)
                foreach (Kind k in fish)
                    if (r < 0.75f && k.name.ToLowerInvariant().Contains("salmon")) return k;
            return fish[(int)(r * 997f) % fish.Count];
        }

        private static int FishRack(Terrain ter, Transform island, Spot s, int rack)
        {
            BeginAt(ter, island, "Cape Mercy fish rack", s);
            const float Top = 2.75f, Spread = 0.95f;
            float[] st = { -3f, -1f, 1f, 3f };
            foreach (float sx in st)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    float gy = GroundRel(ter, island, new Vector3(sx, 0f, sg * Spread), 1.15f);
                    Vector3 foot = new Vector3(sx, gy - 0.25f, sg * Spread), top = new Vector3(sx, Top + 0.14f, -sg * 0.1f);
                    Pole(_mTimber, foot, top, 0.06f);
                    Solid(Matrix4x4.identity, new Vector3(sx, gy + 0.7f, sg * Spread * 0.78f), new Vector3(0.14f, 1.4f, 0.14f));
                }
            Pole(_mTimber, new Vector3(-3.4f, Top, 0f), new Vector3(3.4f, Top, 0f), 0.055f);
            for (int sg = -1; sg <= 1; sg += 2)
            {
                Pole(_mTimber, new Vector3(-3.4f, 1.85f, sg * 0.31f), new Vector3(3.4f, 1.85f, sg * 0.31f), 0.045f);
                Pole(_mTimber, new Vector3(-3.3f, 1.05f, sg * 0.6f), new Vector3(3.3f, 1.05f, sg * 0.6f), 0.04f);
            }
            _b.Flush(_root);
            List<Kind> fish = DryFish();
            if (fish.Count == 0) return 0;
            int n = 0, profile = rack % RackGap.Length;
            var lines = new[] { new Vector2(Top - 0.05f, 0f), new Vector2(1.81f, -0.31f), new Vector2(1.81f, 0.31f) };
            for (int li = 0; li < lines.Length; li++)
            {
                // the fish hang in groups of one species (a catch hung up together), with 1-3 free places between some
                int i = 0, run = 0, gap = 0, group = 0, seed = rack * 31 + li * 7;
                Kind k = null;
                for (float x = -2.85f; x <= 2.86f; x += 0.4f, i++)
                {
                    bool nearLeg = false;
                    foreach (float sx in st) if (Mathf.Abs(x - sx) < 0.16f) nearLeg = true;
                    if (nearLeg) continue;
                    if (profile == 2 && ((li == 2 && x > -1f) || (li == 0 && x > 1f))) continue;   // already taken down
                    if (gap > 0) { gap--; continue; }
                    if (run == 0)
                    {
                        group++;
                        k = RackFish(fish, profile, Hash(seed + group, 11));
                        run = 1 + (int)(Hash(seed + group, 13) * (profile == 3 ? 2.99f : 4.99f));
                    }
                    int h = seed * 17 + i;
                    Quaternion q = Quaternion.Euler((Hash(h, 3) - 0.5f) * 14f, Hash(h, 5) * 360f, (Hash(h, 9) - 0.5f) * 14f) * HangDown(k.b);
                    // only ever higher than the base line (into the pole), so no fish floats under its rail
                    if (PropAt(k, q, new Vector3(x + (Hash(h, 21) - 0.5f) * 0.08f, lines[li].x + Hash(h, 23) * 0.04f, lines[li].y), true, false)) n++;
                    if (--run == 0 && Hash(seed + group, 15) < RackGap[profile])
                        gap = 1 + (int)(Hash(seed + group, 17) * (profile == 3 ? 2.99f : 1.99f));
                }
            }
            return n;
        }

        // ------------------------------------------------------------ net drying rack

        private static void NetRack(Terrain ter, Transform island, Spot s)
        {
            BeginAt(ter, island, "Cape Mercy net rack", s);
            const float PoleY = 2.35f;
            foreach (float px in new[] { -3f, 0f, 3f })
            {
                float gy = GroundRel(ter, island, new Vector3(px, 0f, 0f), 1.15f);
                Pole(_mTimber, new Vector3(px, gy - 0.3f, 0f), new Vector3(px, PoleY + 0.12f, 0f), 0.07f);
                Box(null, new Vector3(px, gy + 0.9f, 0f), new Vector3(0.15f, 1.8f, 0.15f), true);
                // a short fork at the top the pole rests in
                Box(_mTimber, new Vector3(px, PoleY + 0.02f, 0f), new Vector3(0.08f, 0.1f, 0.22f), false, 1f);
            }
            Pole(_mTimber, new Vector3(-3.35f, PoleY + 0.06f, 0f), new Vector3(3.35f, PoleY + 0.06f, 0f), 0.05f);
            // the net hanging down both sides, sagging between the posts, the hem wavy
            var net = _b.Get(_mNet);
            const int NX = 24, NY = 5;
            const float X0 = -2.9f, X1 = 2.9f, Drop = 1.55f;
            for (int sg = -1; sg <= 1; sg += 2)
            {
                var p = new Vector3[NX + 1, NY + 1];
                for (int i = 0; i <= NX; i++)
                    for (int j = 0; j <= NY; j++)
                    {
                        float u = i / (float)NX, t = j / (float)NY;
                        float x = Mathf.Lerp(X0, X1, u);
                        float sag = 0.10f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f)) * t;
                        float hem = 1f - 0.12f * (0.5f + 0.5f * Mathf.Sin(x * 2.3f + sg)) * t;
                        float y = PoleY + 0.02f - Drop * t * hem - sag;
                        float z = sg * (0.05f + 0.26f * t + 0.05f * t * Mathf.Sin(x * 1.7f));
                        p[i, j] = new Vector3(x, y, z);
                    }
                for (int i = 0; i < NX; i++)
                    for (int j = 0; j < NY; j++)
                    {
                        Vector3 a = p[i, j], b = p[i + 1, j], c = p[i + 1, j + 1], d = p[i, j + 1];
                        Vector3 nrm = Vector3.Cross(b - a, d - a).normalized;
                        if (nrm.z * sg < 0f) nrm = -nrm;
                        Vector2 ua = new Vector2(a.x, a.y) / _netScale, ub = new Vector2(b.x, b.y) / _netScale, uc = new Vector2(c.x, c.y) / _netScale, ud = new Vector2(d.x, d.y) / _netScale;
                        net.Face(a, b, c, d, nrm, ua, ub, uc, ud);
                        net.Face(a, b, c, d, -nrm, ua, ub, uc, ud);
                    }
                // cork floats along the top, a lead line along the hem
                for (float x = -2.7f; x <= 2.71f; x += 0.45f)
                    Box(_mCork, new Vector3(x, PoleY - 0.05f, sg * 0.075f), new Vector3(0.13f, 0.07f, 0.05f), false, 1f);
                for (int i = 0; i < NX; i++)
                    Pole(_mDark, p[i, NY], p[i + 1, NY], 0.012f, 5);
            }
            _b.Flush(_root);
        }

        // ------------------------------------------------------------ woodshed

        private static void Woodshed(Terrain ter, Transform island, Spot s)
        {
            BeginAt(ter, island, "Cape Mercy woodshed", s);
            const float SW = 3.0f, SD = 1.3f, FH = 2.1f, BH = 1.7f, Base = 0.15f;
            float hw = SW * 0.5f, hd = SD * 0.5f;
            Box(_mStone, new Vector3(0f, Base - 0.45f, 0f), new Vector3(SW + 0.1f, 0.9f, SD + 0.1f), true, 2.4f);
            Box(_mTimber, new Vector3(0f, Base + 0.025f, 0f), new Vector3(SW, 0.05f, SD), false, 1f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(_mTimber, new Vector3(sx * (hw - 0.06f), Base + (FH - Base) * 0.5f, hd - 0.06f), new Vector3(0.12f, FH - Base, 0.12f), true, 1f);
                Box(_mTimber, new Vector3(sx * (hw - 0.06f), Base + (BH - Base) * 0.5f, -hd + 0.06f), new Vector3(0.12f, BH - Base, 0.12f), true, 1f);
                // side wall of boards
                Box(_mTimber, new Vector3(sx * (hw - 0.02f), Base + (BH - Base) * 0.5f, 0f), new Vector3(0.04f, BH - Base, SD - 0.12f), true, 1f);
            }
            Box(_mTimber, new Vector3(0f, Base + (FH - Base) * 0.5f, hd - 0.06f), new Vector3(0.12f, FH - Base, 0.12f), false, 1f);
            Box(_mTimber, new Vector3(0f, Base + (BH - Base) * 0.5f, -hd + 0.02f), new Vector3(SW, BH - Base, 0.04f), true, 1f);
            Box(_mTimber, new Vector3(0f, FH - 0.08f, hd - 0.06f), new Vector3(SW, 0.14f, 0.14f), false, 1f);
            // mono-pitch roof, high at the open front
            float rise = FH - BH + 0.05f, len = SD + 0.6f, ang = Mathf.Atan2(rise, SD) * Mathf.Rad2Deg;
            Box(_mRoof, Matrix4x4.TRS(new Vector3(0f, (FH + BH) * 0.5f + 0.06f, 0.05f), Quaternion.Euler(-ang, 0f, 0f), Vector3.one), Vector3.zero, new Vector3(SW + 0.4f, 0.08f, len), true, 2f);
            // the stack of logs
            Box(_mLogs, new Vector3(0f, Base + 0.05f + 0.72f, -0.04f), new Vector3(SW - 0.1f, 1.44f, SD - 0.2f), true, 1f);
            // chopping block with an axe, a few logs on the ground in front
            float g = GroundRel(ter, island, new Vector3(0.9f, 0f, hd + 0.9f), 1.15f);
            _b.Get(_mTimber).Cyl(Matrix4x4.identity, new Vector3(0.9f, g - 0.05f, hd + 0.9f), 0.27f, 0.25f, 0.5f, 12, 1f);
            Solid(Matrix4x4.identity, new Vector3(0.9f, g + 0.25f, hd + 0.9f), new Vector3(0.5f, 0.5f, 0.5f));
            if (_hatchet == null)   // no game hatchet found: a simple one built in code
            {
                Matrix4x4 ax = Matrix4x4.TRS(new Vector3(0.95f, g + 0.62f, hd + 0.9f), Quaternion.Euler(0f, 30f, 35f), Vector3.one);
                Box(_mTimber, ax, new Vector3(0f, 0f, 0f), new Vector3(0.04f, 0.7f, 0.04f), false, 1f);
                Box(_mIron, ax, new Vector3(0.06f, -0.33f, 0f), new Vector3(0.16f, 0.1f, 0.025f), false);
            }
            for (int k = 0; k < 3; k++)
            {
                float lx = -0.9f + k * 0.28f, lz = hd + 0.7f + (k % 2) * 0.1f;
                float gy = GroundRel(ter, island, new Vector3(lx, 0f, lz), 1.15f);
                Pole(_mTimber, new Vector3(lx, gy + 0.07f, lz - 0.3f), new Vector3(lx + 0.05f, gy + 0.07f, lz + 0.3f), 0.07f, 7);
            }
            _b.Flush(_root);
            // a snow shovel leaning on the outside of the west side wall
            const float Sx = 0.15f;
            float sy = GroundRel(ter, island, new Vector3(-hw - ShovelFoot, 0f, Sx), 1.15f);
            LeanSnowShovel(new Vector3(-hw - 0.02f - ShovelFoot, sy, Sx), -90f);
            // the game's hatchet lying on the chopping block
            if (_hatchet != null)
                PropAt(_hatchet, Quaternion.Euler(0f, 40f + s.yaw * 0.37f, 0f) * LayFlat(_hatchet.b), new Vector3(0.9f, g + 0.45f, hd + 0.9f), false, false);
        }

        // ------------------------------------------------------------ the well

        private static string Well(Terrain ter, Transform island, Spot s)
        {
            string pick = (_cfgWellTemplate.Value ?? "auto").Trim();
            string cands = "";
            Kind best = null;
            if (!pick.Equals("code", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var seen = new HashSet<string>();
                    foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
                    {
                        if (g == null || g.transform.parent != null && g.transform.parent.name.ToLowerInvariant().Contains("well")) continue;
                        string n = g.name.ToLowerInvariant();
                        if (!n.Contains("well") || n.Contains("dwell") || n.Contains("swell") || n.Contains("jewel") || n.Contains("cape mercy")) continue;
                        if (!g.scene.IsValid()) continue;   // prefabs/assets: only objects placed in the world
                        Bounds b;
                        if (!VisualBounds(g, out b)) continue;
                        bool batched = false;
                        foreach (MeshRenderer r in Looks(g))
                        {
                            Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                            if (r.isPartOfStaticBatch || m.name.StartsWith("Combined Mesh")) { batched = true; break; }
                        }
                        string key = g.name + (batched ? " [static batch: cannot copy]" : "");
                        if (seen.Add(key))
                            cands += (cands.Length > 0 ? ", " : "") + "'" + key + "' (" + b.size.x.ToString("F1") + "x" + b.size.y.ToString("F1") + "x" + b.size.z.ToString("F1") + ")";
                        if (batched || best != null) continue;
                        bool sizeOk = b.size.y > 0.5f && b.size.y < 7f && b.size.x > 0.6f && b.size.x < 7f && b.size.z > 0.6f && b.size.z < 7f;
                        if (pick.Equals("auto", StringComparison.OrdinalIgnoreCase) ? sizeOk : g.name.Equals(pick, StringComparison.OrdinalIgnoreCase))
                            best = new Kind { src = g, b = b, name = g.name };
                    }
                }
                catch (Exception e) { cands += " (search failed: " + e.Message + ")"; }
            }
            BeginAt(ter, island, "Cape Mercy well", s);
            string what;
            if (best != null && PropAt(best, Quaternion.identity, Vector3.zero, false, true))
                what = "a copy of the game's '" + best.name + "'";
            else
            {
                CodeWell(ter, island);
                what = "the stone well built in code";
            }
            _b.Flush(_root);
            return what + " (candidates: " + (cands.Length > 0 ? cands : "none") + ")";
        }

        private static void CodeWell(Terrain ter, Transform island)
        {
            // a round stone curb, dark water inside, a wooden frame with a windlass, a little gable roof and a bucket
            _b.Get(_mStone).Cyl(Matrix4x4.identity, new Vector3(0f, -0.4f, 0f), 0.78f, 0.75f, 1.2f, 18, 1.2f);
            _b.Get(_mDark).Cyl(Matrix4x4.identity, new Vector3(0f, 0.79f, 0f), 0.56f, 0.56f, 0.02f, 18, 1f);
            Solid(Matrix4x4.identity, new Vector3(0f, 0.4f, 0f), new Vector3(1.4f, 0.8f, 1.4f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Box(_mTimber, new Vector3(sx * 0.85f, 1.05f, 0f), new Vector3(0.12f, 2.1f, 0.12f), true, 1f);
                Box(_mTimber, new Vector3(sx * 0.85f, 0.05f, 0f), new Vector3(0.14f, 0.1f, 0.5f), false, 1f);
            }
            Pole(_mTimber, new Vector3(-0.95f, 1.5f, 0f), new Vector3(0.95f, 1.5f, 0f), 0.08f, 10);
            Box(_mIron, new Vector3(1.0f, 1.5f, 0f), new Vector3(0.04f, 0.04f, 0.04f), false);
            Box(_mIron, new Vector3(1.03f, 1.35f, 0f), new Vector3(0.03f, 0.3f, 0.03f), false);
            Box(_mIron, new Vector3(1.03f, 1.2f, 0.08f), new Vector3(0.03f, 0.03f, 0.16f), false);
            Pole(_mDark, new Vector3(0.05f, 1.45f, 0f), new Vector3(0.05f, 1.05f, 0f), 0.012f, 5);
            for (int sz = -1; sz <= 1; sz += 2)
                Box(_mRoof, Matrix4x4.TRS(new Vector3(0f, 2.25f, sz * 0.38f), Quaternion.Euler(sz * 35f, 0f, 0f), Vector3.one), Vector3.zero, new Vector3(2.0f, 0.06f, 0.95f), false, 2f);
            Box(_mTimber, new Vector3(0f, 2.14f, 0f), new Vector3(1.9f, 0.1f, 0.1f), false, 1f);
            Material zinc = Lighthouse.Plain("bucket", new Color(0.35f, 0.33f, 0.30f), 0.5f, 0.3f);
            _b.Get(zinc).Cyl(Matrix4x4.identity, new Vector3(0.45f, 0.8f, 0.35f), 0.14f, 0.17f, 0.26f, 12, 1f);
        }
    }
}
