using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // CLIMATE AND SEASONS: THE 20 CM SNOW LAYER ON THE STONES (pure C#, no Unity: also compiled by tools\SnowPreview).
    //
    // For one stone (its triangles in island metres, outward wound like the game draws them):
    //   - Buried(): a stone that sticks out less than the snow depth disappears under the snow;
    //   - Cap(): a "snow pillow" on the upward-facing faces: the same triangles lifted straight up, thickest
    //     (the snow depth, at most 35% of the stone's height) where the faces are flattest, thinning to ~2 cm
    //     where the up-facing part meets the stone's steep sides (so the cap ends on the stone, no gap);
    //   - Skirt(): a low snow ring round the stone's foot: its inner edge sits inside the stone at the snow
    //     depth, its outer edge dips just under the ground, so the hard rock-ground line is hidden.
    // The winding is kept: Cross(b - a, c - a) points out of the snow (up), as everywhere in the mod.
    internal struct SV3
    {
        public float x, y, z;
        public SV3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static SV3 operator +(SV3 a, SV3 b) { return new SV3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static SV3 operator -(SV3 a, SV3 b) { return new SV3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static SV3 operator *(SV3 a, float s) { return new SV3(a.x * s, a.y * s, a.z * s); }
        public static SV3 Cross(SV3 a, SV3 b) { return new SV3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public float Length { get { return (float)Math.Sqrt(x * x + y * y + z * z); } }
        public SV3 Normalized { get { float l = Length; return l > 1e-9f ? this * (1f / l) : new SV3(0, 1, 0); } }
    }

    internal sealed class SnowMeshPart
    {
        public readonly List<SV3> Pos = new List<SV3>();
        public readonly List<int> Tri = new List<int>();
    }

    internal static class RockSnowGeom
    {
        internal const float MinUp = 0.35f;     // faces steeper than this (normal.y below) get no snow

        internal static float Top(SV3[] tri)
        {
            float t = float.MinValue;
            foreach (SV3 p in tri) if (p.y > t) t = p.y;
            return t;
        }

        internal static float Bottom(SV3[] tri)
        {
            float t = float.MaxValue;
            foreach (SV3 p in tri) if (p.y < t) t = p.y;
            return t;
        }

        /// <summary>The stone disappears under snow of this depth.</summary>
        internal static bool Buried(SV3[] tri, float groundY, float depth)
        {
            return Top(tri) - groundY < depth;
        }

        /// <summary>Adds the snow cap of a stone (indexed, welded so the normals can be smoothed).</summary>
        internal static void Cap(SV3[] tri, float depth, SnowMeshPart o)
        {
            float height = Top(tri) - Bottom(tri);
            float d = Math.Min(depth, 0.35f * height);
            if (d < 0.03f) return;
            int nt = tri.Length / 3;
            var up = new float[nt];
            for (int t = 0; t < nt; t++)
                up[t] = SV3.Cross(tri[3 * t + 1] - tri[3 * t], tri[3 * t + 2] - tri[3 * t]).Normalized.y;

            // weld the corners by position: per corner the flatness of its snowy faces and whether it also
            // touches a steep (snow-free) face = the edge of the cap
            var id = new Dictionary<(long, long, long), int>();
            var cornerOf = new int[tri.Length];
            var sumUp = new List<float>(); var cnt = new List<int>(); var edge = new List<bool>(); var pos = new List<SV3>();
            for (int q = 0; q < tri.Length; q++)
            {
                var key = Key(tri[q]);
                int c;
                if (!id.TryGetValue(key, out c)) { c = pos.Count; id[key] = c; pos.Add(tri[q]); sumUp.Add(0f); cnt.Add(0); edge.Add(false); }
                cornerOf[q] = c;
                float u = up[q / 3];
                if (u > MinUp) { sumUp[c] += u; cnt[c]++; } else edge[c] = true;
            }
            var outIdx = new Dictionary<int, int>();
            for (int t = 0; t < nt; t++)
            {
                if (up[t] <= MinUp) continue;
                for (int k = 0; k < 3; k++)
                {
                    int c = cornerOf[3 * t + k];
                    int oi;
                    if (!outIdx.TryGetValue(c, out oi))
                    {
                        float flat = cnt[c] > 0 ? sumUp[c] / cnt[c] : MinUp;
                        float s = Smooth((flat - MinUp) / (0.9f - MinUp));
                        float lift = edge[c] ? 0.02f : Math.Max(0.02f, d * (0.35f + 0.65f * s));
                        oi = o.Pos.Count; outIdx[c] = oi;
                        o.Pos.Add(new SV3(pos[c].x, pos[c].y + lift, pos[c].z));
                    }
                    o.Tri.Add(oi);
                }
            }
        }

        /// <summary>The foot radius of the stone: mean distance of its outline at height y from (cx, cz).</summary>
        internal static float FootRadius(SV3[] tri, float cx, float cz, float y)
        {
            float sum = 0f; int n = 0;
            for (int t = 0; t < tri.Length; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    SV3 a = tri[t + k], b = tri[t + (k + 1) % 3];
                    if ((a.y - y) * (b.y - y) >= 0f) continue;
                    float f = (y - a.y) / (b.y - a.y);
                    float px = a.x + (b.x - a.x) * f, pz = a.z + (b.z - a.z) * f;
                    sum += (float)Math.Sqrt((px - cx) * (px - cx) + (pz - cz) * (pz - cz)); n++;
                }
            return n > 0 ? sum / n : 0f;
        }

        /// <summary>A snow ring round the stone's foot; ground(x, z) = the terrain height.</summary>
        internal static void Skirt(SV3[] tri, float cx, float cz, float groundY, float depth, Func<float, float, float> ground, SnowMeshPart o)
        {
            float rIn = FootRadius(tri, cx, cz, groundY + depth * 0.5f);
            if (rIn < 0.05f) return;
            rIn *= 0.85f;
            float rOut = rIn + 0.35f + 0.3f * rIn;
            const int Seg = 14;
            int b = o.Pos.Count;
            for (int s = 0; s < Seg; s++)
            {
                double a = 2.0 * Math.PI * s / Seg;
                float ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
                float ix = cx + ca * rIn, iz = cz + sa * rIn, ox = cx + ca * rOut, oz = cz + sa * rOut;
                o.Pos.Add(new SV3(ix, ground(ix, iz) + depth * 0.9f, iz));   // inner: inside the stone, at the snow depth
                o.Pos.Add(new SV3(ox, ground(ox, oz) - 0.03f, oz));          // outer: just under the ground
            }
            for (int s = 0; s < Seg; s++)
            {
                int i0 = b + 2 * s, o0 = i0 + 1, i1 = b + 2 * ((s + 1) % Seg), o1 = i1 + 1;
                // counter-clockwise seen from above in x/z = Cross points up (checked in the preview)
                AddUp(o, i0, i1, o0); AddUp(o, o0, i1, o1);
            }
        }

        // adds the triangle so that Cross(b - a, c - a) points up
        private static void AddUp(SnowMeshPart o, int a, int b, int c)
        {
            SV3 n = SV3.Cross(o.Pos[b] - o.Pos[a], o.Pos[c] - o.Pos[a]);
            if (n.y >= 0f) { o.Tri.Add(a); o.Tri.Add(b); o.Tri.Add(c); }
            else { o.Tri.Add(a); o.Tri.Add(c); o.Tri.Add(b); }
        }

        private static (long, long, long) Key(SV3 p)
        {
            return ((long)Math.Round(p.x * 1000.0), (long)Math.Round(p.y * 1000.0), (long)Math.Round(p.z * 1000.0));
        }

        private static float Smooth(float t) { t = t < 0f ? 0f : t > 1f ? 1f : t; return t * t * (3f - 2f * t); }
    }
}
