using System;
using System.Collections.Generic;
using System.Text;
using R = LampOilIsland.BuildingRules;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The building validator. It runs on a rule-based house (Model) right after it is built, and
    //  lists every structural fault: type, part name, position (house-local and island-local).
    //  Checks (thresholds: BuildingRules.cs):
    //   FLOATING  a part touches nothing within ContactTol: the search goes down, sideways and to
    //             the neighbours (every part's distance to every other part and to the ground), then
    //             everything must be connected to a part standing on the ground
    //   GAP       neighbouring parts GapMin..GapMax apart       OVERLAP  pushed into each other > OverlapMax
    //   CHIMNEY   only over a stove, top ChimneyAboveRoofMin..Max over the roof, at most ChimneysPerHouseMax
    //   OPENING   window / door edges on the grid, MinPier from corners, other openings and joining walls,
    //             MinLintel under the wall plate, windows at least MinWindowSill high
    //   GRID      plan sizes on the grid
    //   GROUND    plinth / porch base reach FoundationEmbedMin under the ground; floor FloorClearMin..Max over it
    //   SUNK      a part (not a foundation) reaches into the ground
    //   STEPS     every step reaches the ground; risers at most StepRiseMax and even
    //   PILE      piles reach PileEmbedMin into the ground
    //   LAMP      a lamp hangs on a hook / bracket that is fixed to a wall, post or beam
    //   SWING     a swing door's leaf hits a part on its way (furniture is not in the model: the fittings checks look at it)
    //  Pure C#: the game and tools\BuildingCheck run the same code.
    // ==========================================================================================
    internal sealed class BuildingIssue
    {
        public string Type, Part, Detail;
        public V3 House, Island;
        public override string ToString()
        {
            return Type.PadRight(9) + " '" + Part + "' at house " + House + ", island (" + Island.x.ToString("F1") + ", " + Island.y.ToString("F2")
                   + ", " + Island.z.ToString("F1") + "): " + Detail;
        }
    }

    internal static class BuildingCheck
    {
        public static List<BuildingIssue> Run(Model m)
        {
            var issues = new List<BuildingIssue>();
            Grid(m, issues);
            Openings(m, issues);
            Swings(m, issues);
            double[,] dist = Distances(m);
            Pairs(m, dist, issues);
            Floating(m, dist, issues);
            Ground(m, issues);
            StairsCheck(m, issues);
            Chimneys(m, issues);
            Lamps(m, dist, issues);
            Mesh(m, issues);
            return issues;
        }

        public static string Report(Model m, List<BuildingIssue> issues)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== " + m.Name + ": " + m.Parts.Count + " parts, " + m.Walls.Count + " walls, " + m.Stairs.Count + " stairs; "
                          + (issues.Count == 0 ? "NO FAULTS" : issues.Count + " FAULT(S)") + " ===");
            var counts = new SortedDictionary<string, int>();
            foreach (BuildingIssue i in issues) { int c; counts.TryGetValue(i.Type, out c); counts[i.Type] = c + 1; }
            if (counts.Count > 0)
            {
                var parts = new List<string>();
                foreach (var kv in counts) parts.Add(kv.Key + " " + kv.Value);
                sb.AppendLine("by type: " + string.Join(", ", parts.ToArray()));
            }
            foreach (BuildingIssue i in issues) sb.AppendLine(i.ToString());
            return sb.ToString();
        }

        private static void Add(Model m, List<BuildingIssue> l, string type, string part, V3 p, string detail)
        {
            l.Add(new BuildingIssue { Type = type, Part = part, House = p, Island = m.ToIsland(p), Detail = detail });
        }

        private static string F(double v) { return v.ToString("F2"); }
        private static string Cm(double v) { return (v * 100).ToString("F0") + " cm"; }

        // ---------------------------------------------------------------- GRID

        private static bool OnGrid(double v)
        {
            double k = v / R.Grid;
            return Math.Abs(k - Math.Round(k)) * R.Grid <= R.GridTol;
        }

        private static void Grid(Model m, List<BuildingIssue> l)
        {
            foreach (var kv in m.GridValues)
                if (!OnGrid(kv.Value)) Add(m, l, "GRID", kv.Key, V3.Zero, F(kv.Value) + " m is not on the " + F(R.Grid) + " m grid");
        }

        // ---------------------------------------------------------------- OPENING

        private static void Openings(Model m, List<BuildingIssue> l)
        {
            foreach (WallSpec w in m.Walls)
            {
                // where other walls join this one (their extent along this wall)
                var joins = new List<double[]>();
                foreach (WallSpec o in m.Walls)
                {
                    if (o == w || o.Axis == w.Axis) continue;
                    double face0 = w.Line - w.T / 2 - 1e-6, face1 = w.Line + w.T / 2 + 1e-6;
                    // o runs across: it joins if one of its ends reaches this wall's faces
                    bool reaches = (o.U0 <= face1 + R.ContactTol && o.U0 >= face0 - R.ContactTol) || (o.U1 >= face0 - R.ContactTol && o.U1 <= face1 + R.ContactTol)
                                   || (o.U0 < face0 && o.U1 > face1);
                    if (reaches && o.Line >= w.U0 - 1e-6 && o.Line <= w.U1 + 1e-6) joins.Add(new[] { o.Line - o.T / 2, o.Line + o.T / 2 });
                }
                var ops = new List<Opening>(w.Openings);
                ops.Sort((a, b) => a.U0.CompareTo(b.U0));
                foreach (Opening o in ops)
                {
                    string n = w.Name + " " + o.Name;
                    V3 c = w.P((o.U0 + o.U1) / 2, (o.Y0 + o.Y1) / 2, 0);
                    foreach (double v in new[] { o.U0, o.U1, o.Y0, o.Y1 })
                        if (!OnGrid(v)) { Add(m, l, "OPENING", n, c, "edge " + F(v) + " m is not on the wall panel grid (" + F(R.Grid) + " m)"); break; }
                    if (o.U0 - w.U0 < R.MinPier - 1e-6 || w.U1 - o.U1 < R.MinPier - 1e-6)
                        Add(m, l, "OPENING", n, c, "too close to the corner: " + Cm(Math.Min(o.U0 - w.U0, w.U1 - o.U1)) + " of wall left (rule " + Cm(R.MinPier) + ")");
                    foreach (double[] j in joins)
                    {
                        double gap = Math.Max(j[0] - o.U1, o.U0 - j[1]);
                        if (gap < R.MinPier - 1e-6)
                            Add(m, l, "OPENING", n, c, (gap < 0 ? "a joining wall runs into it" : "only " + Cm(gap) + " from a joining wall") + " (rule " + Cm(R.MinPier) + ")");
                    }
                    if (w.Y1 - o.Y1 < R.MinLintel - 1e-6)
                        Add(m, l, "OPENING", n, c, "only " + Cm(w.Y1 - o.Y1) + " of wall above it (rule " + Cm(R.MinLintel) + ")");
                    if (o.Kind == OpeningKind.Window && o.Y0 < R.MinWindowSill - 1e-6)
                        Add(m, l, "OPENING", n, c, "window sill only " + Cm(o.Y0) + " above the floor (rule " + Cm(R.MinWindowSill) + ")");
                    if (o.Kind == OpeningKind.Door && Math.Abs(o.Y0) > 1e-6)
                        Add(m, l, "OPENING", n, c, "a door must start at the floor (it starts at " + F(o.Y0) + " m)");
                }
                for (int i = 1; i < ops.Count; i++)
                {
                    double gap = ops[i].U0 - ops[i - 1].U1;
                    if (gap < R.MinPier - 1e-6)
                        Add(m, l, "OPENING", w.Name + " " + ops[i].Name, w.P((ops[i].U0 + ops[i - 1].U1) / 2, ops[i].Y0, 0),
                            (gap < 0 ? "overlaps" : "only " + Cm(gap) + " from") + " '" + ops[i - 1].Name + "' (rule " + Cm(R.MinPier) + ")");
                }
            }
        }

        // ---------------------------------------------------------------- SWING

        private static void Swings(Model m, List<BuildingIssue> l)
        {
            foreach (SwingSpec s in m.Swings)
                for (int side = -1; side <= 1; side += 2)
                {
                    double max = side > 0 ? s.MaxOut : s.MaxIn;
                    var hit = new HashSet<Part>();
                    for (double deg = 5; deg <= max + 1e-6; deg += 5)
                    {
                        Part leaf = s.At(side * deg);
                        foreach (Part p in m.Parts)
                        {
                            if (p == s.Leaf || hit.Contains(p) || BoxGap(leaf, p) > 0) continue;
                            double d = Distance(leaf, p);
                            if (d >= -R.SwingTol) continue;
                            hit.Add(p);
                            Add(m, l, "SWING", s.Leaf.Name, Between(leaf, p), "opening " + (side > 0 ? "outwards" : "inwards") + " it hits '" + p.Name + "' at "
                                + deg.ToString("F0") + " deg (" + Cm(-d) + " deep, rule " + Cm(R.SwingTol) + ")");
                        }
                    }
                }
        }

        // ---------------------------------------------------------------- distances between parts (separating axis test)

        // signed distance: > 0 apart by (at least) that much, < 0 pushed into each other that deep
        public static double Distance(Part a, Part b)
        {
            V3 ax;
            return Distance(a, b, out ax);
        }

        // ... and the axis that separates them most (pointing from a to b)
        public static double Distance(Part a, Part b, out V3 sepAxis)
        {
            sepAxis = V3.Y;
            var axes = new List<V3>();
            foreach (V3 n in a.FaceN) Part.AddDir(axes, n);
            foreach (V3 n in b.FaceN) Part.AddDir(axes, n);
            foreach (V3 ea in a.EdgeDirs)
                foreach (V3 eb in b.EdgeDirs)
                {
                    V3 c = V3.Cross(ea, eb);
                    if (c.Len > 1e-6) Part.AddDir(axes, c.Norm);
                }
            double best = double.MinValue;
            foreach (V3 ax in axes)
            {
                double a0, a1, b0, b1;
                Project(a, ax, out a0, out a1);
                Project(b, ax, out b0, out b1);
                double s = Math.Max(b0 - a1, a0 - b1);
                if (s > best) { best = s; sepAxis = b0 - a1 >= a0 - b1 ? ax : -ax; }
            }
            return best;
        }

        private static void Project(Part p, V3 ax, out double lo, out double hi)
        {
            lo = double.MaxValue; hi = double.MinValue;
            foreach (V3 v in p.Verts) { double d = V3.Dot(v, ax); if (d < lo) lo = d; if (d > hi) hi = d; }
        }

        private static double BoxGap(Part a, Part b)
        {
            double dx = Math.Max(a.Min.x - b.Max.x, b.Min.x - a.Max.x), dy = Math.Max(a.Min.y - b.Max.y, b.Min.y - a.Max.y), dz = Math.Max(a.Min.z - b.Max.z, b.Min.z - a.Max.z);
            return Math.Max(dx, Math.Max(dy, dz));
        }

        // all pair distances (NaN = too far apart to matter)
        private static double[,] Distances(Model m)
        {
            int n = m.Parts.Count;
            var d = new double[n, n];
            for (int i = 0; i < n; i++)
            {
                d[i, i] = double.NaN;
                for (int j = i + 1; j < n; j++)
                {
                    double v = BoxGap(m.Parts[i], m.Parts[j]) > R.NeighbourReach ? double.NaN : Distance(m.Parts[i], m.Parts[j]);
                    d[i, j] = v; d[j, i] = v;
                }
            }
            return d;
        }

        private static V3 Between(Part a, Part b)
        {
            V3 ca = Clamp(a.Center, b), cb = Clamp(b.Center, a);
            return (ca + cb) * 0.5;
        }

        private static V3 Clamp(V3 p, Part b)
        {
            return new V3(Math.Max(b.Min.x, Math.Min(b.Max.x, p.x)), Math.Max(b.Min.y, Math.Min(b.Max.y, p.y)), Math.Max(b.Min.z, Math.Min(b.Max.z, p.z)));
        }

        // pairs that may push into each other on purpose
        private static bool OverlapAllowed(Part a, Part b)
        {
            return Is(a, b, PartKind.Chimney, PartKind.Roof) || Is(a, b, PartKind.Chimney, PartKind.Ridge) || Is(a, b, PartKind.Chimney, PartKind.Ceiling);
        }

        private static bool Is(Part a, Part b, PartKind k1, PartKind k2)
        {
            return (a.Kind == k1 && b.Kind == k2) || (a.Kind == k2 && b.Kind == k1);
        }

        // ---------------------------------------------------------------- GAP / OVERLAP

        private static void Pairs(Model m, double[,] d, List<BuildingIssue> l)
        {
            int n = m.Parts.Count;
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    double v = d[i, j];
                    if (double.IsNaN(v)) continue;
                    Part a = m.Parts[i], b = m.Parts[j];
                    if (v > R.GapMin && v <= R.GapMax && Facing(a, b) && !Filled(m, a, b))
                        Add(m, l, "GAP", a.Name, Between(a, b), Cm(v) + " gap to '" + b.Name + "' (rule: touch, or at least " + Cm(R.GapMax) + " apart)");
                    else if (v < -R.OverlapMax && !OverlapAllowed(a, b))
                        Add(m, l, "OVERLAP", a.Name, Between(a, b), "pushed " + Cm(-v) + " into '" + b.Name + "' (rule: at most " + Cm(R.OverlapMax) + ")");
                }
        }

        // is the space between a and b taken by a third part (e.g. a window jamb between the wall and the window head)?
        // Do the two near sides face each other (their shadows along the separating axis overlap), or are the parts only
        // corner to corner? Only facing parts can have a gap between them.
        internal static bool Facing(Part a, Part b)
        {
            V3 ax;
            Distance(a, b, out ax);
            V3 e1 = V3.Cross(ax, Math.Abs(ax.y) < 0.9 ? V3.Y : V3.X).Norm, e2 = V3.Cross(ax, e1).Norm;
            List<V3> pa = SidePoints(a, ax, true), pb = SidePoints(b, ax, false);
            bool f1, f2;
            double o1 = Overlap(pa, pb, e1, out f1), o2 = Overlap(pa, pb, e2, out f2);
            Explain = "axis " + ax + ", near side points " + pa.Count + " / " + pb.Count + ", overlaps " + o1.ToString("F3") + " / " + o2.ToString("F3");
            return f1 && f2;
        }

        internal static string Explain = "";

        // facing along e: the shadows overlap by more than 1 cm, or one shadow is a line (an edge) lying inside the other;
        // two sides that only meet end to end (touch along a line) do not face each other
        private static double Overlap(List<V3> pa, List<V3> pb, V3 e, out bool facing)
        {
            double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
            foreach (V3 v in pa) { double d = V3.Dot(v, e); a0 = Math.Min(a0, d); a1 = Math.Max(a1, d); }
            foreach (V3 v in pb) { double d = V3.Dot(v, e); b0 = Math.Min(b0, d); b1 = Math.Max(b1, d); }
            double o = Math.Min(a1, b1) - Math.Max(a0, b0);
            facing = o > 0.01 || (o > -0.001 && Math.Min(a1 - a0, b1 - b0) < 0.002);
            return o;
        }

        private static List<V3> SidePoints(Part p, V3 ax, bool far)
        {
            double lo, hi;
            Project(p, ax, out lo, out hi);
            double edge = far ? hi : lo;
            var pts = new List<V3>();
            foreach (V3 v in p.Verts) if (Math.Abs(V3.Dot(v, ax) - edge) < 1e-4) pts.Add(v);
            return pts;
        }

        // The facing sides: the vertices of a nearest to b along the separating axis, and of b nearest to a. From the middle of
        // the SMALLER side, half-way across the gap: if that point is inside a third part, the gap is filled.
        private static bool Filled(Model m, Part a, Part b)
        {
            V3 ax;
            double s = Distance(a, b, out ax);
            V3 ca, cb;
            double sa = Side(a, ax, true, out ca), sb = Side(b, ax, false, out cb);
            V3 p = sa <= sb ? ca + ax * (s / 2) : cb - ax * (s / 2);
            foreach (Part c in m.Parts)
                if (c != a && c != b && c.Contains(p, 0.002)) return true;
            return false;
        }

        // the side of p facing along +ax (far = true) or -ax: its middle, and its size (largest distance of its points from the middle)
        private static double Side(Part p, V3 ax, bool far, out V3 mid)
        {
            List<V3> pts = SidePoints(p, ax, far);
            mid = V3.Zero;
            foreach (V3 v in pts) mid = mid + v;
            mid = mid / Math.Max(1, pts.Count);
            double size = 0;
            foreach (V3 v in pts) size = Math.Max(size, (v - mid).Len);
            return size;
        }

        // ---------------------------------------------------------------- FLOATING

        private static bool StandsOnGround(PartKind k)
        {
            return k == PartKind.Plinth || k == PartKind.PorchBase || k == PartKind.Step || k == PartKind.Pile;
        }

        // lowest point of the part minus the ground, sampled under it (house y); also the place of the worst sample
        private static double BottomOverGround(Model m, Part p, bool worstHigh, out V3 at)
        {
            double worst = worstHigh ? double.MinValue : double.MaxValue;
            at = p.Center;
            double s = R.GroundSample;
            int nx = Math.Max(1, (int)Math.Ceiling((p.Max.x - p.Min.x) / s)), nz = Math.Max(1, (int)Math.Ceiling((p.Max.z - p.Min.z) / s));
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    double x = p.Min.x + (p.Max.x - p.Min.x) * (i == 0 ? 0.001 : i == nx ? 0.999 : (double)i / nx);
                    double z = p.Min.z + (p.Max.z - p.Min.z) * (j == 0 ? 0.001 : j == nz ? 0.999 : (double)j / nz);
                    double y0, y1;
                    if (!p.SpanAt(x, z, out y0, out y1)) continue;
                    double v = y0 - m.GroundRel(x, z);
                    if (worstHigh ? v > worst : v < worst) { worst = v; at = new V3(x, y0, z); }
                }
            return worst;
        }

        private static void Floating(Model m, double[,] d, List<BuildingIssue> l)
        {
            int n = m.Parts.Count;
            var reached = new bool[n];
            var queue = new Queue<int>();
            for (int i = 0; i < n; i++)
            {
                V3 at;
                if (BottomOverGround(m, m.Parts[i], false, out at) <= R.ContactTol) { reached[i] = true; queue.Enqueue(i); }
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                for (int j = 0; j < n; j++)
                    if (!reached[j] && !double.IsNaN(d[i, j]) && d[i, j] <= R.ContactTol) { reached[j] = true; queue.Enqueue(j); }
            }
            for (int i = 0; i < n; i++)
            {
                if (reached[i]) continue;
                double near = double.MaxValue;
                string who = "nothing";
                for (int j = 0; j < n; j++)
                    if (!double.IsNaN(d[i, j]) && d[i, j] < near) { near = d[i, j]; who = m.Parts[j].Name; }
                bool alone = near > R.ContactTol;
                Add(m, l, "FLOATING", m.Parts[i].Name, m.Parts[i].Center,
                    alone ? "touches nothing within " + Cm(R.ContactTol) + (near < double.MaxValue ? " (nearest '" + who + "', " + Cm(near) + ")" : "")
                          : "not connected to anything standing on the ground");
            }
        }

        // ---------------------------------------------------------------- GROUND / SUNK / PILE

        private static void Ground(Model m, List<BuildingIssue> l)
        {
            foreach (Part p in m.Parts)
            {
                V3 at;
                if (p.Kind == PartKind.Plinth || p.Kind == PartKind.PorchBase)
                {
                    double v = BottomOverGround(m, p, true, out at);    // the highest the lower edge gets over the ground
                    if (v > -R.FoundationEmbedMin + 1e-6)
                        Add(m, l, "GROUND", p.Name, at, "the lower edge is " + (v > 0 ? Cm(v) + " ABOVE" : "only " + Cm(-v) + " under") + " the ground (rule: " + Cm(R.FoundationEmbedMin) + " under)");
                }
                else if (p.Kind == PartKind.Pile)
                {
                    double v = BottomOverGround(m, p, true, out at);
                    if (v > -R.PileEmbedMin + 1e-6)
                        Add(m, l, "PILE", p.Name, at, "goes only " + Cm(-v) + " into the ground (rule " + Cm(R.PileEmbedMin) + ")");
                }
                else if (p.Kind == PartKind.Step)
                {
                    double v = BottomOverGround(m, p, true, out at);
                    if (v > R.ContactTol)
                        Add(m, l, "STEPS", p.Name, at, "does not reach the ground: " + Cm(v) + " above it");
                }
                else
                {
                    double v = BottomOverGround(m, p, false, out at);   // the deepest it gets
                    if (v < -R.SinkTol)
                        Add(m, l, "SUNK", p.Name, at, Cm(-v) + " in the ground (snow) (rule: at most " + Cm(R.SinkTol) + ")");
                }
                if (p.Kind == PartKind.Floor || p.Kind == PartKind.Deck)
                {
                    double hi = double.MinValue, lo = double.MaxValue;
                    V3 hiAt = p.Center, loAt = p.Center;
                    double s = R.GroundSample;
                    for (double x = p.Min.x; x <= p.Max.x + 1e-6; x += s)
                        for (double z = p.Min.z; z <= p.Max.z + 1e-6; z += s)
                        {
                            double g = m.GroundRel(x, z);
                            if (g > hi) { hi = g; hiAt = new V3(x, p.Max.y, z); }
                            if (g < lo) { lo = g; loAt = new V3(x, p.Max.y, z); }
                        }
                    if (p.Max.y - hi < R.FloorClearMin - 1e-6)
                        Add(m, l, "GROUND", p.Name, hiAt, "only " + Cm(p.Max.y - hi) + " above the ground: sinks into the snow (rule " + Cm(R.FloorClearMin) + ")");
                    if (p.Max.y - lo > R.FloorClearMax + 1e-6)
                        Add(m, l, "GROUND", p.Name, loAt, F(p.Max.y - lo) + " m above the ground: stands too high (rule " + F(R.FloorClearMax) + " m)");
                }
            }
        }

        // ---------------------------------------------------------------- STEPS

        private static void StairsCheck(Model m, List<BuildingIssue> l)
        {
            foreach (StairSpec s in m.Stairs)
            {
                var levels = new List<double> { s.TopY };
                levels.AddRange(s.Tops);
                double g = m.GroundRel(s.Foot.x, s.Foot.z);
                levels.Add(g);
                double lo = double.MaxValue, hi = double.MinValue;
                for (int i = 1; i < levels.Count; i++)
                {
                    double r = levels[i - 1] - levels[i];
                    lo = Math.Min(lo, r); hi = Math.Max(hi, r);
                    if (r > R.StepRiseMax + R.StepRiseTol)
                        Add(m, l, "STEPS", s.Name, i <= s.Steps.Count ? s.Steps[i - 1].Center : s.Foot,
                            (i == levels.Count - 1 ? "the last riser (onto the ground) is " : "riser " + i + " is ") + Cm(r) + " (rule at most " + Cm(R.StepRiseMax) + ")");
                }
                if (levels.Count > 2 && hi - lo > R.StepRiseTol)
                    Add(m, l, "STEPS", s.Name, s.Foot, "uneven risers: " + Cm(lo) + " .. " + Cm(hi) + " (rule: differ at most " + Cm(R.StepRiseTol) + ")");
            }
        }

        // ---------------------------------------------------------------- CHIMNEY

        private static void Chimneys(Model m, List<BuildingIssue> l)
        {
            int count = 0;
            foreach (Part c in m.Parts)
            {
                if (c.Kind != PartKind.Chimney) continue;
                count++;
                V3 mid = c.Center;
                Part stove = null;
                foreach (Part s in m.Parts)
                    if (s.Kind == PartKind.Stove && mid.x >= s.Min.x - R.ChimneyOverStoveTol && mid.x <= s.Max.x + R.ChimneyOverStoveTol
                        && mid.z >= s.Min.z - R.ChimneyOverStoveTol && mid.z <= s.Max.z + R.ChimneyOverStoveTol && s.Max.y <= c.Min.y + R.ContactTol)
                        stove = s;
                if (stove == null) Add(m, l, "CHIMNEY", c.Name, new V3(mid.x, c.Min.y, mid.z), "not over a stove or hearth");
                double roof = double.MinValue;
                foreach (Part p in m.Parts)
                {
                    if (p.Kind != PartKind.Roof) continue;
                    foreach (double x in new[] { c.Min.x, c.Max.x })
                        foreach (double z in new[] { c.Min.z, c.Max.z })
                        {
                            double y0, y1;
                            if (p.SpanAt(x, z, out y0, out y1)) roof = Math.Max(roof, y1);
                        }
                }
                if (roof == double.MinValue) { Add(m, l, "CHIMNEY", c.Name, new V3(mid.x, c.Max.y, mid.z), "no roof round it"); continue; }
                double above = c.Max.y - roof;
                if (above < R.ChimneyAboveRoofMin - 1e-6 || above > R.ChimneyAboveRoofMax + 1e-6)
                    Add(m, l, "CHIMNEY", c.Name, new V3(mid.x, c.Max.y, mid.z), "top " + F(above) + " m above the roof (rule " + F(R.ChimneyAboveRoofMin) + " .. " + F(R.ChimneyAboveRoofMax) + " m)");
            }
            if (count > R.ChimneysPerHouseMax)
                Add(m, l, "CHIMNEY", m.Name, V3.Zero, count + " chimneys (rule: at most " + R.ChimneysPerHouseMax + " per house)");
        }

        // ---------------------------------------------------------------- MESH: every drawn triangle must face outwards (else the
        // game shows the inside of the part: missing tops, see-through plinths, dark seams between wall panels)

        private static void Mesh(Model m, List<BuildingIssue> l)
        {
            foreach (Part p in m.Parts)
                for (int f = 0; f < p.Faces.Count; f++)
                {
                    V3[] q = Part.DrawOrder(p.Faces[f]);
                    bool bad = false;
                    for (int k = 1; k + 1 < q.Length && !bad; k++)
                        if (V3.Dot(V3.Cross(q[k] - q[0], q[k + 1] - q[0]), p.FaceN[f]) <= 0) bad = true;
                    if (bad)
                    {
                        V3 c = V3.Zero;
                        foreach (V3 v in q) c = c + v;
                        Add(m, l, "MESH", p.Name, c / q.Length, "a face is turned inside out (the game would draw it from the inside)");
                        break;
                    }
                }
        }

        // ---------------------------------------------------------------- LAMP

        private static void Lamps(Model m, double[,] d, List<BuildingIssue> l)
        {
            int n = m.Parts.Count;
            for (int i = 0; i < n; i++)
            {
                Part p = m.Parts[i];
                if (p.Kind != PartKind.Lamp && p.Kind != PartKind.Hook && p.Kind != PartKind.Bracket) continue;
                bool ok = false;
                for (int j = 0; j < n && !ok; j++)
                {
                    if (double.IsNaN(d[i, j]) || d[i, j] > R.ContactTol) continue;
                    PartKind k = m.Parts[j].Kind;
                    if (p.Kind == PartKind.Lamp) ok = k == PartKind.Hook || k == PartKind.Bracket || k == PartKind.Lamp;   // the whole lamp is checked below
                    else if (p.Kind == PartKind.Hook) ok = k == PartKind.Beam || k == PartKind.Bracket;
                    else ok = k == PartKind.Wall || k == PartKind.Post || k == PartKind.Beam || k == PartKind.Bracket;
                }
                if (!ok)
                    Add(m, l, "LAMP", p.Name, p.Center, p.Kind == PartKind.Lamp ? "the lamp does not hang on a hook or bracket"
                        : p.Kind == PartKind.Hook ? "the hook is not fixed to a beam or bracket" : "the bracket is not fixed to a wall, post or beam");
            }
            // every lamp (a group of Lamp parts) must reach a hook through its own parts
            var seen = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (m.Parts[i].Kind != PartKind.Lamp || seen[i]) continue;
                var group = new List<int>();
                var q = new Queue<int>();
                q.Enqueue(i); seen[i] = true;
                bool hung = false;
                while (q.Count > 0)
                {
                    int a = q.Dequeue();
                    group.Add(a);
                    for (int j = 0; j < n; j++)
                    {
                        if (double.IsNaN(d[a, j]) || d[a, j] > R.ContactTol) continue;
                        PartKind k = m.Parts[j].Kind;
                        if (k == PartKind.Hook || k == PartKind.Bracket) hung = true;
                        if (k == PartKind.Lamp && !seen[j]) { seen[j] = true; q.Enqueue(j); }
                    }
                }
                if (!hung) Add(m, l, "LAMP", m.Parts[i].Name, m.Parts[i].Center, "the lamp is not on a hook or bracket (it is only fixed to " + (group.Count > 1 ? "itself" : "nothing") + ")");
            }
        }
    }
}
