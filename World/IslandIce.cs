using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // CAPE MERCY - the inner, continuous ice sheet.
    //
    //  - An irregular, FLOATING ice field about 2.5 km across round the island (own mesh in 128 m
    //    chunks: the top uses the game's terrain shader, water below). Highest next to the island,
    //    thinning outwards.
    //  - A single entrance: in the north a 25 m wide channel that leads from the bottom of the bay (port)
    //    to the outer edge of the ice. Piled-up ice walls on both sides of the channel.
    //  - The ice surface: wind-blown snow, pressure ridges (higher in the west and north-west),
    //    cracks and bare, bluish ice patches.
    //  - The edge of the ice is a vertical "wall" that ships cannot pass through (it has a collider).
    //  - The shape is fixed: always the same noise (not random).
    internal static class IslandIce
    {
        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgRadius;
        internal static ConfigEntry<float> CfgClearAround;
        private static ConfigEntry<string> _cfgIce, _cfgSnow, _cfgBaySnow;
        // the dock asks with this where the ice ends (0 = ice, 1 = open water); set after the ice is built
        internal static Func<float, float, float> OpenAt;
        // the land's height (m) under the ice at an island-local x, z (the sound system stays silent on land); set after the ice is built
        internal static Func<float, float, float> LandAt;
        // the material of the ice sheet's wall and bottom (the floes share it); set after the ice is built
        internal static Material WallMaterial;
        internal static float WallTile = 9f;
        private static ConfigEntry<float> _cfgIceBright, _cfgIceTile, _cfgSnowBright, _cfgSnowTile, _cfgRidge, _cfgIceBlue;
        private static Vector2[] _bayOpen;
        private const float BayOpenMargin = 22f;

        // distance to the (convex) area spanned by the points; 0 inside
        private static float DistToBayOpen(float x, float z)
        {
            Vector2 p = new Vector2(x, z);
            Vector2[] q = _bayOpen;
            // is it inside: the convex hull of the points (simply: in the triangle of any three points)
            for (int a = 0; a < q.Length; a++)
                for (int b = a + 1; b < q.Length; b++)
                    for (int c = b + 1; c < q.Length; c++)
                        if (InTri(p, q[a], q[b], q[c])) return 0f;
            float best = float.MaxValue;
            for (int a = 0; a < q.Length; a++)
                for (int b = a + 1; b < q.Length; b++)
                    best = Mathf.Min(best, DistSeg(p, q[a], q[b]));
            return best;
        }

        private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        private static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        // The channel starts north from the bottom of the bay (z = 110 m), equally narrow all the way;
        // the rest of the bay is covered by ice too. ChannelHalfW is half the channel's width.
        private const float ChannelX = -120f, ChannelStartZ = 110f, BayEndZ = 400f;
        // the channel starts here (south of the bay the ice stays whole: the dock comes here)
        private const float ChannelCutZ = 152f;
        private static float ChannelHalfW = 12.5f;
        // Depth of the open water (channel, outer edge of the ice) on the ice terrain
        private const float OpenY = -10f;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Ice", "Enabled", true, "Whether there is an ice sheet round the island.");
            CfgRadius = cfg.Bind("Ice", "Radius", 1260f, "Radius of the inner ice sheet in metres (1260 = about 2.5 km across).");
            CfgClearAround = cfg.Bind("Ice", "ClearAroundOtherIslands", 500f,
                "If another island is inside the ice sheet's area (e.g. Neverdin at the test location), there is no ice within this many metres of it.");
            _cfgSnow = cfg.Bind("Ice", "SnowTexture", "Snow007A", "Picture of the snow covering the ice field (in the CapeMercy folder).");
            _cfgSnowBright = cfg.Bind("Ice", "SnowBrightness", 0.82f, "Brightness of the snow.");
            _cfgBaySnow = cfg.Bind("Ice", "BaySnowTexture", "Snow006", "Picture of the trodden snow on the bay's ice strip (in the port).");
            _cfgSnowTile = cfg.Bind("Ice", "SnowSize", 8f, "The snow picture repeats every this many metres (the code also mixes in a larger version).");
            _cfgIce = cfg.Bind("Ice", "IceTexture", "Ice002", "Picture of bare ice (cracks, patches, the ice edge). If missing, it is made in code.");
            _cfgIceBright = cfg.Bind("Ice", "IceBrightness", 1.0f, "Brightness of bare ice.");
            _cfgIceTile = cfg.Bind("Ice", "IceSize", 9f, "The bare ice picture repeats every this many metres.");
            _cfgIceBlue = cfg.Bind("Ice", "IceBlueTint", 0.4f, "How much the bare ice picture is tinted blue (0 = original greenish, 1 = fully bluish).");
            _cfgRidge = cfg.Bind("Ice", "RidgeHeight", 1f, "Multiplier for the height of the pressure ridges and the ice walls along the channel (1 = at most about 4.5 m).");
            // The area cleared in the bay (the player's F9 points, in metres from the island's centre, x = east, z = north)
            _bayOpen = new[] { new Vector2(-171f, 162f), new Vector2(-108f, 216f), new Vector2(-54f, 171f), new Vector2(-135f, 171f) };
            var cw = cfg.Bind("Ice", "ChannelWidth", 25f, "Width of the north channel in metres.");
            ChannelHalfW = Mathf.Clamp(cw.Value, 15f, 240f) * 0.5f;
            BindFloatConfig(cfg);
        }

        // ------------------------------------------------------------ the shape of the ice

        private sealed class Shape
        {
            public int nx, nz; public float g, x0, z0; public float[] h; // the island's map
            public List<Vector2> holes = new List<Vector2>();             // centres of other islands
            public float R, clearR;

            public float Island(float x, float z)
            {
                float gx = (x - x0) / g, gz = (z - z0) / g;
                if (gx < 0f || gz < 0f || gx > nx - 1 || gz > nz - 1) return -18f;
                int i0 = Mathf.Min((int)gx, nx - 2), j0 = Mathf.Min((int)gz, nz - 2);
                float fx = gx - i0, fz = gz - j0;
                return Mathf.Lerp(Mathf.Lerp(h[j0 * nx + i0], h[j0 * nx + i0 + 1], fx),
                                  Mathf.Lerp(h[(j0 + 1) * nx + i0], h[(j0 + 1) * nx + i0 + 1], fx), fz);
            }
        }

        private static float Fbm(float x, float z) { return IslandTerrain.Fbm(x, z); }

        // 1 in the middle of the line, falling quickly: lines of ridges and cracks
        private static float Line(float x, float z, float scale, float seed)
        {
            float f = LineFbm(x / scale + seed, z / scale - seed * 0.7f);
            return 1f - Mathf.Abs(f - 0.5f) * 2f;
        }

        // Like Fbm, but every octave is turned by its own odd angle and the place is gently warped: plain value
        // noise is built on a square grid, so its 0.5 contour (our cracks and ridges) often runs in long STRAIGHT
        // north-south / east-west lines (the user saw them as "seams" in the ice).
        private static float LineFbm(float x, float z)
        {
            float wx = x + 0.45f * (IslandTerrain.Noise(x * 0.6f + 41.3f, z * 0.6f - 17.9f) - 0.5f) * 2f;
            float wz = z + 0.45f * (IslandTerrain.Noise(x * 0.6f - 23.7f, z * 0.6f + 55.1f) - 0.5f) * 2f;
            return 0.5f * Turned(wx, wz, 0.61f, 1f, 0f)
                 + 0.3f * Turned(wx, wz, 1.73f, 2.1f, 17f)
                 + 0.2f * Turned(wx, wz, 2.87f, 4.3f, -9f);
        }

        private static float Turned(float x, float z, float ang, float k, float off)
        {
            float c = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            return IslandTerrain.Noise((c * x - sn * z) * k + off, (sn * x + c * z) * k - off * 0.3f);
        }

        // the channel's centre line: gentle bends (the sum of two long waves, at most about 30 m off),
        // it still starts straight at the bottom of the bay, so it does not run into the island's shore
        // radius of the inner ice's outer edge in the given direction (the floe field follows it)
        internal static float InnerEdgeR(float x, float z)
        {
            return CfgRadius.Value * (0.9f + 0.2f * Fbm(x / 700f + 3f, z / 700f - 8f));
        }

        internal static float ChannelCenter(float z)
        {
            float t = Mathf.Max(0f, z - ChannelStartZ);
            float bend = 20f * Mathf.Sin(t / 140f) + 11f * Mathf.Sin(t / 63f + 1.3f) - 11f * Mathf.Sin(1.3f);
            return ChannelX + bend * Mathf.Clamp01(t / 120f);
        }

        // half the channel's width: the full width is the set value +- 6 m, changing slowly
        internal static float ChannelHalfWidth(float z)
        {
            return ChannelHalfW + Mathf.Clamp((Fbm(z / 90f, 3.3f) - 0.5f) * 10f, -3f, 3f);
        }

        // ------------------------------------------------------------ picture of bare, bluish ice (made in code)

        private static Texture2D MakeBlueIce()
        {
            const int N = 256, P = 16; // P grid cells per repeat: the picture's edges match
            var px = new Color32[N * N];
            Func<int, int, float> hp = (i, j) => IslandTerrain.H(((i % P) + P) % P + 500, ((j % P) + P) % P + 900);
            Func<float, float, float> vn = (x, z) =>
            {
                int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
                float fx = x - xi, fz = z - zi;
                fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
                return Mathf.Lerp(Mathf.Lerp(hp(xi, zi), hp(xi + 1, zi), fx), Mathf.Lerp(hp(xi, zi + 1), hp(xi + 1, zi + 1), fx), fz);
            };
            Color deep = new Color(0.30f, 0.43f, 0.52f), light = new Color(0.62f, 0.73f, 0.80f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x * (float)P / N, v = y * (float)P / N;
                    float n = 0.55f * vn(u, v) + 0.3f * vn(u * 2f, v * 2f) + 0.15f * vn(u * 4f, v * 4f);
                    Color c = Color.Lerp(deep, light, n);
                    float streak = vn(u * 4f, v * 0.5f);              // thin, pale bubble streaks
                    if (streak > 0.8f) c = Color.Lerp(c, new Color(0.82f, 0.88f, 0.92f), (streak - 0.8f) * 3f);
                    px[y * N + x] = new Color(c.r, c.g, c.b, 0.35f);  // alpha: a little glossy
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true);
            tex.name = "cape mercy blue ice";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 4;
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        // ------------------------------------------------------------ heights (floating ice)
        //
        // The top of the ice is a little above the water next to the island (where it joins the raised
        // land) and drops a little towards the ring's outer edge. Its bottom is under water; the
        // thickness is set per place (island / edge). There is water under the ice (it floats).

        private static ConfigEntry<float> _cfgTopIsland, _cfgTopEdge, _cfgThickIsland, _cfgThickEdge;

        internal static void BindFloatConfig(ConfigFile cfg)
        {
            _cfgTopIsland = cfg.Bind("Ice", "TopHeightAtIsland", 1.2f, "The top of the ice is this many metres above water next to the island.");
            _cfgTopEdge = cfg.Bind("Ice", "TopHeightAtEdge", 1.0f, "The top of the ice is this many metres above water at the ice sheet's outer edge.");
            _cfgThickIsland = cfg.Bind("Ice", "ThicknessAtIsland", 6.5f, "Full thickness of the ice next to the island (metres).");
            _cfgThickEdge = cfg.Bind("Ice", "ThicknessAtEdge", 6f, "Full thickness of the ice at the outer edge (metres).");
        }

        private struct Sample { public float top, surf, bottom, baseTop, open, chd, hl; }

        private static float BaseTop(float d, float edgeR, out float bottom)
        {
            float u = Mathf.Clamp01((d - 420f) / Mathf.Max(50f, edgeR - 420f));
            u = u * u * (3f - 2f * u);
            float top = Mathf.Lerp(_cfgTopIsland.Value, _cfgTopEdge.Value, u);
            bottom = top - Mathf.Lerp(_cfgThickIsland.Value, _cfgThickEdge.Value, u);
            return top;
        }

        private static Sample Eval(Shape s, float x, float z)
        {
            const float Ramp = 6f;
            float d = Mathf.Sqrt(x * x + z * z);
            float edgeR = InnerEdgeR(x, z);
            float xc = ChannelCenter(z);
            float chDist = Mathf.Abs(x - xc);
            float halfW = ChannelHalfWidth(z);

            // how open the water is (0 = ice, 1 = water), continuously: the ice edge is a short, sloped wall
            float open = Mathf.Clamp01((d - edgeR) / Ramp + 0.5f);
            if (z > ChannelCutZ - Ramp)
                open = Mathf.Max(open, Mathf.Clamp01((halfW - chDist) / Ramp + 0.5f) * Mathf.Clamp01((z - ChannelCutZ) / Ramp + 0.5f));
            if (x > -260f && x < 40f && z > 90f && z < 300f)
            {
                float m = BayOpenMargin * (0.8f + 0.4f * Fbm(x / 25f + 2f, z / 25f));
                open = Mathf.Max(open, Mathf.Clamp01((m - DistToBayOpen(x, z)) / Ramp + 0.5f));
            }
            foreach (Vector2 c in s.holes)
            {
                float dd = Vector2.Distance(c, new Vector2(x, z));
                float hr = s.clearR * (0.85f + 0.3f * Fbm(x / 120f, z / 120f));
                open = Mathf.Max(open, Mathf.Clamp01((hr - dd) / Ramp + 0.5f));
            }
            float bottom;
            float bt = BaseTop(d, edgeR, out bottom);
            float hl = s.Island(x, z);
            float y = IceSurface(x, z, d, edgeR, chDist, halfW, bt, hl);
            return new Sample { top = Mathf.Lerp(y, bottom, open), surf = y, bottom = bottom, baseTop = bt, open = open, chd = chDist, hl = hl };
        }

        // for the map-drawing helper (the top of the ice; kind 1 = open water)
        private static float IceHeight(Shape s, float x, float z, out int kind, out float chDist)
        {
            Sample p = Eval(s, x, z);
            kind = p.open > 0.5f ? 1 : 0;
            chDist = p.chd;
            return p.top;
        }

        // 1 on the bay's ice strip (where the houses and the quay stand), softly 0 outside
        internal static float DockZone(float x, float z)
        {
            return Mathf.Clamp01((x + 260f) / 15f) * Mathf.Clamp01((40f - x) / 15f)
                 * Mathf.Clamp01((z - 90f) / 15f) * Mathf.Clamp01((ChannelCutZ + 25f - z) / 15f);
        }

        // The shore-fast ice: the bay's dock strip is frozen to the shore and does NOT follow the tide (IceTide moves
        // only the floating part); the dock, the houses and the showroom stand on it. A rectangle on the 4 m grid
        // (straight tidal cracks): its east and west sides lie on land, so only short cracks run across the bay's
        // ice west and east of the open water, at z = FastZ1.
        internal const float FastX0 = -264f, FastX1 = 44f, FastZ0 = 0f, FastZ1 = 180f;
        internal static bool IsFast(float x, float z) { return x > FastX0 && x < FastX1 && z > FastZ0 && z < FastZ1; }

        private static float IceSurface(float x, float z, float d, float edgeR, float chDist, float halfW, float bt, float hl)
        {
            float y = bt + 0.35f * (Fbm(x / 80f, z / 80f) - 0.5f);
            Vector2 dir = d > 1f ? new Vector2(x / d, z / d) : Vector2.zero;
            float nw = Mathf.Clamp01(0.5f + 0.5f * Vector2.Dot(dir, new Vector2(-0.7071f, 0.7071f)));
            float k = Mathf.Max(0f, _cfgRidge.Value);
            float amp = (1.3f + 1.6f * nw) * k;                                 // higher in the west / north-west
            float r1 = Mathf.Pow(Mathf.Clamp01((Line(x, z, 230f, 11f) - 0.88f) / 0.12f), 1.5f) * amp;
            float r2 = Mathf.Pow(Mathf.Clamp01((Line(x, z, 95f, 37f) - 0.90f) / 0.10f), 1.5f) * amp * 0.45f;
            // the bay's ice strip (the village quay) stays flat: no pressure ridges there
            float dock = DockZone(x, z);
            float ridges = (r1 + r2) * (1f - dock);
            y += ridges + (Fbm(x / 5f, z / 5f) - 0.5f) * 0.8f * Mathf.Clamp01(ridges / 0.8f);
            if (z > BayEndZ + 60f)
            {
                float entrance = Mathf.Clamp01((z - (edgeR - 300f)) / 250f);
                float wall = (1.4f + 1.4f * entrance) * k * Mathf.Exp(-Mathf.Pow((chDist - halfW - 11f) / 7f, 2f));
                y += wall * (0.7f + 0.6f * Fbm(x / 22f, z / 22f)) + (Fbm(x / 4f, z / 4f) - 0.5f) * wall * 0.4f;
            }
            float toEdge = edgeR - d;
            if (toEdge < 35f) y += (1f - toEdge / 35f) * 0.5f * k * Fbm(x / 6f + 5f, z / 6f);
            // the ridges are at most about 4.5 m higher than the ice's base level (their top softly cut off)
            float cap = bt + 4.5f * Mathf.Max(0.2f, k);
            if (y > cap - 1f) y = cap - 1f + (1f - Mathf.Exp(-(y - (cap - 1f))));
            // flat next to the shore, and it slips a little under the raised shore: the land "grows" out of
            // the ice with its own slope
            if (hl > bt - 4f) y = Mathf.Lerp(y, bt - 0.1f, Mathf.Clamp01((hl - (bt - 4f)) / 4f));
            return y;
        }

        // ------------------------------------------------------------ building (floating mesh)

        internal static string Build(Transform root, int nx, int nz, float g, float x0, float z0, float[] h,
                                     List<Vector2> otherIslands, string dataDir)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var s = new Shape { nx = nx, nz = nz, g = g, x0 = x0, z0 = z0, h = h, R = CfgRadius.Value, clearR = CfgClearAround.Value };
            foreach (Vector2 c in otherIslands)
                if (c.magnitude < s.R * 1.1f + s.clearR) s.holes.Add(c);

            const float Step = 4f, Chunk = 128f, CStep = 2f;
            const int CV = 33, CR = 65;                       // grid points per chunk (4 m), colour map (2 m)
            float maxR = s.R * 1.12f + 20f;
            float half = Mathf.Ceil((maxR + 40f) / Chunk) * Chunk;
            int nch = Mathf.RoundToInt(2f * half / Chunk);

            // --- pictures
            string sf = IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_Color.jpg");
            string bf = IslandTerrain.FindFile(dataDir, _cfgIce.Value, "_Color.jpg");
            float stile = Mathf.Max(1f, _cfgSnowTile.Value), itile = Mathf.Max(1f, _cfgIceTile.Value);
            Texture2D snowCol = IslandTerrain.LoadColor(sf, _cfgSnowBright.Value, new Color(0.75f, 0.78f, 0.82f), "ice snow");
            Texture2D snowNrm = IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_NormalGL.jpg"), "ice snow");
            Texture2D iceCol = bf != null
                ? IslandTerrain.LoadColor(bf, _cfgIceBright.Value, new Color(0.45f, 0.55f, 0.55f), "bare ice",
                                          new Color(0.70f, 0.86f, 1.0f), Mathf.Clamp01(_cfgIceBlue.Value))
                : MakeBlueIce();
            Texture2D iceNrm = IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgIce.Value, "_NormalGL.jpg"), "bare ice");
            string tf = IslandTerrain.FindFile(dataDir, _cfgBaySnow.Value, "_Color.jpg");
            Texture2D baySnowCol = tf != null ? IslandTerrain.LoadColor(tf, _cfgSnowBright.Value, new Color(0.7f, 0.72f, 0.75f), "bay snow") : snowCol;
            Texture2D baySnowNrm = tf != null ? IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgBaySnow.Value, "_NormalGL.jpg"), "bay snow") : snowNrm;
            OpenAt = (ox, oz) => Eval(s, ox, oz).open;
            LandAt = (ox, oz) => s.Island(ox, oz);

            // the top uses the game's terrain shader (it mixes the layers the same way as the island's terrain)
            Terrain tpl = IslandTerrain.TemplateTerrain();
            Shader tsh = (tpl != null && tpl.materialTemplate != null) ? tpl.materialTemplate.shader : null;
            if (tsh == null) tsh = Shader.Find("Nature/Terrain/Standard");
            Shader std = Shader.Find("Standard");
            Material bottomMat = null;
            if (std != null)
            {
                // the same material as the sides of the ice floes (same colour)
                bottomMat = new Material(std) { name = "cape mercy ice wall" };
                bottomMat.mainTexture = iceCol;
                bottomMat.color = Color.white;
                if (bottomMat.HasProperty("_Metallic")) bottomMat.SetFloat("_Metallic", 0f);
                if (bottomMat.HasProperty("_Glossiness")) bottomMat.SetFloat("_Glossiness", 0.45f);
                if (iceNrm != null && bottomMat.HasProperty("_BumpMap")) { bottomMat.SetTexture("_BumpMap", iceNrm); bottomMat.EnableKeyword("_NORMALMAP"); }
            }
            // the ice floes use exactly this material and texture size, so their sides look the same
            WallMaterial = bottomMat;
            WallTile = itile;
            // colours for the baked top (see the chunk loop): the layers' average colours + the snow picture as a mean-0.5 detail layer
            Color avgSnow = AverageColor(snowCol), avgIce = AverageColor(iceCol), avgBay = AverageColor(baySnowCol);
            Texture2D detailSnow = MakeDetail(snowCol, avgSnow);
            // EXPERIMENT (F11, IceTopProbe): kept so the old terrain-shader look can be tried again in the game
            _tops.Clear();
            _layerTex = new[] { snowCol, snowNrm, iceCol, iceNrm, baySnowCol, baySnowNrm };
            _stile = stile; _itile = itile; _tsh = tsh; _tplMat = tpl != null ? tpl.materialTemplate : null;

            var parent = new GameObject("Cape Mercy ice (uszo)");
            parent.transform.SetParent(root, false);
            parent.transform.localPosition = Vector3.zero;
            // the bay's dock strip: frozen to the shore (IceTide does not move it)
            var fastParent = new GameObject("Cape Mercy ice (shore-fast)");
            fastParent.transform.SetParent(root, false);
            fastParent.transform.localPosition = Vector3.zero;

            int chunks = 0, cellsUsed = 0, tris = 0, fastCells = 0, crackWalls = 0;
            var smp = new Sample[(CV + 2) * (CV + 2)];
            var used = new bool[(CV - 1) * (CV - 1)];
            for (int cj = 0; cj < nch; cj++)
                for (int ci = 0; ci < nch; ci++)
                {
                    float cx0 = -half + ci * Chunk, cz0 = -half + cj * Chunk;
                    // the chunk's nearest point is too far away -> no ice in it
                    float nxp = Mathf.Clamp(0f, cx0, cx0 + Chunk), nzp = Mathf.Clamp(0f, cz0, cz0 + Chunk);
                    if (Mathf.Sqrt(nxp * nxp + nzp * nzp) > maxR) continue;

                    for (int j = 0; j < CV + 2; j++)
                        for (int i = 0; i < CV + 2; i++)
                            smp[j * (CV + 2) + i] = Eval(s, cx0 + (i - 1) * Step, cz0 + (j - 1) * Step);
                    Func<int, int, Sample> P = (i, j) => smp[(j + 1) * (CV + 2) + (i + 1)];

                    // two meshes per chunk: 0 = floating ice (follows the tide), 1 = the shore-fast dock strip
                    bool chunkHasFast = cx0 < FastX1 && cx0 + Chunk > FastX0 && cz0 < FastZ1 && cz0 + Chunk > FastZ0;
                    var meshes = new Mesh[2];
                    for (int grp = 0; grp < 2; grp++)
                    {
                    bool fastGrp = grp == 1;
                    if (fastGrp && !chunkHasFast) continue;

                        // --- mesh: inside the grid cells the ice edge is cut along the "open water = 0.5" line
                        // (marching squares), so the edge is a smooth line, not 4 m teeth. At the edge a vertical
                        // ice wall goes down to the ice's bottom; below a flat bottom. Submesh 0: top, 1: wall + bottom.
                        var mv = new List<Vector3>(); var mn = new List<Vector3>(); var muv = new List<Vector2>();
                        var topTri = new List<int>(); var iceTri = new List<int>();
                        int[] cT = new int[CV * CV], cB = new int[CV * CV];
                        for (int q = 0; q < cT.Length; q++) { cT[q] = -1; cB[q] = -1; }
                        var eT = new Dictionary<int, int>(); var eB = new Dictionary<int, int>();
                        Func<int, int, Vector3> Nrm = (i, j) =>
                            new Vector3(P(i - 1, j).surf - P(i + 1, j).surf, 2f * Step, P(i, j - 1).surf - P(i, j + 1).surf).normalized;
                        // the terrain shader maps uv 0..1 onto the centres of the first and last texel of the control map
                        // (texel i = chunk start + i * 2 m), so uv = local metres / chunk size: neighbouring chunks then
                        // sample the same place at their shared edge (no seam)
                        Func<float, float, Vector2> CtlUv = (lx, lz) => new Vector2(lx / Chunk, lz / Chunk);
                        Func<int, int, bool, int> Corner = (i, j, top) =>
                        {
                            int[] arr = top ? cT : cB; int k = j * CV + i;
                            if (arr[k] >= 0) return arr[k];
                            Sample p = P(i, j); float lx = i * Step, lz = j * Step;
                            arr[k] = mv.Count;
                            mv.Add(new Vector3(lx, top ? p.surf : p.bottom, lz));
                            mn.Add(top ? Nrm(i, j) : Vector3.down);
                            muv.Add(top ? CtlUv(lx, lz) : new Vector2((cx0 + lx) / itile, (cz0 + lz) / itile));
                            return arr[k];
                        };
                        // intersection of the grid edge (i1,j1)-(i2,j2) with the 0.5 line
                        Func<int, int, int, int, float> Cross = (i1, j1, i2, j2) =>
                        {
                            float o1 = P(i1, j1).open, o2 = P(i2, j2).open;
                            return Mathf.Clamp((0.5f - o1) / (o2 - o1), 0.02f, 0.98f);
                        };
                        Func<int, int, int, int, bool, int> EdgePt = (i1, j1, i2, j2, top) =>
                        {
                            // key: the smaller end point + direction (horizontal / vertical edge)
                            int ia = Math.Min(i1, i2), ja = Math.Min(j1, j2);
                            int key = (ja * CV + ia) * 2 + (j1 == j2 ? 0 : 1);
                            var map = top ? eT : eB;
                            int idx;
                            if (map.TryGetValue(key, out idx)) return idx;
                            float t = Cross(i1, j1, i2, j2);
                            Sample a = P(i1, j1), b = P(i2, j2);
                            float lx = Mathf.Lerp(i1, i2, t) * Step, lz = Mathf.Lerp(j1, j2, t) * Step;
                            idx = mv.Count;
                            mv.Add(new Vector3(lx, top ? Mathf.Lerp(a.surf, b.surf, t) : Mathf.Lerp(a.bottom, b.bottom, t), lz));
                            mn.Add(top ? Vector3.Lerp(Nrm(i1, j1), Nrm(i2, j2), t).normalized : Vector3.down);
                            muv.Add(top ? CtlUv(lx, lz) : new Vector2((cx0 + lx) / itile, (cz0 + lz) / itile));
                            map[key] = idx;
                            return idx;
                        };

                        int nUsed = 0;
                        var polyT = new List<int>(8); var polyB = new List<int>(8); var isEdge = new List<bool>(8); var outD = new List<Vector3>(8);
                        int[] ci4 = { 0, 1, 1, 0 }, cj4 = { 0, 0, 1, 1 };   // the cell's corners, counter-clockwise
                        for (int j = 0; j < CV - 1; j++)
                            for (int i = 0; i < CV - 1; i++)
                            {
                                // the cell belongs to this mesh (floating / shore-fast)?
                                float ccx = cx0 + (i + 0.5f) * Step, ccz = cz0 + (j + 0.5f) * Step;
                                if (chunkHasFast && IsFast(ccx, ccz) != fastGrp) continue;
                                bool anyIn = false, underLand = true;
                                for (int c = 0; c < 4; c++)
                                {
                                    Sample p = P(i + ci4[c], j + cj4[c]);
                                    if (p.open < 0.5f) anyIn = true;
                                    if (!(p.hl > p.surf + 0.5f)) underLand = false;
                                }
                                if (!anyIn || underLand) continue;
                                nUsed++;
                                polyT.Clear(); polyB.Clear(); isEdge.Clear(); outD.Clear();
                                for (int c = 0; c < 4; c++)
                                {
                                    int ia = i + ci4[c], ja = j + cj4[c], ib = i + ci4[(c + 1) % 4], jb = j + cj4[(c + 1) % 4];
                                    bool inA = P(ia, ja).open < 0.5f, inB = P(ib, jb).open < 0.5f;
                                    if (inA) { polyT.Add(Corner(ia, ja, true)); polyB.Add(Corner(ia, ja, false)); isEdge.Add(false); outD.Add(Vector3.zero); }
                                    if (inA != inB)
                                    {
                                        polyT.Add(EdgePt(ia, ja, ib, jb, true)); polyB.Add(EdgePt(ia, ja, ib, jb, false)); isEdge.Add(true);
                                        // direction pointing from the ice towards the water
                                        Vector3 od = new Vector3(ib - ia, 0f, jb - ja);
                                        outD.Add(inA ? od : -od);
                                    }
                                }
                                int n = polyT.Count;
                                if (n < 3) continue;
                                // top (facing up) and bottom (facing down)
                                for (int k = 1; k < n - 1; k++)
                                {
                                    topTri.Add(polyT[0]); topTri.Add(polyT[k + 1]); topTri.Add(polyT[k]);
                                    iceTri.Add(polyB[0]); iceTri.Add(polyB[k]); iceTri.Add(polyB[k + 1]);
                                }
                                // wall: between two consecutive intersections the polygon runs along the water side
                                for (int k = 0; k < n; k++)
                                {
                                    int k2 = (k + 1) % n;
                                    if (!isEdge[k] || !isEdge[k2]) continue;
                                    Vector3 t0 = mv[polyT[k]], t1 = mv[polyT[k2]], b0 = mv[polyB[k]], b1 = mv[polyB[k2]];
                                    Vector3 dir = t1 - t0; dir.y = 0f;
                                    if (dir.sqrMagnitude < 1e-6f) continue;
                                    Vector3 outN = new Vector3(dir.z, 0f, -dir.x).normalized;
                                    // the wall should face the water (otherwise it is dark and shows from behind)
                                    bool flip = Vector3.Dot(outN, outD[k] + outD[k2]) < 0f;
                                    if (flip) outN = -outN;
                                    int w = mv.Count;
                                    mv.Add(t0); mv.Add(t1); mv.Add(b0); mv.Add(b1);
                                    for (int q = 0; q < 4; q++) mn.Add(outN);
                                    // horizontal texture coordinate along the wall's direction (no stretching)
                                    bool alongX = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z);
                                    float u0 = (alongX ? cx0 + t0.x : cz0 + t0.z) / itile, u1 = (alongX ? cx0 + t1.x : cz0 + t1.z) / itile;
                                    muv.Add(new Vector2(u0, t0.y / itile)); muv.Add(new Vector2(u1, t1.y / itile));
                                    muv.Add(new Vector2(u0, b0.y / itile)); muv.Add(new Vector2(u1, b1.y / itile));
                                    if (!flip)
                                    {
                                        iceTri.Add(w); iceTri.Add(w + 1); iceTri.Add(w + 2);
                                        iceTri.Add(w + 1); iceTri.Add(w + 3); iceTri.Add(w + 2);
                                    }
                                    else
                                    {
                                        iceTri.Add(w); iceTri.Add(w + 2); iceTri.Add(w + 1);
                                        iceTri.Add(w + 1); iceTri.Add(w + 2); iceTri.Add(w + 3);
                                    }
                                }
                                // tidal crack: where the neighbouring cell belongs to the other part, an ice wall from the
                                // top down to the bottom along the shared cell edge (facing the other part), so no gap
                                // shows when the floating ice is higher or lower than the shore-fast strip
                                if (!chunkHasFast) continue;
                                for (int c = 0; c < 4; c++)
                                {
                                    int ia = i + ci4[c], ja = j + cj4[c], ib = i + ci4[(c + 1) % 4], jb = j + cj4[(c + 1) % 4];
                                    // towards the neighbour across this edge (one of +-x, +-z)
                                    Vector3 toN = new Vector3((ia + ib) - (2 * i + 1), 0f, (ja + jb) - (2 * j + 1));
                                    if (IsFast(ccx + toN.x * Step, ccz + toN.z * Step) == fastGrp) continue;
                                    bool inA = P(ia, ja).open < 0.5f, inB = P(ib, jb).open < 0.5f;
                                    int ta = -1, tb = -1, ba = -1, bb = -1;
                                    if (inA) { ta = Corner(ia, ja, true); ba = Corner(ia, ja, false); }
                                    if (inA != inB)
                                    {
                                        int te = EdgePt(ia, ja, ib, jb, true), be = EdgePt(ia, ja, ib, jb, false);
                                        if (inA) { tb = te; bb = be; } else { ta = te; ba = be; }
                                    }
                                    if (inB) { tb = Corner(ib, jb, true); bb = Corner(ib, jb, false); }
                                    if (ta < 0 || tb < 0) continue;
                                    Vector3 t0 = mv[ta], t1 = mv[tb], b0 = mv[ba], b1 = mv[bb];
                                    int w = mv.Count;
                                    mv.Add(t0); mv.Add(t1); mv.Add(b0); mv.Add(b1);
                                    for (int q = 0; q < 4; q++) mn.Add(toN);
                                    bool alongX = toN.z != 0f;
                                    float u0 = (alongX ? cx0 + t0.x : cz0 + t0.z) / itile, u1 = (alongX ? cx0 + t1.x : cz0 + t1.z) / itile;
                                    muv.Add(new Vector2(u0, t0.y / itile)); muv.Add(new Vector2(u1, t1.y / itile));
                                    muv.Add(new Vector2(u0, b0.y / itile)); muv.Add(new Vector2(u1, b1.y / itile));
                                    // Unity: the front face's normal is Cross(b - a, c - a)
                                    if (Vector3.Dot(Vector3.Cross(t1 - t0, b0 - t0), toN) > 0f)
                                    {
                                        iceTri.Add(w); iceTri.Add(w + 1); iceTri.Add(w + 2);
                                        iceTri.Add(w + 1); iceTri.Add(w + 3); iceTri.Add(w + 2);
                                    }
                                    else
                                    {
                                        iceTri.Add(w); iceTri.Add(w + 2); iceTri.Add(w + 1);
                                        iceTri.Add(w + 1); iceTri.Add(w + 2); iceTri.Add(w + 3);
                                    }
                                    crackWalls++;
                                }
                            }
                        if (nUsed == 0) continue;
                        cellsUsed += nUsed;
                        if (fastGrp) fastCells += nUsed;
                        tris += (topTri.Count + iceTri.Count) / 3;
                        var topMesh = new Mesh { name = fastGrp ? "cape mercy ice (shore-fast)" : "cape mercy ice" };
                        topMesh.SetVertices(mv); topMesh.SetNormals(mn); topMesh.SetUVs(0, muv);
                        topMesh.subMeshCount = 2;
                        topMesh.SetTriangles(topTri, 0);
                        topMesh.SetTriangles(iceTri, 1);
                        topMesh.RecalculateBounds();
                        meshes[grp] = topMesh;
                    }
                    if (meshes[0] == null && meshes[1] == null) continue;
                    chunks++;

                    // --- mixing the top's layers (a 2 m colour map for the chunk)
                    var ctl = new Color32[CR * CR];
                    for (int j = 0; j < CR; j++)
                        for (int i = 0; i < CR; i++)
                        {
                            float x = cx0 + i * CStep, z = cz0 + j * CStep;
                            Sample p = Eval(s, x, z);
                            float ridge = Mathf.Clamp01((p.top - p.baseTop - 0.6f) / 1.5f) * 0.5f;  // the wind blows the snow off the ridges
                            float crack = Mathf.Clamp01((Line(x, z, 140f, 71f) - 0.982f) / 0.012f)
                                        + Mathf.Clamp01((Line(x, z, 60f, 23f) - 0.988f) / 0.008f) * 0.7f;
                            float bare = Mathf.Clamp01((Fbm(x / 55f + 9f, z / 55f) - 0.68f) / 0.06f) * 0.8f;
                            float edgeBare = Mathf.Clamp01(1f - (p.chd - ChannelHalfWidth(z)) / 8f) * (z > ChannelCutZ ? 0.35f : 0f);
                            float dark = Mathf.Clamp01(Mathf.Max(crack, Mathf.Max(ridge, Mathf.Max(bare, edgeBare))));
                            // the bay's ice strip (the dock's place): smooth snow, no cracks or bare patches
                            float dock = DockZone(x, z);
                            dark *= 1f - dock;
                            float big = Mathf.Clamp01((Fbm(x / 34f + 4f, z / 34f) - 0.35f) / 0.3f);
                            // layer 3: trodden snow on the bay's ice strip
                            float sn = 1f - dark;
                            ctl[j * CR + i] = new Color((1f - big) * sn * (1f - dock), big * sn * (1f - dock), dark, sn * dock);
                        }
                    var control = new Texture2D(CR, CR, TextureFormat.RGBA32, false, true);
                    control.name = "cape mercy ice control";
                    control.wrapMode = TextureWrapMode.Clamp;
                    control.filterMode = FilterMode.Bilinear;
                    control.SetPixels32(ctl);
                    control.Apply(false, true);

                    // the game update (2026-12-18) broke the terrain shader on a plain mesh (textures do not stick -> black), so
                    // the top is a Standard material: the layer mix is baked into a colour map (1 m/px, the layers' average colours)
                    // and the tiled snow picture is the detail layer (x2, mean 0.5) that adds the grain and the bumps
                    Material topMat;
                    float span = Chunk;  // the mesh's UV 0..1 is the chunk (128 m)
                    if (std != null)
                    {
                        var cmap = new Texture2D(CR, CR, TextureFormat.RGBA32, false);
                        cmap.name = "cape mercy ice colour";
                        cmap.wrapMode = TextureWrapMode.Clamp;
                        cmap.filterMode = FilterMode.Bilinear;
                        var cpx = new Color32[CR * CR];
                        for (int q = 0; q < cpx.Length; q++)
                        {
                            Color32 w4 = ctl[q];   // r,g = snow (two sizes), b = bare ice / dark, a = bay snow
                            float ws = (w4.r + w4.g) / 255f, wi = w4.b / 255f, wb = w4.a / 255f;
                            Color mix = avgSnow * ws + avgIce * wi + avgBay * wb;
                            cpx[q] = new Color(Mathf.Clamp01(mix.r), Mathf.Clamp01(mix.g), Mathf.Clamp01(mix.b), 1f);
                        }
                        cmap.SetPixels32(cpx);
                        cmap.Apply(false, true);
                        topMat = new Material(std) { name = "cape mercy ice top" };
                        topMat.mainTexture = cmap;
                        topMat.color = Color.white;
                        if (topMat.HasProperty("_Metallic")) topMat.SetFloat("_Metallic", 0f);
                        if (topMat.HasProperty("_Glossiness")) topMat.SetFloat("_Glossiness", 0.08f);
                        if (detailSnow != null && topMat.HasProperty("_DetailAlbedoMap"))
                        {
                            topMat.SetTexture("_DetailAlbedoMap", detailSnow);
                            topMat.SetTextureScale("_DetailAlbedoMap", new Vector2(span / stile, span / stile));
                            topMat.SetTextureOffset("_DetailAlbedoMap", new Vector2(cx0 / stile, cz0 / stile));
                            if (snowNrm != null && topMat.HasProperty("_DetailNormalMap"))
                            {
                                topMat.SetTexture("_DetailNormalMap", snowNrm);
                                topMat.SetTextureScale("_DetailNormalMap", new Vector2(span / stile, span / stile));
                                topMat.SetTextureOffset("_DetailNormalMap", new Vector2(cx0 / stile, cz0 / stile));
                                if (topMat.HasProperty("_DetailNormalMapScale")) topMat.SetFloat("_DetailNormalMapScale", 1f);
                                topMat.EnableKeyword("_NORMALMAP");
                            }
                            topMat.EnableKeyword("_DETAIL_MULX2");
                        }
                        if (!_probeLogged)  // DIAGNOSTIC (with IceTopProbe)
                        {
                            _probeLogged = true;
                            Plugin.Note("IceTopProbe build check (Standard top): main " + (topMat.mainTexture != null) + ", detail "
                                + (topMat.HasProperty("_DetailAlbedoMap") && topMat.GetTexture("_DetailAlbedoMap") != null) + ", keywords ["
                                + string.Join(" ", topMat.shaderKeywords) + "], avg snow " + avgSnow.ToString("F2") + ", ice " + avgIce.ToString("F2")
                                + ", bay " + avgBay.ToString("F2") + ", t=" + Time.realtimeSinceStartup.ToString("F1"));
                        }
                    }
                    else
                    {
                        topMat = new Material(Shader.Find("Sprites/Default")) { name = "cape mercy ice top (egyszeru)" };
                        topMat.mainTexture = snowCol;
                        topMat.mainTextureScale = new Vector2(span / stile, span / stile);
                        topMat.mainTextureOffset = new Vector2(cx0 / stile, cz0 / stile);
                    }

                    for (int grp = 0; grp < 2; grp++)
                    {
                        if (meshes[grp] == null) continue;
                        var go = new GameObject("ice " + ci + "_" + cj + (grp == 1 ? " shore-fast" : ""));
                        go.layer = 14;
                        go.transform.SetParent(grp == 1 ? fastParent.transform : parent.transform, false);
                        go.transform.localPosition = new Vector3(cx0, 0f, cz0);
                        go.AddComponent<MeshFilter>().sharedMesh = meshes[grp];
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = new[] { topMat, bottomMat ?? topMat };
                        _tops.Add(new TopChunk { R = mr, Control = control, Std = topMat, X0 = cx0, Z0 = cz0 });
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        go.AddComponent<MeshCollider>().sharedMesh = meshes[grp];
                    }
                }

            float iceKm2 = cellsUsed * Step * Step / 1e6f;
            return "ice sheet (floating): radius " + s.R.ToString("F0") + " m, about " + iceKm2.ToString("F1") + " km2, " + chunks + " chunks, "
                + tris + " triangles; height " + _cfgTopIsland.Value.ToString("F1") + " -> " + _cfgTopEdge.Value.ToString("F1")
                + " m, thickness " + _cfgThickIsland.Value.ToString("F1") + " -> " + _cfgThickEdge.Value.ToString("F1")
                + " m; channel " + (ChannelHalfW * 2f).ToString("F0") + " m; shore-fast dock strip " + (fastCells * Step * Step / 1e4f).ToString("F1")
                + " ha (does not follow the tide), tidal crack " + crackWalls + " wall pieces (both sides); cut out round " + s.holes.Count + " other islands; shader: "
                + (tsh != null ? tsh.name : "Standard (egyszeru)") + "; jegkep: " + (bf != null ? System.IO.Path.GetFileName(bf) : "kodbol")
                + "; " + sw.ElapsedMilliseconds + " ms";
        }

        private static bool _probeLogged;

        // ------------------------------------------------------------ EXPERIMENT: top material modes (F11 cycles them)
        private class TopChunk { public MeshRenderer R; public Texture2D Control; public Material Std, Terr, Copy; public float X0, Z0; }
        private static readonly List<TopChunk> _tops = new List<TopChunk>();
        private static Texture2D[] _layerTex;
        private static float _stile, _itile;
        private static Shader _tsh;
        private static Material _tplMat, _terrShared;
        internal static readonly string[] TopModeNames =
            { "Standard baked (current)", "terrain shader + SetTexture (old way)", "copy of the game's terrain material + SetTexture", "terrain shader + MaterialPropertyBlock" };

        // the old four layers: snow, snow (bigger, shifted), bare ice, bay snow
        private static void Layer(int i, out Texture2D col, out Texture2D nrm, out float tile, out float offX, out float offZ)
        {
            col = _layerTex[i == 2 ? 2 : i == 3 ? 4 : 0]; nrm = _layerTex[i == 2 ? 3 : i == 3 ? 5 : 1];
            tile = i == 1 ? _stile * 2.7f : i == 2 ? _itile : i == 3 ? _stile * 0.5f : _stile;
            offX = i == 1 ? _stile * 0.37f : 0f; offZ = i == 1 ? _stile * 0.61f : 0f;
        }

        private static void FillTerrainMaterial(Material m, TopChunk c)
        {
            m.SetTexture("_Control", c.Control);
            for (int i = 0; i < 4; i++)
            {
                Layer(i, out Texture2D col, out Texture2D nrm, out float tile, out float ox, out float oz);
                SetSplat(m, i, col, nrm, tile, c.X0, c.Z0, ox, oz, 128f);
            }
            m.EnableKeyword("_NORMALMAP");
        }

        // switches every top chunk to one mode; returns a check line for the log
        internal static string ApplyTopMode(int mode)
        {
            if (_tops.Count == 0 || _layerTex == null) return "no ice top chunks";
            if ((mode == 1 || mode == 3) && _tsh == null) return "terrain shader not found";
            if (mode == 2 && _tplMat == null) return "the game's terrain material not found";
            var mpb = new MaterialPropertyBlock();
            foreach (TopChunk c in _tops)
            {
                if (c.R == null) continue;
                Material m;
                if (mode == 1) { if (c.Terr == null) { c.Terr = new Material(_tsh) { name = "cape mercy ice top (terrain)" }; FillTerrainMaterial(c.Terr, c); } m = c.Terr; }
                else if (mode == 2) { if (c.Copy == null) { c.Copy = new Material(_tplMat) { name = "cape mercy ice top (copy)" }; FillTerrainMaterial(c.Copy, c); } m = c.Copy; }
                else if (mode == 3) { if (_terrShared == null) { _terrShared = new Material(_tsh) { name = "cape mercy ice top (block)" }; _terrShared.EnableKeyword("_NORMALMAP"); } m = _terrShared; }
                else m = c.Std;
                Material[] mats = c.R.sharedMaterials;
                mats[0] = m;
                c.R.sharedMaterials = mats;
                if (mode == 3)
                {
                    mpb.Clear();
                    mpb.SetTexture("_Control", c.Control);
                    for (int i = 0; i < 4; i++)
                    {
                        Layer(i, out Texture2D col, out Texture2D nrm, out float tile, out float ox, out float oz);
                        mpb.SetTexture("_Splat" + i, col);
                        if (nrm != null) mpb.SetTexture("_Normal" + i, nrm);
                        mpb.SetVector("_Splat" + i + "_ST", new Vector4(128f / tile, 128f / tile, (c.X0 + ox) / tile, (c.Z0 + oz) / tile));
                        mpb.SetFloat("_Metallic" + i, 0f);
                        mpb.SetFloat("_Smoothness" + i, 0f);
                    }
                    c.R.SetPropertyBlock(mpb);
                }
                else c.R.SetPropertyBlock(null);
            }
            // what the first chunk's material holds now
            TopChunk f = _tops[0];
            Material fm = f.R.sharedMaterials[0];
            var sb = new System.Text.StringBuilder();
            sb.Append("mode ").Append(mode).Append(" = ").Append(TopModeNames[mode]).Append("; shader '").Append(fm.shader.name)
              .Append("' supported ").Append(fm.shader.isSupported).Append(", game terrain material '")
              .Append(_tplMat != null ? _tplMat.name + "' shader '" + _tplMat.shader.name : "none").Append("'; has:");
            foreach (string p in new[] { "_Control", "_Splat0", "_Splat3", "_Normal0", "_Metallic0", "_Smoothness0", "_MainTex", "_Color",
                                         "_TerrainHolesTexture", "_Mask0", "_DiffuseRemapScale0", "_TerrainHeightmapTexture", "_BaseMap" })
                if (fm.HasProperty(p)) sb.Append(' ').Append(p);
            if (mode == 1 || mode == 2)
                sb.Append("; after SetTexture: _Control ").Append(fm.GetTexture("_Control") != null).Append(", _Splat0 ").Append(fm.GetTexture("_Splat0") != null);
            if (_tplMat != null)
            {
                sb.Append("; game material holds:");
                foreach (string p in new[] { "_Control", "_Splat0", "_Normal0", "_MainTex" })
                    if (_tplMat.HasProperty(p)) sb.Append(' ').Append(p).Append(_tplMat.GetTexture(p) != null ? "=set" : "=null");
                sb.Append(", keywords [").Append(string.Join(" ", _tplMat.shaderKeywords)).Append("]");
            }
            return sb.ToString();
        }

        private static Color AverageColor(Texture2D t)
        {
            if (t == null) return new Color(0.7f, 0.75f, 0.8f);
            Color32[] px = t.GetPixels32();
            double r = 0, g = 0, b = 0;
            for (int i = 0; i < px.Length; i++) { r += px[i].r; g += px[i].g; b += px[i].b; }
            double n = Math.Max(1, px.Length) * 255.0;
            return new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
        }

        // the picture divided by its own average colour, then x0.5: the Standard shader's detail layer doubles it back
        private static Texture2D MakeDetail(Texture2D t, Color avg)
        {
            if (t == null) return null;
            Color32[] px = t.GetPixels32();
            float kr = 0.5f / Mathf.Max(0.02f, avg.r), kg = 0.5f / Mathf.Max(0.02f, avg.g), kb = 0.5f / Mathf.Max(0.02f, avg.b);
            for (int i = 0; i < px.Length; i++)
                px[i] = new Color32((byte)Mathf.Clamp(px[i].r * kr, 0f, 255f), (byte)Mathf.Clamp(px[i].g * kg, 0f, 255f),
                                    (byte)Mathf.Clamp(px[i].b * kb, 0f, 255f), 255);
            var d = new Texture2D(t.width, t.height, TextureFormat.RGBA32, true);
            d.SetPixels32(px);
            d.name = "cape mercy ice detail";
            d.wrapMode = TextureWrapMode.Repeat;
            d.anisoLevel = 4;
            d.Apply(true, false);
            return d;
        }

        // setting one layer of the terrain shader: world-sized repetition from the chunk colour map's UV
        private static void SetSplat(Material m, int i, Texture2D tex, Texture2D nrm, float tile, float cx0, float cz0,
                                     float offX, float offZ, float span)
        {
            m.SetTexture("_Splat" + i, tex);
            // uv 0..1 = the chunk  ->  world metres = chunk start + uv * span
            m.SetTextureScale("_Splat" + i, new Vector2(span / tile, span / tile));
            m.SetTextureOffset("_Splat" + i, new Vector2((cx0 + offX) / tile, (cz0 + offZ) / tile));
            if (nrm != null && m.HasProperty("_Normal" + i)) m.SetTexture("_Normal" + i, nrm);
            if (m.HasProperty("_NormalScale" + i)) m.SetFloat("_NormalScale" + i, 1f);
            if (m.HasProperty("_Metallic" + i)) m.SetFloat("_Metallic" + i, 0f);
            if (m.HasProperty("_Smoothness" + i)) m.SetFloat("_Smoothness" + i, 0f);
        }
    }
}
