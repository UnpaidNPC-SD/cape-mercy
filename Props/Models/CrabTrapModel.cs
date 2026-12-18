using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  An old-style crab / lobster pot (the user: "old style, of course; it will be decoration"). Pure C#, no Unity:
    //  the game (TradeHouse.SmallModels.cs) and the offline picture (tools\BuildingCheck "crabtrap" ->
    //  rajzok\rakcsapda.png) use the same triangles.
    //  A wooden lath pot as made before wire traps: a base frame of two sills and two end sills with floor laths, three
    //  bent half-round bows, laths nailed lengthways over the bows with narrow gaps, a hinged door of three laths on the
    //  top held by two battens, knitted net funnels ("heads") closing both ends with a rope ring at the inner mouth,
    //  two flat stones as ballast on the floor, a rope bridle over the top. With the gear: the pot rope coiled beside it
    //  and a wooden spindle buoy.
    //  Frame: x = along the pot, y = up, z = across; the base's lowest point at y 0, the middle at x = z = 0.
    //  Materials: timber, net, rope, stone, buoy (red paint), buoy2 (white paint).
    // ==========================================================================================
    internal sealed class TrapOptions
    {
        public bool Rope = true, Buoy = true, Stones = true;
    }

    internal static class CrabTrapModel
    {
        public const double L = 0.90, W = 0.56, H = 0.44;      // outer length, width, height
        const double Y0 = 0.052;                                // the bows' feet (the floor laths' top)
        const double A = W / 2 - 0.02, B = H - Y0 - 0.02;        // the bows' half width and height (centre line)

        // a point of a bow (t 0..pi: from +z over the top to -z), and its outward normal
        public static V3 Bow(double x, double t, double grow)
        {
            return new V3(x, Y0 + (B + grow) * Math.Sin(t), (A + grow) * Math.Cos(t));
        }

        static V3 BowN(double t) { return new V3(0, Math.Sin(t) / B, Math.Cos(t) / A).Norm; }

        public static List<BoatTri> Build(TrapOptions o)
        {
            if (o == null) o = new TrapOptions();
            var m = new WhaleBoatModel.Mesh();
            double hl = L / 2, hw = W / 2;

            // ---- the base: two long sills, two end sills, floor laths along the pot
            foreach (int s in new[] { -1, 1 })
                m.Beam("timber", new V3(-hl, 0.02, s * (hw - 0.025)), new V3(hl, 0.02, s * (hw - 0.025)), 0.045, 0.04, V3.Y);
            foreach (double x in new[] { -hl + 0.025, hl - 0.025 })
                m.Beam("timber", new V3(x, 0.02, -hw + 0.048), new V3(x, 0.02, hw - 0.048), 0.045, 0.04, V3.Y);
            for (int i = 0; i < 6; i++)
            {
                double z = -hw + 0.075 + i * (W - 0.15) / 5;
                m.Beam("timber", new V3(-hl + 0.005, 0.046, z), new V3(hl - 0.005, 0.046, z), 0.05, 0.012, V3.Y);
            }

            // ---- three bent bows
            const int Seg = 14;
            double[] bows = { -hl + 0.03, 0, hl - 0.03 };
            foreach (double x in bows)
                for (int i = 0; i < Seg; i++)
                {
                    double t0 = Math.PI * i / Seg, t1 = Math.PI * (i + 1) / Seg;
                    // a little longer than the chord so the pieces close at the joints
                    V3 a = Bow(x, t0, 0), b = Bow(x, t1, 0), d = (b - a).Norm * 0.004;
                    m.Beam("timber", a - d, b + d, 0.018, 0.035, V3.X);
                }

            // ---- laths along the pot over the bows (gaps ~3 cm); the middle three on top are the door (shorter, cut at the battens)
            const int Laths = 13;
            for (int k = 0; k < Laths; k++)
            {
                double t = Math.PI * (k + 0.5) / Laths;
                V3 n = BowN(t);
                V3 c0 = Bow(0, t, 0.009 + 0.006);
                bool door = Math.Abs(k - (Laths - 1) / 2.0) < 1.1;
                if (door)
                {
                    // the door's laths: between the middle bow and the end bow on the +x side, a little proud (it lies on the others' ends)
                    m.Beam("timber", new V3(0.035, c0.y, c0.z) + n * 0.003, new V3(hl - 0.06, c0.y, c0.z) + n * 0.003, 0.045, 0.012, n);
                    m.Beam("timber", new V3(-hl, c0.y, c0.z), new V3(0.03, c0.y, c0.z), 0.045, 0.012, n);
                    m.Beam("timber", new V3(hl - 0.055, c0.y, c0.z), new V3(hl, c0.y, c0.z), 0.045, 0.012, n);
                }
                else
                    m.Beam("timber", new V3(-hl, c0.y, c0.z), new V3(hl, c0.y, c0.z), 0.045, 0.012, n);
            }
            // the door's two battens across its laths, a leather hinge strap and a wooden turn-button
            double tTop0 = Math.PI * (5 + 0.5) / Laths - 0.06, tTop1 = Math.PI * (7 + 0.5) / Laths + 0.06;
            foreach (double bx in new[] { 0.09, hl - 0.11 })
            {
                V3 p0 = Bow(bx, tTop0, 0.033), p1 = Bow(bx, tTop1, 0.033);
                m.Beam("timber", p0, p1, 0.04, 0.014, (BowN(tTop0) + BowN(tTop1)).Norm);
            }
            {
                V3 h0 = Bow(0.05, Math.PI / 2, 0.03), h1 = Bow(0.015, Math.PI / 2, 0.03);
                m.Beam("rope", h0 + new V3(0, 0, -0.05), h0 + new V3(0, 0, -0.02), 0.03, 0.006, V3.Y);
                m.Beam("rope", h0 + new V3(0, 0, 0.02), h0 + new V3(0, 0, 0.05), 0.03, 0.006, V3.Y);
                V3 tb = Bow(hl - 0.03, Math.PI / 2, 0.035);
                m.Box("timber", tb + new V3(-0.02, 0.004, 0), V3.X, V3.Y, V3.Z, 0.02, 0.006, 0.035);
            }

            // ---- the net heads: from the end bow's outline (the arch + the floor line) to a rope ring inside the pot
            foreach (int s in new[] { -1, 1 })
            {
                double xo = s * (hl - 0.03), xi = s * (hl - 0.30);
                V3 ring = new V3(xi, 0.21, 0);
                const double Rr = 0.065;
                const int N = 28;
                var outline = new V3[N];
                // the outline's points by angle round the ring's centre, so each one has a partner on the ring
                for (int i = 0; i < N; i++)
                {
                    double ang = 2 * Math.PI * i / N;
                    double dy = Math.Sin(ang), dz = Math.Cos(ang);
                    // the ray from the ring's centre in the end plane: where does it meet the arch or the floor line?
                    double best = 1e9;
                    if (dy < -1e-6) best = (Y0 + 0.004 - ring.y) / dy;
                    // the arch (an ellipse round (Y0, 0)): solve ((ring.y - Y0 + r dy) / B)^2 + (r dz / A)^2 = 1
                    double ca = (dy / B) * (dy / B) + (dz / A) * (dz / A), cb = 2 * (ring.y - Y0) * dy / (B * B), cc = ((ring.y - Y0) / B) * ((ring.y - Y0) / B) - 1;
                    double r = (-cb + Math.Sqrt(cb * cb - 4 * ca * cc)) / (2 * ca);
                    if (r < best) best = r;
                    outline[i] = new V3(xo, ring.y + best * dy, best * dz);
                }
                for (int i = 0; i < N; i++)
                {
                    int j = (i + 1) % N;
                    double a0 = 2 * Math.PI * i / N, a1 = 2 * Math.PI * j / N;
                    V3 r0 = ring + new V3(0, Rr * Math.Sin(a0), Rr * Math.Cos(a0)), r1 = ring + new V3(0, Rr * Math.Sin(a1), Rr * Math.Cos(a1));
                    // the funnel sags a little in the middle
                    V3 m0 = (outline[i] + r0) / 2 + (ring - (outline[i] + r0) / 2).Norm * 0.015;
                    V3 m1 = (outline[j] + r1) / 2 + (ring - (outline[j] + r1) / 2).Norm * 0.015;
                    V3 outw = new V3(s, 0, 0);
                    m.Quad("net", outline[i], outline[j], m1, m0, outw);
                    m.Quad("net", outline[i], outline[j], m1, m0, -outw);
                    m.Quad("net", m0, m1, r1, r0, outw);
                    m.Quad("net", m0, m1, r1, r0, -outw);
                    m.Rod("rope", r0, r1, 0.007, 0.007, 5);
                }
                // two twines holding the mouth up to the top laths
                m.Rod("rope", ring + new V3(0, Rr, 0), Bow(xi, Math.PI / 2, 0.005), 0.0025, 0.0025, 4);
                m.Rod("rope", ring + new V3(0, -Rr, 0), new V3(xi, Y0 + 0.004, 0), 0.0025, 0.0025, 4);
            }

            // ---- ballast stones on the floor, a rope bridle over the top
            if (o.Stones)
            {
                m.Box("stone", new V3(-0.16, Y0 + 0.022, 0.06), new V3(0.97, 0, 0.24).Norm, V3.Y, new V3(-0.24, 0, 0.97).Norm, 0.09, 0.022, 0.06);
                m.Box("stone", new V3(0.17, Y0 + 0.019, -0.07), new V3(0.96, 0, -0.28).Norm, V3.Y, new V3(0.28, 0, 0.96).Norm, 0.08, 0.019, 0.055);
            }
            V3 knot = Bow(-0.05, Math.PI / 2, 0.03) + new V3(0, 0.012, 0);
            V3 eA = Bow(-hl + 0.03, Math.PI / 2, 0.025), eB = Bow(hl - 0.03, Math.PI / 2 - 0.35, 0.025);
            m.Rod("rope", eA, knot, 0.008, 0.008, 6);
            m.Rod("rope", knot, Bow(0.02, Math.PI / 2 - 0.12, 0.03), 0.008, 0.008, 6);
            m.Rod("rope", Bow(0.02, Math.PI / 2 - 0.12, 0.03), eB, 0.008, 0.008, 6);

            // ---- the pot rope coiled on the ground beside the pot, its end up to the bridle; a spindle buoy
            if (o.Rope)
            {
                V3 cc = new V3(-0.05, 0, hw + 0.24);
                const double Rope = 0.009;
                V3 prev = V3.Zero;
                int steps = 0;
                // three loose turns, the outer ones a layer lower, a slight wobble
                for (double a = 0; a <= 2 * Math.PI * 3.2; a += 0.22, steps++)
                {
                    double turn = a / (2 * Math.PI);
                    double r = 0.20 - 0.022 * turn + 0.006 * Math.Sin(a * 3.1);
                    V3 p = cc + new V3(r * Math.Cos(a), Rope + 0.016 * Math.Floor(turn * 0.99) * 0.9 + Rope * 0.3 * Math.Sin(a * 1.7 + 1), r * Math.Sin(a));
                    if (steps > 0) m.Rod("rope", prev, p, Rope, Rope, 6);
                    prev = p;
                }
                // up the pot's side to the bridle
                V3 side = new V3(-0.08, H * 0.55, hw + 0.012);
                m.Rod("rope", prev, side, Rope, Rope, 6);
                m.Rod("rope", side, Bow(-0.08, Math.PI / 2 - 0.5, 0.02), Rope, Rope, 6);
                m.Rod("rope", Bow(-0.08, Math.PI / 2 - 0.5, 0.02), knot, Rope, Rope, 6);
            }
            if (o.Buoy)
            {
                // a wooden spindle buoy lying on its side, red with a white band, a short pole through it
                V3 a0 = new V3(0.30, 0, hw + 0.33), dir = new V3(0.94, 0, 0.34).Norm;
                double[][] prof = { new[] { 0.0, 0.0 }, new[] { 0.03, 0.035 }, new[] { 0.09, 0.07 }, new[] { 0.17, 0.085 }, new[] { 0.25, 0.08 }, new[] { 0.33, 0.06 }, new[] { 0.40, 0.03 }, new[] { 0.43, 0.0 } };
                V3 mid = a0 + V3.Y * 0.085;
                Lathe(m, mid, dir, prof, (s0, s1) => (s0 >= 0.17 && s1 <= 0.25) ? "buoy2" : "buoy", 14);
                m.Rod("timber", mid - dir * 0.10, mid - dir * 0.30, 0.012, 0.010, 6);
                m.Rod("timber", mid + dir * 0.40, mid + dir * 0.52, 0.010, 0.010, 6);
            }
            return m.T;
        }

        // a body of revolution along dir starting at a: profile = (distance along, radius) pairs
        public static void Lathe(WhaleBoatModel.Mesh m, V3 a, V3 dir, double[][] prof, Func<double, double, string> mat, int sides)
        {
            V3 ax = dir.Norm;
            V3 e1 = V3.Cross(ax, Math.Abs(ax.y) < 0.9 ? V3.Y : V3.X).Norm, e2 = V3.Cross(ax, e1).Norm;
            for (int k = 0; k + 1 < prof.Length; k++)
            {
                double s0 = prof[k][0], r0 = prof[k][1], s1 = prof[k + 1][0], r1 = prof[k + 1][1];
                string mt = mat(s0, s1);
                for (int i = 0; i < sides; i++)
                {
                    double t0 = 2 * Math.PI * i / sides, t1 = 2 * Math.PI * (i + 1) / sides;
                    V3 d0 = e1 * Math.Cos(t0) + e2 * Math.Sin(t0), d1 = e1 * Math.Cos(t1) + e2 * Math.Sin(t1);
                    V3 p00 = a + ax * s0 + d0 * r0, p01 = a + ax * s0 + d1 * r0, p11 = a + ax * s1 + d1 * r1, p10 = a + ax * s1 + d0 * r1;
                    V3 outw = (d0 + d1) / 2 + ax * ((r0 - r1) / Math.Max(1e-6, s1 - s0));
                    if (r0 < 1e-6) m.Tri(mt, p00, p11, p10, outw);
                    else if (r1 < 1e-6) m.Tri(mt, p00, p01, p10, outw);
                    else m.Quad(mt, p00, p01, p11, p10, outw);
                }
            }
        }
    }
}
