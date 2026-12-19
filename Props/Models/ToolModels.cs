using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  Old hand-forged tools as decoration: pickaxe, digging shovel, wooden snow shovel. Pure C#, no Unity: the game and
    //  the offline picture (tools\BuildingCheck "tools" -> rajzok\szerszamok.png) use the same triangles.
    //  Frame: the tool stands upright on its head / blade: y = up along the handle, the lowest point at y 0,
    //  x = across the head / blade, z = the front (the hollow side of a blade), the handle's axis at x = z = 0.
    //  Materials: timber, iron. Placing code leans, lays or hangs the whole model.
    // ==========================================================================================
    internal static class ToolModels
    {
        public const double PickLen = 0.90, ShovelLen = 1.15, SnowLen = 1.30;

        // ---------------------------------------------------------------- pickaxe

        public static List<BoatTri> Pickaxe()
        {
            var m = new WhaleBoatModel.Mesh();

            // the oval wooden handle: thick in the eye, slim in the middle, a swelling at the hand end
            Handle(m, new[] { 0.000, 0.085, 0.30, 0.62, 0.84, 0.885, PickLen },
                      new[] { 0.024, 0.026, 0.020, 0.018, 0.021, 0.025, 0.019 },
                      new[] { 0.017, 0.018, 0.015, 0.0135, 0.016, 0.018, 0.014 });

            // the arched iron head: a long point to +x, a flat chisel to -x, the tips bent towards the hand end
            double[] xs = { -0.275, -0.255, -0.20, -0.12, -0.045, 0.045, 0.12, 0.20, 0.25, 0.285 };
            double[] hy = { 0.0035, 0.008, 0.013, 0.018, 0.028, 0.028, 0.019, 0.014, 0.009, 0.002 };
            double[] hz = { 0.036, 0.034, 0.024, 0.018, 0.026, 0.026, 0.018, 0.012, 0.008, 0.002 };
            var rings = new V3[xs.Length][];
            for (int i = 0; i < xs.Length; i++)
            {
                double x = xs[i];
                V3 c = new V3(x, 0.045 + 0.95 * x * x, 0);
                V3 up = new V3(-1.9 * x, 1, 0).Norm;
                rings[i] = new[] { c - up * hy[i] - V3.Z * hz[i], c + up * hy[i] - V3.Z * hz[i], c + up * hy[i] + V3.Z * hz[i], c - up * hy[i] + V3.Z * hz[i] };
            }
            Loft(m, "iron", rings);

            // the collar above the eye, and the wedge in the handle's end below it
            Handle(m, "iron", new[] { 0.070, 0.098 }, new[] { 0.031, 0.029 }, new[] { 0.023, 0.021 });
            m.Box("iron", new V3(0, 0.002, 0), V3.X, V3.Y, V3.Z, 0.016, 0.002, 0.004);
            return m.T;
        }

        // ---------------------------------------------------------------- digging shovel

        public static List<BoatTri> Shovel()
        {
            var m = new WhaleBoatModel.Mesh();
            const double BladeH = 0.29, Half = 0.12, Th = 0.006;

            // the dished iron blade with a rounded cutting edge
            Sheet(m, "iron", 10, 8, Th, (u, v) =>
            {
                double w = v < 0.35 ? Half * (0.45 + 0.55 * Math.Sin(v / 0.35 * Math.PI / 2)) : Half - 0.006 * (v - 0.35);
                double tip = 0.035 * u * u * Math.Max(0, 1 - v / 0.35);                 // the edge rounds up at the corners
                return new V3(u * w, v * BladeH + tip, 0.034 * u * u - 0.012 * v);
            });
            // the turned step along the shoulders (where a boot pushes)
            foreach (int s in new[] { -1, 1 })
                m.Beam("iron", new V3(s * 0.026, BladeH, 0.004), new V3(s * 0.118, BladeH, 0.026), 0.020, 0.008, V3.Y);
            // the stiffening rib and the socket round the handle, with two rivets
            m.Rod("iron", new V3(0, 0.17, -0.006), new V3(0, 0.29, -0.010), 0.004, 0.020, 8);
            m.Rod("iron", new V3(0, 0.29, -0.010), new V3(0, 0.44, 0), 0.026, 0.021, 10);
            foreach (double y in new[] { 0.34, 0.40 })
                m.Box("iron", new V3(0, y, 0.022), V3.X, V3.Y, V3.Z, 0.006, 0.006, 0.004);

            Handle(m, new[] { 0.40, 0.55, 0.95, ShovelLen - 0.03 },
                      new[] { 0.019, 0.019, 0.017, 0.019 },
                      new[] { 0.019, 0.018, 0.016, 0.018 });
            TGrip(m, ShovelLen - 0.018, 0.075);
            return m.T;
        }

        // ---------------------------------------------------------------- wooden snow shovel

        public static List<BoatTri> SnowShovel()
        {
            var m = new WhaleBoatModel.Mesh();
            const double BladeH = 0.36, Half = 0.21, Gap = 0.004;
            const int Boards = 4;

            // four boards side by side, each a little hollow, thinning towards the edge
            for (int b = 0; b < Boards; b++)
            {
                double x0 = -Half + 2 * Half * b / Boards + Gap / 2, x1 = -Half + 2 * Half * (b + 1) / Boards - Gap / 2;
                Sheet(m, "timber", 3, 5, 0.014, (u, v) =>
                {
                    double x = x0 + (x1 - x0) * (u + 1) / 2, q = x / Half;
                    double z = 0.030 * q * q + 0.028 * (1 - v) * (1 - v);                // hollow across, the lip bent forward
                    return new V3(x, 0.012 + v * (BladeH - 0.012), z);
                });
            }
            // the iron wearing strip on the edge
            Sheet(m, "iron", 8, 1, 0.019, (u, v) => new V3(u * Half, v * 0.035, 0.030 * u * u + 0.028 - 0.005 * v));
            // the raised back board at the top, a batten behind the boards, the block that holds the handle
            Sheet(m, "timber", 8, 1, 0.022, (u, v) => new V3(u * Half, BladeH - 0.01 + v * 0.06, 0.030 * u * u + 0.012 * v));
            m.Beam("timber", new V3(-0.19, 0.23, -0.004), new V3(0.19, 0.23, -0.004), 0.018, 0.045, V3.Y);
            m.Rod("timber", new V3(0, 0.15, -0.012), new V3(0, 0.46, -0.028), 0.022, 0.024, 8);
            foreach (double x in new[] { -0.155, -0.05, 0.05, 0.155 })
                m.Box("iron", new V3(x, 0.23, 0.030 * x * x / (Half * Half) + 0.018), V3.X, V3.Y, V3.Z, 0.006, 0.006, 0.004);

            m.Rod("timber", new V3(0, 0.40, -0.027), new V3(0, SnowLen - 0.03, 0), 0.020, 0.018, 8);
            TGrip(m, SnowLen - 0.018, 0.08);
            return m.T;
        }

        // ---------------------------------------------------------------- parts

        private static void TGrip(WhaleBoatModel.Mesh m, double y, double half)
        {
            m.Rod("timber", new V3(-half, y, 0), new V3(0, y, 0), 0.015, 0.018, 8);
            m.Rod("timber", new V3(0, y, 0), new V3(half, y, 0), 0.018, 0.015, 8);
        }

        // an oval shaft along y: half widths rx (along x) and rz at the heights ys
        private static void Handle(WhaleBoatModel.Mesh m, double[] ys, double[] rx, double[] rz) { Handle(m, "timber", ys, rx, rz); }

        private static void Handle(WhaleBoatModel.Mesh m, string mat, double[] ys, double[] rx, double[] rz)
        {
            const int N = 10;
            var rings = new V3[ys.Length][];
            for (int k = 0; k < ys.Length; k++)
            {
                rings[k] = new V3[N];
                for (int i = 0; i < N; i++)
                {
                    double t = 2 * Math.PI * i / N;
                    rings[k][i] = new V3(rx[k] * Math.Cos(t), ys[k], rz[k] * Math.Sin(t));
                }
            }
            Loft(m, mat, rings);
        }

        // skins a row of convex cross sections (same point count), with both ends closed
        private static void Loft(WhaleBoatModel.Mesh m, string mat, V3[][] rings)
        {
            int n = rings[0].Length, last = rings.Length - 1;
            var mid = new V3[rings.Length];
            for (int k = 0; k <= last; k++)
            {
                foreach (V3 p in rings[k]) mid[k] = mid[k] + p;
                mid[k] = mid[k] / n;
            }
            for (int k = 0; k < last; k++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    V3 a = rings[k][i], b = rings[k][j], c = rings[k + 1][j], d = rings[k + 1][i];
                    m.Quad(mat, a, b, c, d, (a + b + c + d) / 4 - (mid[k] + mid[k + 1]) / 2);
                }
            for (int i = 0; i < n; i++)
            {
                m.Tri(mat, mid[0], rings[0][i], rings[0][(i + 1) % n], mid[0] - mid[1]);
                m.Tri(mat, mid[last], rings[last][i], rings[last][(i + 1) % n], mid[last] - mid[last - 1]);
            }
        }

        // a thin curved plate: at(u -1..1 across, v 0..1 up) is its middle surface, t its thickness along z
        private static void Sheet(WhaleBoatModel.Mesh m, string mat, int nu, int nv, double t, Func<double, double, V3> at)
        {
            V3 h = V3.Z * (t / 2);
            for (int i = 0; i < nu; i++)
                for (int k = 0; k < nv; k++)
                {
                    double u0 = -1 + 2.0 * i / nu, u1 = -1 + 2.0 * (i + 1) / nu, v0 = (double)k / nv, v1 = (double)(k + 1) / nv;
                    V3 a = at(u0, v0), b = at(u1, v0), c = at(u1, v1), d = at(u0, v1);
                    m.Quad(mat, a + h, b + h, c + h, d + h, V3.Z);
                    m.Quad(mat, a - h, b - h, c - h, d - h, -V3.Z);
                    if (k == 0) m.Quad(mat, a - h, b - h, b + h, a + h, -V3.Y);
                    if (k == nv - 1) m.Quad(mat, d - h, c - h, c + h, d + h, V3.Y);
                    if (i == 0) m.Quad(mat, a - h, d - h, d + h, a + h, -V3.X);
                    if (i == nu - 1) m.Quad(mat, b - h, c - h, c + h, b + h, V3.X);
                }
        }
    }
}
