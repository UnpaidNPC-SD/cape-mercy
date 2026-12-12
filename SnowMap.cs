using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // CLIMATE AND SEASONS: WHERE THE SNOW STAYS (pure C#, no Unity: also compiled by tools\SnowPreview).
    //
    // Every land cell of the map gets a "persistence" number: the higher it is, the earlier the snow
    // settles there in autumn and the later it melts in spring. The cells with the highest numbers keep
    // their snow even in summer (SummerShare of the land).
    //
    // What keeps snow (real arctic islands):
    //   - height: higher = colder;
    //   - north-facing slopes: little sun (the sun is in the south at 45 N);
    //   - hollows, gullies, the foot of slopes: the wind fills them with drift snow;
    //   - lee slopes: the side facing away from the main wind (WindFrom) gets the drifts;
    //   - the old snow fields of the map (surface type SNOW) are the best places.
    // What loses snow:
    //   - steep slopes and cliffs (it slides off), exposed ridges and tops (the wind blows it away);
    //   - the shore (sea spray, the warmer sea), south-facing slopes.
    // A noise makes the edges patchy and natural. Sea and frozen lakes are not changed (NaN).
    internal sealed class SnowSettings
    {
        public float SummerShare = 0.15f;  // share of the land that keeps snow all summer
        public float WinterShare = 0.97f;  // share of the land under snow in full winter (only cliffs and scoured tops stay dark; the shore is snowy too)
        public float WaterlineM = 2f;      // this wide band at the sea never gets snow (surf, spray): it keeps its own look
        public float WindFrom = 270f;      // the main wind comes from this bearing (270 = west -> drifts on the east sides)
        public float Height = 0.30f, North = 0.32f, Hollow = 0.28f, Lee = 0.15f, Noise = 0.22f;
        public float SlopeSmoothM = 7f;    // slopes / sides are measured on this scale (smaller bumps do not count)
        public float HollowRadiusM = 14f;  // size of the hollows that collect drift
        public float NoiseScaleM = 30f;    // size of the patches
        public float PatchSmoothM = 5f;    // the result is smoothed on this scale: whole patches, no thin strips
        public float OldFieldBonus = 0.18f, ShorePenalty = 0.15f, SteepPenalty = 0.6f;
    }

    internal static class SnowMap
    {
        internal const byte SEA = 0, SHORE = 1, TUNDRA = 2, ROCK = 3, SNOW = 4, LAKE = 5, VILLAGE = 6;

        internal static bool Seasonal(byte m) { return m != SEA && m != LAKE; }

        /// <summary>Persistence per map cell (row-major, j*nx+i); NaN where the season changes nothing.</summary>
        internal static float[] Persistence(int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat, SnowSettings s)
        {
            int n = nx * nz;
            float maxH = 1f;
            for (int k = 0; k < n; k++) if (Seasonal(mat[k]) && h[k] > maxH) maxH = h[k];

            // slightly smoothed heights for the slope / aspect (the 1-cell noise would flicker)
            float[] hs = Blur(h, nx, nz, Math.Max(1, (int)Math.Round(s.SlopeSmoothM / g)));
            float[] hb = Blur(h, nx, nz, Math.Max(1, (int)Math.Round(s.HollowRadiusM / g)));
            hb = Blur(hb, nx, nz, Math.Max(1, (int)Math.Round(s.HollowRadiusM / g)));

            double wr = (s.WindFrom + 180.0) * Math.PI / 180.0;           // where the wind blows TO
            float wdx = (float)Math.Sin(wr), wdz = (float)Math.Cos(wr);   // bearing: 0 = north (+z), 90 = east (+x)

            int wl = (int)Math.Round(s.WaterlineM / g);
            var p = new float[n];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    if (!Seasonal(mat[k]) || NearSea(mat, nx, nz, i, j, wl)) { p[k] = float.NaN; continue; }
                    float dx = (At(hs, nx, nz, i + 1, j) - At(hs, nx, nz, i - 1, j)) / (2f * g);
                    float dz = (At(hs, nx, nz, i, j + 1) - At(hs, nx, nz, i, j - 1)) / (2f * g);
                    float slope = (float)Math.Sqrt(dx * dx + dz * dz);
                    float aspectOn = C01(slope / 0.12f);                  // flat ground has no "side"
                    float inv = slope > 1e-5f ? 1f / slope : 0f;

                    float height = C01(h[k] / maxH);
                    float north = 0.5f + 0.5f * (-dz * inv) * aspectOn;   // descends to the north = faces north
                    float hollow = C01(0.5f + (hb[k] - h[k]) / 1.6f);     // + in hollows, - on ridges
                    float lee = 0.5f + 0.5f * (-(dx * wdx + dz * wdz) * inv) * aspectOn; // descends downwind
                    float x = x0 + i * g, z = z0 + j * g;
                    float noise = Fbm(x / s.NoiseScaleM + 311f, z / s.NoiseScaleM - 127f) - 0.5f;

                    float v = s.Height * height + s.North * north + s.Hollow * hollow + s.Lee * lee + s.Noise * noise * 2f;
                    if (slope > 0.55f) v -= s.SteepPenalty * C01((slope - 0.55f) / 0.45f);
                    if (h[k] < 3f) v -= s.ShorePenalty * C01(1f - h[k] / 3f);
                    if (mat[k] == SHORE) v -= s.ShorePenalty * 0.2f;
                    if (mat[k] == SNOW) v += s.OldFieldBonus;
                    p[k] = v;
                }
            return SmoothValid(p, nx, nz, Math.Max(1, (int)Math.Round(s.PatchSmoothM / g)));
        }

        /// <summary>Share of the land under snow at the season's snow amount (0 summer .. 1 winter).</summary>
        internal static float Share(float snow, SnowSettings s)
        {
            return s.SummerShare + (s.WinterShare - s.SummerShare) * C01(snow);
        }

        /// <summary>The persistence value above which a cell is snowy when "share" of the land is snowy.</summary>
        internal static float Cut(float[] sortedValid, float share)
        {
            if (sortedValid.Length == 0) return 0f;
            if (share <= 0f) return float.MaxValue;
            if (share >= 1f) return float.MinValue;
            int idx = (int)Math.Round((1f - share) * (sortedValid.Length - 1));
            return sortedValid[Math.Max(0, Math.Min(sortedValid.Length - 1, idx))];
        }

        internal static float[] SortedValid(float[] p)
        {
            var l = new List<float>(p.Length);
            foreach (float v in p) if (!float.IsNaN(v)) l.Add(v);
            l.Sort();
            return l.ToArray();
        }

        /// <summary>Snow weight 0..1 of a cell with persistence v at the cut (soft edge of +-band).</summary>
        internal static float Cover(float v, float cut, float band)
        {
            if (float.IsNaN(v)) return 0f;
            float t = C01((v - (cut - band)) / (2f * band));
            return t * t * (3f - 2f * t);
        }

        // ---------------------------------------------------------------- helpers

        // a sea cell within r cells (the waterline band)
        private static bool NearSea(byte[] mat, int nx, int nz, int i, int j, int r)
        {
            for (int dj = -r; dj <= r; dj++)
                for (int di = -r; di <= r; di++)
                {
                    int ii = i + di, jj = j + dj;
                    if (ii < 0 || jj < 0 || ii >= nx || jj >= nz) continue;
                    if (mat[jj * nx + ii] == SEA) return true;
                }
            return false;
        }

        private static float At(float[] a, int nx, int nz, int i, int j)
        {
            i = i < 0 ? 0 : i >= nx ? nx - 1 : i; j = j < 0 ? 0 : j >= nz ? nz - 1 : j;
            return a[j * nx + i];
        }

        // box blur, radius r cells, separable
        internal static float[] Blur(float[] a, int nx, int nz, int r)
        {
            var t = new float[a.Length]; var o = new float[a.Length];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float sum = 0f;
                    for (int d = -r; d <= r; d++) sum += At(a, nx, nz, i + d, j);
                    t[j * nx + i] = sum / (2 * r + 1);
                }
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float sum = 0f;
                    for (int d = -r; d <= r; d++) sum += At(t, nx, nz, i, j + d);
                    o[j * nx + i] = sum / (2 * r + 1);
                }
            return o;
        }

        // blur that keeps NaN cells NaN and ignores them
        private static float[] SmoothValid(float[] p, int nx, int nz, int r)
        {
            var v = new float[p.Length]; var w = new float[p.Length];
            for (int k = 0; k < p.Length; k++) { bool ok = !float.IsNaN(p[k]); v[k] = ok ? p[k] : 0f; w[k] = ok ? 1f : 0f; }
            v = Blur(v, nx, nz, r); w = Blur(w, nx, nz, r);
            var o = new float[p.Length];
            for (int k = 0; k < p.Length; k++) o[k] = float.IsNaN(p[k]) || w[k] < 1e-4f ? float.NaN : v[k] / w[k];
            return o;
        }

        internal static float C01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }

        internal static float Fbm(float x, float z)
        {
            return 0.5f * Noise(x, z) + 0.3f * Noise(x * 2.1f + 17f, z * 2.1f - 5f) + 0.2f * Noise(x * 4.3f - 9f, z * 4.3f + 3f);
        }

        internal static float Noise(float x, float z)
        {
            int xi = (int)Math.Floor(x), zi = (int)Math.Floor(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            float a = Hash(xi, zi), b = Hash(xi + 1, zi), c = Hash(xi, zi + 1), d = Hash(xi + 1, zi + 1);
            return (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fz;
        }

        private static float Hash(int i, int j)
        {
            unchecked
            {
                uint x = (uint)(i * 73856093) ^ (uint)(j * 19349663);
                x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15;
                return (x & 0xFFFF) / 65535f;
            }
        }
    }
}
