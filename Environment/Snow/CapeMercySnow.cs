using System;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // CLIMATE AND SEASONS, step 2: THE SEASONAL SNOW COVER ON THE GROUND.
    //
    // OFF by default ([Season] SnowCover = false): then nothing here runs and the ground looks as before.
    // When on: IslandTerrain.Build hands over its finished layer weights (the "today's look"); SnowMap.cs
    // gives every land cell a persistence number (where the snow stays: high, north-facing, hollows, lee
    // sides, the map's old snow fields; not on cliffs, ridges, the shore). From the season's snow amount
    // (CapeMercySeason.Snow, 0 summer .. 1 winter) a share of the land is snowy: SummerSnowShare in summer
    // (some snow always stays), WinterSnowShare in full winter. The rest shows the summer ground: the map's
    // old snow fields become tundra. Frozen lakes and the sea are not changed.
    // The weights are recomputed only when the snow amount changes by more than 0.01, spread over several
    // frames (no hitch), then written to the terrain in one go.
    // Offline preview of the same calculation: tools\SnowPreview -> rajzok\ho_evszakok.png.
    internal static class CapeMercySnow
    {
        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgSummer, CfgWinter, CfgWind, CfgDepthWinter, CfgDepthSummer;
        internal static ConfigEntry<bool> CfgRockSnow, CfgSkirt, CfgRoofSnow;

        private const int RowsPerFrame = 48;

        private static TerrainData _td;
        private static float[,,] _base, _out;
        private static float[] _p, _mix, _sorted;     // persistence and big/small mix per alphamap pixel
        private static int _ar, _nl, _tundra, _tundraBig, _snow, _snowBig;
        private static float _band;
        private static float _applied = -1f, _target, _cut;
        private static int _row = -1;
        private static float _sx0, _sz0, _astep;
        private static float[] _path;
        private static int _pathLayer;
        private static float[] _yard;                  // the village yards per alphamap pixel: trodden snow there
        private static int _yardLayer;
        internal static string DataDir;
        internal static ConfigEntry<bool> CfgPaths;
        internal static ConfigEntry<string> CfgTrails, CfgTrodden;
        internal static ConfigEntry<float> CfgPathWidth, CfgPacked;

        /// <summary>How much of a trodden path is at island-local (x, z): 0..1.</summary>
        internal static float PathAt(float x, float z) { return TrailPaths.Ready ? TrailPaths.Weight(x, z) : 0f; }

        /// <summary>Goes up by one every time a new snow cover is written to the terrain (RockSnow follows it).</summary>
        internal static int Version { get; private set; }
        internal static bool Active { get { return _td != null; } }
        internal static TerrainData TerrainData { get { return _td; } }

        /// <summary>Snow weight 0..1 of the CURRENT cover at island-local (x, z); 0 at the sea, lakes and the waterline.</summary>
        internal static float CoverAt(float x, float z)
        {
            if (_td == null || _applied < 0f) return 0f;
            int c = Mathf.Clamp(Mathf.RoundToInt((x - _sx0) / _astep - 0.5f), 0, _ar - 1);
            int r = Mathf.Clamp(Mathf.RoundToInt((z - _sz0) / _astep - 0.5f), 0, _ar - 1);
            return SnowMap.Cover(_p[r * _ar + c], _cutApplied, _band);
        }
        private static float _cutApplied;

        /// <summary>Snow depth (m) of the cover that was last written: linear, summer depth at snow 0 .. winter depth at snow 1.</summary>
        internal static float Depth()
        {
            float s = _applied >= 0f ? _applied : CapeMercySeason.Snow;
            float w = CfgDepthWinter != null ? CfgDepthWinter.Value : 0.6f;
            float su = CfgDepthSummer != null ? CfgDepthSummer.Value : 0.2f;
            return Mathf.Max(0.02f, Mathf.Lerp(su, w, Mathf.Clamp01(s)));
        }

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Season", "SnowCover", true,
                "Seasonal snow cover on the ground of Cape Mercy (needs [Season] Enabled). false = the ground looks as before (today's snow fields).");
            CfgSummer = cfg.Bind("Season", "SummerSnowShare", 0.15f,
                "Share of the land that keeps its snow even in summer (0..1): north-facing hollows high up, the old snow fields.");
            CfgWinter = cfg.Bind("Season", "WinterSnowShare2", 1.0f,
                "Share of the land under snow in full winter (0..1; 1 = all of it, the shore too). Never snowy: cliffs steeper than 39 deg and a 2 m band along the open water of the bay. (Key renamed from WinterSnowShare.)");
            SnowSurface.BindConfig(cfg);
            CfgPaths = cfg.Bind("Paths", "Enabled", true,
                "Trodden paths (with [Season] SnowCover): a bare earth strip in summer, packed trodden snow in winter, no stones on them.");
            CfgTrails = cfg.Bind("Paths", "Trails", TrailPaths.DefaultSpec,
                "Waypoints in island metres (F9 prints them): \"x,z; x,z; ...\" for one path, paths separated by |. The route between two "
                + "waypoints is found on the map (it avoids steep slopes, rock, water and the yards). Default: the village's door-to-door paths, the whale station, the boathouse and the lighthouse door (TrailPaths.DefaultSpec).");
            CfgPathWidth = cfg.Bind("Paths", "WidthM", 1.4f, "Width of the trodden strip (m), plus a soft 0.8 m edge on each side.");
            CfgPacked = cfg.Bind("Paths", "PackedSnowM", 0.04f, "Depth of the packed snow on the path in winter (m; the loose snow beside it is [Season] SnowDepthM).");
            CfgTrodden = cfg.Bind("Paths", "TroddenSnowTexture", "Snow006", "Picture of the trodden snow on the paths (ambientCG pack in CapeMercy\\textures).");
            CfgRockSnow = cfg.Bind("Season", "RockSnow", true,
                "With SnowCover: the stones get a snow layer too - small ones disappear under it, bigger ones get a snow cap and a snow ring at the foot.");
            CfgRoofSnow = cfg.Bind("Season", "RoofSnow", true,
                "With SnowCover: snow lies on the roofs from autumn to spring.");
            CfgDepthWinter = cfg.Bind("Season", "SnowDepthWinterM", 0.6f,
                "Depth of the snow layer in full winter (m). It follows the snow cover linearly between summer and winter depth.");
            CfgDepthSummer = cfg.Bind("Season", "SnowDepthSummerM", 0.2f,
                "Depth of the snow layer where snow stays in summer (m). Stones sticking out less than the current depth are buried.");
            CfgSkirt = cfg.Bind("Season", "RockSnowRing", true,
                "A low snow ring round the foot of every snowy stone (hides the hard line between the stone and the snowy ground).");
            CfgWind = cfg.Bind("Season", "WindFromBearing", 270f,
                "The main snow-carrying wind comes from this bearing (270 = west): the drifts lie on the opposite (lee) sides. Only the look, not the game's wind.");
        }

        internal static SnowSettings Settings()
        {
            var s = new SnowSettings();
            if (CfgSummer != null) s.SummerShare = Mathf.Clamp01(CfgSummer.Value);
            if (CfgWinter != null) s.WinterShare = Mathf.Clamp(CfgWinter.Value, s.SummerShare, 1f);
            if (CfgWind != null) s.WindFrom = CfgWind.Value;
            return s;
        }

        /// <summary>Called by IslandTerrain.Build after SetAlphamaps. Returns a report text, or null when off.</summary>
        internal static string Attach(TerrainData td, float[,,] baseWeights, float sx0, float sz0, float S,
                                      int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat,
                                      int tundra, int tundraBig, int snow, int snowBig, int pathLayer, string dataDir)
        {
            _td = null;
            if (!Wanted()) { TrailPaths.Reset(); return null; }
            DataDir = dataDir;
            _pathLayer = pathLayer;
            _ar = baseWeights.GetLength(0); _nl = baseWeights.GetLength(2);
            // the village's yards: the same trodden snow as on the paths, as one more layer on the ground
            _yardLayer = -1;
            TerrainLayer trod = SnowSurface.Trodden();
            if (trod != null)
            {
                var layers = new TerrainLayer[_nl + 1];
                td.terrainLayers.CopyTo(layers, 0);
                layers[_nl] = trod;
                td.terrainLayers = layers;
                _yardLayer = _nl++;
                var wider = new float[_ar, _ar, _nl];
                for (int r = 0; r < _ar; r++)
                    for (int c = 0; c < _ar; c++)
                        for (int l = 0; l < _yardLayer; l++) wider[r, c, l] = baseWeights[r, c, l];
                baseWeights = wider;
                td.SetAlphamaps(0, 0, wider);
            }
            _tundra = tundra; _tundraBig = tundraBig; _snow = snow; _snowBig = snowBig;
            int ar = _ar;
            Sums m = MenuPrep.Take("snow cover", () => Compute(ar, sx0, sz0, S, nx, nz, g, x0, z0, h, mat));
            _sorted = m.sorted;
            if (_sorted.Length == 0) return "seasonal snow: no land cells";
            _band = m.band; _p = m.p; _mix = m.mix; _path = m.path; _yard = m.yard;
            _sx0 = sx0; _sz0 = sz0; _astep = S / _ar;
            _base = baseWeights;
            _out = new float[_ar, _ar, _nl];
            _td = td;
            _applied = -1f; _row = -1;
            SnowSettings s = Settings();
            return "seasonal snow ON: summer " + (s.SummerShare * 100f).ToString("0") + "% .. winter " + (s.WinterShare * 100f).ToString("0")
                + "% of the land, wind from " + s.WindFrom.ToString("0") + " deg; " + m.trails;
        }

        private static bool Wanted() { return CfgOn != null && CfgOn.Value && CapeMercySeason.CfgOn != null && CapeMercySeason.CfgOn.Value; }

        /// <summary>Main menu: the cover's sums in the background (and the trodden paths, which the stones need after it).</summary>
        internal static void Prepare(int ar, float sx0, float sz0, float S, int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat)
        {
            if (Wanted()) MenuPrep.AddStep("snow cover", () => Compute(ar, sx0, sz0, S, nx, nz, g, x0, z0, h, mat));
        }

        private sealed class Sums { internal float[] sorted, p, mix, path, yard; internal float band; internal string trails; }

        // any thread, but never two at once: it fills TrailPaths
        private static Sums Compute(int ar, float sx0, float sz0, float S, int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat)
        {
            TrailPaths.Reset();
            string trails = "trails off";
            if (CfgPaths.Value)
            {
                TrailPaths.WidthM = Mathf.Max(0.3f, CfgPathWidth.Value);
                trails = TrailPaths.Ensure(CfgTrails.Value, nx, nz, g, x0, z0, h, mat,
                    (bx, bz) => TradeHouse.BlocksAny(bx, bz) || Lighthouse.Blocks(bx, bz));
            }
            SnowSettings s = Settings();
            float[] grid = SnowMap.Persistence(nx, nz, g, x0, z0, h, mat, s);
            var o = new Sums { sorted = SnowMap.SortedValid(grid), trails = trails };
            if (o.sorted.Length == 0) return o;
            o.band = 0.012f * (o.sorted[o.sorted.Length - 1] - o.sorted[0]);

            o.p = new float[ar * ar]; o.mix = new float[ar * ar]; o.path = new float[ar * ar];
            o.yard = Yards(ar, sx0, sz0, S);
            float astep = S / ar;
            for (int r = 0; r < ar; r++)
                for (int c = 0; c < ar; c++)
                {
                    float x = sx0 + (c + 0.5f) * astep, z = sz0 + (r + 0.5f) * astep;
                    // the same "shaken" sampling as the base layers, so the edges match
                    float jx = (IslandTerrain.Noise(x * 0.35f, z * 0.35f) - 0.5f) * 3f;
                    float jz = (IslandTerrain.Noise(x * 0.35f + 31f, z * 0.35f) - 0.5f) * 3f;
                    int gi = Mathf.RoundToInt((x + jx - x0) / g), gj = Mathf.RoundToInt((z + jz - z0) / g);
                    float v = float.NaN;
                    if (gi >= 0 && gj >= 0 && gi < nx && gj < nz) v = Bilinear(grid, nx, nz, (x - x0) / g, (z - z0) / g, grid[gj * nx + gi]);
                    o.p[r * ar + c] = v;
                    o.path[r * ar + c] = TrailPaths.Ready ? TrailPaths.Weight(x, z) : 0f;
                    o.mix[r * ar + c] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, IslandTerrain.Fbm(x / 38f, z / 38f)));
                }
            return o;
        }

        // how much of each ground pixel is a village yard (0..1): round the houses and village spots, grown by
        // YardRimM so it reaches under the snow surface's sloping edge, then softened
        private const float YardRimM = 2.5f;

        private static float[] Yards(int ar, float sx0, float sz0, float S)
        {
            float astep = S / ar;
            var hit = new bool[ar * ar];
            for (int r = 0; r < ar; r++)
                for (int c = 0; c < ar; c++)
                    hit[r * ar + c] = TradeHouse.BlocksAny(sx0 + (c + 0.5f) * astep, sz0 + (r + 0.5f) * astep);
            var o = new float[ar * ar];
            float rim = YardRimM / astep;
            int d = (int)rim + 2;
            for (int r = 0; r < ar; r++)
                for (int c = 0; c < ar; c++)
                {
                    int k = r * ar + c;
                    if (!hit[k]) continue;
                    o[k] = 1f;
                    // only the yards' border cells stamp their surroundings
                    if (c > 0 && c < ar - 1 && r > 0 && r < ar - 1 && hit[k - 1] && hit[k + 1] && hit[k - ar] && hit[k + ar]) continue;
                    for (int i = Math.Max(-d, -r); i <= d && r + i < ar; i++)
                        for (int j = Math.Max(-d, -c); j <= d && c + j < ar; j++)
                        {
                            float w = Mathf.Clamp01((rim + 1.5f - Mathf.Sqrt(i * i + j * j)) / 1.5f);
                            int n = (r + i) * ar + c + j;
                            if (w > o[n]) o[n] = w;
                        }
                }
            return o;
        }

        // bilinear between the 4 cells, NaN cells left out; "fallback" when none is valid
        private static float Bilinear(float[] a, int nx, int nz, float fi, float fj, float fallback)
        {
            if (float.IsNaN(fallback)) return float.NaN; // the surface under the pixel is sea / lake: no change
            int i0 = Mathf.Clamp((int)fi, 0, nx - 2), j0 = Mathf.Clamp((int)fj, 0, nz - 2);
            float fx = Mathf.Clamp01(fi - i0), fz = Mathf.Clamp01(fj - j0);
            float sum = 0f, w = 0f;
            Acc(a[j0 * nx + i0], (1 - fx) * (1 - fz), ref sum, ref w);
            Acc(a[j0 * nx + i0 + 1], fx * (1 - fz), ref sum, ref w);
            Acc(a[(j0 + 1) * nx + i0], (1 - fx) * fz, ref sum, ref w);
            Acc(a[(j0 + 1) * nx + i0 + 1], fx * fz, ref sum, ref w);
            return w > 1e-4f ? sum / w : fallback;
        }

        private static void Acc(float v, float wt, ref float sum, ref float w)
        {
            if (float.IsNaN(v)) return;
            sum += v * wt; w += wt;
        }

        /// <summary>Called every frame (from CapeMercySeason.Tick).</summary>
        internal static void Tick()
        {
            if (_td == null) return;
            if (_row < 0)
            {
                float want = CapeMercySeason.Snow;
                if (_applied >= 0f && Mathf.Abs(want - _applied) < 0.01f) return;
                _target = want;
                _cut = SnowMap.Cut(_sorted, SnowMap.Share(_target, Settings()));
                _row = 0;
            }
            int end = Mathf.Min(_ar, _row + RowsPerFrame);
            for (int r = _row; r < end; r++)
                for (int c = 0; c < _ar; c++)
                {
                    float v = _p[r * _ar + c];
                    if (float.IsNaN(v))
                    {
                        for (int l = 0; l < _nl; l++) _out[r, c, l] = _base[r, c, l];
                        continue;
                    }
                    float cover = SnowMap.Cover(v, _cut, _band);
                    float mix = _mix[r * _ar + c];
                    float oldSnow = _base[r, c, _snow] + _base[r, c, _snowBig];
                    for (int l = 0; l < _nl; l++) _out[r, c, l] = _base[r, c, l] * (1f - cover);
                    // summer ground: today's snow fields become tundra
                    _out[r, c, _snow] = 0f; _out[r, c, _snowBig] = 0f;
                    _out[r, c, _tundra] += oldSnow * (1f - cover) * (1f - mix);
                    _out[r, c, _tundraBig] += oldSnow * (1f - cover) * mix;
                    float yard = _yardLayer >= 0 ? _yard[r * _ar + c] : 0f;
                    _out[r, c, _snow] += cover * (1f - mix) * (1f - yard);
                    _out[r, c, _snowBig] += cover * mix * (1f - yard);
                    if (yard > 0f) _out[r, c, _yardLayer] += cover * yard;
                    // a trodden path: bare earth where there is no snow (in the snow the snow surface shows it)
                    float sp = _path[r * _ar + c] * (1f - cover) * 0.9f;
                    if (sp > 0f)
                    {
                        for (int l = 0; l < _nl; l++) _out[r, c, l] *= 1f - sp;
                        _out[r, c, _pathLayer] += sp;
                    }
                }
            _row = end;
            if (_row < _ar) return;
            _row = -1;
            _td.SetAlphamaps(0, 0, _out);
            bool first = _applied < 0f;
            _applied = _target;
            _cutApplied = _cut;
            Version++;
            if (first) Plugin.Note("Seasonal snow applied: snow " + _target.ToString("0.00") + " (" + (SnowMap.Share(_target, Settings()) * 100f).ToString("0") + "% of the land).");
        }
    }
}
