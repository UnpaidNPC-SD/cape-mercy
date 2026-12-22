using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // The lantern workshop behind the market hall's light & oil counter (decoration, user 2026-12-22), placed by hand like the clothes
    // corner (InuitStallGeom.cs, same building blocks and hall frame). From the partition outwards (+x): a shelf of unequal bays, an oil
    // barrel lying on a cradle with a tap and a drip bucket, a bench with a lantern being mended, lanterns hanging from a pole, a stack
    // of split firewood with two crates before it. Timber = LampBoards(), game props = LampProps(), the rest = BuildLampStall().
    // tools\OutfitPreview "lamps" draws it (game props as boxes) and checks that nothing overlaps or leaves its shelf bay.
    internal static partial class InuitOutfitGeom
    {
        internal enum Pose { Stand, Flat, Barrel, Hang, Tail, Tray }     // Flat = on its thinnest side; Barrel = lying, its end to the customers; Hang = y is its top;
        // Tail = a fish hung by the tail, y = its top; Tray = a fish leaning on the one behind it, belly to the customers

        internal struct StallProp
        {
            internal string key, on; internal Pose pose; internal O3 at; internal float yaw;
            internal StallProp(string key, float x, float y, float z, float yaw, string on, Pose pose = Pose.Stand) { this.key = key; at = new O3(x, y, z); this.yaw = yaw; this.on = on; this.pose = pose; }
        }

        internal const float LsX0 = 3.2f, LsX1 = 4.85f;                                                      // the shelf
        internal const float BarX = 5.42f, BarY = 0.76f, BarZ = -4.22f;                                      // the barrel's middle
        internal const float BenchX0 = 6.03f, BenchX1 = 7.03f, BenchZ = -4.49f, BenchD = 0.56f, BenchH = 0.86f;
        internal const float PoleY = 2.28f, PoleZ = -4.46f;
        internal const float LogX0 = 7.22f, LogX1 = 8.70f, LogZ = -4.55f, LogH = 1.10f;
        internal static readonly float[] LsDivs = { 3.22f, 3.76f, 4.36f, 4.83f };

        internal static List<Board> LampBoards()
        {
            var b = new List<Board>();
            ShelfBoards(b, LsX0, LsX1, LsDivs);
            // the barrel's cradle: two bearers on feet, a chock either side
            foreach (float z in new[] { BarZ - 0.30f, BarZ + 0.30f })
            {
                b.Add(new Board(BarX, 0.25f, z, 0.90f, 0.10f, 0.10f));
                foreach (int s in new[] { -1, 1 })
                {
                    b.Add(new Board(BarX + s * 0.36f, 0.10f, z, 0.10f, 0.20f, 0.12f));
                    b.Add(new Board(BarX + s * 0.34f, 0.355f, z, 0.12f, 0.11f, 0.10f));
                }
            }
            // the bench
            float xm = (BenchX0 + BenchX1) * 0.5f, l = BenchX1 - BenchX0;
            b.Add(new Board(xm, BenchH - 0.03f, BenchZ, l, 0.06f, BenchD));
            foreach (int s in new[] { -1, 1 })
            {
                foreach (int q in new[] { -1, 1 }) b.Add(new Board(xm + s * (l * 0.5f - 0.07f), (BenchH - 0.06f) * 0.5f, BenchZ + q * (BenchD * 0.5f - 0.06f), 0.08f, BenchH - 0.06f, 0.08f));
                b.Add(new Board(xm + s * (l * 0.5f - 0.07f), BenchH - 0.12f, BenchZ, 0.05f, 0.10f, BenchD - 0.20f));
            }
            b.Add(new Board(xm, 0.22f, BenchZ, l - 0.08f, 0.04f, BenchD - 0.08f));
            // the pole of the hanging lanterns on two wall brackets
            b.Add(new Board(6.0f, PoleY, PoleZ, 2.0f, 0.05f, 0.05f));
            foreach (float x in new[] { 5.12f, 6.88f })
            {
                b.Add(new Board(x, PoleY - 0.05f, WallZ + 0.20f, 0.05f, 0.05f, 0.40f));
                b.Add(new Board(x, PoleY - 0.12f, WallZ + 0.02f, 0.07f, 0.26f, 0.04f));
            }
            // the firewood's runners and end posts
            foreach (int s in new[] { -1, 1 })
            {
                b.Add(new Board((LogX0 + LogX1) * 0.5f, 0.03f, LogZ + s * 0.13f, LogX1 - LogX0 + 0.10f, 0.06f, 0.07f));
                b.Add(new Board(s < 0 ? LogX0 - 0.03f : LogX1 + 0.03f, LogH * 0.5f + 0.03f, LogZ, 0.06f, LogH + 0.06f, 0.08f));
            }
            return b;
        }

        // the game's own props. on "shelf" = must stay inside one bay; "" = stands on the floor
        internal static List<StallProp> LampProps()
        {
            const string Oil = "lantern oil bottle", Small = "lantern m", Big = "lantern m big", Empty = "empty bottle";
            float y0 = ShLevels[0] + 0.015f, y1 = ShLevels[1] + 0.015f, y2 = ShLevels[2] + 0.015f, y3 = ShLevels[3] + 0.015f;
            return new List<StallProp>
            {
                // lanterns only on the top board, each bay different
                new StallProp(Big, 3.44f, y3, -4.53f, 180f, "shelf"),
                new StallProp(Small, 3.93f, y3, -4.60f, 180f, "shelf"), new StallProp(Small, 4.20f, y3, -4.50f, 90f, "shelf"),
                new StallProp(Oil, 4.68f, y3, -4.63f, 0f, "shelf"),
                // the full oil bottles: a close group of four, then two, then the last one
                new StallProp(Oil, 3.36f, y2, -4.65f, 0f, "shelf"), new StallProp(Oil, 3.58f, y2, -4.66f, 90f, "shelf"),
                new StallProp(Oil, 3.38f, y2, -4.42f, 180f, "shelf"), new StallProp(Oil, 3.62f, y2, -4.43f, 0f, "shelf"),
                new StallProp(Oil, 3.90f, y2, -4.61f, 0f, "shelf"), new StallProp(Oil, 4.12f, y2, -4.52f, 90f, "shelf"),
                new StallProp(Oil, 4.52f, y2, -4.45f, 0f, "shelf"),
                // the empties below, one fallen over, a bucket
                new StallProp(Empty, 3.38f, y1, -4.65f, 0f, "shelf"), new StallProp(Empty, 3.60f, y1, -4.42f, 180f, "shelf"),
                new StallProp(Empty, 4.08f, y1, -4.50f, 0f, "shelf", Pose.Flat),
                new StallProp("bucket", 4.60f, y1, -4.52f, 90f, "shelf"),
                // the lowest board: oakum for the rags and wicks; its narrow bay is empty but for one bottle
                new StallProp("oakum", 3.47f, y0, -4.54f, 0f, "shelf"),
                new StallProp(Empty, 4.55f, y0, -4.62f, 180f, "shelf"),
                // the barrel and what drips from its tap
                new StallProp("barrel water", BarX, BarY - 0.50f, BarZ, 0f, "cradle", Pose.Barrel),
                new StallProp("bucket", BarX, 0f, BarZ + 0.72f, 90f, ""),
                // the bench: a lantern on its side, one waiting, a bottle; under it two bottles and a bucket
                new StallProp(Small, 6.31f, BenchH, -4.36f, 0f, "bench", Pose.Flat),
                new StallProp(Big, 6.81f, BenchH, -4.58f, 180f, "bench"),
                new StallProp(Oil, 6.24f, BenchH, -4.65f, 0f, "bench"),
                new StallProp(Oil, 6.30f, 0.24f, -4.58f, 0f, "bench"), new StallProp(Empty, 6.53f, 0.24f, -4.50f, 0f, "bench"),
                // the hanging ones, each at its own height
                new StallProp(Big, 5.36f, 2.16f, PoleZ, 180f, "hang", Pose.Hang),
                new StallProp(Small, 6.12f, 1.99f, PoleZ, 180f, "hang", Pose.Hang),
                new StallProp(Big, 6.58f, 2.10f, PoleZ, 180f, "hang", Pose.Hang),
                // two crates of firewood before the stack
                new StallProp("crate of firewood", 8.40f, 0f, -3.70f, 90f, ""),
                new StallProp("crate of firewood", 8.38f, 0.46f, -3.74f, 90f, "crate"),
            };
        }

        internal static List<OTri> BuildLampStall()
        {
            _out = new List<OTri>(); _t = new List<OTri>(); _seed = 97; _part = OPart.Coat;
            Tap(new O3(BarX, BarY - 0.27f, BarZ + 0.50f));

            // the cords of the hanging lanterns
            foreach (StallProp p in LampProps())
                if (p.pose == Pose.Hang)
                {
                    Ring g = Make(new O3(p.at.x, PoleY, PoleZ), Y, Z, 0.034f, 0.034f, 0.034f, 10, None);
                    var line = new List<O3>(g.p); line.Add(g.p[0]);
                    Thong(line, 0.007f, Rope, None);
                    Thong(new List<O3> { new O3(p.at.x, PoleY - 0.03f, PoleZ), new O3(p.at.x, p.at.y - 0.015f, PoleZ) }, 0.006f, Rope, None);
                }
            Drop(p => p);

            // on the bench: a tin funnel upside down, a coil of wick, a rag
            Loft(new List<Ring>
            {
                Level(0f, 0.070f), Level(0.012f, 0.070f), Level(0.075f, 0.016f), Level(0.135f, 0.010f)
            }, (k, i) => Tin, true, true);
            Drop(p => p + new O3(6.68f, BenchH, -4.31f));
            foreach (float r in new[] { 0.052f, 0.036f, 0.020f })
            {
                Ring g = Make(new O3(0f, 0.009f + (0.052f - r) * 0.25f, 0f), X, Z, r, r, r, 12, None);
                var line = new List<O3>(g.p); line.Add(g.p[0]);
                Thong(line, 0.0095f, Cream, None);
            }
            Drop(p => p + new O3(6.90f, BenchH, -4.31f));
            FoldedPile(new O3(6.49f, BenchH, -4.66f), 0.17f, 0.18f, 16f, 0.024f, WoolBlue);
            // rags on the lowest shelf
            FoldedPile(new O3(4.03f, ShLevels[0] + 0.015f, -4.55f), 0.36f, 0.32f, -6f, 0.040f, Cream, WoolGreen, Cream, WoolOchre);

            // ---- the firewood: rows of split pieces, no two alike, the top row not full; a few have come down
            float y = 0.06f; int row = 0;
            while (y < LogH - 0.06f)
            {
                float h = 0.082f + 0.022f * Rnd(), x = LogX0 + 0.004f, end = LogX1 - 0.004f;
                bool last = y + h + 0.10f >= LogH;
                if (last) { x += 0.16f; end -= 0.52f; }
                while (x < end - 0.05f)
                {
                    float w = 0.085f + 0.065f * Rnd();
                    if (end - x - w < 0.07f) w = end - x;
                    if (w > 0.17f) w *= 0.5f;
                    float lx = x + w * 0.5f, ly = y, push = (Rnd() - 0.5f) * 0.05f;
                    Log(w - 0.004f, h - 0.002f, 0.42f, Rnd() < 0.5f);
                    Drop(p => p + new O3(lx, ly, LogZ + push));
                    x += w;
                }
                y += h; row++;
            }
            Log(0.12f, 0.09f, 0.42f); Drop(p => TurnY(p, 63f) + new O3(7.52f, 0f, -4.02f));
            Log(0.10f, 0.085f, 0.40f); Drop(p => TurnY(p, 18f) + new O3(7.86f, 0f, -3.93f));
            Log(0.11f, 0.08f, 0.42f); Drop(p => TurnY(TurnX(p, 0f), 100f) + new O3(7.30f, 0f, -3.72f));

            List<OTri> r2 = _out; _t = null; _out = null;
            return r2;
        }

        private static Ring Level(float y, float r) { return Make(new O3(0f, y, 0f), X, Z, r, r, r, 12, None); }

        // a split piece along z, standing on y = 0 (over = turned upside down): a rough five-sided section, bark on its back, pale ends
        private static void Log(float w, float h, float len, bool over = false)
        {
            float j = 0.55f + 0.45f * Rnd(), j2 = 0.55f + 0.45f * Rnd(), k = 0.12f + 0.76f * Rnd(), in0 = 0.16f * Rnd(), in1 = 0.16f * Rnd();
            int bark = Rnd() < 0.55f ? 2 + (int)(Rnd() * 1.99f) : Rnd() < 0.5f ? 1 : 9;
            var rings = new List<Ring>();
            foreach (float z in new[] { -0.5f, 0.5f })
            {
                float e = 0.96f + 0.04f * Rnd();
                Func<float, float, O3> p = (px, py) => new O3((px - 0.5f) * w * e, (over ? 1f - py : py) * h, z * len);
                rings.Add(new Ring { mid = p(0.5f, 0.45f), w = None, p = new[] { p(in0, 0f), p(1f - in1, 0f), p(1f, 0.92f * j), p(k, 1f), p(0f, 0.92f * j2) } });
            }
            Loft(rings, (q, i) => i == bark ? Bark : Split, false, false);
            Cap(rings[0], rings[1].mid, Split); Cap(rings[1], rings[0].mid, Split);
        }

        // a wooden tap in the barrel's end; at = where it goes in
        private static void Tap(O3 at)
        {
            Func<float, float, Ring> along = (z, r) => Make(new O3(0f, 0f, z), X, Y, r, r, r, 8, None);
            Loft(new List<Ring> { along(-0.08f, 0.026f), along(0.05f, 0.030f), along(0.06f, 0.022f), along(0.17f, 0.022f), along(0.18f, 0.018f) }, (k, i) => Wood, true, true);
            Func<float, float, Ring> up = (y, r) => Make(new O3(0f, y, 0.115f), X, Z, r, r, r, 8, None);
            Loft(new List<Ring> { up(0.015f, 0.013f), up(0.065f, 0.013f) }, (k, i) => Wood, true, true);             // the key
            Loft(new List<Ring> { Make(new O3(-0.045f, 0.072f, 0.115f), Y, Z, 0.011f, 0.011f, 0.011f, 6, None), Make(new O3(0.045f, 0.072f, 0.115f), Y, Z, 0.011f, 0.011f, 0.011f, 6, None) }, (k, i) => Wood, true, true);
            Loft(new List<Ring> { Make(new O3(0f, -0.055f, 0.155f), X, Z, 0.012f, 0.012f, 0.012f, 8, None), Make(new O3(0f, 0f, 0.155f), X, Z, 0.013f, 0.013f, 0.013f, 8, None) }, (k, i) => Wood, true, true);   // the spout
            Drop(p => p + at);
        }
    }
}
