using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The inn's own decoration: whale-rib chandelier, hearth chair with a hide, crossed harpoons, firewood, coat pegs, boots,
    //  memorial wall (whale rib, walrus tusks, old net with floats). Pure C#, no Unity: the game (TradeHouse.InnDecor.cs) and
    //  the offline picture (tools\BuildingCheck "inndecor" -> rajzok\fogado_*.png) use the same triangles.
    //  Wall pieces: the wall is the plane z = 0, the room is on +z, y from the floor unless said otherwise.
    // ==========================================================================================
    internal static class InnDecorModels
    {
        private static V3 P(double x, double y, double z) { return new V3(x, y, z); }

        // a closed tube through the points; hw = half width along 'side', hh = half height across it. 'side' stays the same all along.
        private static void Tube(WhaleBoatModel.Mesh m, string mat, V3[] p, double[] hw, double[] hh, V3 side, int sides)
        {
            if (hh == null) hh = hw;
            int n = p.Length;
            var ring = new V3[n][]; var tg = new V3[n];
            for (int k = 0; k < n; k++)
            {
                tg[k] = (p[Math.Min(k + 1, n - 1)] - p[Math.Max(k - 1, 0)]).Norm;
                V3 s = (side - tg[k] * V3.Dot(side, tg[k])).Norm, up = V3.Cross(s, tg[k]).Norm;
                ring[k] = new V3[sides];
                for (int j = 0; j < sides; j++)
                {
                    double a = 2 * Math.PI * j / sides;
                    ring[k][j] = p[k] + s * (hw[k] * Math.Cos(a)) + up * (hh[k] * Math.Sin(a));
                }
            }
            for (int j = 0; j < sides; j++)
            {
                int j2 = (j + 1) % sides;
                for (int k = 0; k < n - 1; k++)
                    m.Quad(mat, ring[k][j], ring[k][j2], ring[k + 1][j2], ring[k + 1][j],
                           (ring[k][j] + ring[k][j2] + ring[k + 1][j] + ring[k + 1][j2]) / 4 - (p[k] + p[k + 1]) / 2);
                m.Tri(mat, p[0], ring[0][j], ring[0][j2], -tg[0]);
                m.Tri(mat, p[n - 1], ring[n - 1][j], ring[n - 1][j2], tg[n - 1]);
            }
        }

        private static V3 Bez(V3 a, V3 b, V3 c, double t) { return a * ((1 - t) * (1 - t)) + b * (2 * t * (1 - t)) + c * (t * t); }

        // ------------------------------------------------------------ the chandelier: y 0 = the hub's underside, the rope goes up to ropeTop
        public const int Lamps = 3;
        public const double LampDrop = 0.03;      // the lanterns' tops hang at this height
        public const double Reach = 0.80;         // nothing is farther from the middle line
        private const double LampR = 0.50;

        public static V3 LampTop(int i) { double a = 2 * Math.PI * i / Lamps + Math.PI / 2; return P(LampR * Math.Cos(a), LampDrop, LampR * Math.Sin(a)); }

        public static List<BoatTri> Chandelier(double ropeTop)
        {
            var m = new WhaleBoatModel.Mesh();
            const double Knot = 1.25;
            // the hub: a whale's vertebra, bound with rope
            CrabTrapModel.Lathe(m, V3.Zero, V3.Y, new[] { new[] { 0.0, 0.0 }, new[] { 0.004, 0.10 }, new[] { 0.03, 0.125 }, new[] { 0.07, 0.10 }, new[] { 0.12, 0.10 }, new[] { 0.16, 0.12 }, new[] { 0.185, 0.095 }, new[] { 0.19, 0.0 } }, (a, b) => "bone", 14);
            CrabTrapModel.Lathe(m, P(0, 0.065, 0), V3.Y, new[] { new[] { 0.0, 0.10 }, new[] { 0.006, 0.128 }, new[] { 0.055, 0.128 }, new[] { 0.06, 0.10 } }, (a, b) => "rope", 14);
            for (int i = 0; i < 6; i++)
            {
                double a = 2 * Math.PI * i / 6 + Math.PI / 2, wob = 0.03 * Math.Sin(i * 2.4);
                V3 d = P(Math.Cos(a), 0, Math.Sin(a)), side = P(-Math.Sin(a), 0, Math.Cos(a));
                V3 p0 = d * 0.08 + V3.Y * 0.09, p1 = d * (0.72 + wob) - V3.Y * 0.06, p2 = d * 0.74 + V3.Y * (0.60 + wob);
                const int N = 12;
                var pts = new V3[N + 1]; var hw = new double[N + 1]; var hh = new double[N + 1];
                for (int k = 0; k <= N; k++)
                {
                    double t = (double)k / N;
                    pts[k] = Bez(p0, p1, p2, t);
                    hw[k] = 0.034 - 0.018 * t; hh[k] = 0.024 - 0.012 * t;
                }
                Tube(m, "bone", pts, hw, hh, side, 8);
                // a rope from two thirds up the rib to the knot
                V3 at = Bez(p0, p1, p2, 0.78);
                m.Rod("rope", at, P(0, Knot, 0), 0.009, 0.009, 5);
                Tube(m, "rope", new[] { Bez(p0, p1, p2, 0.75), Bez(p0, p1, p2, 0.81) }, new[] { 0.032, 0.031 }, new[] { 0.026, 0.025 }, side, 8);
                if (i % 2 == 0)
                {
                    // a lantern hangs here: a loop round the rib, a short rope down
                    double best = 0; for (double t = 0; t <= 1; t += 0.01) if (Math.Abs(V3.Dot(Bez(p0, p1, p2, t), d) - LampR) < Math.Abs(V3.Dot(Bez(p0, p1, p2, best), d) - LampR)) best = t;
                    V3 on = Bez(p0, p1, p2, best);
                    Tube(m, "rope", new[] { Bez(p0, p1, p2, best - 0.03), Bez(p0, p1, p2, best + 0.03) }, new[] { 0.036, 0.036 }, new[] { 0.028, 0.028 }, side, 8);
                    m.Rod("rope", on, LampTop(i / 2) - V3.Y * 0.03, 0.009, 0.009, 5);
                }
            }
            CrabTrapModel.Lathe(m, P(0, Knot - 0.05, 0), V3.Y, new[] { new[] { 0.0, 0.0 }, new[] { 0.015, 0.03 }, new[] { 0.05, 0.042 }, new[] { 0.09, 0.03 }, new[] { 0.11, 0.0 } }, (a, b) => "rope", 8);
            m.Rod("rope", P(0, Knot, 0), P(0, ropeTop, 0), 0.017, 0.017, 7);
            return m.T;
        }

        // ------------------------------------------------------------ a low hearth chair (front = +z), a hide thrown over back and seat
        public const double ChairW = 0.58, ChairD = 0.56, ChairH = 0.96;

        public static List<BoatTri> HearthChair(int look)
        {
            var m = new WhaleBoatModel.Mesh();
            const double Seat = 0.40, W = 0.25, Zb = -0.22, Zf = 0.23;
            foreach (int s in new[] { -1, 1 })
            {
                m.Beam("timber", P(s * W, 0, Zb), P(s * W, 0.94, Zb - 0.03), 0.055, 0.055, V3.Z);
                m.Beam("timber", P(s * W, 0, Zf), P(s * W, 0.62, Zf), 0.055, 0.055, V3.Z);
                m.Beam("timber", P(s * W, 0.635, Zb - 0.02), P(s * W, 0.635, Zf + 0.035), 0.075, 0.03, V3.Y);      // arm rest
                m.Beam("timber", P(s * W, 0.16, Zb), P(s * W, 0.16, Zf), 0.03, 0.045, V3.Y);
            }
            m.Box("timber", P(0, Seat - 0.02, 0.005), V3.X, V3.Y, V3.Z, W - 0.028, 0.02, 0.235);
            m.Box("timber", P(0, Seat - 0.07, Zf), V3.X, V3.Y, V3.Z, W - 0.028, 0.03, 0.015);
            foreach (double y in new[] { 0.56, 0.72, 0.87 })
                m.Box("timber", P(0, y, Zb - 0.02), V3.X, V3.Y, V3.Z, W - 0.028, 0.055, 0.012);

            // the hide: a sheet along this line (z, y) from behind the back over the seat to the front, its edge uneven
            double[][] line = { new[] { -0.262, 0.62 }, new[] { -0.266, 0.80 }, new[] { -0.262, 0.945 }, new[] { -0.235, 0.955 }, new[] { -0.208, 0.93 }, new[] { -0.20, 0.75 },
                                new[] { -0.195, 0.55 }, new[] { -0.175, 0.44 }, new[] { -0.12, 0.415 }, new[] { 0.03, 0.412 }, new[] { 0.19, 0.415 }, new[] { 0.262, 0.405 }, new[] { 0.272, 0.34 }, new[] { 0.274, 0.22 } };
            double[] half = { 0.10, 0.17, 0.205, 0.205, 0.205, 0.195, 0.19, 0.20, 0.205, 0.195, 0.205, 0.20, 0.17, 0.09 };
            const int C = 6;
            var g = new V3[line.Length, C + 1];
            for (int k = 0; k < line.Length; k++)
                for (int c = 0; c <= C; c++)
                {
                    double u = 2.0 * c / C - 1, edge = 1 - 0.10 * Math.Abs(Math.Sin(k * 1.7 + look * 2 + (u < 0 ? 1 : 0)));
                    g[k, c] = P(u * half[k] * edge, line[k][1] + 0.004 * Math.Cos(c * 2.1 + k), line[k][0]);
                }
            for (int k = 0; k + 1 < line.Length; k++)
                for (int c = 0; c < C; c++)
                {
                    string mt = (look == 0 ? "hide" : "seal") + (c == 0 || c == C - 1 || k == 0 || k == line.Length - 2 ? "edge" : "");
                    double dz = line[k + 1][0] - line[k][0], dy = line[k + 1][1] - line[k][1];
                    V3 n = P(0, dz, -dy);                    // the sheet's upper side (up on the seat, forward on the back's front)
                    m.Quad(mt, g[k, c], g[k, c + 1], g[k + 1, c + 1], g[k + 1, c], n);
                    m.Quad(mt, g[k, c], g[k, c + 1], g[k + 1, c + 1], g[k + 1, c], -n);
                }
            return m.T;
        }

        // ------------------------------------------------------------ two crossed whaling harpoons on pegs, middle at 0
        public static List<BoatTri> Harpoons()
        {
            var m = new WhaleBoatModel.Mesh();
            for (int i = 0; i < 2; i++)
            {
                double s = i == 0 ? 1 : -1, z = 0.035 + 0.045 * i;
                V3 d = P(s * 0.88, 0.475, 0).Norm, n = V3.Cross(V3.Z, d).Norm, c = P(0, 0, z);
                m.Rod("timber", c - d * 0.78, c + d * 0.22, 0.017, 0.019, 8);                        // shaft
                m.Rod("iron", c + d * 0.16, c + d * 0.30, 0.023, 0.014, 8);                          // socket
                m.Rod("iron", c + d * 0.28, c + d * 0.72, 0.008, 0.007, 6);                          // shank
                // the head: two flukes
                V3 tip = c + d * 0.86, back = c + d * 0.70;
                foreach (int f in new[] { -1, 1 })
                    foreach (V3 o in new[] { V3.Z, -V3.Z })
                    {
                        m.Tri("iron", tip, back + n * (0.052 * f) - d * 0.03, back + V3.Z * (V3.Dot(o, V3.Z) * 0.009), o);
                    }
                for (int k = 0; k < 3; k++) m.Rod("rope", c - d * (0.02 + 0.035 * k), c - d * (0.045 + 0.035 * k), 0.024, 0.024, 8);   // the line's whipping
                foreach (double t in new[] { -0.36, 0.13 })                                           // the pegs that carry it
                    m.Rod("iron", P((d * t).x, (d * t).y - 0.026, 0), P((d * t).x, (d * t).y - 0.026, z + 0.03), 0.008, 0.008, 6);
            }
            return m.T;
        }

        // ------------------------------------------------------------ split firewood in a low pile: x -w/2..w/2, the ends look to +z (z 0..len)
        public static List<BoatTri> Firewood(double w, int rows, double len)
        {
            var m = new WhaleBoatModel.Mesh();
            const double Rr = 0.055;
            int n = (int)(w / (2 * Rr));
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < n - r; i++)
                {
                    double j = Math.Sin(i * 12.9 + r * 7.3), rad = Rr * (0.90 + 0.09 * j), x = (i - (n - r - 1) / 2.0) * 2 * Rr, y = Rr + r * Rr * 1.72;
                    double z0 = 0.01, z1 = len - 0.03 + 0.025 * Math.Sin(i * 5.1 + r * 3.7);
                    V3 a = P(x, y, z0), b = P(x, y, z1);
                    CrabTrapModel.Lathe(m, a, b - a, new[] { new[] { 0.0, rad }, new[] { z1 - z0, rad } }, (q, t) => "log", 7);
                    CrabTrapModel.Lathe(m, b, V3.Z, new[] { new[] { 0.0, rad }, new[] { 0.002, 0.0 } }, (q, t) => "logend", 7);
                }
            return m.T;
        }

        // ------------------------------------------------------------ a peg board with two coats and a cap: y 0 = the board's middle, x -0.36..0.36
        public static List<BoatTri> CoatPegs()
        {
            var m = new WhaleBoatModel.Mesh();
            m.Box("timber", P(0, 0, 0.012), V3.X, V3.Y, V3.Z, 0.36, 0.055, 0.012);
            foreach (double x in new[] { -0.19, 0.14, 0.30 })
                m.Rod("bone", P(x, -0.01, 0.02), P(x, 0.025, 0.11), 0.012, 0.009, 7);
            Coat(m, "oilskin", -0.19, 0.92, 1);
            Coat(m, "wool", 0.14, 0.80, 2);
            // a knitted cap on the last peg
            CrabTrapModel.Lathe(m, P(0.30, -0.10, 0.075), V3.Y, new[] { new[] { 0.0, 0.0 }, new[] { 0.002, 0.062 }, new[] { 0.045, 0.066 }, new[] { 0.05, 0.058 }, new[] { 0.10, 0.05 }, new[] { 0.14, 0.026 }, new[] { 0.15, 0.0 } }, (a, b) => b <= 0.046 ? "wooledge" : "capwool", 12);
            return m.T;
        }

        private static void Coat(WhaleBoatModel.Mesh m, string mat, double x, double len, int seed)
        {
            // half width, half depth, height below the peg
            double[] y = { 0.01, -0.03, -0.09, -0.16, -0.35, -0.60, -len }, hw = { 0.03, 0.065, 0.13, 0.155, 0.15, 0.165, 0.185 }, hd = { 0.015, 0.03, 0.045, 0.05, 0.05, 0.055, 0.06 };
            const int S = 28;
            var ring = new V3[y.Length, S];
            for (int k = 0; k < y.Length; k++)
                for (int j = 0; j < S; j++)
                {
                    double a = 2 * Math.PI * j / S, fold = 1 + 0.16 * Math.Max(0, k - 2) / 4.0 * Math.Cos(7 * a + seed);
                    ring[k, j] = P(x + hw[k] * Math.Cos(a), y[k], Math.Max(0.026, 0.085 + hd[k] * fold * Math.Sin(a)));
                }
            for (int j = 0; j < S; j++)
            {
                int j2 = (j + 1) % S;
                for (int k = 0; k + 1 < y.Length; k++)
                {
                    V3 mid = (ring[k, j] + ring[k, j2] + ring[k + 1, j] + ring[k + 1, j2]) / 4;
                    m.Quad(mat, ring[k, j], ring[k, j2], ring[k + 1, j2], ring[k + 1, j], P(mid.x - x, 0.02, mid.z - 0.085));
                }
                m.Tri(mat, P(x, y[0], 0.085), ring[0, j], ring[0, j2], V3.Y);
                m.Tri(mat, P(x, -len + 0.02, 0.085), ring[y.Length - 1, j], ring[y.Length - 1, j2], -V3.Y);
            }
            foreach (int s in new[] { -1, 1 })      // the sleeves hang down at the sides
                Tube(m, mat, new[] { P(x + s * 0.115, -0.09, 0.09), P(x + s * 0.155, -0.20, 0.105), P(x + s * 0.165, -0.42, 0.115), P(x + s * 0.155, -0.62, 0.125) },
                     new[] { 0.035, 0.048, 0.043, 0.047 }, new[] { 0.03, 0.04, 0.037, 0.04 }, V3.X, 9);
            m.Beam(mat + "edge", P(x, -0.07, 0.137), P(x, -len + 0.03, 0.152), 0.018, 0.012, V3.Z);     // the front edge
            for (int b = 0; b < 4; b++) m.Rod("bone", P(x + 0.028, -0.16 - 0.13 * b, 0.13), P(x + 0.028, -0.16 - 0.13 * b, 0.152), 0.009, 0.009, 7);
        }

        // a pair of sea boots standing on the floor, toes to +z, middle at 0
        public static List<BoatTri> Boots()
        {
            var m = new WhaleBoatModel.Mesh();
            foreach (int s in new[] { -1, 1 })
            {
                double x = s * 0.075, dz = s < 0 ? 0 : 0.025;
                Tube(m, "leather", new[] { P(x, 0.37, -0.05 + dz), P(x, 0.20, -0.052 + dz), P(x, 0.08, -0.05 + dz) }, new[] { 0.058, 0.05, 0.046 }, new[] { 0.066, 0.056, 0.055 }, V3.X, 12);
                Tube(m, "leather", new[] { P(x, 0.065, -0.10 + dz), P(x, 0.075, -0.04 + dz), P(x, 0.062, 0.05 + dz), P(x, 0.052, 0.12 + dz), P(x, 0.045, 0.155 + dz) }, new[] { 0.035, 0.045, 0.047, 0.042, 0.022 }, new[] { 0.045, 0.055, 0.045, 0.034, 0.02 }, V3.X, 12);
                m.Box("tip", P(x, 0.015, 0.025 + dz), V3.X, V3.Y, V3.Z, 0.042, 0.015, 0.125);
                CrabTrapModel.Lathe(m, P(x, 0.3755, -0.05 + dz), V3.Y, new[] { new[] { 0.0, 0.052 }, new[] { 0.001, 0.0 } }, (a, b) => "tip", 12);   // the dark opening
                Tube(m, "leatheredge", new[] { P(x, 0.335, -0.05 + dz), P(x, 0.375, -0.05 + dz) }, new[] { 0.061, 0.062 }, new[] { 0.069, 0.07 }, V3.X, 12);
            }
            return m.T;
        }

        // ------------------------------------------------------------ the memorial wall: x 0 = the clock's middle; a rib over everything, tusks at x 0.78, the net at x -0.75
        public static List<BoatTri> MemorialWall()
        {
            var m = new WhaleBoatModel.Mesh();
            // the rib on two pegs
            const int N = 16;
            var pts = new V3[N + 1]; var hw = new double[N + 1]; var hh = new double[N + 1];
            for (int k = 0; k <= N; k++)
            {
                double t = (double)k / N;
                pts[k] = P(-1.18 + 2.33 * t, 2.23 + 0.30 * Math.Sin(Math.PI * (0.05 + 0.85 * t)), 0.05);
                hh[k] = 0.026; hw[k] = 0.052 - 0.028 * t;
            }
            Tube(m, "bone", pts, hh, hw, V3.Z, 9);
            foreach (int k in new[] { 4, 12 })
                m.Rod("iron", P(pts[k].x, pts[k].y - hw[k] - 0.008, 0), P(pts[k].x, pts[k].y - hw[k] - 0.004, 0.10), 0.009, 0.009, 6);

            // walrus tusks on a board
            const double Tx = 0.78, Ty = 1.86;
            m.Box("timber", P(Tx, Ty, 0.014), V3.X, V3.Y, V3.Z, 0.17, 0.12, 0.014);
            m.Box("timber", P(Tx, Ty, 0.031), V3.X, V3.Y, V3.Z, 0.145, 0.095, 0.006);
            Tube(m, "bone", new[] { P(Tx, Ty + 0.07, 0.03), P(Tx, Ty + 0.045, 0.08), P(Tx, Ty - 0.02, 0.115), P(Tx, Ty - 0.06, 0.11) }, new[] { 0.06, 0.085, 0.09, 0.07 }, new[] { 0.03, 0.045, 0.045, 0.02 }, V3.X, 10);
            foreach (int s in new[] { -1, 1 })
            {
                const int K = 9;
                var q = new V3[K + 1]; var r = new double[K + 1];
                for (int k = 0; k <= K; k++)
                {
                    double t = (double)k / K;
                    q[k] = Bez(P(Tx + s * 0.055, Ty - 0.02, 0.105), P(Tx + s * 0.12, Ty - 0.28, 0.15), P(Tx + s * 0.085, Ty - 0.52, 0.06), t);
                    r[k] = 0.025 * (1 - 0.8 * t * t);
                }
                Tube(m, "bone", q, r, null, V3.X, 9);
            }

            // an old net hung from three pegs, its foot line with floats
            const double Nx0 = -1.13, Nx1 = -0.38;
            const int Cc = 12, Rr = 8;
            var g = new V3[Cc + 1, Rr + 1];
            for (int c = 0; c <= Cc; c++)
            {
                double u = (double)c / Cc, sag = 0.10 * Math.Abs(Math.Sin(2 * Math.PI * u)), x = Nx0 + (Nx1 - Nx0) * u;
                double top = 2.08 - sag, bot = 1.08 - 0.16 * Math.Sin(Math.PI * u) + 0.10 * u;
                for (int r = 0; r <= Rr; r++)
                {
                    double v = (double)r / Rr;
                    g[c, r] = P(x + 0.05 * v * Math.Sin(3 * Math.PI * u), top + (bot - top) * v, 0.03 + 0.02 * Math.Sin(5 * Math.PI * u) * Math.Sin(Math.PI * v) + 0.02 * v);
                }
            }
            for (int c = 0; c < Cc; c++)
            {
                for (int r = 0; r < Rr; r++) m.Quad("net", g[c, r], g[c + 1, r], g[c + 1, r + 1], g[c, r + 1], V3.Z);
                m.Rod("rope", g[c, 0], g[c + 1, 0], 0.009, 0.009, 5);
                m.Rod("rope", g[c, Rr], g[c + 1, Rr], 0.009, 0.009, 5);
            }
            foreach (int c in new[] { 0, Cc / 2, Cc })
                m.Rod("iron", P(g[c, 0].x, g[c, 0].y - 0.012, 0), P(g[c, 0].x, g[c, 0].y - 0.004, 0.07), 0.007, 0.007, 6);
            for (int c = 1, k = 0; c < Cc; c += 2, k++)
            {
                V3 f = g[c, Rr] + P(0, 0, 0.03), ax = (g[c + 1, Rr] - g[c - 1, Rr]).Norm;
                string fm = k == 1 ? "buoy" : k == 4 ? "buoy2" : "cork";
                CrabTrapModel.Lathe(m, f - ax * 0.04, ax, new[] { new[] { 0.0, 0.0 }, new[] { 0.004, 0.022 }, new[] { 0.02, 0.036 }, new[] { 0.06, 0.036 }, new[] { 0.076, 0.022 }, new[] { 0.08, 0.0 } }, (a, b) => fm, 10);
            }
            return m.T;
        }

        // ------------------------------------------------------------ the feast: a long dug-out wooden tray (rounded rectangle), y 0 = the table top
        public const double TrayX = 0.98, TrayZ = 0.31, TrayFloor = 0.02, TrayRim = 0.045;

        public static List<BoatTri> Tray()
        {
            var m = new WhaleBoatModel.Mesh();
            double[] inset = { 0.05, 0.005, 0, 0.006, 0.026, 0.045 }, y = { 0, 0.036, 0.041, TrayRim, TrayRim, TrayFloor };
            const int S = 48;
            Func<double, double, double, V3> at = (ins, yy, a) =>
            {
                double ca = Math.Cos(a), sa = Math.Sin(a);
                return P((TrayX - ins) * Math.Sign(ca) * Math.Pow(Math.Abs(ca), 0.4), yy, (TrayZ - ins) * Math.Sign(sa) * Math.Pow(Math.Abs(sa), 0.4));
            };
            for (int i = 0; i < S; i++)
            {
                double a0 = 2 * Math.PI * i / S, a1 = 2 * Math.PI * (i + 1) / S;
                for (int k = 0; k + 1 < inset.Length; k++)
                {
                    V3 mid = (at(inset[k], y[k], a0) + at(inset[k], y[k], a1)) / 2, d = P(mid.x * 0.3, 0, mid.z).Norm;
                    V3 o = k < 2 ? d : k == 2 ? d + V3.Y : k == 3 ? V3.Y : V3.Y - d * 0.5;
                    m.Quad("trencher", at(inset[k], y[k], a0), at(inset[k], y[k], a1), at(inset[k + 1], y[k + 1], a1), at(inset[k + 1], y[k + 1], a0), o);
                }
                m.Tri("trencher", P(0, TrayFloor, 0), at(0.045, TrayFloor, a0), at(0.045, TrayFloor, a1), V3.Y);
            }
            // a bed of kelp under the crab: overlapping blades
            for (int i = 0; i < 11; i++)
            {
                double a = 2 * Math.PI * i / 11 + 0.2 * Math.Sin(i * 3.1), l = 0.20 + 0.03 * Math.Sin(i * 1.9), yy = TrayFloor + 0.003 + 0.001 * i;
                V3 d = P(Math.Cos(a), 0, Math.Sin(a)), n = P(-d.z, 0, d.x);
                m.Quad("kelp", P(0, yy, 0) - n * 0.03, P(0, yy, 0) + n * 0.03, P(0, yy + 0.006, 0) + d * (l * 0.6) + n * 0.04, P(0, yy + 0.006, 0) + d * (l * 0.6) - n * 0.04, V3.Y);
                m.Tri("kelp", P(0, yy + 0.006, 0) + d * (l * 0.6) - n * 0.04, P(0, yy + 0.006, 0) + d * (l * 0.6) + n * 0.04, P(0, yy, 0) + d * l, V3.Y);
            }
            return m.T;
        }

        // ------------------------------------------------------------ a polar bear's skin on the floor, its head to +z (x +-0.76, z -0.80..0.98)
        public static List<BoatTri> BearSkin()
        {
            var m = new WhaleBoatModel.Mesh();
            // strips across: middle line, z / half width along it
            V3[] body = { P(0, 0, 0.62), P(0, 0, 0.50), P(0, 0, 0.34), P(0, 0, 0.10), P(0, 0, -0.20), P(0, 0, -0.45), P(0, 0, -0.62), P(0, 0, -0.72), P(0, 0, -0.80) };
            Pelt(m, body, new[] { 0.09, 0.24, 0.35, 0.35, 0.37, 0.38, 0.30, 0.09, 0.03 }, 0.030);
            foreach (int s in new[] { -1, 1 })
            {
                Pelt(m, new[] { P(s * 0.12, 0, 0.36), P(s * 0.34, 0, 0.42), P(s * 0.55, 0, 0.52), P(s * 0.68, 0, 0.58), P(s * 0.76, 0, 0.62) }, new[] { 0.14, 0.12, 0.095, 0.10, 0.05 }, 0.026);
                Pelt(m, new[] { P(s * 0.12, 0, -0.42), P(s * 0.34, 0, -0.50), P(s * 0.52, 0, -0.62), P(s * 0.62, 0, -0.71), P(s * 0.68, 0, -0.77) }, new[] { 0.17, 0.14, 0.105, 0.105, 0.05 }, 0.026);
                foreach (double k in new[] { -0.05, 0.0, 0.05 })       // claws
                {
                    m.Rod("tip", P(s * (0.745 - k * 0.3), 0.012, 0.615 + k), P(s * (0.79 - k * 0.3), 0.006, 0.64 + k), 0.007, 0.002, 5);
                    m.Rod("tip", P(s * (0.665 + k * 0.5), 0.012, -0.76 + k * 0.6), P(s * (0.70 + k * 0.5), 0.006, -0.795 + k * 0.6), 0.007, 0.002, 5);
                }
                CrabTrapModel.Lathe(m, P(s * 0.095, 0.125, 0.70), P(s * 0.5, 1, -0.1), new[] { new[] { 0.0, 0.034 }, new[] { 0.025, 0.032 }, new[] { 0.042, 0.018 }, new[] { 0.048, 0.0 } }, (a, b) => "bear", 8);
                CrabTrapModel.Lathe(m, P(s * 0.062, 0.118, 0.825), P(s * 0.5, 0.6, 0.6), new[] { new[] { 0.0, 0.011 }, new[] { 0.008, 0.008 }, new[] { 0.011, 0.0 } }, (a, b) => "tip", 7);
            }
            Tube(m, "bear", new[] { P(0, 0.03, 0.52), P(0, 0.06, 0.62), P(0, 0.08, 0.72), P(0, 0.075, 0.81), P(0, 0.055, 0.88), P(0, 0.048, 0.95), P(0, 0.046, 0.975) },
                 new[] { 0.09, 0.115, 0.125, 0.10, 0.06, 0.05, 0.03 }, new[] { 0.025, 0.055, 0.075, 0.068, 0.05, 0.042, 0.025 }, V3.X, 12);
            CrabTrapModel.Lathe(m, P(0, 0.066, 0.955), P(0, 0.25, 1), new[] { new[] { 0.0, 0.024 }, new[] { 0.015, 0.02 }, new[] { 0.024, 0.0 } }, (a, b) => "tip", 8);
            return m.T;
        }

        // a lying pelt along the points p (half widths w): highest in the middle, thin and lighter / darker at the edge
        private static void Pelt(WhaleBoatModel.Mesh m, V3[] p, double[] w, double h)
        {
            double[] f = { -1, -0.75, 0, 0.75, 1 }, y = { 0.003, h * 0.85, h, h * 0.85, 0.003 };
            var g = new V3[p.Length, 5];
            for (int k = 0; k < p.Length; k++)
            {
                V3 t = (p[Math.Min(k + 1, p.Length - 1)] - p[Math.Max(k - 1, 0)]).Norm, n = V3.Cross(V3.Y, t).Norm;
                bool end = k == p.Length - 1;
                for (int j = 0; j < 5; j++) g[k, j] = p[k] + n * (w[k] * f[j] * (1 + 0.05 * Math.Sin(k * 2.7 + j))) + V3.Y * (end ? 0.004 : y[j]);
            }
            for (int k = 0; k + 1 < p.Length; k++)
                for (int j = 0; j < 4; j++)
                    m.Quad(j == 0 || j == 3 ? "bearedge" : "bear", g[k, j], g[k, j + 1], g[k + 1, j + 1], g[k + 1, j], V3.Y);
        }

        // ------------------------------------------------------------ behind the bar: a narwhal's tusk on two leather straps, middle at 0, 2 m along x
        public static List<BoatTri> NarwhalTusk()
        {
            var m = new WhaleBoatModel.Mesh();
            const int N = 60, S = 12;
            var ring = new V3[N + 1, S];
            for (int k = 0; k <= N; k++)
            {
                double t = (double)k / N, r = 0.040 - 0.032 * t;
                for (int j = 0; j < S; j++)
                {
                    double a = 2 * Math.PI * j / S, q = r * (1 + 0.13 * Math.Cos(3 * a + 34 * t));       // the spiral grooves
                    ring[k, j] = P(-1 + 2 * t, 0.12 * t + q * Math.Cos(a), 0.075 + q * Math.Sin(a));
                }
            }
            for (int j = 0; j < S; j++)
            {
                int j2 = (j + 1) % S;
                double am = 2 * Math.PI * (j + 0.5) / S;
                for (int k = 0; k < N; k++) m.Quad("bone", ring[k, j], ring[k, j2], ring[k + 1, j2], ring[k + 1, j], P(0, Math.Cos(am), Math.Sin(am)));
                m.Tri("bone", P(-1, 0, 0.075), ring[0, j], ring[0, j2], -V3.X);
                m.Tri("bone", P(1.02, 0.12, 0.075), ring[N, j], ring[N, j2], V3.X);
            }
            foreach (double x in new[] { -0.55, 0.45 })
            {
                double yy = 0.06 * (x + 1);
                Loop(m, "leather", P(x, yy, 0.072), V3.X, 0.044, 0.044, 0.018, 0.005, 1);
                m.Box("leather", P(x, yy + 0.09, 0.008), V3.X, V3.Y, V3.Z, 0.018, 0.07, 0.008);
                m.Rod("iron", P(x, yy + 0.13, 0), P(x, yy + 0.13, 0.028), 0.010, 0.010, 7);
            }
            return m.T;
        }

        // loops of rope / strap round the axis ax: radii ra, rb, cross-section half sizes wAx (along the axis) and wR; turns lie beside each other
        private static void Loop(WhaleBoatModel.Mesh m, string mat, V3 c, V3 ax, double ra, double rb, double wAx, double wR, int turns)
        {
            V3 e1 = V3.Cross(ax, Math.Abs(ax.y) < 0.9 ? V3.Y : V3.X).Norm, e2 = V3.Cross(ax, e1).Norm;
            int n = 22 * turns;
            var p = new V3[n + 1]; var h1 = new double[n + 1]; var h2 = new double[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double a = 2 * Math.PI * i / 22, wob = turns > 1 ? 1 + 0.03 * Math.Sin(i * 0.61) : 1;
                p[i] = c + (e1 * (ra * Math.Cos(a)) + e2 * (rb * Math.Sin(a))) * wob + ax * (turns > 1 ? ((double)i / n - 0.5) * 2 * wAx * turns : 0);
                h1[i] = wAx; h2[i] = wR;
            }
            Tube(m, mat, p, h1, h2, ax, 7);
        }

        // two small kegs lying on a stand, their heads with the taps to +z (x +-0.56, z 0.02..0.50, top 0.76)
        public static List<BoatTri> KegStand()
        {
            var m = new WhaleBoatModel.Mesh();
            foreach (double z in new[] { 0.10, 0.36 })
            {
                m.Beam("timber", P(-0.54, 0.30, z), P(0.54, 0.30, z), 0.06, 0.07, V3.Y);
                foreach (double x in new[] { -0.49, 0.0, 0.49 }) m.Beam("timber", P(x, 0, z), P(x, 0.265, z), 0.06, 0.06, V3.Z);
                foreach (double x in new[] { -0.47, -0.05, 0.05, 0.47 }) m.Beam("timber", P(x, 0.335, z), P(x + (x == -0.47 || x == 0.05 ? 0.10 : -0.10), 0.36, z), 0.05, 0.05, V3.Y);
            }
            foreach (double x in new[] { -0.49, 0.49 }) m.Beam("timber", P(x, 0.12, 0.10), P(x, 0.12, 0.36), 0.03, 0.05, V3.Y);
            foreach (double x in new[] { -0.26, 0.26 })
            {
                V3 a = P(x, 0.545, 0.03);
                double[] zs = { 0, 0.001, 0.06, 0.14, 0.21, 0.28, 0.36, 0.42 }, r = { 0, 0.155, 0.172, 0.188, 0.193, 0.188, 0.172, 0.155 };
                var prof = new double[zs.Length + 2][];
                for (int i = 0; i < zs.Length; i++) prof[i] = new[] { zs[i], r[i] };
                prof[zs.Length] = new[] { 0.421, 0.138 }; prof[zs.Length + 1] = new[] { 0.422, 0.138 };
                CrabTrapModel.Lathe(m, a, V3.Z, prof, (q, t) => "log", 18);
                CrabTrapModel.Lathe(m, a + V3.Z * 0.421, V3.Z, new[] { new[] { 0.0, 0.140 }, new[] { 0.002, 0.0 } }, (q, t) => "trencher", 18);
                foreach (double z in new[] { 0.045, 0.135, 0.285, 0.375 })
                {
                    double rr = 0.004 + (z < 0.06 ? 0.168 : z < 0.2 ? 0.187 : z < 0.3 ? 0.186 : 0.168);
                    CrabTrapModel.Lathe(m, a + V3.Z * (z - 0.014), V3.Z, new[] { new[] { 0.0, rr - 0.012 }, new[] { 0.001, rr }, new[] { 0.027, rr }, new[] { 0.028, rr - 0.012 } }, (q, t) => "iron", 18);
                }
                m.Rod("timber", P(x, 0.455, 0.43), P(x, 0.45, 0.51), 0.016, 0.013, 8);                    // the tap
                m.Rod("timber", P(x, 0.45, 0.49), P(x, 0.505, 0.49), 0.007, 0.012, 7);
            }
            return m.T;
        }

        // ------------------------------------------------------------ two crossed oars and a coil of rope on the wall, the crossing at 0 (x +-0.68, y +-0.98)
        public static List<BoatTri> CrossedOars()
        {
            var m = new WhaleBoatModel.Mesh();
            for (int i = 0; i < 2; i++)
            {
                double s = i == 0 ? 1 : -1, z = 0.05 + 0.065 * i;
                V3 d = P(s * 0.55, 0.835, 0).Norm;
                OarOn(m, P(0, 0, z) - d * 1.12, P(0, 0, z) + d * 1.12, V3.Cross(V3.Z, d).Norm, V3.Z, 0.60, 0.075);
                foreach (double t in new[] { -0.55, 0.30 }) m.Rod("iron", P(d.x * t, d.y * t - 0.036, 0), P(d.x * t, d.y * t - 0.036, z + 0.045), 0.009, 0.009, 6);
            }
            m.Rod("iron", P(0, -0.10, 0), P(0, -0.08, 0.24), 0.010, 0.010, 6);
            Loop(m, "rope", P(0, -0.33, 0.195), V3.Z, 0.17, 0.235, 0.012, 0.012, 4);
            Loop(m, "rope", P(0.13, -0.38, 0.195), P(0.3, 1, 0).Norm, 0.03, 0.055, 0.012, 0.010, 3);       // the coil's binding
            return m.T;
        }

        // an oar from the grip a to the blade's end b; side = the blade's width direction, flat = its thin direction
        private static void OarOn(WhaleBoatModel.Mesh m, V3 a, V3 b, V3 side, V3 flat, double blade, double halfW)
        {
            V3 d = (b - a).Norm, bs = b - d * blade;
            m.Rod("oar", a, a + d * 0.14, 0.017, 0.017, 7);
            m.Rod("oar", a + d * 0.14, bs + d * 0.12, 0.028, 0.022, 9);
            Tube(m, "oar", new[] { bs, bs + d * (blade * 0.25), b - d * 0.03, b }, new[] { 0.024, halfW * 0.8, halfW, halfW * 0.85 }, new[] { 0.02, 0.012, 0.009, 0.007 }, side, 10);
            V3 g = a + (b - a) * 0.30;
            m.Rod("leather", g - d * 0.08, g + d * 0.08, 0.031, 0.031, 9);
        }

        // a coil of rope lying on the floor (radius 0.2)
        public static List<BoatTri> RopeCoil()
        {
            var m = new WhaleBoatModel.Mesh();
            Loop(m, "rope", P(0, 0.075, 0), V3.Y, 0.175, 0.175, 0.015, 0.015, 5);
            Loop(m, "rope", P(0, 0.06, 0), V3.Y, 0.14, 0.14, 0.015, 0.015, 4);
            return m.T;
        }

        // ------------------------------------------------------------ whole dried fish hanging by their tails from a pole on the wall, the pole at y 0 (x +-0.60)
        public static List<BoatTri> DriedFish()
        {
            var m = new WhaleBoatModel.Mesh();
            const double Z = 0.15;
            m.Rod("timber", P(-0.60, 0, Z), P(0.60, 0, Z), 0.016, 0.014, 8);
            foreach (double x in new[] { -0.52, 0.52 })
            {
                m.Beam("timber", P(x, -0.022, 0), P(x, -0.022, Z + 0.035), 0.035, 0.03, V3.Y);
                Loop(m, "rope", P(x, -0.006, Z), V3.X, 0.026, 0.034, 0.012, 0.006, 1);
            }
            for (int i = 0; i < 7; i++)
            {
                double x = -0.42 + 0.14 * i, len = 0.46 + 0.05 * Math.Sin(i * 2.3), lean = 0.012 * Math.Sin(i * 4.1), z = Z + 0.004 * Math.Cos(i * 2.0), k = len / 0.46;
                string mt = i % 3 == 1 ? "fishdark" : "fishdry";
                Loop(m, "rope", P(x, -0.018, Z), V3.X, 0.022, 0.036, 0.006, 0.004, 1);
                double top = -0.045;
                double[] yy = { 0, 0.05, 0.13, 0.22, 0.31, 0.38, 0.43, 0.46 }, w = { 0.012, 0.014, 0.028, 0.044, 0.050, 0.043, 0.028, 0.010 }, t = { 0.006, 0.007, 0.012, 0.017, 0.019, 0.019, 0.014, 0.006 };
                var p = new V3[yy.Length];
                for (int j = 0; j < yy.Length; j++) p[j] = P(x + lean * yy[j] / 0.46, top - yy[j] * k, z);
                Tube(m, mt, p, w, t, V3.X, 10);
                foreach (V3 o in new[] { V3.Z, -V3.Z })
                {
                    foreach (int s in new[] { -1, 1 })
                    {
                        m.Tri(mt, P(x, top - 0.03, z), P(x + s * 0.010, top - 0.005, z), P(x + s * 0.048, top + 0.055, z + 0.022), o);         // the tail fin
                        V3 f = p[3];
                        m.Tri(mt, f + P(s * 0.038, 0.05, 0), f + P(s * 0.040, -0.05, 0), f + P(s * 0.066, 0.045, 0), o);                       // back and belly fins
                    }
                }
                foreach (int s in new[] { -1, 1 })
                    CrabTrapModel.Lathe(m, p[5] + P(0.014, -0.012, s * 0.016), V3.Z * s, new[] { new[] { 0.0, 0.007 }, new[] { 0.004, 0.0 } }, (a, b) => "tip", 7);
            }
            return m.T;
        }

        // ------------------------------------------------------------ on the roof trusses (y 0 = the tie beams' top, house x / z): two long steering oars, a rolled net
        public static List<BoatTri> OnTheBeams()
        {
            var m = new WhaleBoatModel.Mesh();
            OarOn(m, P(-2.62, 0.03, 1.52), P(2.66, 0.03, 1.60), V3.Z, V3.Y, 1.3, 0.09);
            OarOn(m, P(2.60, 0.03, 1.86), P(-2.60, 0.03, 1.80), V3.Z, V3.Y, 1.2, 0.09);
            const int N = 14;
            var p = new V3[N + 1]; var r = new double[N + 1]; var r2 = new double[N + 1]; var q = new double[N + 1]; var q2 = new double[N + 1];
            for (int k = 0; k <= N; k++)
            {
                double t = (double)k / N, x = -0.35 + 2.85 * t, span = Math.Sin(Math.PI * Math.Max(0, Math.Min(1, x / 2.25)));
                r[k] = (k == 0 || k == N ? 0.075 : 0.125) + 0.012 * Math.Sin(k * 2.2); r2[k] = r[k] * 0.85; q[k] = r[k] + 0.008; q2[k] = r2[k] + 0.008;
                p[k] = P(x, 0.115 - 0.07 * span, -1.65 + 0.02 * Math.Sin(k * 1.3));
            }
            Tube(m, "netroll", p, r, r2, V3.Z, 12);
            Tube(m, "net", p, q, q2, V3.Z, 12);
            foreach (int k in new[] { 2, 6, 9, 12 }) Loop(m, "rope", p[k], V3.X, q[k] + 0.006, q2[k] + 0.006, 0.014, 0.009, 1);
            foreach (int k in new[] { 4, 7, 11 })
                CrabTrapModel.Lathe(m, p[k] + P(-0.04, -0.02, 0.15), V3.X, new[] { new[] { 0.0, 0.0 }, new[] { 0.004, 0.025 }, new[] { 0.02, 0.04 }, new[] { 0.06, 0.04 }, new[] { 0.076, 0.025 }, new[] { 0.08, 0.0 } }, (a, b) => "cork", 10);
            return m.T;
        }
    }
}
