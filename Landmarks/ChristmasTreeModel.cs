using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The Christmas tree (user, 2026-12-19): a log trunk with whale ribs lashed to it as branches, five tiers, each tier
    //  turned a little from the one below so the ribs do not fall on each other; fewer and shorter ribs upwards. Each rib
    //  slopes down from the trunk and curves back to nearly level at its end; a crab-pot buoy or a coloured paper lantern hangs in the crook just
    //  before the curl (it cannot slide off), a yellow lantern stands on the top of the log. Pure C#, no Unity.
    //  Frame: the trunk's foot at x = z = 0, y = 0 (ground level; the log goes Sink deeper). Materials: log, logend, bone,
    //  rope, buoy, buoy2 (+ lanred / langreen / lanyellow boxes with Preview only: in the game the lanterns are the game's
    //  own paper lantern items, placed by Effects\TradeHouse.ChristmasTree.cs).
    // ==========================================================================================
    internal sealed class ChristmasTreeOptions
    {
        public double TrunkH = 4.1, TrunkR0 = 0.19, TrunkR1 = 0.13, Sink = 0.3;
        public double[] TierY = { 1.62, 2.20, 2.75, 3.27, 3.75 };       // height of each tier's lashing
        public double[] TierLen = { 1.9, 1.6, 1.3, 1.0, 0.72 };         // rib length (straight, root to tip)
        public int[] TierN = { 8, 8, 7, 6, 5 };                          // ribs per tier
        public double TierTurn = 17;                                     // extra turn per tier (deg) besides half a rib gap
        public double Jitter = 12;                                       // each rib may turn this much (deg) to keep its hung thing clear
        public double Drop1 = 0.21, Drop2 = 0.34, DropTip = 0.32;     // Bezier drops per m of rib: steeply down from the log, the end levels out
        public double RopeLen = 0.08;                                    // rope from the rib's underside to the hung thing's top
        public bool Preview;                                             // lantern stand-in boxes (BuildingCheck picture)
    }

    internal sealed class ChristmasTreeInfo
    {
        public sealed class Lantern { public V3 Top, Side; public int Color; }    // Color: 0 red, 1 green, 2 yellow
        public List<Lantern> Lanterns = new List<Lantern>();
        public V3 TopStand;                                                       // where the top lantern's bottom stands
        public int Ribs, Buoys;
        public double Height, Reach, LowestHang = double.MaxValue;
        public List<string> Faults = new List<string>();

        public string Report()
        {
            return "christmas tree: " + Ribs + " ribs in 5 tiers, " + Buoys + " buoys, " + (Lanterns.Count + 1) + " lanterns, trunk "
                   + Height.ToString("F1") + " m, reach " + Reach.ToString("F2") + " m, lowest hanging thing " + LowestHang.ToString("F2") + " m above the ground";
        }
    }

    internal static class ChristmasTreeModel
    {
        public const double LanternW = 0.23, LanternH = 0.46, BuoyR = 0.085, BuoyH = 0.61;
        const int Ring = 8, Seg = 18;
        public static readonly string[] LanternKeys = { "lantern e red", "lantern e green", "lantern e yellow" };

        sealed class Hung { public V3 top; public double r, h; public string what; }

        public static List<BoatTri> Build(ChristmasTreeOptions o, out ChristmasTreeInfo info)
        {
            if (o == null) o = new ChristmasTreeOptions();
            info = new ChristmasTreeInfo();
            var m = new WhaleBoatModel.Mesh();
            Func<double, double> trunkR = y => o.TrunkR0 + (o.TrunkR1 - o.TrunkR0) * Math.Max(0, Math.Min(1, y / o.TrunkH));

            // ---- the log: a slight flare at the foot, a light end grain on top
            var prof = new List<double[]> { new[] { 0.0, o.TrunkR0 + 0.03 }, new[] { o.Sink + 0.15, o.TrunkR0 + 0.01 } };
            for (int k = 1; k <= 6; k++) { double y = o.TrunkH * k / 6; prof.Add(new[] { o.Sink + y, trunkR(y) }); }
            prof.Add(new[] { o.Sink + o.TrunkH, 0.0 });
            CrabTrapModel.Lathe(m, new V3(0, -o.Sink, 0), V3.Y, prof.ToArray(), (s0, s1) => s1 - s0 < 1e-9 ? "logend" : "log", 14);
            info.Height = o.TrunkH;
            info.TopStand = new V3(0, o.TrunkH, 0);

            var ribs = new List<V3[]>(); var ribR = new List<double[]>();     // rib centre samples and their radii (overlap check)
            var hung = new List<Hung>();
            int lanternNo = 0;
            double turn = 0;
            for (int t = 0; t < o.TierY.Length; t++)
            {
                int n = o.TierN[t];
                double h = o.TierY[t], L = o.TierLen[t], r0 = trunkR(h);
                if (t > 0) turn = BestTurn(o, h, L, r0, n, turn + 180.0 / n + o.TierTurn, ribs, ribR, hung);
                // the rope band round the log at this tier
                CrabTrapModel.Lathe(m, new V3(0, h - 0.07, 0), V3.Y, new[] { new[] { 0.0, r0 + 0.012 }, new[] { 0.02, r0 + 0.022 }, new[] { 0.12, r0 + 0.022 }, new[] { 0.14, r0 + 0.012 } }, (a, b) => "rope", 14);
                for (int i = 0; i < n; i++)
                {
                    V3 rad, side; Func<double, V3> pos, tan; Func<double, double> hw, ht;
                    Path(o, h, L, r0, RibAngle(o, h, L, r0, turn + 360.0 * i / n, i % 2 == 0, ribs, ribR, hung), out rad, out side, out pos, out tan, out hw, out ht);

                    var rings = new V3[Seg + 1][]; var cen = new V3[Seg + 1]; var tg = new V3[Seg + 1]; var rr = new double[Seg + 1];
                    for (int k = 0; k <= Seg; k++)
                    {
                        double u = (double)k / Seg;
                        V3 c = pos(u), tt = tan(u), nn = V3.Cross(side, tt).Norm;
                        rings[k] = new V3[Ring];
                        for (int j = 0; j < Ring; j++)
                        {
                            double an = 2 * Math.PI * j / Ring;
                            rings[k][j] = c + side * (hw(u) * Math.Cos(an)) + nn * (ht(u) * Math.Sin(an));
                        }
                        cen[k] = c; tg[k] = tt; rr[k] = hw(u);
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
                        m.Tri("bone", cen[0], rings[0][j], rings[0][j2], -tg[0]);
                        m.Tri("bone", cen[Seg], rings[Seg][j], rings[Seg][j2], tg[Seg]);
                    }
                    ribs.Add(cen); ribR.Add(rr);
                    info.Ribs++;
                    info.Reach = Math.Max(info.Reach, Math.Sqrt(cen[Seg].x * cen[Seg].x + cen[Seg].z * cen[Seg].z));

                    // the lashing at the root: a rope wrap round the rib just outside the log
                    {
                        double u = 0.07; V3 c = pos(u), tt = tan(u), nn = V3.Cross(side, tt).Norm;
                        m.Box("rope", c, tt, nn, side, 0.035, ht(u) + 0.015, hw(u) + 0.015);
                    }

                    // the crook: the lowest point of the rib's outer half; a rope knot round it, a rope down
                    double ul = Crook(pos);
                    V3 cr = pos(ul), ct = tan(ul), cn = V3.Cross(side, ct).Norm;
                    m.Box("rope", cr, ct, cn, side, 0.025, ht(ul) + 0.012, hw(ul) + 0.012);
                    V3 hook = cr - V3.Y * (ht(ul) + 0.012), top = hook - V3.Y * o.RopeLen;
                    m.Rod("rope", hook, top, 0.011, 0.011, 5);

                    bool lantern = i % 2 == 0;
                    if (lantern)
                    {
                        int col = lanternNo++ % 3;
                        info.Lanterns.Add(new ChristmasTreeInfo.Lantern { Top = top, Side = side, Color = col });
                        hung.Add(new Hung { top = top, r = LanternW * 0.62, h = LanternH, what = "lantern" });
                        if (o.Preview) LanternBox(m, top, rad, side, col);
                    }
                    else
                    {
                        Buoy(m, top);
                        info.Buoys++;
                        hung.Add(new Hung { top = top, r = BuoyR, h = BuoyH, what = "buoy" });
                    }
                    info.LowestHang = Math.Min(info.LowestHang, top.y - hung[hung.Count - 1].h);
                }
            }
            if (o.Preview) LanternBox(m, info.TopStand + V3.Y * LanternH, V3.X, V3.Z, 2);

            // ---- checks: nothing hung touches a rib, the log, another hung thing or the ground
            for (int a = 0; a < hung.Count; a++)
            {
                Hung p = hung[a];
                double yTop = p.top.y, yBot = p.top.y - p.h;
                if (yBot < 0.2) info.Faults.Add(p.what + " " + a + " hangs " + yBot.ToString("F2") + " m above the ground");
                double dl = Math.Sqrt(p.top.x * p.top.x + p.top.z * p.top.z);
                if (dl < p.r + o.TrunkR0 + 0.03) info.Faults.Add(p.what + " " + a + " touches the log");
                for (int b = 0; b < ribs.Count; b++)
                    for (int k = 0; k < ribs[b].Length; k++)
                    {
                        V3 c = ribs[b][k]; double rr = ribR[b][k];
                        if (c.y - rr > yTop || c.y + rr < yBot) continue;
                        double dx = c.x - p.top.x, dz = c.z - p.top.z;
                        if (Math.Sqrt(dx * dx + dz * dz) < p.r + rr) { info.Faults.Add(p.what + " " + a + " touches rib " + b); b = ribs.Count; break; }
                    }
                for (int b = a + 1; b < hung.Count; b++)
                {
                    Hung q = hung[b];
                    if (q.top.y - q.h > yTop || q.top.y < yBot) continue;
                    double dx = q.top.x - p.top.x, dz = q.top.z - p.top.z;
                    if (Math.Sqrt(dx * dx + dz * dz) < p.r + q.r) info.Faults.Add(p.what + " " + a + " touches " + q.what + " " + b);
                }
            }
            return m.T;
        }

        // one rib: cubic Bezier in its (out, up) plane, down from the log (~35 deg), curving to nearly level at the end; bearing in degrees
        static void Path(ChristmasTreeOptions o, double h, double L, double r0, double deg, out V3 rad, out V3 side,
                         out Func<double, V3> pos, out Func<double, V3> tan, out Func<double, double> hw, out Func<double, double> ht)
        {
            double a = deg * Math.PI / 180;
            V3 rd = new V3(Math.Cos(a), 0, Math.Sin(a)); rad = rd; side = new V3(-Math.Sin(a), 0, Math.Cos(a));
            V3 root = rd * (r0 - 0.03) + V3.Y * h;
            double[] px = { 0, 0.5 * L, 0.80 * L, L }, py = { 0, -o.Drop1 * L, -o.Drop2 * L, -o.DropTip * L };
            pos = u => root + rd * Bez(px, u) + V3.Y * Bez(py, u);
            tan = u => (rd * BezD(px, u) + V3.Y * BezD(py, u)).Norm;
            double W = 0.045 + 0.02 * L;
            Func<double, double> w = u => W * (1 - 0.5 * u) * Round(u);
            hw = w; ht = u => 0.62 * w(u);
        }

        // the crook: the lowest point of the rib's outer half (where the rope sits)
        static double Crook(Func<double, V3> pos)
        {
            double ul = 0.5, low = double.MaxValue;
            for (double u = 0.5; u <= 1.0; u += 0.01) { double y = pos(u).y; if (y < low) { low = y; ul = u; } }
            return ul;
        }

        // The tier's turn (deg) that keeps its hung things furthest from the lower tiers' ribs and hung things (and its ribs
        // from the lower hung things); among equally good turns the one nearest 'pref' (half a rib gap plus a little twist).
        static double BestTurn(ChristmasTreeOptions o, double h, double L, double r0, int n, double pref, List<V3[]> ribs, List<double[]> ribR, List<Hung> hung)
        {
            double best = pref, bestGap = double.MinValue, gapDeg = 360.0 / n;
            for (double d = 0; d < gapDeg; d += 2)
            {
                double turn = pref + d, worst = double.MaxValue;
                for (int i = 0; i < n && worst > bestGap; i++)
                {
                    V3 rad, side; Func<double, V3> pos, tan; Func<double, double> hw, ht;
                    worst = Math.Min(worst, RibGap(o, h, L, r0, RibAngle(o, h, L, r0, turn + 360.0 * i / n, i % 2 == 0, ribs, ribR, hung), i % 2 == 0, ribs, ribR, hung));
                }
                double score = Math.Min(worst, 0.25) - 0.0005 * Math.Min(d, gapDeg - d);   // above 25 cm clearance: keep near pref
                if (score > bestGap + 1e-9) { bestGap = score; best = turn; }
            }
            return best;
        }

        // one rib's bearing within +-Jitter of base that keeps it and its hung thing clearest (small turns preferred)
        static double RibAngle(ChristmasTreeOptions o, double h, double L, double r0, double baseDeg, bool lantern, List<V3[]> ribs, List<double[]> ribR, List<Hung> hung)
        {
            if (hung.Count == 0) return baseDeg;
            double best = baseDeg, bestS = double.MinValue;
            for (double j = 0; j <= o.Jitter; j += 1)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    if (j == 0 && sg > 0) continue;
                    double d = baseDeg + sg * j;
                    double sc = Math.Min(RibGap(o, h, L, r0, d, lantern, ribs, ribR, hung), 0.15) - 0.001 * j;
                    if (sc > bestS + 1e-9) { bestS = sc; best = d; }
                }
            return best;
        }

        // the clearance of one rib (bearing deg) and its hung thing from the lower ribs and hung things
        static double RibGap(ChristmasTreeOptions o, double h, double L, double r0, double deg, bool lantern, List<V3[]> ribs, List<double[]> ribR, List<Hung> hung)
        {
            V3 rad, side; Func<double, V3> pos, tan; Func<double, double> hw, ht;
            Path(o, h, L, r0, deg, out rad, out side, out pos, out tan, out hw, out ht);
            double ul = Crook(pos);
            var p = new Hung { top = pos(ul) - V3.Y * (ht(ul) + 0.012 + o.RopeLen) };
            if (lantern) { p.r = LanternW * 0.62; p.h = LanternH; } else { p.r = BuoyR; p.h = BuoyH; }
            double worst = Gap(p, ribs, ribR, hung);
            for (int k = 0; k <= Seg; k += 2)
            {
                double u = (double)k / Seg; V3 c = pos(u); double rr = hw(u);
                foreach (Hung q in hung)
                {
                    if (c.y - rr > q.top.y || c.y + rr < q.top.y - q.h) continue;
                    double dx = c.x - q.top.x, dz = c.z - q.top.z;
                    worst = Math.Min(worst, Math.Sqrt(dx * dx + dz * dz) - q.r - rr);
                }
            }
            return worst;
        }

        // the smallest horizontal clearance of a hung thing from the ribs and hung things it shares heights with
        static double Gap(Hung p, List<V3[]> ribs, List<double[]> ribR, List<Hung> hung)
        {
            double g = double.MaxValue, yTop = p.top.y, yBot = p.top.y - p.h;
            for (int b = 0; b < ribs.Count; b++)
                for (int k = 0; k < ribs[b].Length; k++)
                {
                    V3 c = ribs[b][k]; double rr = ribR[b][k];
                    if (c.y - rr > yTop || c.y + rr < yBot) continue;
                    double dx = c.x - p.top.x, dz = c.z - p.top.z;
                    g = Math.Min(g, Math.Sqrt(dx * dx + dz * dz) - p.r - rr);
                }
            foreach (Hung q in hung)
            {
                if (q.top.y - q.h > yTop || q.top.y < yBot) continue;
                double dx = q.top.x - p.top.x, dz = q.top.z - p.top.z;
                g = Math.Min(g, Math.Sqrt(dx * dx + dz * dz) - p.r - q.r);
            }
            return g;
        }

        static double Bez(double[] p, double u)
        {
            double v = 1 - u;
            return v * v * v * p[0] + 3 * v * v * u * p[1] + 3 * v * u * u * p[2] + u * u * u * p[3];
        }
        static double BezD(double[] p, double u)
        {
            double v = 1 - u;
            return 3 * v * v * (p[1] - p[0]) + 6 * v * u * (p[2] - p[1]) + 3 * u * u * (p[3] - p[2]);
        }
        static double Round(double u) { return u > 0.94 ? Math.Sqrt(Math.Max(0.08, 1 - Math.Pow((u - 0.94) / 0.06, 2))) : 1; }

        // the crab pots' wooden spindle buoy, hanging upright from 'top': a short pole, the red body with a white band, a pole below
        static void Buoy(WhaleBoatModel.Mesh m, V3 top)
        {
            double[][] prof = { new[] { 0.0, 0.0 }, new[] { 0.03, 0.035 }, new[] { 0.09, 0.07 }, new[] { 0.17, 0.085 }, new[] { 0.25, 0.08 }, new[] { 0.33, 0.06 }, new[] { 0.40, 0.03 }, new[] { 0.43, 0.0 } };
            V3 down = -V3.Y, a = top + down * 0.08;
            m.Rod("timber", top, a + down * 0.02, 0.011, 0.011, 6);
            CrabTrapModel.Lathe(m, a, down, prof, (s0, s1) => (s0 >= 0.17 && s1 <= 0.25) ? "buoy2" : "buoy", 12);
            m.Rod("timber", a + down * 0.41, a + down * 0.53, 0.010, 0.009, 6);
        }

        // a stand-in box for a paper lantern (pictures only)
        static void LanternBox(WhaleBoatModel.Mesh m, V3 top, V3 rad, V3 side, int col)
        {
            string mat = col == 0 ? "lanred" : col == 1 ? "langreen" : "lanyellow";
            m.Box(mat, top - V3.Y * (LanternH / 2), rad, V3.Y, side, LanternW / 2, LanternH / 2, LanternW / 2);
        }
    }
}
