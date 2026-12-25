using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The snowman (docs/snowman.md). Pure C#, no Unity: BuildingCheck draws it (-CheckArgs snowman). Frame: y = 0 is the snow he
    //  stands on, he looks towards +z. Materials: snow, coal (eyes, mouth, buttons), branch (arms).
    //  Hat and nose are the game's own things (Snowman.cs puts them on); Preview adds stand-ins with their real measures.
    // ==========================================================================================
    internal static class SnowmanModel
    {
        internal const double HatSeatY = 1.44, HatScale = 1.10;      // where the brim sits; the hat was made for a 26 cm head
        internal const double HatDrop = 0.043;                        // the brim's front and back hang this much below the seat
        internal const double NoseY = 1.30, NoseTip = 0.41, NoseScale = 0.9, NoseDip = 0.09;
        internal const double CarrotTip = 0.168, CarrotTop = 0.134, CarrotR = 0.036;   // the game's carrot: tip at z -0.168, thick end at +0.134

        private sealed class Ball
        {
            public double Y, Rx, Ry; public int Seed;
            // how far the surface is from the plain ellipsoid in this direction (1 = on it)
            public double K(V3 d)
            {
                double s = Seed * 1.7;
                return 1 + 0.020 * Math.Sin(3.1 * d.x + 2.3 * d.y + s) * Math.Cos(2.7 * d.z - 1.9 * d.y + 2 * s)
                         + 0.014 * Math.Sin(6.3 * d.x - 4.1 * d.z + 3 * s) + 0.009 * Math.Sin(9.7 * d.y + 8.3 * d.z + 5 * s) * Math.Cos(8.9 * d.x + s);
            }
            public V3 At(V3 d) { double k = K(d); return new V3(d.x * Rx * k, Y + d.y * Ry * k, d.z * Rx * k); }
            // the point of the front at this x and y
            public V3 Front(double x, double y, out V3 outward)
            {
                double dx = x / Rx, dy = (y - Y) / Ry;
                var d = new V3(dx, dy, Math.Sqrt(Math.Max(0, 1 - dx * dx - dy * dy)));
                outward = new V3(d.x / Rx, d.y / Ry, d.z / Rx).Norm;
                return At(d);
            }
        }

        private static readonly Ball Low = new Ball { Y = 0.31, Rx = 0.42, Ry = 0.37, Seed = 1 };
        private static readonly Ball Mid = new Ball { Y = 0.88, Rx = 0.31, Ry = 0.29, Seed = 2 };
        private static readonly Ball Head = new Ball { Y = 1.30, Rx = 0.21, Ry = 0.20, Seed = 3 };

        internal static List<BoatTri> Build(bool preview = false)
        {
            var m = new WhaleBoatModel.Mesh();
            foreach (Ball b in new[] { Low, Mid, Head }) Sphere(m, b);
            Mound(m);

            V3 n;
            foreach (double x in new[] { -0.075, 0.075 }) { V3 p = Head.Front(x, 1.345, out n); Stone(m, p, n, 0.024, (int)(x * 1000)); }
            double[,] mouth = { { -0.095, 1.232 }, { -0.052, 1.204 }, { 0, 1.194 }, { 0.052, 1.204 }, { 0.095, 1.232 } };
            for (int i = 0; i < 5; i++) { V3 p = Head.Front(mouth[i, 0], mouth[i, 1], out n); Stone(m, p, n, 0.014, 20 + i); }
            for (int i = 0; i < 3; i++) { V3 p = Mid.Front(0.006 * (i - 1), 1.02 - 0.13 * i, out n); Stone(m, p, n, 0.025, 30 + i); }

            // the arms: from the harbour the right one is raised (that is his left, -x)
            Branch(m, V3.Zero, V3.X, V3.Y, V3.Z, new[] { new V3(-0.20, 0.96, 0.02), new V3(-0.40, 1.09, 0.05), new V3(-0.56, 1.24, 0.07), new V3(-0.70, 1.44, 0.08) },
                   new[] { new V3(-0.56, 1.24, 0.07), new V3(-0.75, 1.29, 0.12), new V3(-0.45, 1.13, 0.055), new V3(-0.47, 1.29, 0.0) });
            Branch(m, V3.Zero, V3.X, V3.Y, V3.Z, new[] { new V3(0.20, 0.95, 0.02), new V3(0.42, 0.93, 0.07), new V3(0.60, 0.90, 0.10), new V3(0.78, 0.97, 0.13) },
                   new[] { new V3(0.60, 0.90, 0.10), new V3(0.75, 0.80, 0.16), new V3(0.47, 0.925, 0.08), new V3(0.58, 1.02, 0.03) });

            if (preview)
            {
                Hat(m, new V3(0, HatSeatY, 0));
                V3 f = NoseDir;
                V3 tip = new V3(0, NoseY, 0) + f * NoseTip;
                m.Rod("carrot", tip - f * ((CarrotTip + CarrotTop) * NoseScale), tip, CarrotR * NoseScale, 0.008, 10);
            }
            return m.T;
        }

        internal static V3 NoseDir { get { return new V3(0, -NoseDip, 1).Norm; } }

        // what is left on the bare ground in summer, y = 0 the ground: his stones and the two branches (hat and carrot: Snowman.cs)
        internal static List<BoatTri> Remains(bool preview = false)
        {
            var m = new WhaleBoatModel.Mesh();
            double[,] at = { { -0.20, 0.34, 0.024 }, { 0.09, 0.42, 0.024 }, { -0.05, 0.47, 0.014 }, { 0.02, 0.36, 0.014 }, { 0.16, 0.30, 0.014 }, { -0.12, 0.25, 0.014 },
                             { 0.25, 0.44, 0.014 }, { 0.30, 0.12, 0.025 }, { -0.33, 0.10, 0.025 }, { 0.38, 0.29, 0.025 } };
            for (int i = 0; i < at.GetLength(0); i++) Stone(m, new V3(at[i, 0], at[i, 2] * 0.35, at[i, 1]), V3.Y, at[i, 2], 40 + i);
            Branch(m, new V3(-0.48, 0.012, -0.10), new V3(0.35, 0, 0.94).Norm, new V3(0.94, 0, -0.35).Norm, V3.Y,
                   new[] { new V3(-0.3, 0, 0), new V3(-0.08, 0.02, 0.004), new V3(0.12, -0.01, 0.002), new V3(0.33, 0.05, 0) },
                   new[] { new V3(0.12, -0.01, 0.002), new V3(0.28, -0.09, 0.03), new V3(-0.02, 0.01, 0.004), new V3(0.07, 0.12, 0.02) });
            Branch(m, new V3(0.42, 0.012, -0.22), new V3(0.90, 0, -0.44).Norm, new V3(0.44, 0, 0.90).Norm, V3.Y,
                   new[] { new V3(-0.3, 0, 0), new V3(-0.08, -0.02, 0.004), new V3(0.10, 0.0, 0.002), new V3(0.29, -0.05, 0) },
                   new[] { new V3(0.10, 0.0, 0.002), new V3(0.25, 0.09, 0.02), new V3(-0.04, -0.01, 0.004), new V3(0.05, -0.12, 0.03) });
            if (preview)
            {
                Hat(m, HatOnGround);
                V3 a = CarrotOnGround, d = CarrotLies;
                m.Rod("carrot", a - d * (CarrotTop * NoseScale), a + d * (CarrotTip * NoseScale), CarrotR * NoseScale, 0.008, 10);
            }
            return m.T;
        }

        internal static readonly V3 HatOnGround = new V3(-0.02, HatDrop, -0.08), CarrotOnGround = new V3(0.10, CarrotR * NoseScale * 0.8, 0.56);
        internal static readonly V3 CarrotLies = new V3(0.80, -0.04, 0.60).Norm;   // where the tip points

        // ---------------------------------------------------------------- pieces

        private static void Sphere(WhaleBoatModel.Mesh m, Ball b)
        {
            const int N = 32, R = 18;
            var c = new V3(0, b.Y, 0);
            for (int j = 0; j < R; j++)
                for (int i = 0; i < N; i++)
                {
                    V3 p = b.At(Dir(j, i, R, N)), q = b.At(Dir(j, i + 1, R, N)), r = b.At(Dir(j + 1, i + 1, R, N)), s = b.At(Dir(j + 1, i, R, N));
                    m.Quad("snow", p, q, r, s, (p + q + r + s) / 4 - c);
                }
        }

        private static V3 Dir(int j, int i, int R, int N)
        {
            double t = Math.PI * j / R, a = 2 * Math.PI * (i % N) / N;
            return new V3(Math.Sin(t) * Math.Cos(a), -Math.Cos(t), Math.Sin(t) * Math.Sin(a));
        }

        // snow pushed up round his foot: hides the gap on the slope
        private static void Mound(WhaleBoatModel.Mesh m)
        {
            const int N = 32;
            double[] r = { 0.30, 0.42, 0.54, 0.68, 0.86 }, y = { 0.10, 0.075, 0.035, 0.0, -0.10 };
            Func<int, int, V3> at = (k, i) =>
            {
                double a = 2 * Math.PI * (i % N) / N, w = 1 + 0.07 * Math.Sin(2 * a + 0.8) + 0.05 * Math.Sin(5 * a + 2.1);
                return new V3(r[k] * w * Math.Cos(a), y[k] + 0.012 * Math.Sin(3 * a + k), r[k] * w * Math.Sin(a));
            };
            for (int k = 0; k + 1 < r.Length; k++)
                for (int i = 0; i < N; i++) m.Quad("snow", at(k, i), at(k, i + 1), at(k + 1, i + 1), at(k + 1, i), V3.Y);
        }

        // an uneven dark pebble pressed into the snow, its middle on the surface
        private static void Stone(WhaleBoatModel.Mesh m, V3 p, V3 outward, double r, int seed)
        {
            var rnd = new Random(seed * 7919 + 13);
            V3 e1 = V3.Cross(outward, Math.Abs(outward.y) < 0.9 ? V3.Y : V3.X).Norm, e2 = V3.Cross(outward, e1);
            const int N = 6;
            var ring = new V3[N]; var top = new V3[N];
            for (int i = 0; i < N; i++)
            {
                double a = 2 * Math.PI * (i + 0.5 * rnd.NextDouble()) / N, q = r * (0.85 + 0.3 * rnd.NextDouble());
                V3 d = e1 * Math.Cos(a) + e2 * Math.Sin(a);
                ring[i] = p + d * q; top[i] = p + d * (q * 0.55) + outward * (r * (0.55 + 0.2 * rnd.NextDouble()));
            }
            V3 cap = p + outward * (r * 0.72), back = p - outward * (r * 0.6);
            for (int i = 0; i < N; i++)
            {
                int k = (i + 1) % N;
                m.Quad("coal", ring[i], ring[k], top[k], top[i], (ring[i] + ring[k]) / 2 - p + outward * (r * 0.4));
                m.Tri("coal", top[i], top[k], cap, outward);
                m.Tri("coal", ring[i], ring[k], back, (ring[i] + ring[k]) / 2 - p - outward * r);
            }
        }

        // a bent stick through "main", and two side twigs (pairs of points in "twigs"); the points are in the frame at, ax, ay, az
        private static void Branch(WhaleBoatModel.Mesh m, V3 at, V3 ax, V3 ay, V3 az, V3[] main, V3[] twigs)
        {
            Func<V3, V3> w = p => at + ax * p.x + ay * p.y + az * p.z;
            double[] r = { 0.015, 0.0125, 0.010, 0.004 };
            for (int i = 0; i + 1 < main.Length; i++) m.Rod("branch", w(main[i]), w(main[i + 1]), r[i], r[i + 1], 7);
            for (int i = 0; i + 1 < twigs.Length; i += 2) m.Rod("branch", w(twigs[i]), w(twigs[i + 1]), 0.0075, 0.003, 6);
        }

        // stand-in with the measures of the game's hat (Chr_HeadCoverings_Base_Hair_09): the brim hangs at the front and the back
        private static void Hat(WhaleBoatModel.Mesh m, V3 seat)
        {
            const int N = 12;
            double[] r = { 0.145, 0.150, 0.150, 0.110, 0.095, 0.09 }, y = { 0.0, 0.03, 0.075, 0.13, 0.17, 0.26 };
            for (int i = 0; i < N; i++)
            {
                double a0 = 2 * Math.PI * i / N, a1 = 2 * Math.PI * (i + 1) / N;
                V3 d0 = new V3(Math.Cos(a0), 0, Math.Sin(a0)), d1 = new V3(Math.Cos(a1), 0, Math.Sin(a1));
                Func<V3, double, double, V3> at = (d, rr, yy) => seat + (d * rr + V3.Y * yy) * HatScale;
                Func<V3, V3> rim = d => seat + new V3(d.x * 0.268, -0.039 * d.z * d.z + 0.01 * d.x * d.x, d.z * 0.224) * HatScale;
                for (int k = 0; k + 1 < r.Length; k++) m.Quad(k == 1 ? "hatband" : "hat", at(d0, r[k], y[k]), at(d1, r[k], y[k]), at(d1, r[k + 1], y[k + 1]), at(d0, r[k + 1], y[k + 1]), d0 + d1);
                m.Tri("hat", at(d0, 0.09, 0.26), at(d1, 0.09, 0.26), seat + V3.Y * (0.25 * HatScale), V3.Y);
                m.Quad("hat", at(d0, 0.145, 0.012), at(d1, 0.145, 0.012), rim(d1), rim(d0), V3.Y);
                m.Quad("hat", at(d0, 0.145, 0.0), at(d1, 0.145, 0.0), rim(d1), rim(d0), -V3.Y);
            }
        }
    }
}
