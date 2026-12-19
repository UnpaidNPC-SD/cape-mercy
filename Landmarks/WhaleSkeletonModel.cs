using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  A whale skeleton half sunk in the snow, about 16 m long (the user: "a whale skeleton at the F9 point"). Pure C#, no
    //  Unity. Frame: the snout points to -x, the tail to +x, the middle of the rib cage stands at x = z = 0; "ground" gives
    //  the ground height under (x, z) relative to the model's origin. Material: bone.
    // ==========================================================================================
    internal static class WhaleSkeletonModel
    {
        const int Sides = 8;

        public static List<BoatTri> Build(Func<double, double, double> ground, int seed)
        {
            var m = new WhaleBoatModel.Mesh();
            var rnd = new Random(seed);
            Func<double, double> jit = a => (rnd.NextDouble() * 2 - 1) * a;
            Func<double, double, double, V3> at = (x, y, z) => new V3(x, ground(x, z) + y, z);

            // --- skull: the long flat upper jaw, then the broad brain case
            Tube(m, new[] { at(-7.6, 0.12, 0), at(-6.6, 0.40, 0), at(-5.5, 0.72, 0), at(-4.8, 1.05, 0), at(-4.35, 1.25, 0), at(-3.95, 1.30, 0) },
                    new[] { 0.10, 0.28, 0.46, 0.95, 0.85, 0.35 }, new[] { 0.06, 0.10, 0.16, 0.34, 0.42, 0.25 });
            // --- the two lower jaws, bowed outwards, lying in the snow
            foreach (int s in new[] { -1, 1 })
                Tube(m, new[] { at(-4.3, 0.85, s * 0.95), at(-5.0, 0.42, s * 1.42), at(-5.9, 0.20, s * 1.35), at(-6.8, 0.10, s * 0.85), at(-7.7, 0.04, s * 0.14) },
                        new[] { 0.19, 0.17, 0.15, 0.12, 0.07 }, null);

            // --- backbone: height of the vertebrae above the ground along x
            double[] sx = { -3.9, -2.2, -0.5, 1.0, 3.0, 4.8, 6.4, 8.5 };
            double[] sy = { 1.45, 2.55, 2.95, 2.85, 2.00, 1.05, 0.35, -0.04 };
            for (double x = -3.75; x < 8.5; )
            {
                double k = Math.Max(0, Math.Min(1, (x - 1.0) / 7.5));      // 0 in the chest .. 1 at the tail's end
                double r = 0.27 - 0.21 * k, len = 0.34 - 0.18 * k;
                double y = Lerp(sx, sy, x), y1 = Lerp(sx, sy, x + len);
                V3 a = at(x, y, jit(0.03)), b = at(x + len, y1, jit(0.03)), c = (a + b) / 2;
                Tube(m, new[] { a, b }, new[] { r, r }, null);
                if (k < 0.7)
                {
                    double h = 0.55 * (1 - k);
                    Tube(m, new[] { c + V3.Y * (r * 0.6), c + new V3(0.16 + jit(0.05), r + h, jit(0.04)) }, new[] { 0.09, 0.04 }, null);
                    foreach (int s in new[] { -1, 1 })
                        Tube(m, new[] { c + V3.Z * (s * r * 0.6), c + new V3(0.05, -0.05 + jit(0.04), s * (r + 0.30 * (1 - k))) }, new[] { 0.07, 0.035 }, null);
                }
                x += len + 0.11 - 0.06 * k;
            }

            // --- eight pairs of ribs: out from the backbone and down into the snow; one is broken off
            double[] half = { 1.35, 1.75, 2.00, 2.15, 2.10, 1.95, 1.65, 1.30 };
            for (int i = 0; i < 8; i++)
            {
                double x = -3.15 + 0.86 * i, y = Lerp(sx, sy, x);
                foreach (int s in new[] { -1, 1 })
                {
                    double w = half[i] + jit(0.12), lean = 0.30 + jit(0.10);
                    V3 p0 = at(x, y - 0.05, s * 0.18), p1 = at(x + 0.05, y * 1.08, s * w * 1.35), p2 = at(x + lean, -0.25, s * w * 0.92);
                    bool broken = i == 5 && s < 0;
                    int n = 12, last = broken ? 5 : n;
                    var pts = new V3[last + 1]; var rad = new double[last + 1];
                    for (int j = 0; j <= last; j++)
                    {
                        double t = (double)j / n;
                        pts[j] = p0 * ((1 - t) * (1 - t)) + p1 * (2 * t * (1 - t)) + p2 * (t * t);
                        rad[j] = 0.12 - 0.065 * t;
                    }
                    Tube(m, pts, rad, null);
                    if (broken)                                             // the broken-off end, lying beside it
                        Tube(m, new[] { at(x - 0.3, 0.07, s * (w + 0.5)), at(x + 0.5, 0.09, s * (w + 0.95)), at(x + 1.4, 0.05, s * (w + 0.9)) },
                                new[] { 0.09, 0.075, 0.05 }, null);
                }
            }
            return m.T;
        }

        static double Lerp(double[] xs, double[] ys, double x)
        {
            if (x <= xs[0]) return ys[0];
            for (int i = 1; i < xs.Length; i++)
                if (x <= xs[i]) return ys[i - 1] + (ys[i] - ys[i - 1]) * (x - xs[i - 1]) / (xs[i] - xs[i - 1]);
            return ys[ys.Length - 1];
        }

        // a closed tube through the points; half width per point, and half height (null = round)
        static void Tube(WhaleBoatModel.Mesh m, V3[] p, double[] hw, double[] hh)
        {
            if (hh == null) hh = hw;
            int n = p.Length;
            var ring = new V3[n][]; var tg = new V3[n];
            for (int k = 0; k < n; k++)
            {
                tg[k] = (p[Math.Min(k + 1, n - 1)] - p[Math.Max(k - 1, 0)]).Norm;
                V3 side = V3.Cross(tg[k], Math.Abs(tg[k].y) < 0.95 ? V3.Y : V3.X).Norm, up = V3.Cross(side, tg[k]).Norm;
                ring[k] = new V3[Sides];
                for (int j = 0; j < Sides; j++)
                {
                    double a = 2 * Math.PI * j / Sides;
                    ring[k][j] = p[k] + side * (hw[k] * Math.Cos(a)) + up * (hh[k] * Math.Sin(a));
                }
            }
            for (int k = 0; k < n - 1; k++)
                for (int j = 0; j < Sides; j++)
                {
                    int j2 = (j + 1) % Sides;
                    V3 mid = (ring[k][j] + ring[k][j2] + ring[k + 1][j] + ring[k + 1][j2]) / 4 - (p[k] + p[k + 1]) / 2;
                    m.Quad("bone", ring[k][j], ring[k][j2], ring[k + 1][j2], ring[k + 1][j], mid);
                }
            for (int j = 0; j < Sides; j++)
            {
                int j2 = (j + 1) % Sides;
                m.Tri("bone", p[0], ring[0][j], ring[0][j2], -tg[0]);
                m.Tri("bone", p[n - 1], ring[n - 1][j], ring[n - 1][j2], tg[n - 1]);
            }
        }
    }
}
