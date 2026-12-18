using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The whaleboat (the user: for the boathouse and other places later). Pure C#, no Unity: the game
    //  (TradeHouse.WhaleBoat.cs) and the offline picture (tools\BuildingCheck "whaleboat") use the same triangles.
    //  A 19th-century double-ended whaleboat: 8.5 m, beam 1.86 m, clinker built (8 overlapping strakes a side),
    //  both ends pointed with raked stems that rise above the gunwale, strong sheer. Inside: floorboards, 5 thwarts,
    //  the bow box (thigh board) and chock, the stern sheets with the loggerhead, two line tubs, the harpoon crotch on
    //  the starboard bow with two harpoons, 5 pulling oars and the long steering oar, thole pins.
    //  Frame: x = towards the bow, y = up, z = to port (starboard is -z); the keel's lowest point is at (0, 0, 0).
    //  Every triangle is drawn on the side its corner order shows (Cross(b - a, c - a) points to the viewer),
    //  the same rule as Part.DrawOrder. Materials: paint (white hull), sheer (dark top strake), inside (buff paint),
    //  timber, iron, rope.
    // ==========================================================================================
    internal sealed class BoatTri { public string Mat; public V3 A, B, C, N; }

    internal sealed class BoatOptions
    {
        public bool Oars = true, SteeringOar = true, Harpoons = true, Tubs = true;
    }

    internal static class WhaleBoatModel
    {
        public const double Lh = 4.25, Bmax = 0.93, Plank = 0.025, Lap = 0.018;
        public const int Strakes = 8, Sub = 2, Stations = 56;
        public const double FloorY = 0.24;          // floorboard top over the keel's bottom
        public static readonly double[] Thwarts = { 2.55, 1.45, 0.35, -0.75, -1.85 };

        // ---------------------------------------------------------------- the hull's lines

        public static double Breadth(double u) { double a = Math.Abs(u); return a >= 1 ? 0 : Bmax * Math.Pow(1 - Math.Pow(a, 2.3), 0.8); }
        public static double Sheer(double u) { return 0.70 + 0.40 * Math.Pow(Math.Abs(u), 2.6); }
        public static double KeelLine(double u) { return 0.08 + 0.10 * Math.Pow(Math.Abs(u), 4); }

        // a point on the outside of the hull: u = -1 (stern) .. 1 (bow), s = 0 (keel) .. 1 (sheer), side = +1 port / -1 starboard
        public static V3 Hull(double u, double s, int side)
        {
            double th = Math.Max(0, Math.Min(1, s)) * Math.PI / 2;
            double k = KeelLine(u), sh = Sheer(u);
            double f = Math.Pow(1 - Math.Cos(th), 0.9);
            double y = k + (sh - k) * f;
            double w = Breadth(u) * Math.Pow(Math.Sin(th), 0.65);
            double x = u * Lh * (1 - 0.09 * Math.Pow(1 - f, 1.5));   // raked stems: the ends lean out towards the top
            return new V3(x, y, side * w);
        }

        // the outward normal of the hull surface there (numerically)
        private static V3 HullN(double u, double s, int side)
        {
            double e = 1e-3;
            V3 du = Hull(Math.Min(1, u + e), s, side) - Hull(Math.Max(-1, u - e), s, side);
            V3 ds = Hull(u, Math.Min(1, s + e), side) - Hull(u, Math.Max(0, s - e), side);
            V3 n = V3.Cross(du, ds).Norm;
            V3 p = Hull(u, s, side);
            V3 c = new V3(p.x, KeelLine(u) + 0.5 * (Sheer(u) - KeelLine(u)), 0);
            if (V3.Dot(n, p - c) < 0) n = -n;
            if (n.Len < 0.5) n = new V3(0, -1, 0);
            return n;
        }

        // station x -> u (the stations crowd towards the ends, where the hull bends most)
        private static double U(int k) { return Math.Sin(Math.PI / 2 * (2.0 * k / Stations - 1)); }

        // u of the station at x (on the sheer line, ignoring the rake: good enough inside the boat)
        public static double UAt(double x) { return Math.Max(-1, Math.Min(1, x / Lh)); }

        // the inside half width of the hull at x and height y (planking subtracted); 0 if below the keel line
        public static double InnerHalfWidth(double x, double y)
        {
            double u = UAt(x), lo = 0, hi = 1;
            if (y <= KeelLine(u)) return 0;
            if (y >= Sheer(u)) return Breadth(u) - Plank;
            for (int i = 0; i < 40; i++) { double m = (lo + hi) / 2; if (Hull(u, m, 1).y < y) lo = m; else hi = m; }
            return Math.Max(0, Hull(u, lo, 1).z - Plank - Lap);
        }

        // ---------------------------------------------------------------- building

        internal sealed class Mesh
        {
            public readonly List<BoatTri> T = new List<BoatTri>();

            // a triangle, turned so that it shows towards "outward"
            public void Tri(string mat, V3 a, V3 b, V3 c, V3 outward)
            {
                V3 n = V3.Cross(b - a, c - a);
                if (n.Len < 1e-12) return;
                if (V3.Dot(n, outward) < 0) { V3 t = b; b = c; c = t; n = -n; }
                T.Add(new BoatTri { Mat = mat, A = a, B = b, C = c, N = n.Norm });
            }

            public void Quad(string mat, V3 a, V3 b, V3 c, V3 d, V3 outward)
            {
                Tri(mat, a, b, c, outward);
                Tri(mat, a, c, d, outward);
            }

            // a box with its middle at c and half sizes along the (orthonormal) axes ax, ay, az
            public void Box(string mat, V3 c, V3 ax, V3 ay, V3 az, double hx, double hy, double hz)
            {
                V3[] p = new V3[8];
                for (int i = 0; i < 8; i++)
                    p[i] = c + ax * ((i & 1) == 0 ? -hx : hx) + ay * ((i & 2) == 0 ? -hy : hy) + az * ((i & 4) == 0 ? -hz : hz);
                int[][] f = { new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 } };
                foreach (int[] q in f)
                {
                    V3 m = (p[q[0]] + p[q[1]] + p[q[2]] + p[q[3]]) / 4;
                    Quad(mat, p[q[0]], p[q[1]], p[q[2]], p[q[3]], m - c);
                }
            }

            // a beam from a to b, its cross-section w (sideways) x h, "up" gives the h direction
            public void Beam(string mat, V3 a, V3 b, double w, double h, V3 up)
            {
                V3 ax = (b - a).Norm;
                V3 az = V3.Cross(ax, up).Norm;
                if (az.Len < 0.5) az = V3.Cross(ax, V3.Z).Norm;
                V3 ay = V3.Cross(az, ax).Norm;
                Box(mat, (a + b) / 2, ax, ay, az, (b - a).Len / 2, h / 2, w / 2);
            }

            // a round rod from a to b (closed ends)
            public void Rod(string mat, V3 a, V3 b, double r0, double r1, int sides)
            {
                V3 ax = (b - a).Norm;
                V3 e1 = V3.Cross(ax, Math.Abs(ax.y) < 0.9 ? V3.Y : V3.X).Norm, e2 = V3.Cross(ax, e1).Norm;
                for (int i = 0; i < sides; i++)
                {
                    double t0 = 2 * Math.PI * i / sides, t1 = 2 * Math.PI * (i + 1) / sides;
                    V3 d0 = e1 * Math.Cos(t0) + e2 * Math.Sin(t0), d1 = e1 * Math.Cos(t1) + e2 * Math.Sin(t1);
                    Quad(mat, a + d0 * r0, a + d1 * r0, b + d1 * r1, b + d0 * r1, (d0 + d1) / 2);
                    Tri(mat, a, a + d0 * r0, a + d1 * r0, -ax);
                    Tri(mat, b, b + d0 * r1, b + d1 * r1, ax);
                }
            }

            // a flat slab between two cross lines (x0, half width w0) and (x1, w1), top at y, thickness t
            public void Slab(string mat, double x0, double w0, double x1, double w1, double y, double t)
            {
                V3[] top = { new V3(x0, y, -w0), new V3(x1, y, -w1), new V3(x1, y, w1), new V3(x0, y, w0) };
                V3[] bot = new V3[4];
                for (int i = 0; i < 4; i++) bot[i] = top[i] - V3.Y * t;
                V3 c = new V3((x0 + x1) / 2, y - t / 2, 0);
                Quad(mat, top[0], top[1], top[2], top[3], V3.Y);
                Quad(mat, bot[0], bot[1], bot[2], bot[3], -V3.Y);
                for (int i = 0; i < 4; i++)
                {
                    int j = (i + 1) % 4;
                    V3 m = (top[i] + top[j]) / 2;
                    Quad(mat, top[i], top[j], bot[j], bot[i], new V3(m.x - c.x, 0, m.z - c.z));
                }
            }
        }

        public static List<BoatTri> Build(BoatOptions o)
        {
            if (o == null) o = new BoatOptions();
            var m = new Mesh();
            HullShell(m);
            Structure(m);
            Fittings(m, o);
            return m.T;
        }

        // the planking: outside clinker strakes (each plank's lower edge laps over the one below), the smooth inside, the gunwale cap
        private static void HullShell(Mesh m)
        {
            int ns = Strakes * Sub;
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < Stations; k++)
                {
                    double u0 = U(k), u1 = U(k + 1);
                    for (int st = 0; st < Strakes; st++)
                    {
                        string mat = st == Strakes - 1 ? "sheer" : "paint";
                        for (int j = 0; j < Sub; j++)
                        {
                            double s0 = (st * Sub + j) / (double)ns, s1 = (st * Sub + j + 1) / (double)ns;
                            double o0 = Lap * (1 - j / (double)Sub), o1 = Lap * (1 - (j + 1) / (double)Sub);
                            V3 a = Out(u0, s0, side, o0), b = Out(u1, s0, side, o0), c = Out(u1, s1, side, o1), d = Out(u0, s1, side, o1);
                            V3 nrm = HullN((u0 + u1) / 2, (s0 + s1) / 2, side);
                            m.Quad(mat, a, b, c, d, nrm);
                            // inside
                            V3 ia = In(u0, s0, side), ib = In(u1, s0, side), ic = In(u1, s1, side), id = In(u0, s1, side);
                            m.Quad("inside", ia, ib, ic, id, -nrm);
                        }
                        // the lap: the lower edge of the plank above, facing down and out
                        if (st < Strakes - 1)
                        {
                            double s = (st + 1) / (double)Strakes;
                            V3 a = Out(u0, s, side, 0), b = Out(u1, s, side, 0), c = Out(u1, s, side, Lap), d = Out(u0, s, side, Lap);
                            V3 nrm = HullN((u0 + u1) / 2, s, side);
                            m.Quad(st + 1 == Strakes - 1 ? "sheer" : "paint", a, b, c, d, nrm - V3.Y * 0.5);
                        }
                    }
                    // the gunwale cap: from the outside to the inside along the sheer, facing up
                    m.Quad("timber", Out(u0, 1, side, 0), Out(u1, 1, side, 0), In(u1, 1, side), In(u0, 1, side), V3.Y);
                }
        }

        private static V3 Out(double u, double s, int side, double off) { return Hull(u, s, side) + HullN(u, s, side) * off; }
        private static V3 In(double u, double s, int side) { return Hull(u, s, side) - HullN(u, s, side) * Plank; }

        // the backbone: keel, both stems (rising above the gunwale), gunwale rails, floorboards, thwarts, the end platforms
        private static void Structure(Mesh m)
        {
            // keel: under the keel line from end to end
            for (int k = 0; k < Stations; k++)
            {
                V3 a = Hull(U(k), 0, 1), b = Hull(U(k + 1), 0, 1);
                if (Math.Abs(U(k)) > 0.985 && Math.Abs(U(k + 1)) > 0.985) continue;
                m.Beam("timber", a - V3.Y * 0.04, b - V3.Y * 0.04, 0.09, 0.09, V3.Y);
            }
            // stems: along the end line, from the keel to 0.16 m above the sheer
            for (int e = -1; e <= 1; e += 2)
            {
                const int n = 8;
                V3 prev = Hull(e, 0, 1);
                for (int i = 1; i <= n; i++)
                {
                    V3 p = Hull(e, i / (double)n, 1);
                    m.Beam("timber", prev, p, 0.09, 0.10, new V3(e, 0, 0));
                    prev = p;
                }
                V3 top = Hull(e, 1, 1), dir = (top - Hull(e, 0.85, 1)).Norm;
                m.Beam("timber", top, top + dir * 0.18, 0.09, 0.10, new V3(e, 0, 0));
                // the bow / stern chock on top of the stem: a block with a groove for the line (two cheeks)
                V3 ct = top + dir * 0.18;
                for (int s = -1; s <= 1; s += 2)
                    m.Box("timber", ct + new V3(-e * 0.12, 0.03, s * 0.055), V3.X, V3.Y, V3.Z, 0.14, 0.04, 0.02);
            }
            // gunwale rails outside the sheer strake
            for (int side = -1; side <= 1; side += 2)
                for (int k = 1; k < Stations - 1; k++)
                {
                    V3 a = Out(U(k), 1, side, 0.025) - V3.Y * 0.03, b = Out(U(k + 1), 1, side, 0.025) - V3.Y * 0.03;
                    m.Beam("timber", a, b, 0.045, 0.06, V3.Y);
                }
            // floorboards: three planks from the stern sheets to the bow box, cut where the hull gets too narrow
            foreach (double pz in new[] { -0.25, 0.0, 0.25 })
            {
                double x0 = double.NaN, x1 = double.NaN;
                for (double x = -3.6; x <= 3.6; x += 0.05)
                    if (InnerHalfWidth(x, FloorY) > Math.Abs(pz) + 0.12) { if (double.IsNaN(x0)) x0 = x; x1 = x; }
                if (double.IsNaN(x0)) continue;
                m.Box("inside", new V3((x0 + x1) / 2, FloorY - 0.015, pz), V3.X, V3.Y, V3.Z, (x1 - x0) / 2, 0.015, 0.1);
            }
            // thwarts across, 0.25 m under the sheer, on a riser strip each side
            foreach (double tx in Thwarts)
            {
                double y = ThwartY(tx), w = InnerHalfWidth(tx, y - 0.04) - 0.005;
                m.Slab("inside", tx - 0.12, w, tx + 0.12, w, y, 0.04);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                // the riser: a strip along the inside under the thwarts' ends
                V3 prev = default(V3);
                bool first = true;
                for (double x = Thwarts[Thwarts.Length - 1] - 0.4; x <= Thwarts[0] + 0.41; x += 0.4)
                {
                    double y = ThwartY(x) - 0.06;
                    V3 p = new V3(x, y, side * (InnerHalfWidth(x, y) - 0.012));
                    if (!first) m.Beam("inside", prev, p, 0.025, 0.07, V3.Y);
                    prev = p; first = false;
                }
            }
            // stern sheets (the after platform) and the bow box (thigh board): slabs fitted to the hull
            SlabFit(m, -3.95, -3.15, Sheer(UAt(-3.3)) - 0.12);
            SlabFit(m, 3.3, 3.62, Sheer(UAt(3.4)) - 0.30);
        }

        public static double ThwartY(double x) { return Sheer(UAt(x)) - 0.25; }

        private static void SlabFit(Mesh m, double x0, double x1, double y)
        {
            double w0 = InnerHalfWidth(x0, y - 0.04) - 0.005, w1 = InnerHalfWidth(x1, y - 0.04) - 0.005;
            m.Slab("inside", x0, Math.Max(0.02, w0), x1, Math.Max(0.02, w1), y, 0.04);
        }

        // the gear: loggerhead, line tubs, harpoon crotch and harpoons, oars, thole pins
        private static void Fittings(Mesh m, BoatOptions o)
        {
            // the loggerhead: a stout post through the stern sheets, the whale line turns round it
            double ly = Sheer(UAt(-3.55));
            m.Rod("timber", new V3(-3.55, FloorY, 0), new V3(-3.55, ly + 0.2, 0), 0.075, 0.075, 10);
            m.Rod("timber", new V3(-3.55, ly + 0.2, 0), new V3(-3.55, ly + 0.26, 0), 0.095, 0.06, 10);

            if (o.Tubs)
            {
                Tub(m, -0.2, 0.34, 0.38);
                Tub(m, -2.55, 0.24, 0.3);
            }

            // thole pins: a pair on the gunwale at every thwart, sides alternating (whaleboat oars pull from both sides in turn)
            for (int i = 0; i < Thwarts.Length; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                double x = Thwarts[i] - 0.1;
                foreach (double dx in new[] { -0.07, 0.07 })
                {
                    V3 g = Hull(UAt(x + dx), 1, side);
                    m.Rod("timber", g, g + V3.Y * 0.13, 0.016, 0.014, 6);
                }
            }

            if (o.Harpoons)
            {
                // the crotch: a forked stick on the starboard bow, two harpoons resting in it pointing forward
                double cx = 2.75;
                V3 g = Hull(UAt(cx), 1, -1) + new V3(0, 0, 0.06);
                V3 fork = g + V3.Y * 0.38;
                m.Rod("timber", g, fork, 0.025, 0.022, 6);
                foreach (double dz in new[] { -0.09, 0.09 })
                    m.Rod("timber", fork, fork + new V3(0, 0.16, dz), 0.018, 0.015, 6);
                for (int h = 0; h < 2; h++)
                {
                    double dz = h == 0 ? -0.04 : 0.04;
                    V3 a = fork + new V3(-1.9, -0.2 + h * 0.02, dz + 0.1), b = fork + new V3(0.55, 0.06 + h * 0.02, dz);
                    m.Rod("timber", a, b, 0.022, 0.02, 6);
                    // the iron: a long shank and the barbed head
                    V3 d = (b - a).Norm;
                    V3 c = b + d * 0.55;
                    m.Rod("iron", b, c, 0.009, 0.009, 5);
                    m.Rod("iron", c, c + d * 0.12, 0.03, 0.002, 5);
                    m.Rod("iron", c + d * 0.03, c - d * 0.07 + new V3(0, 0.05, 0), 0.008, 0.004, 4);
                }
            }

            if (o.Oars)
            {
                // five pulling oars lying fore and aft on the thwarts, the steering oar over the stern
                double ty = ThwartY(0.35) + 0.0;
                double[] len = { 5.0, 5.3, 5.5, 5.3, 5.0 };
                double[] oz = { -0.52, -0.3, 0.3, 0.52, 0.08 };
                for (int i = 0; i < len.Length; i++)
                {
                    double y = ty + 0.035 + (i == 4 ? 0.07 : 0);
                    double x0 = 0.35 - len[i] / 2 - 0.2, x1 = x0 + len[i];
                    Oar(m, new V3(x0, y + 0.02, oz[i]), new V3(x1, y - 0.01, oz[i] * 0.92), 0.13);
                }
                if (o.SteeringOar)
                {
                    // the steering oar: through the becket on the stern post, its loom resting on the after thwart
                    V3 rest = new V3(-1.85, ThwartY(-1.85) + 0.06, 0.3), chock = Hull(-1, 1, 1) + new V3(-0.15, 0.27, 0.12);
                    V3 dir = (chock - rest).Norm;
                    Oar(m, rest - dir * 0.6, chock + dir * 2.6, 0.2);
                }
            }
        }

        private static void Tub(Mesh m, double x, double r, double h)
        {
            const int n = 14;
            double y0 = FloorY, y1 = FloorY + h;
            for (int i = 0; i < n; i++)
            {
                double t0 = 2 * Math.PI * i / n, t1 = 2 * Math.PI * (i + 1) / n;
                V3 a = new V3(x + r * 0.92 * Math.Cos(t0), y0, r * 0.92 * Math.Sin(t0)), b = new V3(x + r * 0.92 * Math.Cos(t1), y0, r * 0.92 * Math.Sin(t1));
                V3 c = new V3(x + r * Math.Cos(t1), y1, r * Math.Sin(t1)), d = new V3(x + r * Math.Cos(t0), y1, r * Math.Sin(t0));
                V3 mid = new V3(Math.Cos((t0 + t1) / 2), 0, Math.Sin((t0 + t1) / 2));
                m.Quad("timber", a, b, c, d, mid);
                // the inside wall down to the coiled line
                V3 ci = new V3(x + (r - 0.02) * Math.Cos(t1), y1, (r - 0.02) * Math.Sin(t1)), di = new V3(x + (r - 0.02) * Math.Cos(t0), y1, (r - 0.02) * Math.Sin(t0));
                V3 cl = new V3(ci.x, y1 - 0.06, ci.z), dl = new V3(di.x, y1 - 0.06, di.z);
                m.Quad("timber", di, ci, cl, dl, -mid);
                m.Quad("timber", d, c, ci, di, V3.Y);   // the rim
                m.Tri("rope", new V3(x, y1 - 0.06, 0), dl, cl, V3.Y);
                m.Tri("timber", new V3(x, y0, 0), a, b, -V3.Y);
                // iron hoops
                foreach (double hy in new[] { 0.2, 0.8 })
                {
                    double y = y0 + h * hy, rr = r * (0.92 + 0.08 * hy) + 0.006;
                    V3 p = new V3(x + rr * Math.Cos(t0), y, rr * Math.Sin(t0)), q = new V3(x + rr * Math.Cos(t1), y, rr * Math.Sin(t1));
                    m.Quad("iron", p - V3.Y * 0.02, q - V3.Y * 0.02, q + V3.Y * 0.02, p + V3.Y * 0.02, mid);
                }
            }
        }

        // an oar from the handle a to the blade's tip b; blade = the last third, bw wide
        private static void Oar(Mesh m, V3 a, V3 b, double bw)
        {
            V3 d = (b - a).Norm;
            double len = (b - a).Len, bl = Math.Min(1.1, len * 0.22);
            V3 h = a + d * 0.12, bs = b - d * bl;
            m.Rod("timber", a, h, 0.022, 0.022, 6);              // the handle
            m.Rod("timber", h, bs, 0.036, 0.03, 8);              // the loom
            V3 side = V3.Cross(d, V3.Y).Norm;
            if (side.Len < 0.5) side = V3.Z;
            V3 up = V3.Cross(side, d).Norm;
            m.Box("timber", (bs + b) / 2, d, up, side, bl / 2, 0.012, bw / 2);   // the blade, lying flat
        }
    }
}
