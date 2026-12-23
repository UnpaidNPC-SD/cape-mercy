using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // The clothes corner of the market hall's middle stall (decoration behind the counter, user 2026-12-22): a rail with three
    // parkas and a pair of trousers, a shelf of UNEQUAL bays with furs, tied rolls, folded piles, boots and mittens, a crate of furs
    // and a bin of standing rolls. Placed by hand on purpose: different sizes, small turns, gaps left empty.
    // Hall frame (MarketHallPlan: floor y 0, back wall z -4.8, the customers look towards -z, so +x is on their left).
    // No Unity types: tools\OutfitPreview "stall" draws the same thing. Timber = StallBoards(), the clothes = BuildStall().
    internal static partial class InuitOutfitGeom
    {
        internal struct Board { internal O3 at, size; internal Board(float x, float y, float z, float sx, float sy, float sz) { at = new O3(x, y, z); size = new O3(sx, sy, sz); } }

        internal const float WallZ = -4.8f, ShX0 = 0.7f, ShX1 = 2.8f, ShD = 0.5f, ShTop = 2.3f;
        internal const float RailX0 = -2.74f, RailX1 = -0.76f, RailZ = -4.36f, RailY = 1.80f;
        internal const float CrateX = -2.12f, CrateZ = -4.28f, CrateL = 0.92f, CrateD = 0.56f, CrateH = 0.36f;
        internal const float BinX = -0.37f, BinZ = -4.49f, BinW = 0.56f, BinD = 0.50f, BinH = 0.50f;
        internal static readonly float[] ShLevels = { 0.12f, 0.62f, 1.12f, 1.64f };
        internal static readonly float[] ShDivs = { 0.72f, 1.58f, 2.22f, 2.78f };   // sides + dividers (their middles)

        internal static List<Board> StallBoards()
        {
            var b = new List<Board>();
            ShelfBoards(b, ShX0, ShX1, ShDivs);
            // the clothes rail: two posts on cross feet, the rail through them
            foreach (float x in new[] { RailX0 + 0.04f, RailX1 - 0.04f })
            {
                b.Add(new Board(x, 0.95f, RailZ, 0.07f, 1.90f, 0.07f));
                b.Add(new Board(x, 0.04f, RailZ, 0.09f, 0.08f, 0.62f));
            }
            b.Add(new Board((RailX0 + RailX1) * 0.5f, RailY, RailZ, RailX1 - RailX0 + 0.06f, 0.045f, 0.045f));
            // the open crate of furs under it
            const float T = 0.025f;
            b.Add(new Board(CrateX, 0.03f, CrateZ, CrateL, 0.03f, CrateD));
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float y in new[] { 0.10f, 0.27f })
                {
                    b.Add(new Board(CrateX, y, CrateZ + s * (CrateD * 0.5f - T * 0.5f), CrateL, 0.15f, T));
                    b.Add(new Board(CrateX + s * (CrateL * 0.5f - T * 0.5f), y, CrateZ, T, 0.15f, CrateD - 2f * T));
                }
                foreach (int q in new[] { -1, 1 })
                    b.Add(new Board(CrateX + s * (CrateL * 0.5f - 0.05f), CrateH * 0.5f, CrateZ + q * (CrateD * 0.5f - 0.045f), 0.04f, CrateH, 0.04f));
            }
            // a tall slatted bin for the standing rolls (the game's basket is a flat tray with a handle across: user, 2026-12-22)
            b.Add(new Board(BinX, 0.05f, BinZ, BinW - 0.04f, 0.03f, BinD - 0.04f));
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float y in new[] { 0.09f, 0.21f, 0.33f, 0.45f })
                {
                    b.Add(new Board(BinX, y, BinZ + s * (BinD * 0.5f - 0.01f), BinW, 0.10f, 0.02f));
                    b.Add(new Board(BinX + s * (BinW * 0.5f - 0.01f), y, BinZ, 0.02f, 0.10f, BinD - 0.04f));
                }
                foreach (int q in new[] { -1, 1 })
                    b.Add(new Board(BinX + s * (BinW * 0.5f + 0.005f), BinH * 0.5f + 0.01f, BinZ + q * (BinD * 0.5f - 0.04f), 0.03f, BinH + 0.02f, 0.05f));
            }
            return b;
        }

        // an open shelf at the back wall, x0..x1; divs = the middles of its sides and dividers
        private static void ShelfBoards(List<Board> b, float x0, float x1, float[] divs)
        {
            float zc = WallZ + ShD * 0.5f, xc = (x0 + x1) * 0.5f, w = x1 - x0;
            b.Add(new Board(xc, ShTop * 0.5f, WallZ + 0.01f, w, ShTop, 0.02f));                       // back panel
            foreach (float x in divs) b.Add(new Board(x, ShTop * 0.5f, zc, 0.04f, ShTop, ShD));
            foreach (float y in ShLevels) b.Add(new Board(xc, y, zc, w - 0.04f, 0.03f, ShD - 0.02f));
            b.Add(new Board(xc, ShTop + 0.02f, zc + 0.02f, w + 0.06f, 0.04f, ShD + 0.04f));
            b.Add(new Board(xc, 0.05f, WallZ + ShD - 0.01f, w - 0.04f, 0.1f, 0.02f));                 // kick board
        }

        // ------------------------------------------------------------ building

        private static List<OTri> _worn, _out;

        internal static List<OTri> BuildStall()
        {
            _worn = Build(); _out = new List<OTri>(); _t = new List<OTri>(); _seed = 41; _part = OPart.Coat;

            // ---- the rail, from the middle of the stall outwards: one coat to the front, two half turned, the trousers at the end
            HangCoat(-1.20f, 6f, 1.00f, 1.5f, null);
            HangCoat(-1.72f, 57f, 0.95f, -2f, new[] { Hide, Pale, Pale, Hide, Red, Seal });
            HangCoat(-2.08f, 70f, 1.02f, 2f, new[] { Hide, Seal, Pale, White, Red, Dark });
            HangTrousers(-2.46f, 38f);

            // ---- the crate of furs: rolls stuffed in askew, a hide thrown over the edge
            float cy = 0.10f;
            FurRoll(new O3(CrateX - 0.18f, cy + 0.10f, CrateZ - 0.10f), 4f, 0f, 0.095f, 0.52f, Hide, Ruff2);
            FurRoll(new O3(CrateX - 0.14f, cy + 0.11f, CrateZ + 0.12f), -3f, 0f, 0.100f, 0.50f, Pale, White);
            FurRoll(new O3(CrateX - 0.12f, cy + 0.27f, CrateZ - 0.01f), 11f, 5f, 0.090f, 0.56f, Seal, Ruff);
            FoldedPile(new O3(CrateX + 0.28f, 0.05f, CrateZ), 0.27f, 0.42f, 4f, 0.064f, Ruff, Hide, White, Seal, Pale);

            // ---- the bin: five rolls standing on its floor, each leaning outwards against its side
            StandingRoll(new O3(BinX - 0.155f, 0.065f, BinZ - 0.13f), 3f, -3f, 0.068f, 0.74f, WoolBlue, false);
            StandingRoll(new O3(BinX + 0.000f, 0.065f, BinZ - 0.13f), 0f, -4f, 0.066f, 0.82f, Cream, false);
            StandingRoll(new O3(BinX + 0.155f, 0.065f, BinZ - 0.13f), -3f, -2f, 0.070f, 0.63f, WoolOchre, false);
            StandingRoll(new O3(BinX - 0.110f, 0.065f, BinZ + 0.09f), 4f, 3f, 0.082f, 0.60f, Seal, true);
            StandingRoll(new O3(BinX + 0.110f, 0.065f, BinZ + 0.09f), -5f, 2f, 0.085f, 0.69f, Hide, true);

            // ---- the shelf. l = level, bay 0 (wide) .. 2 (narrow, on the customers' left)
            float z = WallZ + 0.27f;
            float y0 = ShLevels[0] + 0.015f, y1 = ShLevels[1] + 0.015f, y2 = ShLevels[2] + 0.015f, y3 = ShLevels[3] + 0.015f;
            // top: three furs in a heap with their ends to the customers, a pile of hides; the narrow bay holds one small roll
            FurRoll(new O3(0.90f, y3 + 0.105f, z), 92f, 0f, 0.105f, 0.44f, Hide, Ruff2);
            FurRoll(new O3(1.13f, y3 + 0.112f, z + 0.02f), 87f, 0f, 0.112f, 0.45f, Seal, Ruff);
            FurRoll(new O3(1.02f, y3 + 0.288f, z + 0.01f), 95f, 0f, 0.100f, 0.43f, Pale, White);
            FurRoll(new O3(1.40f, y3 + 0.085f, z - 0.02f), 78f, 0f, 0.085f, 0.36f, White, White);
            FoldedPile(new O3(1.88f, y3, z), 0.46f, 0.38f, -3f, 0.060f, Hide, Seal, Pale, Hide);
            TiedRoll(new O3(2.46f, y3 + 0.07f, z), 14f, 0.07f, 0.34f, WoolOchre);
            // second: rolled clothes tied with twine, one rolled away from the heap; folded shirts; the narrow bay nearly sold out
            TiedRoll(new O3(0.83f, y2 + 0.075f, z), 90f, 0.075f, 0.38f, WoolBlue);
            TiedRoll(new O3(0.99f, y2 + 0.070f, z + 0.01f), 93f, 0.070f, 0.40f, Cream);
            TiedRoll(new O3(1.145f, y2 + 0.074f, z - 0.01f), 88f, 0.074f, 0.37f, Hide);
            TiedRoll(new O3(0.91f, y2 + 0.200f, z), 87f, 0.068f, 0.38f, WoolGreen);
            TiedRoll(new O3(1.07f, y2 + 0.198f, z + 0.02f), 94f, 0.066f, 0.36f, WoolOchre);
            TiedRoll(new O3(1.42f, y2 + 0.070f, z + 0.02f), 66f, 0.070f, 0.36f, Red);
            FoldedPile(new O3(1.89f, y2, z), 0.44f, 0.36f, 4f, 0.045f, WoolBlue, Cream, WoolBlue, WoolGreen, WoolOchre, Cream);
            FoldedPile(new O3(2.49f, y2, z - 0.01f), 0.36f, 0.34f, -7f, 0.045f, WoolGreen, Cream);
            // third: two bolts of cloth lying along the shelf, mittens in a loose heap, a pair of boots
            TiedRoll(new O3(1.13f, y1 + 0.085f, z - 0.09f), 1f, 0.085f, 0.72f, Cream);
            TiedRoll(new O3(1.10f, y1 + 0.080f, z + 0.09f), -2f, 0.080f, 0.66f, WoolBlue);
            TiedRoll(new O3(1.15f, y1 + 0.228f, z), 4f, 0.076f, 0.68f, Red);
            Mittens(new O3(1.76f, y1, z + 0.07f), 96f, null);
            Mittens(new O3(2.02f, y1, z + 0.04f), 70f, new[] { Pale, Seal, Seal, Pale });
            Boots(new O3(2.50f, y1, z - 0.02f), 14f, null);
            // bottom: more boots; its middle bay stays for the oakum, the narrow one for a bucket (game props)
            Boots(new O3(0.95f, y0, z - 0.02f), -8f, new[] { Seal, Hide });
            Boots(new O3(1.34f, y0, z - 0.03f), 11f, null);

            List<OTri> r = _out; _t = null; _out = null; _worn = null;
            return r;
        }

        // ------------------------------------------------------------ moving the pieces

        internal static O3 TurnY(O3 p, float deg)
        {
            double a = deg * Math.PI / 180.0; float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new O3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
        }

        internal static O3 TurnX(O3 p, float deg)   // + = the top towards +z
        {
            double a = deg * Math.PI / 180.0; float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new O3(p.x, p.y * c - p.z * s, p.y * s + p.z * c);
        }

        internal static O3 TurnZ(O3 p, float deg)   // + = the top towards -x
        {
            double a = deg * Math.PI / 180.0; float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new O3(p.x * c - p.y * s, p.x * s + p.y * c, p.z);
        }

        // swap = pairs of colours: from, to
        private static OTri Moved(OTri t, Func<O3, O3> f, int[] swap)
        {
            O3 mid = (t.a + t.b + t.c) * (1f / 3f);
            O3 n = (f(mid + t.n * 0.004f) - f(mid)).Unit;
            t.a = f(t.a); t.b = f(t.b); t.c = f(t.c);
            O3 flat = O3.Cross(t.b - t.a, t.c - t.a).Unit;
            t.n = O3.Dot(n, flat) > 0.98f ? flat : n;
            if (swap != null) for (int i = 0; i + 1 < swap.Length; i += 2) if (t.color == swap[i]) { t.color = swap[i + 1]; break; }
            return t;
        }

        // what was built into _t since the last call goes to its place
        private static void Drop(Func<O3, O3> f)
        {
            foreach (OTri t in _t) _out.Add(Moved(t, f, null));
            _t.Clear();
        }

        // ------------------------------------------------------------ on the rail

        private static readonly OWeight None = new OWeight("Hips");

        // a wooden hanger's hook over the rail; y0 = where it leaves the garment
        private static void Hook(float y0, float top)
        {
            var line = new List<O3> { new O3(0f, y0, 0f), new O3(0f, top - 0.035f, 0f) };
            for (int i = 0; i <= 6; i++)
            {
                double a = Math.PI * (-0.15 + 1.15 * i / 6.0);
                line.Add(new O3(0f, top + 0.034f * (float)Math.Sin(a), 0.034f * (float)Math.Cos(a)));
            }
            Thong(line, 0.006f, Dark, None);
        }

        // An empty parka: flat, the sleeves straight down, the hood fallen back, a hanger in the neck.
        private static void HangCoat(float x, float yaw, float scale, float roll, int[] swap)
        {
            HangCoat(new O3(x, RailY, RailZ), yaw, scale, roll, swap, false);
        }

        // place = the point it hangs from; loop: by a thong on a peg (InuitPegsGeom.cs) instead of a hanger
        private static void HangCoat(O3 place, float yaw, float scale, float roll, int[] swap, bool loop)
        {
            const float Flat = 0.62f, NeckY = 1.485f, Hook0 = 0.13f;
            Func<O3, O3> f = p =>
            {
                p.z *= Flat;
                p = TurnZ((p - new O3(0f, NeckY + Hook0, 0f)) * scale, roll);
                return TurnY(p, yaw) + place;
            };
            foreach (OTri t in _worn)
            {
                if (t.part > OPart.SleeveL) continue;
                Func<O3, O3> pose = p => p;
                if (t.part == OPart.Hood)
                    pose = p => { O3 at = new O3(0f, 1.455f, -0.085f); O3 d = TurnX(p - at, -78f); return at + new O3(d.x * 0.94f, d.y * 0.62f, d.z * 0.80f); };
                else if (t.part != OPart.Coat)
                {
                    float s = t.part == OPart.SleeveR ? 1f : -1f;
                    O3 at = new O3(s * Shoulder.x, Shoulder.y, Shoulder.z);
                    pose = p => at + TurnZ(p - at, -9f * s);
                }
                _out.Add(Moved(Moved(t, pose, null), f, swap));
            }
            // the neck: dark inside, and the hanger's shoulders
            Ring neck = Make(new O3(0f, 1.488f, 0f), X, Z, 0.100f, 0.083f, 0.114f, 16, None);
            Cap(neck, new O3(0f, 1.0f, 0f), Dark);
            if (loop)
            {
                Thong(new List<O3> { new O3(-0.045f, 1.47f, 0f), new O3(-0.028f, NeckY + Hook0 - 0.03f, 0f), new O3(0f, NeckY + Hook0 + 0.012f, 0f), new O3(0.028f, NeckY + Hook0 - 0.03f, 0f), new O3(0.045f, 1.47f, 0f) }, 0.007f, Dark, None);
                Drop(f);
                return;
            }
            var bar = new List<Ring>();
            for (int i = -2; i <= 2; i++) bar.Add(Make(new O3(i * 0.046f, 1.500f - 0.006f * i * i, 0f), Z, Y, 0.020f, 0.012f, 0.012f, 6, None));
            Loft(bar, (k, i) => Wood, true, true);
            Hook(1.50f, NeckY + Hook0);
            Drop(f);
        }

        private static void HangTrousers(float x, float yaw)
        {
            const float Waist = 0.955f, Hook0 = 0.10f;
            Func<O3, O3> f = p => { p.z = (p.z + 0.02f) * 0.55f; return TurnY(p - new O3(0f, Waist + Hook0, 0f), yaw) + new O3(x, RailY, RailZ); };
            foreach (OTri t in _worn) if (t.part == OPart.Trousers) _out.Add(Moved(t, f, new[] { White, Pale, Pale, Hide }));
            var bar = new List<Ring>();
            for (int i = -1; i <= 1; i += 2) bar.Add(Make(new O3(i * 0.15f, Waist + 0.008f, -0.02f), Z, Y, 0.040f, 0.018f, 0.018f, 6, None));
            Loft(bar, (k, i) => Wood, true, true);
            Hook(Waist + 0.01f, Waist + Hook0);
            Drop(f);
        }

        // ------------------------------------------------------------ on the shelf

        // a boot pair on its soles, the toes to the customers, one a little ahead of the other
        private static void Boots(O3 at, float yaw, int[] swap)
        {
            foreach (OPart part in new[] { OPart.BootR, OPart.BootL })
            {
                float s = part == OPart.BootR ? 1f : -1f, own = s * 5f + (s > 0f ? 4f : 0f), ahead = s > 0f ? 0.015f : -0.015f;
                Func<O3, O3> f = p => TurnY(TurnY(new O3(p.x - s * 0.114f, p.y + 0.002f, p.z - 0.01f), own) + new O3(s * 0.082f, 0f, ahead), yaw) + at;
                foreach (OTri t in _worn) if (t.part == part) _out.Add(Moved(t, f, swap));
                Ring top = Make(new O3(s * 0.114f, 0.392f, -0.032f), X, Z, 0.080f, 0.076f, 0.076f, 14, None);
                Cap(top, new O3(s * 0.114f, 0f, 0f), Dark);
                Drop(f);
            }
        }

        // two mittens lying flat, the second half on the first
        private static void Mittens(O3 at, float yaw, int[] swap)
        {
            O3 d = (new O3(0.4400f, 0.6400f, -0.0250f) - Hand).Unit;
            float tilt = (float)(Math.Atan2(d.x, -d.y) * 180.0 / Math.PI);
            for (int i = 0; i < 2; i++)
            {
                int k = i;
                Func<O3, O3> f = p =>
                {
                    O3 q = TurnZ(p - Hand, -tilt);                    // the hand straight down: length -y, thickness x, width z
                    q = new O3(-q.y - 0.08f, q.x * 0.72f, q.z);        // laid down: length x, thickness y
                    q = TurnZ(q, k == 0 ? 0f : 7f);
                    return TurnY(q, yaw + (k == 0 ? -8f : 19f)) + at + new O3(k * 0.05f, 0.041f + k * 0.062f, -k * 0.02f);
                };
                foreach (OTri t in _worn) if (t.part == OPart.MittenR) _out.Add(Moved(t, f, swap));
            }
        }

        // A roll along x, its middle at 0: a soft, slightly uneven tube, the spiral to be seen at both ends, the loose edge as a lip.
        private static void Roll(float r, float len, int color, int endColor)
        {
            const int N = 14;
            var wob = new float[N];
            for (int i = 0; i < N; i++) wob[i] = 0.97f + 0.06f * Rnd();
            var rings = new List<Ring>();
            float[] at = { -0.5f, -0.47f, -0.22f, 0.05f, 0.27f, 0.47f, 0.5f };
            foreach (float q in at)
            {
                float k = Math.Abs(q) > 0.49f ? 0.93f : 0.985f + 0.03f * Rnd();
                Ring g = Make(new O3(q * len, 0f, 0f), Z, Y, r * k, r * k, r * k, N, None);
                for (int i = 0; i < N; i++) g.p[i] = O3.Lerp(g.mid, g.p[i], wob[i]);
                rings.Add(g);
            }
            Loft(rings, (k, i) => color, false, false);
            foreach (int s in new[] { -1, 1 })
            {
                Ring e = rings[s < 0 ? 0 : rings.Count - 1];
                O3 inside = new O3(0f, 0f, 0f);
                const int Bands = 5;
                for (int b = 0; b < Bands; b++)
                    for (int i = 0; i < N; i++)
                    {
                        // the spiral: each turn begins a little further in
                        Func<int, int, O3> p = (bb, ii) => O3.Lerp(e.p[ii % N], e.mid, Math.Min(1f, (bb + (bb == 0 ? 0f : ii / (float)N)) / Bands));
                        int c = b % 2 == 0 ? endColor : Dark, sh = 1 + (i & 1);
                        Tri(p(b, i), p(b, i + 1), p(b + 1, i + 1), None, None, None, inside, c, sh);
                        Tri(p(b, i), p(b + 1, i + 1), p(b + 1, i), None, None, None, inside, c, sh);
                    }
            }
            // the loose edge, a flat strip lying on the front
            var lip = new List<Ring>();
            foreach (float q in new[] { -0.485f, 0f, 0.485f })
                lip.Add(Make(new O3(q * len, r * 0.55f + 0.004f * Rnd(), r * 0.84f), new O3(0f, 0.84f, -0.55f), new O3(0f, 0.55f, 0.84f), r * 0.30f, 0.010f, 0.010f, 6, None));
            Loft(lip, (k, i) => color, true, true);
        }

        private static void Twine(float x, float r)
        {
            Ring g = Make(new O3(x, 0f, 0f), Z, Y, r * 1.035f, r * 1.035f, r * 1.035f, 14, None);
            var line = new List<O3>(g.p); line.Add(g.p[0]);
            Thong(line, 0.006f, Rope, None);
        }

        private static void TiedRoll(O3 at, float yaw, float r, float len, int color)
        {
            Roll(r, len, color, color);
            Twine(-len * (0.20f + 0.06f * Rnd()), r); Twine(len * (0.20f + 0.06f * Rnd()), r);
            Drop(p => TurnY(p, yaw) + at);
        }

        // a rolled fur: hide outside, the hair standing out at both ends
        private static void FurRoll(O3 at, float yaw, float tip, float r, float len, int color, int fur)
        {
            Roll(r, len, color, fur);
            foreach (int s in new[] { -1, 1 })
            {
                Ring g = Make(new O3(s * (len * 0.5f - 0.012f), 0f, 0f), Z, Y, r * 0.90f, r * 0.90f, r * 0.90f, 18, None);
                Fur(g.p, g.mid, X * s, 0.012f, 0.022f, new[] { 35f, 80f }, new[] { fur, White }, None);
            }
            Twine(0.03f * (Rnd() - 0.5f), r);
            Drop(p => TurnY(TurnZ(p, tip), yaw) + at);
        }

        // a roll on its end; lean = degrees, the top towards -x; back = the top towards +z
        private static void StandingRoll(O3 at, float lean, float back, float r, float len, int color, bool fur)
        {
            Roll(r, len, color, fur ? Ruff2 : color);
            if (fur)
            {
                Ring g = Make(new O3(len * 0.5f - 0.012f, 0f, 0f), Z, Y, r * 0.90f, r * 0.90f, r * 0.90f, 18, None);
                Fur(g.p, g.mid, X, 0.012f, 0.024f, new[] { 35f, 80f }, new[] { Ruff2, White }, None);
            }
            Twine(len * 0.22f, r); Twine(-len * 0.2f, r);
            Drop(p => TurnX(TurnZ(TurnZ(p, 90f) + new O3(0f, len * 0.5f, 0f), lean), back) + at);
        }

        // Folded clothes on each other, the round fold to the customers. Every piece has its own size, turn and thickness.
        private static void FoldedPile(O3 at, float w, float d, float yaw, float thick, params int[] colors)
        {
            float y = 0f;
            foreach (int color in colors)
            {
                float h = thick * (0.85f + 0.35f * Rnd()), ww = w * (0.90f + 0.10f * Rnd()), dd = d * (0.92f + 0.08f * Rnd());
                float turn = yaw + (Rnd() - 0.5f) * 7f, dx = (Rnd() - 0.5f) * 0.025f, dz = (Rnd() - 0.5f) * 0.02f, y0 = y;
                for (int half = 0; half < 2; half++)      // the two layers of the fold, the upper one set back a little
                {
                    float hh = h * 0.5f, set = half * 0.008f;
                    var rings = new List<Ring>();
                    foreach (float q in new[] { -0.5f, -0.46f, -0.15f, 0.18f, 0.46f, 0.5f })
                    {
                        float k = Math.Abs(q) > 0.49f ? 0.55f : 1f, sag = (Rnd() - 0.5f) * 0.004f;
                        // a flat section with a round front
                        float t = hh * 0.5f * k, f = dd * 0.5f - set, b = -dd * 0.5f + set;
                        O3 m = new O3(q * ww, hh * (half + 0.5f) + (half == 1 ? sag : 0f), 0f);
                        rings.Add(new Ring { mid = m, w = None, p = new[] { m + new O3(0f, -t, b), m + new O3(0f, -t, f - 0.018f), m + new O3(0f, -t * 0.5f, f - 0.004f), m + new O3(0f, t * 0.5f, f - 0.004f), m + new O3(0f, t, f - 0.018f), m + new O3(0f, t, 0f), m + new O3(0f, t, b) } });
                    }
                    Loft(rings, (k, i) => color, true, true);
                }
                Drop(p => TurnY(TurnY(p, turn) + new O3(dx, y0, dz), 0f) + at);
                y += h;
            }
        }
    }
}
