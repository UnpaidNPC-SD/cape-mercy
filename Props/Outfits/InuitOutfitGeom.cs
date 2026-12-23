using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // Plain vector, so tools\OutfitPreview can draw the same shapes without Unity.
    internal struct O3
    {
        internal float x, y, z;
        internal O3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static O3 operator +(O3 a, O3 b) { return new O3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static O3 operator -(O3 a, O3 b) { return new O3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static O3 operator *(O3 a, float k) { return new O3(a.x * k, a.y * k, a.z * k); }
        internal static float Dot(O3 a, O3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        internal static O3 Cross(O3 a, O3 b) { return new O3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        internal O3 Unit { get { float l = (float)Math.Sqrt(Dot(this, this)); return l < 1e-7f ? this : this * (1f / l); } }
        internal static O3 Lerp(O3 a, O3 b, float t) { return a + (b - a) * t; }
    }

    // which bones carry a vertex: a, and b with the share t (and c with the share u)
    internal struct OWeight
    {
        internal string a, b, c; internal float t, u;
        internal OWeight(string a) : this(a, a, 0f, a, 0f) { }
        internal OWeight(string a, string b, float t) : this(a, b, t, a, 0f) { }
        internal OWeight(string a, string b, float t, string c, float u) { this.a = a; this.b = b; this.t = t; this.c = c; this.u = u; }
    }

    // n = the normal used for the light (flat faces: their own; fur tufts: the direction of the tuft, which looks soft)
    internal struct OTri { internal O3 a, b, c, n; internal OWeight wa, wb, wc; internal int color, shade; internal OPart part; }

    // the pieces that can be worn separately (InuitWearable.cs)
    internal enum OPart { Coat, Hood, SleeveR, SleeveL, MittenR, MittenL, Trousers, BootR, BootL, HoodDown }

    // The Inuit winter clothes (hooded parka, trousers, mittens, mukluks) as flat-shaded triangles in the REFERENCE POSE of the
    // game's modular characters: metres, feet at y = 0, face to +z, the left hand at -x, arms hanging slightly out.
    // InuitOutfit.cs hangs them on the bones of a real figure. Reference bones = measured from the game's own character.
    internal static partial class InuitOutfitGeom
    {
        internal const int Hide = 0, Pale = 1, White = 2, Dark = 3, Ruff = 4, Red = 5, Seal = 6, Sole = 7, Ruff2 = 8,
            Wood = 9, Rope = 10, WoolBlue = 11, WoolGreen = 12, WoolOchre = 13, Cream = 14, Split = 15, Bark = 16, Tin = 17,
            Salt = 18, IceA = 19, IceB = 20, Flesh = 21, FleshPale = 22, SkinDark = 23, SkinPale = 24, Brass = 25, Dried = 26, Colors = 27,   // 9.. = only the market stalls (InuitStallGeom.cs, LampStallGeom.cs, FishStallGeom.cs)
            Shades = 4;

        internal static readonly float[,] Palette =   // sRGB
        {
            { 0.47f, 0.32f, 0.20f }, { 0.76f, 0.64f, 0.47f }, { 0.87f, 0.83f, 0.74f }, { 0.20f, 0.14f, 0.10f },
            { 0.55f, 0.47f, 0.38f }, { 0.52f, 0.17f, 0.12f }, { 0.40f, 0.39f, 0.38f }, { 0.66f, 0.52f, 0.34f },
            { 0.66f, 0.58f, 0.48f }, { 0.42f, 0.30f, 0.19f }, { 0.62f, 0.52f, 0.36f }, { 0.28f, 0.32f, 0.38f },
            { 0.31f, 0.35f, 0.25f }, { 0.60f, 0.43f, 0.21f }, { 0.78f, 0.72f, 0.60f }, { 0.64f, 0.48f, 0.31f }, { 0.29f, 0.22f, 0.17f }, { 0.44f, 0.42f, 0.38f }, { 0.86f, 0.85f, 0.82f }, { 0.72f, 0.84f, 0.90f }, { 0.86f, 0.93f, 0.96f },
            { 0.76f, 0.40f, 0.28f }, { 0.85f, 0.60f, 0.47f }, { 0.30f, 0.35f, 0.38f }, { 0.66f, 0.68f, 0.66f }, { 0.58f, 0.44f, 0.21f }, { 0.64f, 0.53f, 0.36f }
        };
        internal static readonly float[] ShadeK = { 0.955f, 0.985f, 1.015f, 1.045f };

        // reference bones, right side (the left one is the mirror image)
        internal static readonly O3 Shoulder = new O3(0.1910f, 1.3904f, -0.0484f), Elbow = new O3(0.2885f, 1.0652f, -0.0484f),
            Hand = new O3(0.3886f, 0.8142f, -0.0258f), Index = new O3(0.4308f, 0.7195f, 0.0022f), Thumb = new O3(0.3909f, 0.7780f, 0.0198f),
            UpperLeg = new O3(0.0990f, 0.8316f, -0.0205f), LowerLeg = new O3(0.1116f, 0.4325f, -0.0205f),
            Ankle = new O3(0.1144f, 0.0557f, -0.0369f), Ball = new O3(0.1144f, -0.0030f, 0.0595f), Toes = new O3(0.1144f, -0.0030f, 0.1325f),
            Hips = new O3(0f, 0.8763f, 0f), Spine1 = new O3(0f, 0.9790f, -0.0155f), Spine2 = new O3(0f, 1.1603f, -0.0065f),
            Spine3 = new O3(0f, 1.3374f, -0.0327f), Neck = new O3(0f, 1.4490f, -0.0242f), Head = new O3(0f, 1.5691f, -0.0048f),
            HeadTop = new O3(0f, 1.7845f, 0.0057f);

        private static List<OTri> _t;
        private static int _seed;
        private static OPart _part;

        internal static List<OTri> Build()
        {
            _t = new List<OTri>(); _seed = 7;
            _part = OPart.Coat; Parka();
            _part = OPart.Hood; Hood();
            _part = OPart.Trousers; Pelvis();
            int half = _t.Count;
            _part = OPart.SleeveR; Sleeve();
            _part = OPart.MittenR; Mitten();
            _part = OPart.Trousers; TrouserLeg();
            _part = OPart.BootR; Mukluk();
            int end = _t.Count;
            for (int i = half; i < end; i++)   // the left side: mirrored, so the winding turns too
            {
                OTri q = _t[i];
                _t.Add(new OTri { a = Flip(q.a), b = Flip(q.c), c = Flip(q.b), n = Flip(q.n), wa = Left(q.wa), wb = Left(q.wc), wc = Left(q.wb), color = q.color, shade = q.shade, part = q.part == OPart.Trousers ? q.part : q.part + 1 });
            }
            List<OTri> r = _t; _t = null;
            return r;
        }

        private static O3 Flip(O3 p) { return new O3(-p.x, p.y, p.z); }
        private static string Left(string b) { return b.EndsWith("_R", StringComparison.Ordinal) ? b.Substring(0, b.Length - 1) + "L" : b; }
        private static OWeight Left(OWeight w) { return new OWeight(Left(w.a), Left(w.b), w.t, Left(w.c), w.u); }

        private static float Rnd()   // repeatable 0..1
        {
            _seed = unchecked(_seed * 1103515245 + 12345);
            return ((_seed >> 16) & 0x7fff) / 32767f;
        }

        // ------------------------------------------------------------ building blocks

        private static void Tri(O3 a, O3 b, O3 c, OWeight wa, OWeight wb, OWeight wc, O3 inside, int color, int shade, O3? soft = null)
        {
            O3 n = O3.Cross(b - a, c - a);
            if (O3.Dot(n, n) < 1e-14f) return;
            if (O3.Dot(n, (a + b + c) * (1f / 3f) - inside) < 0f) { O3 p = b; b = c; c = p; OWeight w = wb; wb = wc; wc = w; n = n * -1f; }
            _t.Add(new OTri { a = a, b = b, c = c, n = soft ?? n.Unit, wa = wa, wb = wb, wc = wc, color = color, shade = shade, part = _part });
        }

        private sealed class Ring
        {
            internal O3[] p; internal O3 mid; internal OWeight w; internal bool skirt;
            internal OWeight At(int i) { return skirt ? Skirt(p[i]) : w; }
        }

        private static Ring Make(O3 mid, O3 u, O3 v, float ru, float front, float back, int n, OWeight w, Func<float, O3> shift = null)
        {
            var r = new Ring { p = new O3[n], mid = mid, w = w };
            for (int i = 0; i < n; i++)
            {
                double a = 2.0 * Math.PI * i / n;
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                r.p[i] = mid + u * (ru * c) + v * ((s > 0f ? front : back) * s);
                if (shift != null) r.p[i] += shift((float)a);
            }
            return r;
        }

        // a ring across the direction n; its front (first half) looks to +z
        private static Ring Across(O3 mid, O3 n, float ru, float rz, int count, OWeight w)
        {
            n = n.Unit;
            O3 z = new O3(0f, 0f, 1f);
            return Make(mid, O3.Cross(n, z).Unit, (z - n * O3.Dot(n, z)).Unit, ru, rz, rz, count, w);
        }

        private static void Loft(IList<Ring> rings, Func<int, int, int> color, bool capStart, bool capEnd, bool inward = false)
        {
            int n = rings[0].p.Length;
            for (int k = 0; k + 1 < rings.Count; k++)
            {
                Ring r = rings[k], q = rings[k + 1];
                O3 mid = (r.mid + q.mid) * 0.5f;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n, c = color(k, i), sh = (int)(Rnd() * 3.99f);
                    O3 from = inward ? r.p[i] + q.p[j] - mid : mid;   // a lining is seen from the inside
                    Tri(r.p[i], r.p[j], q.p[j], r.At(i), r.At(j), q.At(j), from, c, sh);
                    Tri(r.p[i], q.p[j], q.p[i], r.At(i), q.At(j), q.At(i), from, c, sh);
                }
            }
            if (capStart) Cap(rings[0], rings[1].mid, color(0, 0));
            if (capEnd) Cap(rings[rings.Count - 1], rings[rings.Count - 2].mid, color(rings.Count - 2, 0));
        }

        // The inside of an open end (hem, cuff), or one would look through the clothes there: from the edge inwards, closed at the end.
        private static void Lining(Ring[] rings, float smaller)
        {
            var l = new List<Ring>();
            for (int k = 0; k < rings.Length; k++)
            {
                Ring q = rings[k]; int n = q.p.Length;
                var c = new Ring { p = new O3[n], mid = q.mid, w = q.w, skirt = q.skirt };
                for (int i = 0; i < n; i++)
                {
                    O3 to = q.skirt ? new O3(q.mid.x, q.p[i].y, q.mid.z) : q.mid;   // the coat's hem is not level
                    c.p[i] = k == 0 ? q.p[i] : O3.Lerp(q.p[i], to, smaller);
                }
                l.Add(c);
            }
            Loft(l, (k, i) => Dark, false, false, true);
            Ring end = l[l.Count - 1];
            Cap(end, end.mid * 2f - l[0].mid, Dark);
        }

        private static void Cap(Ring r, O3 inside, int color)
        {
            for (int i = 0; i < r.p.Length; i++) Tri(r.mid, r.p[i], r.p[(i + 1) % r.p.Length], r.w, r.w, r.w, inside, color, 1);
        }

        // a roll of fur along a closed line: a thick ring and rows of pointed tufts. away = from the middle outwards; along = the
        // other direction across the roll. rows: tuft directions in degrees from away towards along.
        private static void Fur(O3[] line, O3 mid, O3 along, float thick, float tuft, float[] rows, int[] colors, OWeight all, bool skirt = false)
        {
            int n = line.Length;
            const int S = 6;
            var away = new O3[n];
            for (int i = 0; i < n; i++)
            {
                O3 d = line[i] - mid;
                away[i] = (d - along * O3.Dot(d, along)).Unit;
            }
            Func<int, float, O3> skin = (i, deg) =>
            {
                double a = deg * Math.PI / 180.0;
                return line[i] + (away[i] * (float)Math.Cos(a) + along * (float)Math.Sin(a)) * thick;
            };
            Func<O3, OWeight> w = p => skirt ? Skirt(p) : all;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                O3 core = (line[i] + line[j]) * 0.5f;
                for (int s = 0; s < S; s++)
                {
                    float a0 = 360f * s / S, a1 = 360f * (s + 1) / S;
                    int sh = (int)(Rnd() * 2.99f);
                    Tri(skin(i, a0), skin(j, a0), skin(j, a1), w(line[i]), w(line[j]), w(line[j]), core, colors[0], sh);
                    Tri(skin(i, a0), skin(j, a1), skin(i, a1), w(line[i]), w(line[j]), w(line[i]), core, colors[0], sh);
                }
                for (int k = 0; k < rows.Length; k++)
                {
                    float deg = rows[k] + (Rnd() - 0.5f) * 22f;
                    O3 side = (line[j] - line[i]) * 0.95f;
                    O3 c0 = (skin(i, deg) + skin(j, deg)) * 0.5f + (line[j] - line[i]) * ((k % 2) * 0.5f);
                    O3 dir = (c0 - (line[i] + line[j]) * 0.5f - (line[j] - line[i]) * ((k % 2) * 0.5f)).Unit;
                    O3 over = O3.Cross(side, dir).Unit * (thick * 0.55f);
                    O3 baseMid = c0 - dir * (thick * 0.35f);
                    O3 tip = c0 + dir * (tuft * (0.7f + 0.6f * Rnd())) + side * ((Rnd() - 0.5f) * 0.9f);
                    O3 b0 = baseMid - side + over, b1 = baseMid + side + over, b2 = baseMid + side * 0.1f - over * 1.2f;
                    int c = colors[k % colors.Length], sh = (int)(Rnd() * 3.99f);
                    O3 mass = (b0 + b1 + b2 + tip) * 0.25f, soft = (dir + (away[i] + away[j]) * 0.5f).Unit;
                    Tri(b0, b1, tip, w(b0), w(b1), w(tip), mass, c, sh, soft);
                    Tri(b1, b2, tip, w(b1), w(b2), w(tip), mass, c, sh, soft);
                    Tri(b2, b0, tip, w(b2), w(b0), w(tip), mass, c, sh, soft);
                }
            }
        }

        // a thin thong along an open line
        private static void Thong(IList<O3> line, float r, int color, OWeight w)
        {
            var rings = new List<Ring>();
            for (int i = 0; i < line.Count; i++)
            {
                O3 d = (line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]).Unit;
                O3 u = O3.Cross(d, Math.Abs(d.y) > 0.9f ? new O3(1f, 0f, 0f) : new O3(0f, 1f, 0f)).Unit;
                rings.Add(Make(line[i], u, O3.Cross(d, u).Unit, r, r, r, 4, w));
            }
            Loft(rings, (k, i) => color, true, true);
        }

        // ------------------------------------------------------------ the clothes

        private static readonly O3 X = new O3(1f, 0f, 0f), Y = new O3(0f, 1f, 0f), Z = new O3(0f, 0f, 1f);

        // the coat below the hips goes along with the thighs, so the legs do not come through it when walking or sitting
        private static OWeight Skirt(O3 p)
        {
            float top = 0.90f - 0.07f * Math.Max(0f, Math.Min(1f, -p.z / 0.13f));   // later at the back: it covers the seat when sitting
            float t = Math.Max(0f, Math.Min(1f, (top - p.y) / 0.26f)), side = Math.Max(0f, Math.Min(1f, 0.5f + 0.5f * p.x / 0.12f));
            t = t * t * (3f - 2f * t) * 0.85f;
            // Only TWO bones per corner, the strongest first: the game may ignore a third one, and then the left leg came through the coat.
            float h = 1f - t, r = t * side, l = t * (1f - side);
            string near = r >= l ? "UpperLeg_R" : "UpperLeg_L", far = r >= l ? "UpperLeg_L" : "UpperLeg_R";
            float n = Math.Max(r, l), f = Math.Min(r, l);
            if (h < f) return new OWeight(near, far, f / (n + f));
            return h >= n ? new OWeight("Hips", near, n / (h + n)) : new OWeight(near, "Hips", h / (h + n));
        }

        private static void Parka()
        {
            const int N = 24;
            // hem: higher at the sides, a longer tail at the back
            Func<float, O3> hem = a =>
            {
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                return new O3(0f, 0.045f * c * c - (s < 0f ? 0.10f * s * s : 0f), 0f);
            };
            Func<float, float, float, float, OWeight, float, Ring> at = (y, rx, f, b, w, h) =>
                Make(new O3(0f, y, 0f), X, Z, rx, f, b, N, w, h <= 0f ? (Func<float, O3>)null : a => hem(a) * h);
            OWeight hips = new OWeight("Hips"), s1 = new OWeight("Spine_01"), s2 = new OWeight("Spine_02"), s3 = new OWeight("Spine_03");
            var r = new List<Ring>
            {
                at(0.585f, 0.262f, 0.188f, 0.240f, hips, 1f),
                at(0.612f, 0.260f, 0.187f, 0.239f, hips, 1f),
                at(0.630f, 0.258f, 0.186f, 0.238f, hips, 1f),
                at(0.665f, 0.254f, 0.184f, 0.236f, hips, 1f),
                at(0.760f, 0.242f, 0.177f, 0.226f, hips, 0.6f),
                at(0.880f, 0.226f, 0.170f, 0.206f, hips, 0.2f),
                at(1.000f, 0.212f, 0.166f, 0.182f, s1, 0f),
                at(1.100f, 0.204f, 0.163f, 0.174f, new OWeight("Spine_01", "Spine_02", 0.5f), 0f),
                at(1.200f, 0.206f, 0.162f, 0.176f, s2, 0f),
                at(1.300f, 0.212f, 0.155f, 0.184f, new OWeight("Spine_02", "Spine_03", 0.5f), 0f),
                at(1.375f, 0.212f, 0.134f, 0.184f, s3, 0f),
                at(1.420f, 0.196f, 0.110f, 0.168f, s3, 0f),
                at(1.468f, 0.128f, 0.098f, 0.140f, s3, 0f),
                at(1.500f, 0.095f, 0.080f, 0.110f, s3, 0f)
            };
            for (int k = 0; k <= 5; k++) r[k].skirt = true;
            Loft(r, (k, i) =>
            {
                if (k == 0 || k == 2) return White;
                if (k == 1) return Red;
                bool gore = k >= 7 && k <= 11 && (i == 4 || i == 7);              // the two pale chest inserts
                if (gore || (k == 8 || k == 9) && (i == 3 || i == 8)) return White;
                bool back = k >= 8 && k <= 10 && i >= 16 && i <= 19;              // pale yoke at the back
                return back ? Pale : Hide;
            }, false, false);
            Lining(new[] { r[0], r[3], r[4], r[5] }, 0.05f);
            Fur(r[0].p, new O3(0f, 0.585f, 0f), Y * -1f, 0.010f, 0.030f, new[] { 60f, 95f }, new[] { White, Pale }, hips, true);
        }

        private static void Hood()
        {
            const int N = 24;
            OWeight h = new OWeight("Head");
            // rings across z, from the face opening back to a slightly pointed crown
            Func<float, float, float, float, float, float, Ring> at = (z, y, rx, up, down, lean) =>
                Make(new O3(0f, y, z), X, Y, rx, up, down, N, h, a =>
                {
                    // squarer than an ellipse above, as the heads are (not at the opening)
                    float c = (float)Math.Cos(a), sn = (float)Math.Sin(a), full = z < 0.09f && sn > 0f ? 0.016f * Math.Abs(2f * c * sn) * Math.Min(1f, rx / 0.15f) : 0f;
                    return new O3(Math.Sign(c) * full, full * 0.7f, lean * sn);
                });
            var r = new List<Ring>
            {
                at(0.098f, 1.610f, 0.142f, 0.166f, 0.166f, 0.016f),
                at(0.055f, 1.614f, 0.153f, 0.184f, 0.176f, 0.012f),
                at(-0.010f, 1.618f, 0.158f, 0.198f, 0.180f, 0f),
                at(-0.080f, 1.622f, 0.152f, 0.194f, 0.176f, -0.006f),
                at(-0.128f, 1.628f, 0.130f, 0.168f, 0.158f, -0.008f),
                at(-0.166f, 1.638f, 0.092f, 0.126f, 0.120f, -0.008f),
                at(-0.188f, 1.652f, 0.042f, 0.060f, 0.060f, -0.004f)
            };
            Loft(r, (k, i) => k > 0 && (i == 5 || i == 6) ? Pale : Hide, false, true);
            var lining = new List<Ring>();
            foreach (Ring q in r) { var l = new Ring { p = new O3[N], mid = q.mid, w = h }; for (int i = 0; i < N; i++) l.p[i] = O3.Lerp(q.p[i], q.mid, 0.06f); lining.Add(l); }
            Loft(lining, (k, i) => Dark, false, false, true);
            var edge = new O3[34];
            for (int i = 0; i < edge.Length; i++)   // the same opening, finer, for denser fur
            {
                float q = i * (float)N / edge.Length; int k = (int)q;
                edge[i] = O3.Lerp(r[0].p[k], r[0].p[(k + 1) % N], q - k);
            }
            Fur(edge, r[0].mid, Z, 0.027f, 0.040f, new[] { -40f, -8f, 24f, 56f, 88f }, new[] { Ruff, Ruff2, Ruff, Ruff2, Ruff }, h);
        }

        private static void Sleeve()
        {
            const int N = 12;
            O3 d1 = (Elbow - Shoulder).Unit, d2 = (Hand - Elbow).Unit;
            OWeight body = new OWeight("Spine_03"), up = new OWeight("Shoulder_R"), low = new OWeight("Elbow_R");
            O3 end = Hand - d2 * 0.015f;
            var r = new List<Ring>
            {
                Across(new O3(0.110f, 1.345f, -0.032f), X, 0.072f, 0.085f, N, body),
                Across(new O3(0.176f, 1.352f, -0.042f), new O3(0.80f, -0.60f, 0f), 0.092f, 0.096f, N, new OWeight("Spine_03", "Shoulder_R", 0.5f)),
                Across(Shoulder + d1 * 0.085f, d1, 0.094f, 0.098f, N, up),
                Across(Shoulder + d1 * 0.180f, d1, 0.090f, 0.095f, N, up),
                Across(Shoulder + d1 * 0.205f, d1, 0.089f, 0.094f, N, up),
                Across(Shoulder + d1 * 0.225f, d1, 0.088f, 0.093f, N, up),
                Across(Elbow - d1 * 0.055f, d1, 0.085f, 0.089f, N, new OWeight("Shoulder_R", "Elbow_R", 0.15f)),
                Across(Elbow, d1 + d2, 0.084f, 0.088f, N, new OWeight("Shoulder_R", "Elbow_R", 0.5f)),
                Across(Elbow + d2 * 0.055f, d2, 0.082f, 0.085f, N, new OWeight("Shoulder_R", "Elbow_R", 0.85f)),
                Across(Elbow + d2 * 0.120f, d2, 0.080f, 0.082f, N, low),
                Across(Elbow + d2 * 0.200f, d2, 0.079f, 0.080f, N, low),
                Across(Elbow + d2 * 0.215f, d2, 0.079f, 0.080f, N, low),
                Across(end, d2, 0.078f, 0.079f, N, low)
            };
            Loft(r, (k, i) => k == 3 || k == 11 ? White : k == 4 || k == 10 ? Red : Hide, false, false);
            Lining(new[] { r[12], r[10], r[9] }, 0.10f);
            Fur(Across(end, d2, 0.076f, 0.077f, 14, low).p, end, d2, 0.016f, 0.034f, new[] { 0f, 45f, 85f }, new[] { Ruff, White, Ruff2 }, low);
        }

        private static void Mitten()
        {
            const int N = 10;
            OWeight h = new OWeight("Hand_R");
            O3 d = (new O3(0.4400f, 0.6400f, -0.0250f) - Hand).Unit;
            Func<float, float, float, float, Ring> at = (l, thick, wide, z) => Across(Hand + d * l + new O3(0f, 0f, z), d, thick, wide, N, h);
            Loft(new List<Ring>
            {
                at(-0.065f, 0.056f, 0.060f, 0f), at(-0.025f, 0.053f, 0.057f, 0f), at(0.020f, 0.046f, 0.053f, 0f), at(0.070f, 0.044f, 0.064f, 0f), at(0.120f, 0.044f, 0.068f, 0f),
                at(0.170f, 0.041f, 0.063f, 0f), at(0.208f, 0.032f, 0.047f, 0f), at(0.226f, 0.015f, 0.023f, 0f)
            }, (k, i) => k >= 3 && (i == 4 || i == 5 || i == 6) ? Seal : Pale, true, true);
            O3 t0 = new O3(0.392f, 0.768f, 0.012f), t1 = new O3(0.400f, 0.715f, 0.056f), t2 = new O3(0.402f, 0.668f, 0.078f), t3 = new O3(0.403f, 0.648f, 0.083f);
            Loft(new List<Ring>
            {
                Across(t0, t1 - t0, 0.026f, 0.030f, 8, h), Across(t1, t2 - t0, 0.026f, 0.027f, 8, h),
                Across(t2, t2 - t1, 0.021f, 0.022f, 8, h), Across(t3, t3 - t2, 0.010f, 0.011f, 8, h)
            }, (k, i) => Pale, false, true);
        }

        // the seat of the trousers: seen only when they are worn without the coat
        private static void Pelvis()
        {
            OWeight h = new OWeight("Hips");
            Func<float, float, float, float, Ring> at = (y, rx, f, b) => Make(new O3(0f, y, 0f), X, Z, rx, f, b, 18, h);
            Loft(new List<Ring>
            {
                at(0.955f, 0.172f, 0.122f, 0.152f), at(0.935f, 0.176f, 0.124f, 0.156f), at(0.880f, 0.184f, 0.124f, 0.158f), at(0.800f, 0.180f, 0.110f, 0.140f),
                at(0.745f, 0.140f, 0.080f, 0.095f), at(0.720f, 0.080f, 0.050f, 0.070f)
            }, (k, i) => k == 0 ? Pale : White, true, true);
        }

        private static void TrouserLeg()
        {
            const int N = 14;
            OWeight up = new OWeight("UpperLeg_R"), low = new OWeight("LowerLeg_R");
            Func<float, float, float, float, OWeight, Ring> at = (y, x, rx, rz, w) => Make(new O3(x, y, -0.026f), X, Z, rx, rz, rz, N, w);
            Ring hem = at(0.335f, 0.114f, 0.092f, 0.094f, low);
            var r = new List<Ring>
            {
                at(0.830f, 0.100f, 0.100f, 0.110f, up), at(0.700f, 0.104f, 0.102f, 0.116f, up), at(0.560f, 0.108f, 0.098f, 0.110f, up),
                at(0.495f, 0.110f, 0.096f, 0.106f, new OWeight("UpperLeg_R", "LowerLeg_R", 0.15f)), at(0.435f, 0.111f, 0.094f, 0.102f, new OWeight("UpperLeg_R", "LowerLeg_R", 0.5f)),
                at(0.380f, 0.113f, 0.093f, 0.097f, new OWeight("UpperLeg_R", "LowerLeg_R", 0.9f)), hem
            };
            Loft(r, (k, i) => k == 5 ? Pale : White, true, false);
            Lining(new[] { hem, r[5], r[4] }, 0.08f);
            Fur(hem.p, hem.mid, Y * -1f, 0.011f, 0.026f, new[] { 20f, 80f }, new[] { White, Pale }, low);
        }

        private static void Mukluk()
        {
            const int N = 14;
            OWeight low = new OWeight("LowerLeg_R"), foot = new OWeight("Ankle_R"), toe = new OWeight("Ball_R");
            Func<float, float, float, float, OWeight, Ring> at = (y, z, rx, rz, w) => Make(new O3(0.114f, y, z), X, Z, rx, rz, rz, N, w);
            Loft(new List<Ring>
            {
                at(0.400f, -0.032f, 0.080f, 0.076f, low), at(0.300f, -0.036f, 0.077f, 0.074f, low), at(0.275f, -0.037f, 0.076f, 0.073f, low),
                at(0.255f, -0.038f, 0.075f, 0.072f, low), at(0.170f, -0.041f, 0.069f, 0.068f, low),
                at(0.110f, -0.040f, 0.066f, 0.069f, new OWeight("LowerLeg_R", "Ankle_R", 0.5f)), at(0.060f, -0.036f, 0.063f, 0.074f, foot)
            }, (k, i) => k == 1 ? Red : k == 2 ? White : k >= 3 && (i == 3) ? Pale : Seal, false, false);

            // the foot, from the heel to the toes: rounded above, a pale sole turned up at the edge
            float[,] st =   // z, half width, top height
            {
                { -0.128f, 0.030f, 0.060f }, { -0.112f, 0.050f, 0.085f }, { -0.060f, 0.060f, 0.105f }, { 0.010f, 0.062f, 0.118f },
                { 0.060f, 0.066f, 0.092f }, { 0.110f, 0.066f, 0.076f }, { 0.146f, 0.052f, 0.062f }, { 0.168f, 0.028f, 0.045f }
            };
            var f = new List<Ring>();
            for (int k = 0; k < st.GetLength(0); k++)
            {
                float z = st[k, 0], w = st[k, 1], top = st[k, 2], x0 = 0.114f;
                var p = new[]
                {
                    new O3(x0 + w * 0.88f, -0.002f, z), new O3(x0 + w, 0.028f, z), new O3(x0 + w * 0.86f, 0.028f + (top - 0.028f) * 0.55f, z), new O3(x0 + w * 0.42f, top, z),
                    new O3(x0 - w * 0.42f, top, z), new O3(x0 - w * 0.86f, 0.028f + (top - 0.028f) * 0.55f, z), new O3(x0 - w, 0.028f, z), new O3(x0 - w * 0.88f, -0.002f, z)
                };
                f.Add(new Ring { p = p, mid = new O3(x0, top * 0.45f, z), w = z > 0.05f ? toe : foot });
            }
            Loft(f, (k, i) => i == 0 || i == 6 || i == 7 ? Sole : i == 3 && k >= 3 ? Pale : Seal, true, true);

            // thongs: two turns round the ankle and a cross up the shaft
            foreach (float y in new[] { 0.108f, 0.124f })
            {
                Ring b = at(y, -0.040f, 0.071f, 0.074f, foot);
                var line = new List<O3>(b.p); line.Add(b.p[0]);
                Thong(line, 0.0055f, Sole, new OWeight("LowerLeg_R", "Ankle_R", 0.4f));
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var line = new List<O3>();
                for (int i = 0; i <= 14; i++)
                {
                    float q = i / 14f;
                    double a = Math.PI * 0.5 + s * Math.PI * (2.0 * q - 0.0);
                    float y = 0.124f + 0.125f * q, rr = 0.0715f + 0.007f * q;
                    line.Add(new O3(0.114f + rr * 1.02f * (float)Math.Cos(a), y, -0.040f + rr * (float)Math.Sin(a)));
                }
                Thong(line, 0.0050f, Sole, low);
            }
        }
    }
}
