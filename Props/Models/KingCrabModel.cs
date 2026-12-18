using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  A red king crab (the user: "a crab model too, e.g. a king crab"). Pure C#, no Unity: the game
    //  (TradeHouse.SmallModels.cs) and the offline picture (tools\BuildingCheck "kingcrab" -> rajzok\kiralyrak.png)
    //  use the same triangles.
    //  A big male at rest: spiny carapace ~24 cm wide (rounded, narrower at the front, two swollen gill regions, a
    //  pointed rostrum), eyes on short stalks, three pairs of long walking legs spread out and bent down to the ground,
    //  the two claws folded in front (the right one bigger, as in the real crab). Leg span ~1.1 m. Dark red above,
    //  cream below, lighter orange spine tips, dark claw and leg tips.
    //  Frame: x = forward, y = up, z = to its left; the lowest leg tip touches y 0, the body's middle at x = z = 0.
    //  Scale: 1 = this size (Build(scale) multiplies everything).
    //  Materials: shell, belly, spine, tip, eye.
    // ==========================================================================================
    internal static class KingCrabModel
    {
        const double RX = 0.105, RZ = 0.12, RYT = 0.055, RYB = 0.035;   // carapace half sizes: length, width, top, bottom
        const double BodyY = 0.13;                                      // the body's middle over the ground (before the fit)

        // the carapace surface: u = angle round (0 = forward, + = to the left), v = -pi/2 (bottom) .. pi/2 (top)
        static V3 Shell(double u, double v)
        {
            double cu = Math.Cos(u), su = Math.Sin(u), cv = Math.Cos(v), sv = Math.Sin(v);
            // narrower at the front, broadest a little behind the middle
            double wide = 1 - 0.20 * Math.Max(0, cu) * Math.Max(0, cu) + 0.04 * Math.Max(0, -cu);
            double rx = RX * (1 + 0.06 * Math.Max(0, -cu)), rz = RZ * wide;
            double x = rx * cu * cv, z = rz * su * cv;
            double y = sv >= 0 ? RYT * sv : RYB * sv;
            if (sv > 0)
            {
                // the swollen gill (branchial) regions left and right, the gastric hump in front, a groove between
                double bump = Gauss(x + 0.02, Math.Abs(z) - 0.055, 0.045) * 0.018 + Gauss(x - 0.035, z, 0.03) * 0.012
                            - Gauss(x - 0.005, Math.Abs(z) - 0.022, 0.012) * 0.006;
                y += bump * Math.Pow(sv, 0.6);
            }
            // the edge a little sharper (a rim)
            y *= 1 - 0.18 * Math.Pow(cv, 8);
            return new V3(x, BodyY + y, z);
        }

        static double Gauss(double dx, double dz, double s) { return Math.Exp(-(dx * dx + dz * dz) / (s * s)); }

        public static List<BoatTri> Build(double scale)
        {
            var m = new WhaleBoatModel.Mesh();
            Carapace(m);
            Eyes(m);
            // three walking legs a side: where they leave the body, the heading (from forward, + = outwards to the left)
            double[] lx = { 0.035, -0.005, -0.045 };
            double[] head = { 62, 96, 128 };
            double[] spread = { 1.0, 1.05, 0.98 };
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 3; k++)
                {
                    double zz = side * RZ * (0.86 - 0.05 * k);
                    Leg(m, new V3(lx[k], BodyY - 0.018, zz), head[k] + (side < 0 ? 3 : -2) * (k - 1), side, spread[k], k * 7 + (side + 1));
                }
            Claw(m, 1, 0.82);    // its left, the smaller one
            Claw(m, -1, 1.0);    // its right, the big one
            // fit: the lowest point to y 0, then scale
            double min = double.MaxValue;
            foreach (BoatTri t in m.T) min = Math.Min(min, Math.Min(t.A.y, Math.Min(t.B.y, t.C.y)));
            foreach (BoatTri t in m.T)
            {
                t.A = new V3(t.A.x, t.A.y - min, t.A.z) * scale;
                t.B = new V3(t.B.x, t.B.y - min, t.B.z) * scale;
                t.C = new V3(t.C.x, t.C.y - min, t.C.z) * scale;
            }
            return m.T;
        }

        static void Carapace(WhaleBoatModel.Mesh m)
        {
            const int NU = 36, NV = 14;
            V3 c = new V3(0, BodyY, 0);
            for (int i = 0; i < NU; i++)
                for (int j = 0; j < NV; j++)
                {
                    double u0 = 2 * Math.PI * i / NU, u1 = 2 * Math.PI * (i + 1) / NU;
                    double v0 = -Math.PI / 2 + Math.PI * j / NV, v1 = -Math.PI / 2 + Math.PI * (j + 1) / NV;
                    V3 a = Shell(u0, v0), b = Shell(u1, v0), cc = Shell(u1, v1), d = Shell(u0, v1);
                    V3 mid = (a + b + cc + d) / 4;
                    string mat = (v0 + v1) / 2 < -0.05 ? "belly" : "shell";
                    m.Quad(mat, a, b, cc, d, mid - c);
                }
            // spines: on the top in rough rows, bigger along the rim and on the gill regions
            var rnd = new Random(7);
            for (int i = 0; i < 70; i++)
            {
                double u = 2 * Math.PI * rnd.NextDouble(), v = 0.15 + 1.2 * Math.Pow(rnd.NextDouble(), 0.8);
                bool rim = i < 22;
                if (rim) { u = 2 * Math.PI * i / 22 + 0.05; v = 0.12; }
                Spine(m, u, v, rim ? 0.017 : 0.008 + 0.008 * rnd.NextDouble(), rim ? 0.0055 : 0.004);
            }
            // the rostrum: a pointed beak forward with two small horns over the eyes
            V3 r0 = Shell(0, 0.35);
            m.Rod("shell", r0 - new V3(0.012, 0, 0), r0 + new V3(0.035, 0.012, 0), 0.008, 0.0015, 6);
            foreach (int s in new[] { -1, 1 })
                m.Rod("spine", r0 + new V3(0.01, 0.004, s * 0.008), r0 + new V3(0.03, 0.02, s * 0.016), 0.0035, 0.001, 5);
        }

        static void Spine(WhaleBoatModel.Mesh m, double u, double v, double len, double r)
        {
            V3 p = Shell(u, v);
            V3 n = V3.Cross(Shell(u + 0.01, v) - Shell(u - 0.01, v), Shell(u, v + 0.01) - Shell(u, v - 0.01)).Norm;
            if (V3.Dot(n, p - new V3(0, BodyY, 0)) < 0) n = -n;
            n = (n + V3.Y * 0.4).Norm;
            m.Rod("shell", p - n * 0.003, p + n * len * 0.55, r, r * 0.55, 5);
            m.Rod("spine", p + n * len * 0.55, p + n * len, r * 0.55, 0.0006, 5);
        }

        static void Eyes(WhaleBoatModel.Mesh m)
        {
            foreach (int s in new[] { -1, 1 })
            {
                V3 a = Shell(s * 0.22, 0.25) + new V3(-0.005, 0, 0), b = a + new V3(0.022, 0.012, s * 0.008);
                m.Rod("shell", a, b, 0.0045, 0.004, 6);
                m.Rod("eye", b - new V3(0.002, 0, 0), b + new V3(0.008, 0.002, s * 0.002), 0.0055, 0.004, 8);
            }
            // antennae, short and thin
            foreach (int s in new[] { -1, 1 })
            {
                V3 a = Shell(s * 0.1, 0.05);
                m.Rod("shell", a, a + new V3(0.05, 0.018, s * 0.03), 0.002, 0.0008, 4);
            }
        }

        // one walking leg: coxa, merus (out and up), carpus (the knee, bending down), propodus, dactyl (pointed, on the ground)
        static void Leg(WhaleBoatModel.Mesh m, V3 root, double headingDeg, int side, double f, int seed)
        {
            double h = headingDeg * Math.PI / 180;
            V3 outw = new V3(Math.Cos(h), 0, side * Math.Sin(h));
            V3 p = root;
            // (length, elevation deg, start radius, end radius)
            double[][] seg = { new[] { 0.03, 2, 0.019, 0.019 }, new[] { 0.155 * f, 16, 0.023, 0.020 }, new[] { 0.06 * f, -8, 0.019, 0.018 },
                               new[] { 0.135 * f, -42, 0.017, 0.013 }, new[] { 0.075 * f, -68, 0.012, 0.0015 } };
            var rnd = new Random(seed);
            for (int i = 0; i < seg.Length; i++)
            {
                double e = (seg[i][1] + (rnd.NextDouble() - 0.5) * 6) * Math.PI / 180;
                V3 d = outw * Math.Cos(e) + V3.Y * Math.Sin(e);
                V3 q = p + d * seg[i][0];
                string mat = i == 4 ? "tip" : "shell";
                if (i == 4)
                {
                    m.Rod("shell", p, p + d * seg[i][0] * 0.35, seg[i][2], seg[i][2] * 0.8, 7);
                    m.Rod("tip", p + d * seg[i][0] * 0.35, q, seg[i][2] * 0.8, seg[i][3], 7);
                }
                else m.Rod(mat, p - d * 0.004, q + d * 0.004, seg[i][2], seg[i][3], 8);
                // spines along the top of the merus and the propodus
                if (i == 1 || i == 3)
                {
                    V3 side2 = V3.Cross(d, V3.Y).Norm;
                    V3 up = V3.Cross(side2, d).Norm;
                    if (up.y < 0) up = -up;
                    int n = i == 1 ? 6 : 4;
                    for (int k = 1; k <= n; k++)
                    {
                        V3 b = p + d * (seg[i][0] * k / (n + 1)) + up * (seg[i][2] * 0.85);
                        V3 dir = (up + d * 0.6 + side2 * ((k % 2) * 2 - 1) * 0.3).Norm;
                        m.Rod("shell", b - dir * 0.002, b + dir * 0.006, 0.0028, 0.0018, 4);
                        m.Rod("spine", b + dir * 0.006, b + dir * 0.012, 0.0018, 0.0004, 4);
                    }
                }
                p = q;
            }
        }

        // a claw folded in front of the body: merus forward and out, carpus turning in, the hand (palm) and two fingers
        static void Claw(WhaleBoatModel.Mesh m, int side, double f)
        {
            V3 root = new V3(0.075, BodyY - 0.025, side * 0.055);
            Func<double, double, V3> dir = (headDeg, elevDeg) =>
            {
                double h = headDeg * Math.PI / 180, e = elevDeg * Math.PI / 180;
                return new V3(Math.Cos(h) * Math.Cos(e), Math.Sin(e), side * Math.Sin(h) * Math.Cos(e));
            };
            V3 a = root, b = a + dir(35, -12) * 0.075 * f;
            m.Rod("shell", a, b, 0.017 * f, 0.018 * f, 8);
            V3 c = b + dir(-15, -18) * 0.045 * f;
            m.Rod("shell", b - dir(35, -12) * 0.006, c, 0.017 * f, 0.019 * f, 8);
            // the hand turns in towards the middle, its back up
            V3 hd = dir(-68, -25);
            V3 d = c + hd * 0.085 * f;
            m.Rod("shell", c - hd * 0.008, d, 0.021 * f, 0.024 * f, 9);
            // spines on the hand's back
            for (int k = 1; k <= 4; k++)
            {
                V3 sp = c + hd * (0.085 * f * k / 5) + V3.Y * 0.02 * f;
                m.Rod("spine", sp - V3.Y * 0.004, sp + (V3.Y + hd * 0.5).Norm * 0.009, 0.003, 0.0005, 4);
            }
            // fixed finger (lower) and the moving finger (dactyl, a little open)
            V3 ff = (hd + new V3(0, -0.25, 0)).Norm, mf = (hd + new V3(0, 0.15, 0)).Norm;
            V3 f0 = d + new V3(0, -0.009, 0) * f, m0 = d + new V3(0, 0.01, 0) * f;
            m.Rod("shell", f0, f0 + ff * 0.035 * f, 0.011 * f, 0.007 * f, 7);
            m.Rod("tip", f0 + ff * 0.035 * f, f0 + ff * 0.06 * f, 0.007 * f, 0.0015, 7);
            m.Rod("shell", m0, m0 + mf * 0.035 * f, 0.010 * f, 0.0065 * f, 7);
            m.Rod("tip", m0 + mf * 0.035 * f, m0 + mf * 0.062 * f, 0.0065 * f, 0.0015, 7);
        }
    }
}
