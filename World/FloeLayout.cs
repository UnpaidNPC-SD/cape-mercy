using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // CAPE MERCY - layout and shapes of the outer ice floe field, in PURE C# (no Unity), so the offline preview
    // (tools\FloePreview) uses exactly the same code as the game. IceFloes.cs turns the result into Unity meshes.
    //
    // Three kinds of ice (the user's wish):
    //   Large   - big continuous floes, smooth, gently wavy snow surface, rounded rim
    //   Broken  - angular floes cut into 2-6 plates by cracks (0.4-1.8 m of open water), plates drifted and tilted a little
    //   Ridged  - two plates pressed together: one rafted (pushed up over the other), a rubble ridge of tilted ice
    //             blocks along the crack (1-4 m high)
    // Where (the user's wish): more ridging on the WEST / NORTH-WEST side (the pack is pressed against the island from
    // there), larger and calmer floes in the SOUTH, mixed sizes everywhere, and the water lanes between the floes have
    // very different widths (packed zones, wide lanes, long open leads).
    // Everything is deterministic (hash noise, fixed seeds) and static.
    //
    // For a later summer variant (Climate thread): FloeParams.Extent (0..1 = how far the field reaches from the inner
    // ice), Density and SizeScale can be driven by the season; nothing here reads the season itself.

    internal struct FV2
    {
        public float x, z;
        public FV2(float x, float z) { this.x = x; this.z = z; }
    }

    internal struct FV3
    {
        public float x, y, z;
        public FV3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static FV3 operator +(FV3 a, FV3 b) { return new FV3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static FV3 operator -(FV3 a, FV3 b) { return new FV3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static FV3 operator *(FV3 a, float s) { return new FV3(a.x * s, a.y * s, a.z * s); }
        public static float Dot(FV3 a, FV3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static FV3 Cross(FV3 a, FV3 b) { return new FV3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public float Length { get { return (float)Math.Sqrt(x * x + y * y + z * z); } }
        public FV3 Normalized { get { float l = Length; return l > 1e-9f ? this * (1f / l) : new FV3(0f, 1f, 0f); } }
    }

    internal enum FloeKind { Large = 0, Broken = 1, Ridged = 2 }

    internal sealed class FloeParams
    {
        public float OuterR = 5000f;        // outer radius of the field (m)
        public float Extent = 1f;           // 0..1: how far the field reaches between the inner ice and OuterR (summer: less)
        public float Density = 1f;          // multiplier for the number of floes
        public float SizeScale = 1f;        // multiplier for the floe sizes
        public float MixLarge = 0.40f, MixBroken = 0.35f, MixRidged = 0.25f;   // share of the ICE AREA
        public float RidgeBearing = 295f;   // the side where the pack is pressed (degrees from north, clockwise; 295 = WNW)
        public float RidgeBias = 1.0f;      // how strongly the ridging gathers on that side
        public float CalmBearing = 180f;    // the side with the large calm floes (180 = south)
        public float CalmBias = 0.9f;
        public float GapMin = 2.5f, GapMax = 30f;   // water between neighbouring floes (m), varies over the field
        public float Leads = 1f;            // width multiplier of the long open leads (0 = none)
        public float PackLevel = 0.40f;     // lower = more of the field is packed ice, higher = more open water
        public float ClearR = 500f;         // keep this far from other islands' ports
        public List<FV2> Others = new List<FV2>();
        // layout seed: 0 = the original fixed layout; any other value moves the noise fields and the candidate order
        public uint Seed = 0;
        // no floe may reach into these circles (x, y = radius, z): boats' hulls
        public List<FV3> Keep = new List<FV3>();
        // derived from Seed (FloeLayout.Prepare)
        internal float Ox, Oz; internal int Si, Sj; internal uint Sh;
        public Func<float, float, float> InnerEdgeR;   // radius of the inner ice sheet's edge in the direction of (x, z)
        public Func<float, float> ChannelCenter;       // x of the channel's centre line at z (north side)
    }

    internal sealed class FloeSpot
    {
        public float x, z, r, seed;
        public float gap;        // water wanted round it (m)
        public List<FV2> poly;   // outline (convex, counter-clockwise seen from above with x right, z up)
        public uint hash;
        public FloeKind kind;
        public float rough;      // 0..1 roughness at the spot (ridge height)
        public float calm;       // 0..1 how much it lies on the calm side
        public float ridgeAng;   // direction of the ridge crest (radians, from +x towards +z)
    }

    // Mesh buffer: render triangles (submesh 0 = snow, 1 = ice) and a separate, simpler collider mesh.
    internal sealed class FloeMeshBuf
    {
        public List<FV3> v = new List<FV3>();
        public List<FV2> uv = new List<FV2>();
        public List<int> top = new List<int>(), side = new List<int>();
        public List<FV3> cv = new List<FV3>();
        public List<int> ct = new List<int>();
        public float SnowTile = 8f, IceTile = 9f;
        public bool RidgeBlocks = false;   // tilted ice blocks on the ridges (looks only; costly, the user turned them off)
    }

    internal static class FloeLayout
    {
        // ---------------------------------------------------------------- noise (the same as IslandTerrain's)

        internal static float H(int i, int j)
        {
            uint x = (uint)(i * 73856093) ^ (uint)(j * 19349663);
            x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15;
            return (x & 0xFFFF) / 65535f;
        }

        internal static float Noise(float x, float z)
        {
            int xi = (int)Math.Floor(x), zi = (int)Math.Floor(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Lerp(Lerp(H(xi, zi), H(xi + 1, zi), fx), Lerp(H(xi, zi + 1), H(xi + 1, zi + 1), fx), fz);
        }

        internal static float Fbm(float x, float z)
        {
            return 0.5f * Noise(x, z) + 0.3f * Noise(x * 2.1f + 17f, z * 2.1f - 5f) + 0.2f * Noise(x * 4.3f - 9f, z * 4.3f + 3f);
        }

        // 1 on a winding line, falling off to both sides (long leads)
        private static float Line(float x, float z, float scale, float seed)
        {
            float f = Fbm(x / scale + seed, z / scale - seed * 0.7f);
            return 1f - Math.Abs(f - 0.5f) * 2f;
        }

        internal static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        internal static float Clamp01(float t) { return t < 0f ? 0f : t > 1f ? 1f : t; }
        internal static float Clamp(float t, float lo, float hi) { return t < lo ? lo : t > hi ? hi : t; }
        private static float Smooth(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }

        // small deterministic random stream for one floe
        private struct Rng
        {
            private uint s;
            public Rng(uint seed) { s = seed * 2654435761u + 0x9E3779B9u; if (s == 0) s = 1; }
            public float Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
            public float Range(float a, float b) { return a + (b - a) * Next(); }
        }

        private const float PI = (float)Math.PI;

        // ---------------------------------------------------------------- fields over the map

        // bearing of the point seen from the island (radians, from north, clockwise)
        private static float Bearing(float x, float z) { return (float)Math.Atan2(x, z); }

        // 0..1 how much the point lies on the given side (a wide lobe)
        private static float Side(float x, float z, float bearingDeg)
        {
            float c = (float)Math.Cos(Bearing(x, z) - bearingDeg * PI / 180f);
            return Clamp01(c);
        }

        // roughness score: high = ridged, middle = broken, low = large smooth floes
        internal static float Rough(FloeParams p, float x, float z)
        {
            float d = (float)Math.Sqrt(x * x + z * z);
            float inner = p.InnerEdgeR(x, z);
            float w = Side(x, z, p.RidgeBearing), s = Side(x, z, p.CalmBearing);
            float r = p.RidgeBias * (w - 0.35f) - p.CalmBias * (s - 0.25f);
            float nx = x + p.Ox, nz = z + p.Oz;
            r += 2.2f * (Fbm(nx / 1300f + 11f, nz / 1300f - 4f) - 0.5f) + 1.0f * (Fbm(nx / 380f - 7f, nz / 380f + 2f) - 0.5f);
            r += 0.35f * w * Clamp01(1f - (d - inner) / 700f);    // pressed against the inner ice on the ridged side
            return r;
        }

        // 0..1 ice cover wish at the point (0 = open water)
        internal static float Density(FloeParams p, float x, float z)
        {
            float d = (float)Math.Sqrt(x * x + z * z);
            float inner = p.InnerEdgeR(x, z);
            if (d < inner + 30f) return 0f;
            float reach = inner + (p.OuterR - inner) * Clamp01(p.Extent);
            if (d > reach) return 0f;
            float w = Side(x, z, p.RidgeBearing), s = Side(x, z, p.CalmBearing);
            // packed ice fields and open water between them, with fairly sharp edges
            float nx = x + p.Ox, nz = z + p.Oz;
            float v = Fbm(nx / 950f + 5f, nz / 950f - 3f) + 0.35f * (Fbm(nx / 330f - 2f, nz / 330f + 7f) - 0.5f);
            v += 0.18f * Clamp01(1f - (d - inner) / 400f);         // piled up next to the inner ice
            v += 0.12f * w * Clamp01(1f - (d - inner) / 1500f);    // the pack pressed onto the ridged side
            v -= 0.05f * s;                                         // the calm side is a bit more open
            v -= 0.10f * Clamp01((d - inner) / Math.Max(1f, p.OuterR - inner));   // looser outwards
            float dens = 0.12f + 0.88f * Smooth((v - p.PackLevel) / 0.24f);   // packed fields, loose ice between them
            dens *= Clamp01((reach - d) / 700f);
            // the northern entrance lane: sparser towards the channel's mouth
            if (z > 0f && p.ChannelCenter != null)
            {
                float lane = Math.Abs(x - p.ChannelCenter(Math.Min(z, inner)));
                dens *= Lerp(0.15f, 1f, Clamp01((lane - 60f) / 160f));
            }
            // long open leads of varying width (cracks of the whole pack)
            if (p.Leads > 0f)
            {
                float l1 = Line(nx, nz, 1700f, 3.1f), w1 = p.Leads * (0.010f + 0.035f * Fbm(nx / 900f, nz / 900f + 4f));
                float l2 = Line(nx, nz, 750f, 8.7f), w2 = p.Leads * (0.004f + 0.018f * Fbm(nx / 600f + 6f, nz / 600f));
                dens *= Clamp01((1f - w1 - l1) / 0.012f) * Clamp01((1f - w2 - l2) / 0.010f);
            }
            return Clamp01(dens) * Math.Max(0f, p.Density);
        }

        // ---------------------------------------------------------------- placement
        //
        // Like real pack ice: the sea is divided into cells (a power diagram = Voronoi cells with sizes), every cell
        // is one floe, shrunk by half the water lane round it. Cells where the ice cover wish says "water" stay empty,
        // so the open water forms irregular lanes, leads and polynyas of very different widths.

        // typical floe radius at the point (m)
        internal static float Size(FloeParams p, float x, float z)
        {
            float d = (float)Math.Sqrt(x * x + z * z);
            float inner = p.InnerEdgeR(x, z);
            float calm = Side(x, z, p.CalmBearing), w = Side(x, z, p.RidgeBearing);
            float s = Lerp(16f, 52f, Smooth((Fbm((x + p.Ox) / 700f + 21f, (z + p.Oz) / 700f - 17f) - 0.3f) / 0.4f));
            s *= 1f + 1.1f * (float)Math.Pow(calm, 1.5);      // big calm floes in the south
            s *= 1f - 0.2f * w;                                 // the ridged side is broken up more
            float outward = Clamp01((d - inner) / Math.Max(1f, p.OuterR - inner));
            s *= Lerp(1f, 0.6f, (float)Math.Pow(outward, 0.8f));
            return s * Math.Max(0.1f, p.SizeScale);
        }

        private const float CandStep = 20f, Bin = 50f;

        // how far the field reaches towards the north (m from the island centre)
        internal static float Reach(FloeParams p)
        {
            float inner = p.InnerEdgeR != null ? p.InnerEdgeR(0f, 1f) : 0f;
            return inner + (p.OuterR - inner) * Clamp01(p.Extent);
        }

        // the seed's offsets (seed 0 = none = the original layout)
        internal static void Prepare(FloeParams p)
        {
            if (p.Seed == 0) { p.Ox = p.Oz = 0f; p.Si = p.Sj = 0; p.Sh = 0; return; }
            uint h = p.Seed * 0x9E3779B1u; h ^= h >> 15; h *= 0x85EBCA6Bu; h ^= h >> 13;
            p.Sh = h == 0 ? 1u : h;
            // noise offsets up to +-150 km (the noise scales are 210..1700 m: still exact enough in float)
            p.Ox = ((h & 0xFFFF) / 65535f - 0.5f) * 300000f;
            p.Oz = (((h >> 16) & 0xFFFF) / 65535f - 0.5f) * 300000f;
            uint g = h * 0xC2B2AE35u; g ^= g >> 16;
            p.Si = (int)(g & 0x3FFFF) - 0x20000; p.Sj = (int)((g >> 14) & 0x3FFFF) - 0x20000;
        }

        internal static List<FloeSpot> Place(FloeParams p, out string stats)
        {
            Prepare(p);
            int kept = 0;
            // a smaller (summer) field needs no candidates beyond its reach (the inner sheet edge is < 1.7 km)
            float R = Math.Min(p.OuterR, 1700f + p.OuterR * Clamp01(p.Extent));
            // 1) seed points: candidates on a jittered 15 m grid in random order, each keeps a size-dependent distance
            //    (Poisson discs of varying size -> mixed floe sizes)
            var cand = new List<KeyValuePair<float, int>>();
            int nc = (int)Math.Ceiling(R / CandStep);
            int side = 2 * nc + 1;
            for (int j = -nc; j <= nc; j++)
                for (int i = -nc; i <= nc; i++)
                {
                    float x = (i + 0.5f) * CandStep, z = (j + 0.5f) * CandStep;
                    float d2 = x * x + z * z;
                    if (d2 > (R + 60f) * (R + 60f) || d2 < 900f * 900f) continue;
                    cand.Add(new KeyValuePair<float, int>(H(i * 3 + 101 + p.Si, j * 7 - 55 + p.Sj), (j + nc) * side + (i + nc)));
                }
            cand.Sort((a, b) => a.Key.CompareTo(b.Key));
            var px = new List<float>(); var pz = new List<float>(); var ps = new List<float>();
            int nb = (int)Math.Ceiling((R + 100f) / Bin), bw = 2 * nb + 1;
            var bins = new List<int>[bw * bw];
            Func<int, int, List<int>> Bins = (bi2, bj2) =>
                bi2 < -nb || bj2 < -nb || bi2 > nb || bj2 > nb ? null : bins[(bj2 + nb) * bw + bi2 + nb];
            float maxS = 0f;
            foreach (var c in cand)
            {
                int i = c.Value % side - nc, j = c.Value / side - nc;
                float x = (i + H(i + 7 + p.Si, j + 3 + p.Sj)) * CandStep, z = (j + H(i - 5 + p.Si, j + 11 + p.Sj)) * CandStep;
                float d = (float)Math.Sqrt(x * x + z * z);
                if (d < p.InnerEdgeR(x, z) + 15f) continue;
                float s = Size(p, x, z) * Lerp(0.55f, 1.6f, (float)Math.Pow(H(i * 5 + 13 + p.Si, j * 3 - 29 + p.Sj), 1.3));
                bool ok = true;
                int reach = (int)Math.Ceiling((s + maxS) * 0.85f / Bin);
                int bi = (int)Math.Floor(x / Bin), bj = (int)Math.Floor(z / Bin);
                for (int nj = bj - reach; nj <= bj + reach && ok; nj++)
                    for (int ni = bi - reach; ni <= bi + reach && ok; ni++)
                    {
                        List<int> l;
                        if ((l = Bins(ni, nj)) == null) continue;
                        foreach (int q in l)
                        {
                            float dx = px[q] - x, dz = pz[q] - z, md = 0.85f * (s + ps[q]);
                            if (dx * dx + dz * dz < md * md) { ok = false; break; }
                        }
                    }
                if (!ok) continue;
                int id = px.Count;
                px.Add(x); pz.Add(z); ps.Add(s);
                if (s > maxS) maxS = s;
                List<int> bl;
                if ((bl = Bins(bi, bj)) == null) { bl = new List<int>(); bins[(bj + nb) * bw + bi + nb] = bl; }
                bl.Add(id);
            }

            // 2) which cells are ice, their cell polygons, shrunk by half the lane
            var list = new List<FloeSpot>();
            for (int k = 0; k < px.Count; k++)
            {
                float x = px[k], z = pz[k], s = ps[k];
                float dens = Density(p, x, z);
                uint hh = (uint)(k * 2654435761u) ^ 0x68E31DA4u ^ p.Sh;
                float rp = H(k * 13 + 7 + p.Si, k * 5 - 3 + p.Sj);
                if (rp >= dens) continue;
                // cell: an irregular 7-gon of about radius s (limits lonely cells), cut by the power bisectors of the neighbours
                var poly = new List<FV2>(8);
                float a0 = H(k * 3 + 1, k + 17) * 2f * PI;
                for (int a = 0; a < 7; a++)
                {
                    float ang = a0 + (a + 0.6f * (H(k + a * 31, a * 7 - k) - 0.5f)) * 2f * PI / 7f;
                    float rr = s * Lerp(0.95f, 1.35f, H(k * 7 - a, a * 13 + k));
                    poly.Add(new FV2(x + (float)Math.Cos(ang) * rr, z + (float)Math.Sin(ang) * rr));
                }
                int reach = (int)Math.Ceiling((s * 1.35f + maxS) * 1.35f / Bin);
                int bi = (int)Math.Floor(x / Bin), bj = (int)Math.Floor(z / Bin);
                for (int nj = bj - reach; nj <= bj + reach && poly != null; nj++)
                    for (int ni = bi - reach; ni <= bi + reach && poly != null; ni++)
                    {
                        List<int> l;
                        if ((l = Bins(ni, nj)) == null) continue;
                        foreach (int q in l)
                        {
                            if (q == k) continue;
                            float dx = px[q] - x, dz = pz[q] - z, dd2 = dx * dx + dz * dz;
                            if (dd2 > (s * 1.35f + ps[q] * 1.35f) * (s * 1.35f + ps[q] * 1.35f)) continue;
                            // power bisector: |X-P|^2 - s^2 = |X-Q|^2 - sq^2  ->  keep the side of P
                            float dl = (float)Math.Sqrt(dd2);
                            float t = 0.5f + (s * s - ps[q] * ps[q]) / (2f * dd2);    // along P->Q
                            t = Clamp(t, 0.2f, 0.8f);
                            poly = ClipHalf(poly, new FV2(x + dx * t, z + dz * t), new FV2(dx / dl, dz / dl));
                            if (poly == null) break;
                        }
                    }
                if (poly == null || poly.Count < 3) continue;

                // lanes: narrow in the packed fields, wide where it is loose; irregular along the edges
                float w = Side(x, z, p.RidgeBearing);
                float gap = Lerp(p.GapMax, p.GapMin, (float)Math.Pow(Clamp01(dens), 0.6));
                gap = p.GapMin + (gap - p.GapMin) * (0.4f + 1.2f * Fbm((x + p.Ox) / 210f + 13f, (z + p.Oz) / 210f - 6f)) * (1f - 0.5f * w);
                var rng = new Rng(hh);
                var inset = new float[poly.Count];
                for (int e = 0; e < inset.Length; e++) inset[e] = 0.5f * gap * rng.Range(0.5f, 1.6f);
                List<FV2> shrunk = null;
                for (int tries = 0; tries < 4 && shrunk == null; tries++)
                {
                    shrunk = Offset(poly, inset);
                    if (shrunk == null || Area(shrunk) < 12f) { shrunk = null; for (int e = 0; e < inset.Length; e++) inset[e] *= 0.5f; }
                }
                if (shrunk == null) continue;
                // not into the inner ice, not near other islands
                FV2 c = Centroid(shrunk);
                bool bad = false;
                foreach (FV2 v in shrunk)
                    if (Math.Sqrt(v.x * v.x + v.z * v.z) < p.InnerEdgeR(v.x, v.z) + 12f) { bad = true; break; }
                foreach (FV2 o in p.Others)
                    if (Math.Sqrt((o.x - c.x) * (o.x - c.x) + (o.z - c.z) * (o.z - c.z)) < p.ClearR + s * 1.2f) { bad = true; break; }
                if (!bad && p.Keep.Count > 0)
                {
                    float fr = 0f;
                    foreach (FV2 v in shrunk) fr = Math.Max(fr, (float)Math.Sqrt((v.x - c.x) * (v.x - c.x) + (v.z - c.z) * (v.z - c.z)));
                    foreach (FV3 kp in p.Keep)
                        if (Math.Sqrt((kp.x - c.x) * (kp.x - c.x) + (kp.z - c.z) * (kp.z - c.z)) < kp.y + fr) { bad = true; kept++; break; }
                }
                if (bad) continue;

                var fl = new FloeSpot
                {
                    x = c.x, z = c.z, r = (float)Math.Sqrt(Area(shrunk) / PI), poly = shrunk, gap = gap,
                    calm = Side(c.x, c.z, p.CalmBearing), hash = hh, seed = (k * 0.618f + (p.Sh & 0xFFF) * 0.37f) % 97f,
                    rough = Rough(p, c.x, c.z),
                };
                float pr = p.RidgeBearing * PI / 180f;
                fl.ridgeAng = (float)Math.Atan2(Math.Cos(pr), Math.Sin(pr)) + PI * 0.5f + (Fbm((c.x + p.Ox) / 600f + 2f, (c.z + p.Oz) / 600f - 9f) - 0.5f) * 2.4f;
                list.Add(fl);
            }

            // 3) kinds: the roughness score cut so that the kinds get the wished share of the ice AREA
            float sum = Math.Max(1e-4f, p.MixLarge + p.MixBroken + p.MixRidged);
            var order = new List<FloeSpot>(list);
            order.Sort((a, b) => a.rough.CompareTo(b.rough));
            double tot = 0; foreach (FloeSpot f in order) tot += f.r * f.r;
            double acc = 0, c1 = tot * p.MixLarge / sum, c2 = tot * (p.MixLarge + p.MixBroken) / sum;
            float lo = order.Count > 0 ? order[0].rough : 0f, hi = order.Count > 0 ? order[order.Count - 1].rough : 1f;
            foreach (FloeSpot f in order)
            {
                double mid = acc + 0.5 * f.r * f.r;
                f.kind = mid < c1 ? FloeKind.Large : mid < c2 ? FloeKind.Broken : FloeKind.Ridged;
                acc += f.r * f.r;
            }
            // ridge height: 0..1 within the ridged ones
            float rlo = float.MaxValue;
            foreach (FloeSpot f in order) if (f.kind == FloeKind.Ridged && f.rough < rlo) rlo = f.rough;
            foreach (FloeSpot f in order) f.rough = f.kind == FloeKind.Ridged ? Clamp01(0.3f + 0.7f * (f.rough - rlo) / Math.Max(1e-3f, hi - rlo)) : 0f;

            double[] area = new double[3]; int[] cnt = new int[3];
            foreach (FloeSpot f in list) { area[(int)f.kind] += Area(f.poly); cnt[(int)f.kind]++; }
            double alla = area[0] + area[1] + area[2];
            stats = list.Count + " floes (of " + px.Count + " cells): large/smooth " + cnt[0] + ", broken " + cnt[1] + ", ridged " + cnt[2]
                + "; ice area " + (alla / 1e6).ToString("F1") + " km2 = large " + Pct(area[0], alla) + ", broken " + Pct(area[1], alla)
                + ", ridged " + Pct(area[2], alla) + "; seed " + p.Seed + ", reach " + Reach(p).ToString("F0") + " m (north)"
                + (p.Keep.Count > 0 ? ", " + kept + " floes left out round " + p.Keep.Count + " boats" : "");
            return list;
        }

        private static string Pct(double a, double all) { return all > 0 ? (100.0 * a / all).ToString("F0") + "%" : "-"; }

        private static long Key(int i, int j) { return ((long)i << 32) ^ (uint)j; }

        // keeps the part of a convex polygon on the side opposite to n (n points away from what is kept)
        private static List<FV2> ClipHalf(List<FV2> poly, FV2 o, FV2 n)
        {
            var r = new List<FV2>(poly.Count + 1);
            for (int i = 0; i < poly.Count; i++)
            {
                FV2 a = poly[i], b = poly[(i + 1) % poly.Count];
                float sa = (a.x - o.x) * n.x + (a.z - o.z) * n.z, sb = (b.x - o.x) * n.x + (b.z - o.z) * n.z;
                if (sa <= 0f) r.Add(a);
                if ((sa <= 0f) != (sb <= 0f))
                {
                    float t = sa / (sa - sb);
                    r.Add(new FV2(a.x + (b.x - a.x) * t, a.z + (b.z - a.z) * t));
                }
            }
            return r.Count >= 3 ? r : null;
        }

        // ---------------------------------------------------------------- shapes

        internal static void AddFloe(FloeMeshBuf b, FloeSpot f, FV3 origin, float thick)
        {
            if (f.kind == FloeKind.Large) AddLarge(b, f, origin, thick);
            else AddPlates(b, f, origin, thick);
        }

        // --- emitters (every face is turned so it faces 'hint'; Unity draws (a, b, c) from the side Cross(b - a, c - a) points to)

        private static int Uv(FloeMeshBuf b, FV3 p, FV3 n, bool snow)
        {
            float t = snow ? b.SnowTile : b.IceTile;
            float ax = Math.Abs(n.x), ay = Math.Abs(n.y), az = Math.Abs(n.z);
            if (ay >= ax && ay >= az) b.uv.Add(new FV2(p.x / t, p.z / t));
            else if (ax >= az) b.uv.Add(new FV2(p.z / t, p.y / t));
            else b.uv.Add(new FV2(p.x / t, p.y / t));
            return b.v.Count - 1;
        }

        // convex polygon face (fan), flat shaded; mat: 0 snow, 1 ice, -1 = snow if it faces up
        private static void Face(FloeMeshBuf b, FV3[] pts, FV3 hint, FV3 origin, int mat, bool render, bool collide)
        {
            int n = pts.Length;
            if (n < 3) return;
            FV3 nrm = FV3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
            for (int i = 2; i < n - 1 && nrm.Length < 1e-6f; i++) nrm = FV3.Cross(pts[i] - pts[0], pts[i + 1] - pts[0]);
            bool flip = FV3.Dot(nrm, hint) < 0f;
            nrm = (flip ? nrm * -1f : nrm).Normalized;
            if (render)
            {
                bool snow = mat == 0 || (mat < 0 && nrm.y > 0.55f);
                List<int> tl = snow ? b.top : b.side;
                int s0 = b.v.Count;
                for (int i = 0; i < n; i++) { b.v.Add(pts[i] - origin); Uv(b, pts[i], nrm, snow); }
                for (int i = 1; i < n - 1; i++)
                {
                    tl.Add(s0);
                    if (flip) { tl.Add(s0 + i + 1); tl.Add(s0 + i); } else { tl.Add(s0 + i); tl.Add(s0 + i + 1); }
                }
            }
            if (collide)
            {
                int c0 = b.cv.Count;
                for (int i = 0; i < n; i++) b.cv.Add(pts[i] - origin);
                for (int i = 1; i < n - 1; i++)
                {
                    b.ct.Add(c0);
                    if (flip) { b.ct.Add(c0 + i + 1); b.ct.Add(c0 + i); } else { b.ct.Add(c0 + i); b.ct.Add(c0 + i + 1); }
                }
            }
        }

        // --- Large: smooth round floe, gently wavy top (rings), smooth sloping side

        private static void AddLarge(FloeMeshBuf b, FloeSpot f, FV3 origin, float thick)
        {
            float topY = 0.5f, botY = topY - thick;
            // the cell outline with rounded corners (Chaikin twice), the rim a little wavy
            List<FV2> outline = Chaikin(f.poly);
            if (f.poly.Count < 7 && f.r > 12f) outline = Chaikin(outline);
            int n = outline.Count;
            FV2 cen = Centroid(outline);
            var rimX = new float[n]; var rimZ = new float[n];
            for (int i = 0; i < n; i++)
            {
                float w = 0.05f * (Noise(outline[i].x / 9f + f.seed, outline[i].z / 9f) - 0.5f) * 2f;
                rimX[i] = cen.x + (outline[i].x - cen.x) * (1f + w);
                rimZ[i] = cen.z + (outline[i].z - cen.z) * (1f + w);
            }
            float amp = 0.28f * Clamp(f.r / 50f, 0.4f, 1f);
            Func<float, float, float> hgt = (x, z) => topY + 0.07f + amp * (Fbm(x / 26f + f.seed, z / 26f) - 0.45f);

            float cx = cen.x, cz = cen.z;
            float[] fr = { 0.45f, 0.85f, 1f };
            // render + collider top: centre + rings; the rim is slightly rounded (a bit lower)
            var pts = new List<FV3> { new FV3(cx, hgt(cx, cz), cz) };
            for (int ring = 0; ring < fr.Length; ring++)
                for (int i = 0; i < n; i++)
                {
                    float x = cx + (rimX[i] - cx) * fr[ring], z = cz + (rimZ[i] - cz) * fr[ring];
                    float y = ring == fr.Length - 1 ? topY : hgt(x, z);
                    pts.Add(new FV3(x, y, z));
                }
            int t0 = b.v.Count, k0 = b.cv.Count;
            foreach (FV3 q in pts) { b.v.Add(q - origin); b.uv.Add(new FV2(q.x / b.SnowTile, q.z / b.SnowTile)); b.cv.Add(q - origin); }
            for (int i = 0; i < n; i++)
            {
                int i1 = (i + 1) % n;
                Tri(b.top, t0, 0, 1 + i1, 1 + i); Tri(b.ct, k0, 0, 1 + i1, 1 + i);
                for (int ring = 0; ring < fr.Length - 1; ring++)
                {
                    int a0 = 1 + ring * n, a1 = a0 + n;
                    Tri(b.top, t0, a0 + i, a0 + i1, a1 + i); Tri(b.top, t0, a0 + i1, a1 + i1, a1 + i);
                    Tri(b.ct, k0, a0 + i, a0 + i1, a1 + i); Tri(b.ct, k0, a0 + i1, a1 + i1, a1 + i);
                }
            }

            // side wall (smooth, a little further in at the bottom) + collider wall
            int s0 = b.v.Count, sc0 = b.cv.Count;
            float per = 0f;
            FV3 prev = default(FV3);
            for (int i = 0; i <= n; i++)
            {
                int ii = i % n;
                float x = rimX[ii], z = rimZ[ii];
                float xb = cx + (x - cx) * 0.9f, zb = cz + (z - cz) * 0.9f;
                var top = new FV3(x, topY, z);
                if (i > 0) per += (top - prev).Length;
                prev = top;
                b.v.Add(top - origin); b.v.Add(new FV3(xb, botY, zb) - origin);
                b.uv.Add(new FV2(per / b.IceTile, topY / b.IceTile)); b.uv.Add(new FV2(per / b.IceTile, botY / b.IceTile));
                b.cv.Add(top - origin); b.cv.Add(new FV3(xb, botY, zb) - origin);
            }
            for (int i = 0; i < n; i++)
            {
                int q0 = i * 2;
                Tri(b.side, s0, q0, q0 + 2, q0 + 1); Tri(b.side, s0, q0 + 2, q0 + 3, q0 + 1);
                Tri(b.ct, sc0, q0, q0 + 2, q0 + 1); Tri(b.ct, sc0, q0 + 2, q0 + 3, q0 + 1);
            }
            // bottom (render only)
            int u0 = b.v.Count;
            b.v.Add(new FV3(cx, botY - 0.2f, cz) - origin); b.uv.Add(new FV2(cx / b.IceTile, cz / b.IceTile));
            for (int i = 0; i < n; i++)
            {
                float x = cx + (rimX[i] - cx) * 0.9f, z = cz + (rimZ[i] - cz) * 0.9f;
                b.v.Add(new FV3(x, botY, z) - origin); b.uv.Add(new FV2(x / b.IceTile, z / b.IceTile));
            }
            for (int i = 0; i < n; i++) Tri(b.side, u0, 0, 1 + i, 1 + (i + 1) % n);
        }

        private static void Tri(List<int> l, int o, int a, int b2, int c) { l.Add(o + a); l.Add(o + b2); l.Add(o + c); }

        // --- Broken and Ridged: an angular convex outline cut into plates

        private sealed class Plate
        {
            public List<FV2> poly;
            public List<int> cutEdge;   // per edge: index of the cut line it lies on, -1 = outer rim
        }

        private static void AddPlates(FloeMeshBuf b, FloeSpot f, FV3 origin, float thick)
        {
            var rng = new Rng(f.hash ^ 0x5bd1e995u);
            List<FV2> hull = f.poly;
            var plates = new List<Plate> { new Plate { poly = hull, cutEdge = Fill(hull.Count, -1) } };

            // cut lines: (point, direction)
            var cuts = new List<KeyValuePair<FV2, FV2>>();
            FV2 rc = new FV2(f.x + rng.Range(-0.15f, 0.15f) * f.r, f.z + rng.Range(-0.15f, 0.15f) * f.r);
            FV2 rd = new FV2((float)Math.Cos(f.ridgeAng), (float)Math.Sin(f.ridgeAng));
            if (f.kind == FloeKind.Ridged) cuts.Add(new KeyValuePair<FV2, FV2>(rc, rd));
            else
            {
                int nc = f.r < 9f ? (rng.Next() < 0.5f ? 1 : 0) : 1 + (f.r > 20f ? 1 : 0) + (rng.Next() < 0.55f ? 1 : 0);
                for (int c = 0; c < nc; c++)
                {
                    float a = rng.Next() * PI;
                    cuts.Add(new KeyValuePair<FV2, FV2>(
                        new FV2(f.x + rng.Range(-0.4f, 0.4f) * f.r, f.z + rng.Range(-0.4f, 0.4f) * f.r),
                        new FV2((float)Math.Cos(a), (float)Math.Sin(a))));
                }
            }
            for (int c = 0; c < cuts.Count; c++)
            {
                var next = new List<Plate>();
                foreach (Plate pl in plates)
                {
                    Plate l, r;
                    Split(pl, cuts[c].Key, cuts[c].Value, c, out l, out r);
                    if (l != null) next.Add(l);
                    if (r != null) next.Add(r);
                }
                plates = next;
            }

            float topY = 0.5f, botY = topY - thick;
            float crack = f.kind == FloeKind.Ridged ? 0.12f : rng.Range(0.2f, 0.9f);   // half-width of the cracks
            int rafted = -1;
            if (f.kind == FloeKind.Ridged && plates.Count == 2)
            {
                // the plate on the pressure side rides up over the other
                FV2 c0 = Centroid(plates[0].poly);
                float sideN = (c0.x - rc.x) * -rd.z + (c0.z - rc.z) * rd.x;
                rafted = sideN > 0f ? 0 : 1;
                if (rng.Next() < 0.5f) rafted = 1 - rafted;
            }
            for (int pi = 0; pi < plates.Count; pi++)
            {
                Plate pl = plates[pi];
                var inset = new float[pl.poly.Count];
                for (int e = 0; e < inset.Length; e++)
                    inset[e] = pl.cutEdge[e] < 0 ? 0f : (pi == rafted ? -1.6f : crack * rng.Range(0.6f, 1.4f));
                List<FV2> poly = Offset(pl.poly, inset);
                if (poly == null || Area(poly) < 2f) continue;
                FV2 c = Centroid(poly);
                // drift apart a little (broken), tilt a little
                if (f.kind == FloeKind.Broken)
                {
                    float dx = c.x - f.x, dz = c.z - f.z, dl = (float)Math.Sqrt(dx * dx + dz * dz) + 1e-3f;
                    float drift = rng.Range(0f, 0.5f);
                    for (int i = 0; i < poly.Count; i++) poly[i] = new FV2(poly[i].x + dx / dl * drift, poly[i].z + dz / dl * drift);
                    c = new FV2(c.x + dx / dl * drift, c.z + dz / dl * drift);
                }
                // tilt: the edges move at most ~0.15 m (now and then a plate dips one edge ~0.45 m towards the water)
                float pr = 1f;
                foreach (FV2 q in poly) pr = Math.Max(pr, (float)Math.Sqrt((q.x - c.x) * (q.x - c.x) + (q.z - c.z) * (q.z - c.z)));
                float y0 = topY + rng.Range(-0.08f, 0.1f), tx = rng.Range(-0.15f, 0.15f) / pr, tz = rng.Range(-0.15f, 0.15f) / pr;
                if (f.kind == FloeKind.Broken && rng.Next() < 0.2f) { tx *= 3f; tz *= 3f; }
                if (pi == rafted)
                {
                    // raised and tilted up towards the ridge (pushed over the other plate)
                    y0 += 0.55f;
                    float sx = rc.x - c.x, sz = rc.z - c.z, sl = (float)Math.Sqrt(sx * sx + sz * sz) + 1e-3f;
                    float slope = rng.Range(0.35f, 0.6f) / pr;   // its ridge edge rises ~0.4-0.6 m more
                    tx = sx / sl * slope; tz = sz / sl * slope;
                }
                float ty0 = y0, ttx = tx, ttz = tz; FV2 tc = c;
                Func<float, float, float> plane = (x, z) => ty0 + ttx * (x - tc.x) + ttz * (z - tc.z);
                Slab(b, poly, plane, botY + (pi == rafted ? 0.55f : 0f), origin);
            }

            if (f.kind == FloeKind.Ridged && f.r >= 14f) AddRidge(b, f, hull, rc, rd, origin, ref rng);
        }

        private static List<int> Fill(int n, int v) { var l = new List<int>(n); for (int i = 0; i < n; i++) l.Add(v); return l; }

        // one plate: top (fan from the centroid), side walls (tapering in at the bottom), bottom
        private static void Slab(FloeMeshBuf b, List<FV2> poly, Func<float, float, float> topAt, float botY, FV3 origin)
        {
            int n = poly.Count;
            FV2 c = Centroid(poly);
            var top = new FV3[n];
            var bot = new FV3[n];
            for (int i = 0; i < n; i++)
            {
                top[i] = new FV3(poly[i].x, topAt(poly[i].x, poly[i].z), poly[i].z);
                bot[i] = new FV3(c.x + (poly[i].x - c.x) * 0.92f, botY, c.z + (poly[i].z - c.z) * 0.92f);
            }
            Face(b, top, new FV3(0f, 1f, 0f), origin, 0, true, true);
            for (int i = 0; i < n; i++)
            {
                int i1 = (i + 1) % n;
                var mid = new FV3((poly[i].x + poly[i1].x) * 0.5f - c.x, 0f, (poly[i].z + poly[i1].z) * 0.5f - c.z);
                Face(b, new[] { top[i], top[i1], bot[i1], bot[i] }, mid, origin, 1, true, true);
            }
            // bottom (render only, faces down; the plate is convex so a fan works) - without it the plate is see-through from below
            Face(b, bot, new FV3(0f, -1f, 0f), origin, 1, true, false);
        }

        // the pressure ridge: a rubble mound along the crack + tilted ice blocks on it
        private static void AddRidge(FloeMeshBuf b, FloeSpot f, List<FV2> hull, FV2 rc, FV2 rd, FV3 origin, ref Rng rng)
        {
            float tmin, tmax;
            if (!ClipLine(hull, rc, rd, out tmin, out tmax)) return;
            tmin += 1.5f; tmax -= 1.5f;
            float L = tmax - tmin;
            if (L < 4f) return;
            float hmax = Lerp(1.5f, 4.5f, f.rough) * Clamp(f.r / 22f, 0.45f, 1f);
            Func<float, float> hAt = t =>
            {
                float u = Clamp01((t - tmin) / L);
                float env = (float)Math.Pow(Math.Sin(PI * Lerp(0.04f, 0.96f, u)), 0.5);
                return hmax * env * (0.75f + 0.5f * Noise(t / 7f + f.seed, f.seed * 0.3f));
            };
            FV2 nrm = new FV2(-rd.z, rd.x);
            float baseY = 0.6f;

            // mound: segments, cross section = triangle (two slopes), end caps
            int segs = (int)Clamp((float)Math.Round(L / 6f), 2, 6);
            FV3 prevL = default(FV3), prevR = default(FV3), prevA = default(FV3);
            for (int s = 0; s <= segs; s++)
            {
                float t = tmin + L * s / segs;
                float h = hAt(t) * 0.55f;
                float bw = 1.5f * h + 1.2f;
                float cx = rc.x + rd.x * t, cz = rc.z + rd.z * t;
                float off = (Noise(t / 5f, f.seed) - 0.5f) * 0.8f;
                var A = new FV3(cx + nrm.x * off, baseY + h, cz + nrm.z * off);
                var Lp = new FV3(cx + nrm.x * bw, baseY - 0.15f, cz + nrm.z * bw);
                var Rp = new FV3(cx - nrm.x * bw, baseY - 0.15f, cz - nrm.z * bw);
                if (s == 0) Face(b, new[] { Lp, A, Rp }, new FV3(-rd.x, 0f, -rd.z), origin, -1, true, true);
                else
                {
                    Face(b, new[] { prevL, prevA, A, Lp }, new FV3(nrm.x, 1f, nrm.z), origin, -1, true, true);
                    Face(b, new[] { prevR, prevA, A, Rp }, new FV3(-nrm.x, 1f, -nrm.z), origin, -1, true, true);
                }
                if (s == segs) Face(b, new[] { Lp, A, Rp }, new FV3(rd.x, 0f, rd.z), origin, -1, true, true);
                prevL = Lp; prevR = Rp; prevA = A;
            }

            // blocks (looks only): broken ice slabs leaning on the mound
            if (!b.RidgeBlocks) return;
            int nb = (int)Clamp((float)Math.Round(L / 3.2f * (0.6f + 0.6f * f.rough)), 3, 9);
            for (int k = 0; k < nb; k++)
            {
                float t = tmin + L * rng.Next();
                float h = hAt(t);
                float bw = 1.5f * h * 0.55f + 1.2f;
                float lat = rng.Range(-1f, 1f);
                lat = lat * Math.Abs(lat) * bw * 0.85f;
                float len = rng.Range(1.2f, 3.4f), wid = rng.Range(0.8f, 2.1f), th = rng.Range(0.25f, 0.6f);
                float y = baseY + h * (1f - Math.Abs(lat) / (bw + 0.01f)) * rng.Range(0.45f, 0.95f);
                var cen = new FV3(rc.x + rd.x * t + nrm.x * lat, y, rc.z + rd.z * t + nrm.z * lat);
                float yaw = (float)Math.Atan2(rd.z, rd.x) + rng.Range(-0.7f, 0.7f);
                float lean = rng.Range(0.35f, 1.2f) * (lat >= 0f ? 1f : -1f);   // leaning onto the mound
                float roll = rng.Range(-0.4f, 0.4f);
                Block(b, cen, len, th, wid, yaw, lean, roll, origin);
            }
        }

        // a box: local x = length (along yaw), y = thickness, z = width; turned by roll (about z), lean (about x), yaw (about y)
        private static void Block(FloeMeshBuf b, FV3 c, float len, float th, float wid, float yaw, float lean, float roll, FV3 origin)
        {
            var p = new FV3[8];
            for (int i = 0; i < 8; i++)
            {
                var q = new FV3((i & 1) != 0 ? len * 0.5f : -len * 0.5f, (i & 2) != 0 ? th * 0.5f : -th * 0.5f, (i & 4) != 0 ? wid * 0.5f : -wid * 0.5f);
                q = RotZ(q, roll); q = RotX(q, lean); q = RotY(q, yaw);
                p[i] = c + q;
            }
            int[][] faces =
            {
                new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 },   // -x, +x
                new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 },   // -y, +y
                new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 },   // -z, +z
            };
            int skip = -1; float low = 0f;
            for (int fi = 0; fi < 6; fi++)
            {
                FV3 mid = (p[faces[fi][0]] + p[faces[fi][1]] + p[faces[fi][2]] + p[faces[fi][3]]) * 0.25f;
                float dy = (mid - c).Normalized.y;
                if (dy < low) { low = dy; skip = fi; }
            }
            for (int fi = 0; fi < 6; fi++)
            {
                if (fi == skip) continue;   // the one facing down lies on the rubble
                int[] fc = faces[fi];
                FV3[] q = { p[fc[0]], p[fc[1]], p[fc[2]], p[fc[3]] };
                FV3 mid = (q[0] + q[1] + q[2] + q[3]) * 0.25f;
                Face(b, q, mid - c, origin, -1, true, false);
            }
        }

        private static FV3 RotX(FV3 v, float a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return new FV3(v.x, v.y * c - v.z * s, v.y * s + v.z * c); }
        private static FV3 RotZ(FV3 v, float a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return new FV3(v.x * c - v.y * s, v.x * s + v.y * c, v.z); }
        // yaw: local x turns to the direction 'a' (radians, from +x towards +z)
        private static FV3 RotY(FV3 v, float a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); return new FV3(v.x * c - v.z * s, v.y, v.x * s + v.z * c); }

        // ---------------------------------------------------------------- 2D polygon helpers (x, z)

        private static float Cross2(FV2 o, FV2 a, FV2 b) { return (a.x - o.x) * (b.z - o.z) - (a.z - o.z) * (b.x - o.x); }

        // corner cutting: every edge keeps its middle half (rounds the corners, stays convex)
        private static List<FV2> Chaikin(List<FV2> p)
        {
            var o = new List<FV2>(p.Count * 2);
            for (int i = 0; i < p.Count; i++)
            {
                FV2 a = p[i], b = p[(i + 1) % p.Count];
                o.Add(new FV2(a.x * 0.75f + b.x * 0.25f, a.z * 0.75f + b.z * 0.25f));
                o.Add(new FV2(a.x * 0.25f + b.x * 0.75f, a.z * 0.25f + b.z * 0.75f));
            }
            return o;
        }

        // (relative to the first point: the world coordinates are thousands of metres, floats would cancel out)
        private static float Area(List<FV2> p)
        {
            double a = 0, ox = p[0].x, oz = p[0].z;
            for (int i = 0; i < p.Count; i++)
            {
                FV2 u = p[i], w = p[(i + 1) % p.Count];
                a += (u.x - ox) * (w.z - oz) - (w.x - ox) * (u.z - oz);
            }
            return (float)(a * 0.5);
        }

        private static FV2 Centroid(List<FV2> p)
        {
            double a = 0, cx = 0, cz = 0, ox = p[0].x, oz = p[0].z;
            for (int i = 0; i < p.Count; i++)
            {
                double ux = p[i].x - ox, uz = p[i].z - oz, wx = p[(i + 1) % p.Count].x - ox, wz = p[(i + 1) % p.Count].z - oz;
                double k = ux * wz - wx * uz;
                a += k; cx += (ux + wx) * k; cz += (uz + wz) * k;
            }
            if (Math.Abs(a) < 1e-6)
            {
                cx = 0; cz = 0; foreach (FV2 q in p) { cx += q.x; cz += q.z; }
                return new FV2((float)(cx / p.Count), (float)(cz / p.Count));
            }
            return new FV2((float)(ox + cx / (3 * a)), (float)(oz + cz / (3 * a)));
        }

        // splits a convex plate by the line (o, d); edge tags follow; new edges get the cut index
        private static void Split(Plate pl, FV2 o, FV2 d, int cutIndex, out Plate left, out Plate right)
        {
            var L = new Plate { poly = new List<FV2>(), cutEdge = new List<int>() };
            var R = new Plate { poly = new List<FV2>(), cutEdge = new List<int>() };
            int n = pl.poly.Count;
            Func<FV2, float> side = q => (q.x - o.x) * d.z - (q.z - o.z) * d.x;   // > 0: right of the line
            for (int i = 0; i < n; i++)
            {
                FV2 a = pl.poly[i], bq = pl.poly[(i + 1) % n];
                float sa = side(a), sb = side(bq);
                int tag = pl.cutEdge[i];
                if (sa <= 0f) { L.poly.Add(a); L.cutEdge.Add(tag); }
                if (sa > 0f) { R.poly.Add(a); R.cutEdge.Add(tag); }
                if ((sa <= 0f) != (sb <= 0f))
                {
                    float t = sa / (sa - sb);
                    var x = new FV2(a.x + (bq.x - a.x) * t, a.z + (bq.z - a.z) * t);
                    // the point starts the next edge: on the side we leave, that edge is the cut; on the side we enter, the old edge
                    if (sa <= 0f) { L.poly.Add(x); L.cutEdge.Add(cutIndex); R.poly.Add(x); R.cutEdge.Add(tag); }
                    else { R.poly.Add(x); R.cutEdge.Add(cutIndex); L.poly.Add(x); L.cutEdge.Add(tag); }
                }
            }
            left = L.poly.Count >= 3 && Area(L.poly) > 1f ? L : null;
            right = R.poly.Count >= 3 && Area(R.poly) > 1f ? R : null;
            if (left == null && right == null) left = pl;
        }

        // moves every edge of a convex ccw polygon inwards by inset[e] (negative = outwards); null if it collapses
        private static List<FV2> Offset(List<FV2> p, float[] inset)
        {
            int n = p.Count;
            var nx = new float[n]; var nz = new float[n]; var c = new float[n];
            for (int e = 0; e < n; e++)
            {
                FV2 a = p[e], b = p[(e + 1) % n];
                float dx = b.x - a.x, dz = b.z - a.z, l = (float)Math.Sqrt(dx * dx + dz * dz);
                if (l < 1e-4f) return null;
                // outward normal of a ccw polygon (x right, z up): (dz, -dx)
                nx[e] = dz / l; nz[e] = -dx / l;
                c[e] = nx[e] * a.x + nz[e] * a.z - inset[e];
            }
            var o = new List<FV2>(n);
            for (int i = 0; i < n; i++)
            {
                int e0 = (i + n - 1) % n, e1 = i;
                float det = nx[e0] * nz[e1] - nz[e0] * nx[e1];
                if (Math.Abs(det) < 1e-4f) { o.Add(new FV2(p[i].x - nx[e1] * inset[e1], p[i].z - nz[e1] * inset[e1])); continue; }
                float x = (c[e0] * nz[e1] - nz[e0] * c[e1]) / det;
                float z = (nx[e0] * c[e1] - c[e0] * nx[e1]) / det;
                o.Add(new FV2(x, z));
            }
            if (Area(o) <= 0f) return null;
            for (int i = 0; i < n; i++) if (Cross2(o[i], o[(i + 1) % n], o[(i + 2) % n]) < -1e-4f) return null;   // must stay convex
            // a collapsed edge would turn round: check that every edge still points the same way
            for (int e = 0; e < n; e++)
            {
                FV2 a = o[e], b = o[(e + 1) % n];
                if ((b.x - a.x) * (p[(e + 1) % n].x - p[e].x) + (b.z - a.z) * (p[(e + 1) % n].z - p[e].z) < 0f) return null;
            }
            return o;
        }

        // part of the line o + t d inside a convex ccw polygon
        private static bool ClipLine(List<FV2> p, FV2 o, FV2 d, out float tmin, out float tmax)
        {
            tmin = -1e9f; tmax = 1e9f;
            int n = p.Count;
            for (int e = 0; e < n; e++)
            {
                FV2 a = p[e], b = p[(e + 1) % n];
                float nx = b.z - a.z, nz = -(b.x - a.x);                // outward
                float num = nx * (a.x - o.x) + nz * (a.z - o.z), den = nx * d.x + nz * d.z;
                if (Math.Abs(den) < 1e-6f) { if (num < 0f) return false; continue; }
                float t = num / den;
                if (den > 0f) { if (t < tmax) tmax = t; } else { if (t > tmin) tmin = t; }
            }
            return tmax > tmin;
        }
    }
}
