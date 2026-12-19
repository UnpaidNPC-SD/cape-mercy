using System;
using System.Collections.Generic;
using System.Text;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The whale-rib beacon (the user: "three curved whale ribs leaned against each other, tied where they start to
    //  spread apart, a chalice set in the spread, the beacon fire burns in it"). Pure C#, no Unity: the game and the
    //  offline picture (tools\BuildingCheck "beacon" -> rajzok\csontjelzofeny.png) use the same triangles.
    //  Frame: the axis is x = z = 0, y = up, the feet stand at y 0 (the model's own ground level).
    //  Each rib is an arc of constant curvature in a vertical plane through the axis: it starts at the foot leaning
    //  INWARD (Lean0), turns upright at the contact point (where the three ribs touch and are lashed) and then bends
    //  outward, so above the lashing the ribs spread like a tulip. The ribs are flat strips: broad across the plane of
    //  the curve (width), thin along it (thickness), a knobbed head at the foot and a rounded tip.
    //  The goblet: a stem wedged in the little triangular gap between the three ribs at the contact point, a bowl that
    //  sits at the LOWEST height where it clears the ribs by GapMin, three iron clips from the rim to the ribs.
    //  Materials: bone, iron, rope, ropered, oil.
    // ==========================================================================================
    internal sealed class BeaconOptions
    {
        public int Seed = 1;                    // every tower gets a slightly different set of bones
        public double RibLength = 7.4;          // length of the rib's arc (m)
        public double Lean0 = 28;               // degrees the foot leans inward
        public double Curv = 0.19;              // curvature (1 / radius, per m)
        public double BowlRadius = 0.62;        // outer radius of the goblet's rim
        public double BowlDepth = 0.46;
        public double GapMin = 0.05;            // least air between the bowl and a rib
        public string Rope = "rope";            // lashing: "rope" (natural) or "ropered"
                public double Yaw = 90;                 // azimuth of the first rib (degrees)
    }

    internal sealed class BeaconInfo
    {
        public double ContactY, TopY, RimY, OilY, RimR, TipRadius, FootRadius, StemLen, MinGap, StemGap, CollarOff, LashAir;
        public double[] FootX = new double[3], FootZ = new double[3];
        public double BlockRadius;              // keep rocks / ice / paths out of this circle
        public List<string> Faults = new List<string>();
        public string Report()
        {
            var sb = new StringBuilder();
            sb.Append("beacon: feet r " + FootRadius.ToString("F2") + " m, ribs touch at y " + ContactY.ToString("F2") + ", tips at y " + TopY.ToString("F2")
                      + " (circle r " + TipRadius.ToString("F2") + "), stem " + StemLen.ToString("F2") + " m, bowl rim y " + RimY.ToString("F2") + " r " + RimR.ToString("F2")
                      + ", fire at y " + OilY.ToString("F2") + "; least bowl-rib gap " + MinGap.ToString("F3") + " m, stem-gap " + StemGap.ToString("F3") + " m, lashing air " + LashAir.ToString("F3") + " m");
            return sb.ToString();
        }
    }

    internal static class BeaconModel
    {
        const int Ring = 10, Seg = 28;          // sides round a rib, pieces along it

        // flat-rib size at u = 0..1 along the arc: width (across the curve's plane) and thickness
        internal static double Wd(double u)
        {
            double w = 0.05 + 0.27 * Math.Pow(1 - u, 0.85) + 0.09 * Math.Exp(-(u / 0.035) * (u / 0.035));
            return w * Round(u);
        }
        internal static double Th(double u)
        {
            double t = 0.03 + 0.15 * Math.Pow(1 - u, 0.85) + 0.06 * Math.Exp(-(u / 0.035) * (u / 0.035));
            return t * Round(u);
        }
        static double Round(double u) { return u > 0.95 ? Math.Sqrt(Math.Max(0.06, 1 - Math.Pow((u - 0.95) / 0.05, 2))) : 1; }

        sealed class Rib
        {
            public double Theta, L, Lean, K, R0, Uc, Yc;
            public V3 Radial, Side;
            // centreline point and tangent at arc length s
            public void At(double s, out double r, out double y, out double phi)
            {
                phi = -Lean + K * s;
                r = R0 + (Math.Cos(Lean) - Math.Cos(phi)) / K;
                y = (Math.Sin(phi) + Math.Sin(Lean)) / K;
            }
        }

        public static List<BoatTri> Build(BeaconOptions o, out BeaconInfo info)
        {
            if (o == null) o = new BeaconOptions();
            info = new BeaconInfo();
            var rnd = new Random(o.Seed * 7919 + 13);
            var m = new WhaleBoatModel.Mesh();
            Func<double, double> jit = a => (rnd.NextDouble() * 2 - 1) * a;

            // ---- the three ribs: a little different from one another
            var ribs = new Rib[3];
            for (int i = 0; i < 3; i++)
            {
                var b = new Rib();
                b.Theta = (o.Yaw + 120 * i + jit(2)) * Math.PI / 180;
                b.L = o.RibLength * (1 + jit(0.05));
                b.Lean = (o.Lean0 + jit(1.5)) * Math.PI / 180;
                b.K = o.Curv * (1 + jit(0.03));
                b.Uc = b.Lean / (b.K * b.L);                              // where the rib stands upright
                double dIn = Wd(b.Uc) / (2 * Math.Sqrt(3));                 // inner face of three touching flat ribs
                double rMin = dIn + Th(b.Uc) / 2;
                b.R0 = rMin + (1 - Math.Cos(b.Lean)) / b.K;
                b.Yc = Math.Sin(b.Lean) / b.K;
                b.Radial = new V3(Math.Cos(b.Theta), 0, Math.Sin(b.Theta));
                b.Side = new V3(-Math.Sin(b.Theta), 0, Math.Cos(b.Theta));
                ribs[i] = b;
                info.FootX[i] = b.R0 * b.Radial.x; info.FootZ[i] = b.R0 * b.Radial.z;
            }
            double yc = (ribs[0].Yc + ribs[1].Yc + ribs[2].Yc) / 3;
            info.ContactY = yc; info.FootRadius = (ribs[0].R0 + ribs[1].R0 + ribs[2].R0) / 3;
            double dC = Wd(ribs[0].Uc) / (2 * Math.Sqrt(3));
            foreach (Rib b in ribs) info.CollarOff = Math.Max(info.CollarOff, Math.Abs(b.Yc - yc));

            foreach (Rib b in ribs)
            {
                var rings = new V3[Seg + 1][];
                var cen = new V3[Seg + 1]; var tan = new V3[Seg + 1];
                for (int k = 0; k <= Seg; k++)
                {
                    double u = (double)k / Seg, r, y, phi;
                    b.At(u * b.L, out r, out y, out phi);
                    V3 c = b.Radial * r + V3.Y * y;
                    V3 t = b.Radial * Math.Sin(phi) + V3.Y * Math.Cos(phi);
                    V3 n = V3.Cross(b.Side, t).Norm;
                    double hw = Wd(u) / 2, ht = Th(u) / 2;
                    rings[k] = new V3[Ring];
                    for (int j = 0; j < Ring; j++)
                    {
                        double a = 2 * Math.PI * j / Ring;
                        rings[k][j] = c + b.Side * (hw * Math.Cos(a)) + n * (ht * Math.Sin(a));
                    }
                    cen[k] = c; tan[k] = t;
                    if (r + 0 > info.TipRadius && k == Seg) info.TipRadius = r;
                    if (k == Seg && y > info.TopY) info.TopY = y;
                }
                for (int k = 0; k < Seg; k++)
                    for (int j = 0; j < Ring; j++)
                    {
                        int j2 = (j + 1) % Ring;
                        V3 mid = (rings[k][j] + rings[k][j2] + rings[k + 1][j] + rings[k + 1][j2]) / 4 - (cen[k] + cen[k + 1]) / 2;
                        m.Quad("bone", rings[k][j], rings[k][j2], rings[k + 1][j2], rings[k + 1][j], mid);
                    }
                for (int j = 0; j < Ring; j++)
                {
                    int j2 = (j + 1) % Ring;
                    m.Tri("bone", cen[0], rings[0][j], rings[0][j2], -tan[0]);
                    m.Tri("bone", cen[Seg], rings[Seg][j], rings[Seg][j2], tan[Seg]);
                }
            }

            // ---- the lashing: a rope wrap between two iron bands, round the OUTSIDE of the three ribs where they touch.
            // It follows their common outline (a rounded triangle), so it never sinks into the bone.
            double y0 = yc - 0.13, y1 = yc + 0.13;
            double[] support = Outline(ribs, y0 - 0.02, y1 + 0.02);
            string rope = o.Rope;
            var turn = new List<double[]>();
            int turns = 8; double h = (y1 - y0) / turns;
            turn.Add(new[] { LashAir, y0 });
            for (int k = 0; k < turns; k++) { turn.Add(new[] { LashAir + 0.016, y0 + h * (k + 0.5) }); turn.Add(new[] { LashAir, y0 + h * (k + 1) }); }
            Wrap(m, rope, turn, support);
            foreach (double yb in new[] { y0 - 0.02, y1 })
                Wrap(m, "iron", new List<double[]> { new[] { LashAir, yb }, new[] { 0.035, yb }, new[] { 0.035, yb + 0.02 }, new[] { LashAir, yb + 0.02 }, new[] { LashAir, yb } }, support);
            info.LashAir = LashGap(ribs, support, y0 - 0.02, y1 + 0.02);
            if (info.LashAir < 0.001) info.Faults.Add("the lashing sinks into a rib (air " + info.LashAir.ToString("F3") + " m)");

            // ---- the goblet: where does the bowl fit? the lowest height with GapMin of air to every rib
            double Rb = o.BowlRadius, D = o.BowlDepth;
            double[][] bowl =
            {   // (radius, height above the bowl's bottom): the OUTSIDE, bottom to rim
                new[] { 0.045, 0.00 }, new[] { 0.11, 0.035 }, new[] { 0.21 * Rb / 0.4, 0.085 * D / 0.34 }, new[] { 0.31 * Rb / 0.4, 0.16 * D / 0.34 },
                new[] { 0.375 * Rb / 0.4, 0.25 * D / 0.34 }, new[] { Rb, D },
            };
            double yb0 = yc + 0.25, yBowl = double.NaN, gap = 0;
            for (double yb = yb0; yb < info.TopY - 0.1; yb += 0.01)
            {
                double g = BowlGap(ribs, bowl, yb);
                if (g >= o.GapMin) { yBowl = yb; gap = g; break; }
            }
            if (double.IsNaN(yBowl)) { info.Faults.Add("the goblet does not fit between the ribs (bowl r " + Rb.ToString("F2") + ")"); yBowl = info.TopY - D - 0.2; gap = BowlGap(ribs, bowl, yBowl); }
            info.MinGap = gap; info.RimY = yBowl + D; info.RimR = Rb; info.OilY = yBowl + D * 0.8; info.StemLen = yBowl - yc;

            // stem: pointed foot inside the lashing, a node half way, rings under the bowl
            double sr = 0.040;
            double sMid = (yc + yBowl) / 2;
            var stem = new List<double[]>
            {
                new[] { 0.0, yc - 0.20 }, new[] { 0.025, yc - 0.16 }, new[] { sr, yc - 0.10 }, new[] { sr, sMid - 0.09 },
                new[] { 0.075, sMid - 0.05 }, new[] { 0.085, sMid }, new[] { 0.075, sMid + 0.05 }, new[] { sr, sMid + 0.09 },
                new[] { sr, yBowl - 0.12 }, new[] { 0.065, yBowl - 0.09 }, new[] { sr, yBowl - 0.06 }, new[] { 0.06, yBowl + 0.02 },
            };
            Lathe(m, "iron", stem, 14);
            info.StemGap = dC - sr;
            if (info.StemGap < 0.003) info.Faults.Add("the stem does not fit the gap between the ribs (gap " + info.StemGap.ToString("F3") + ")");

            // bowl: outside, lip, inside (one closed profile, traversed so the (dy, -dr) normal looks out of the metal)
            var prof = new List<double[]>();
            foreach (double[] p in bowl) prof.Add(new[] { p[0], yBowl + p[1] });
            prof.Add(new[] { Rb + 0.012, yBowl + D + 0.012 });
            prof.Add(new[] { Rb - 0.025, yBowl + D + 0.012 });
            prof.Add(new[] { Rb - 0.03, yBowl + D });
            for (int i = bowl.Length - 2; i >= 0; i--) prof.Add(new[] { Math.Max(0.0, bowl[i][0] - 0.03), yBowl + bowl[i][1] + 0.03 });
            prof.Add(new[] { 0.0, yBowl + 0.06 });
            Lathe(m, "iron", prof, 22);
            // the oil: a dark disc a little below the rim (the fire sits on it)
            double ro = Rb - 0.045;
            Lathe(m, "oil", new List<double[]> { new[] { 0.0, yBowl + D * 0.8 }, new[] { ro, yBowl + D * 0.8 } }, 22, true);

            // three clips from the rim to the ribs: an iron arm and a band round the rib
            foreach (Rib b in ribs)
            {
                double s = RibAtHeight(b, yBowl + D - 0.05);
                double r, y, phi; b.At(s, out r, out y, out phi);
                double u = s / b.L;
                V3 c = b.Radial * r + V3.Y * y;
                V3 t = b.Radial * Math.Sin(phi) + V3.Y * Math.Cos(phi);
                V3 n = V3.Cross(b.Side, t).Norm;
                double ht = Th(u) / 2;
                m.Box("iron", c, t, n, b.Side, 0.03, ht + 0.018, Wd(u) / 2 + 0.018);
                V3 rimPt = b.Radial * (Rb + 0.01) + V3.Y * (yBowl + D - 0.04);
                m.Beam("iron", rimPt, c - b.Radial * (ht + 0.015), 0.03, 0.025, V3.Y);
            }

            // (no stones: the bone feet are set straight into the ice; the placing code sinks them ~0.3 m)
            info.BlockRadius = 2.0;
            return m.T;
        }

        // arc length where the rib reaches height y (searched from "from"; by default above the contact point)
        static double RibAtHeight(Rib b, double y) { return RibAtHeight(b, y, b.Uc * b.L); }

        static double RibAtHeight(Rib b, double y, double from)
        {
            double lo = from, hi = b.L;
            for (int i = 0; i < 40; i++)
            {
                double mid = (lo + hi) / 2, r, yy, phi; b.At(mid, out r, out yy, out phi);
                if (yy < y) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }

        // the least air between the bowl (bottom at yb) and the ribs' inner faces
        static double BowlGap(Rib[] ribs, double[][] bowl, double yb)
        {
            double least = double.MaxValue;
            for (int i = 0; i < bowl.Length - 1; i++)
                for (int q = 0; q <= 4; q++)
                {
                    double f = q / 4.0, br = bowl[i][0] + (bowl[i + 1][0] - bowl[i][0]) * f, by = yb + bowl[i][1] + (bowl[i + 1][1] - bowl[i][1]) * f;
                    foreach (Rib b in ribs)
                    {
                        double s = RibAtHeight(b, by), r, yy, phi; b.At(s, out r, out yy, out phi);
                        double d = r - Th(s / b.L) / 2 / Math.Max(0.5, Math.Cos(phi));
                        least = Math.Min(least, d - br);
                    }
                }
            return least;
        }

        // ---- the lashing's outline
        const double LashAir = 0.004;           // air between the bone and the inner side of the rope / bands
        const int Dirs = 72;

        // the point j of a rib's cross-section at height y (the same ring as the drawn mesh)
        static V3 SectionPoint(Rib b, double y, int j)
        {
            double s = RibAtHeight(b, y, 0), r, yy, phi; b.At(s, out r, out yy, out phi);
            V3 t = b.Radial * Math.Sin(phi) + V3.Y * Math.Cos(phi);
            V3 n = V3.Cross(b.Side, t).Norm;
            double a = 2 * Math.PI * j / Ring, u = s / b.L;
            return b.Radial * r + V3.Y * yy + b.Side * (Wd(u) / 2 * Math.Cos(a)) + n * (Th(u) / 2 * Math.Sin(a));
        }

        // how far the three ribs reach from the axis in each of Dirs directions, between two heights
        static double[] Outline(Rib[] ribs, double lo, double hi)
        {
            var sup = new double[Dirs];
            for (int q = 0; q <= 10; q++)
                foreach (Rib b in ribs)
                    for (int j = 0; j < Ring; j++)
                    {
                        V3 p = SectionPoint(b, lo + (hi - lo) * q / 10, j);
                        for (int d = 0; d < Dirs; d++)
                        {
                            double a = 2 * Math.PI * d / Dirs;
                            sup[d] = Math.Max(sup[d], p.x * Math.Cos(a) + p.z * Math.Sin(a));
                        }
                    }
            return sup;
        }

        // radius of the outline, pushed out by off, along direction d
        static double OutlineRadius(double[] sup, int d, double off)
        {
            double r = double.MaxValue;
            for (int e = 0; e < Dirs; e++)
            {
                double c = Math.Cos(2 * Math.PI * (d - e) / Dirs);
                if (c > 0.1) r = Math.Min(r, (sup[e] + off) / c);
            }
            return r;
        }

        // the least air between the bone and the straight inner faces of the wrap
        static double LashGap(Rib[] ribs, double[] sup, double lo, double hi)
        {
            var inner = new V3[Dirs];
            for (int d = 0; d < Dirs; d++)
            {
                double a = 2 * Math.PI * d / Dirs, r = OutlineRadius(sup, d, LashAir);
                inner[d] = new V3(r * Math.Cos(a), 0, r * Math.Sin(a));
            }
            double least = double.MaxValue;
            for (int q = 0; q <= 20; q++)
                foreach (Rib b in ribs)
                    for (int j = 0; j < Ring; j++)
                    {
                        V3 p = SectionPoint(b, lo + (hi - lo) * q / 20, j);
                        for (int d = 0; d < Dirs; d++)
                        {
                            V3 e = inner[(d + 1) % Dirs] - inner[d], w = p - inner[d];
                            least = Math.Min(least, (e.x * w.z - e.z * w.x) / Math.Sqrt(e.x * e.x + e.z * e.z));
                        }
                    }
            return least;
        }

        // like Lathe, but the profile is (distance outside the outline, y)
        static void Wrap(WhaleBoatModel.Mesh m, string mat, List<double[]> p, double[] sup)
        {
            for (int i = 0; i < p.Count - 1; i++)
            {
                double dr = p[i + 1][0] - p[i][0], dy = p[i + 1][1] - p[i][1];
                for (int j = 0; j < Dirs; j++)
                {
                    int j2 = (j + 1) % Dirs;
                    double a0 = 2 * Math.PI * j / Dirs, a1 = 2 * Math.PI * (j + 1) / Dirs, am = (a0 + a1) / 2;
                    double r0 = OutlineRadius(sup, j, p[i][0]), r1 = OutlineRadius(sup, j2, p[i][0]);
                    double r2 = OutlineRadius(sup, j2, p[i + 1][0]), r3 = OutlineRadius(sup, j, p[i + 1][0]);
                    V3 A = new V3(r0 * Math.Cos(a0), p[i][1], r0 * Math.Sin(a0)), B = new V3(r1 * Math.Cos(a1), p[i][1], r1 * Math.Sin(a1));
                    V3 C = new V3(r2 * Math.Cos(a1), p[i + 1][1], r2 * Math.Sin(a1)), Dd = new V3(r3 * Math.Cos(a0), p[i + 1][1], r3 * Math.Sin(a0));
                    m.Quad(mat, A, B, C, Dd, new V3(Math.Cos(am) * dy, -dr, Math.Sin(am) * dy));
                }
            }
        }

        // a solid of revolution round the y axis from a profile of (radius, y); the outward side is the (dy, -dr) normal
        static void Lathe(WhaleBoatModel.Mesh m, string mat, List<double[]> p, int sides, bool disc = false)
        {
            for (int i = 0; i < p.Count - 1; i++)
            {
                double dr = p[i + 1][0] - p[i][0], dy = p[i + 1][1] - p[i][1];
                if (disc) { dr = 0; dy = 1; }
                for (int j = 0; j < sides; j++)
                {
                    double a0 = 2 * Math.PI * j / sides, a1 = 2 * Math.PI * (j + 1) / sides, am = (a0 + a1) / 2;
                    V3 A = new V3(p[i][0] * Math.Cos(a0), p[i][1], p[i][0] * Math.Sin(a0)), B = new V3(p[i][0] * Math.Cos(a1), p[i][1], p[i][0] * Math.Sin(a1));
                    V3 C = new V3(p[i + 1][0] * Math.Cos(a1), p[i + 1][1], p[i + 1][0] * Math.Sin(a1)), Dd = new V3(p[i + 1][0] * Math.Cos(a0), p[i + 1][1], p[i + 1][0] * Math.Sin(a0));
                    V3 outward = new V3(Math.Cos(am) * dy, -dr, Math.Sin(am) * dy);
                    m.Quad(mat, A, B, C, Dd, outward);
                }
            }
        }
    }
}
