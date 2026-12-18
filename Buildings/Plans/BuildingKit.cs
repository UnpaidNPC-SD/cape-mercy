using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;

namespace LampOilIsland
{
    // ==========================================================================================
    //  Modules of the rule-based houses: wall panels round the openings, window, door, plinth,
    //  floor, a gable roof computed from the walls, gables, trusses, porch, steps, lamp, chimney.
    //  Every module makes parts that TOUCH their neighbours exactly (no gaps, no overlaps), so the
    //  validator's log stays empty. Pure C#: shared by the game and tools\BuildingCheck.
    // ==========================================================================================
    internal static class BuildingKit
    {
        // ---------------------------------------------------------------- walls and openings

        public static Opening Window(double u0, double u1, double y0, double y1, bool dark, string name)
        {
            return new Opening { Kind = OpeningKind.Window, U0 = u0, U1 = u1, Y0 = y0, Y1 = y1, Dark = dark, Name = name };
        }

        public static Opening Door(double u0, double u1, double y1, DoorState st, string name)
        {
            return new Opening { Kind = OpeningKind.Door, U0 = u0, U1 = u1, Y0 = 0, Y1 = y1, State = st, Name = name };
        }

        // a wall: panels between and round the openings, then each opening's frame, glass or leaves
        public static void Wall(Model m, WallSpec w)
        {
            m.Walls.Add(w);
            var ops = new List<Opening>(w.Openings);
            ops.Sort((a, b) => a.U0.CompareTo(b.U0));
            double u = w.U0;
            int k = 0;
            foreach (Opening o in ops)
            {
                if (o.U0 > u + 1e-6) m.Add(Panel(w, w.Name + " pier " + (k++), u, o.U0, w.Y0, w.Y1));
                if (o.Y0 > w.Y0 + 1e-6) m.Add(Panel(w, w.Name + " under " + o.Name, o.U0, o.U1, w.Y0, o.Y0));
                if (o.Y1 < w.Y1 - 1e-6) m.Add(Panel(w, w.Name + " over " + o.Name, o.U0, o.U1, o.Y1, w.Y1));
                u = Math.Max(u, o.U1);
            }
            if (w.U1 > u + 1e-6) m.Add(Panel(w, w.Name + " pier " + k, u, w.U1, w.Y0, w.Y1));
            foreach (Opening o in ops)
            {
                if (o.Kind == OpeningKind.Window) WindowParts(m, w, o);
                else DoorParts(m, w, o);
            }
        }

        private static Part Panel(WallSpec w, string name, double u0, double u1, double y0, double y1)
        {
            Part p = WBox(w, name, PartKind.Wall, "wall", true, u0, u1, y0, y1, -w.T / 2, w.T / 2);
            p.Group = w.Name;
            return p;
        }

        // a box in the wall's (u, y, w) frame
        public static Part WBox(WallSpec w, string name, PartKind kind, string mat, bool solid, double u0, double u1, double y0, double y1, double w0, double w1)
        {
            V3 a = w.P(u0, y0, w0), b = w.P(u1, y1, w1);
            return Part.Box(name, kind, mat, solid, a.x, b.x, a.y, b.y, a.z, b.z);
        }

        private static void WindowParts(Model m, WallSpec w, Opening o)
        {
            double f = R.FrameW, t = w.T / 2;
            string n = w.Name + " " + o.Name;
            m.Add(WBox(w, n + " jamb L", PartKind.Frame, "trim", true, o.U0, o.U0 + f, o.Y0, o.Y1, -t, t));
            m.Add(WBox(w, n + " jamb R", PartKind.Frame, "trim", true, o.U1 - f, o.U1, o.Y0, o.Y1, -t, t));
            m.Add(WBox(w, n + " head", PartKind.Frame, "trim", true, o.U0 + f, o.U1 - f, o.Y1 - f, o.Y1, -t, t));
            m.Add(WBox(w, n + " sill", PartKind.Frame, "trim", true, o.U0 + f, o.U1 - f, o.Y0, o.Y0 + f, -t, t + R.SillOut));
            string pane = o.Dark ? "dark" : "glass";
            m.Add(WBox(w, n + " pane", PartKind.Glass, pane, true, o.U0 + f, o.U1 - f, o.Y0 + f, o.Y1 - f, -0.005, 0.005));
            double uc = (o.U0 + o.U1) / 2, yc = o.Y0 + f + (o.Y1 - o.Y0 - 2 * f) * 0.62;
            m.Add(WBox(w, n + " muntin |", PartKind.Frame, "trim", false, uc - 0.02, uc + 0.02, o.Y0 + f, o.Y1 - f, -0.02, 0.02));
            m.Add(WBox(w, n + " muntin -", PartKind.Frame, "trim", false, o.U0 + f, o.U1 - f, yc - 0.02, yc + 0.02, -0.02, 0.02));
            // a lit ("dark") pane of a room you cannot enter: a soft glow just outside the sill, on the outer side
            if (o.Dark && w.Exterior)
            {
                V3 c = w.P((o.U0 + o.U1) / 2, (o.Y0 + o.Y1) / 2, t + R.SillOut + 0.01);
                m.Glows.Add(new GlowSpec { Name = n, P = c, N = w.P(0, 0, 1) - w.P(0, 0, 0), Up = V3.Y, W = o.U1 - o.U0, H = o.Y1 - o.Y0 });
            }
        }

        private static void DoorParts(Model m, WallSpec w, Opening o)
        {
            double f = R.FrameW, t = w.T / 2, lt = R.LeafT;
            string n = w.Name + " " + o.Name;
            m.Add(WBox(w, n + " jamb L", PartKind.Frame, "timber", true, o.U0, o.U0 + f, o.Y0, o.Y1, -t, t));
            m.Add(WBox(w, n + " jamb R", PartKind.Frame, "timber", true, o.U1 - f, o.U1, o.Y0, o.Y1, -t, t));
            m.Add(WBox(w, n + " head", PartKind.Frame, "timber", true, o.U0 + f, o.U1 - f, o.Y1 - f, o.Y1, -t, t));
            double a = o.U0 + f, b = o.U1 - f, top = o.Y1 - f;
            if (o.State == DoorState.NoLeaf) return;
            if (o.State == DoorState.Shut)
            {
                m.Add(WBox(w, n + " leaf", PartKind.Door, "timber", true, a, b, o.Y0, top, -lt / 2, lt / 2));
                return;
            }
            if (o.State == DoorState.Swing) { SwingLeaf(m, w, o, n + " leaf", a, b, 1); return; }
            if (o.State == DoorState.SwingDouble)
            {
                double c = (a + b) / 2;
                SwingLeaf(m, w, o, n + " leaf L", a, c, 1);
                SwingLeaf(m, w, o, n + " leaf R", c, b, -1);
                return;
            }
            // open inwards, folded flat against the inside of the wall beside the opening
            if (o.State == DoorState.Open)
                m.Add(WBox(w, n + " leaf", PartKind.Door, "timber", true, o.U0 - (b - a), o.U0, o.Y0, top, -t - lt, -t));
            else
            {
                // folded flat against the wall BESIDE the opening (not under the lintel)
                double h = (b - a) / 2;
                m.Add(WBox(w, n + " leaf L", PartKind.Door, "timber", true, o.U0 - h, o.U0, o.Y0, top, -t - lt, -t));
                m.Add(WBox(w, n + " leaf R", PartKind.Door, "timber", true, o.U1, o.U1 + h, o.Y0, top, -t - lt, -t));
            }
        }

        // a swing door's leaf between u0 and u1, in the middle of the wall; dir +1: hinged at u0, -1: at u1
        private static void SwingLeaf(Model m, WallSpec w, Opening o, string name, double u0, double u1, int dir)
        {
            double lt = R.LeafT, g = R.SwingGap, top = o.Y1 - R.FrameW;
            Part leaf = m.Add(WBox(w, name, PartKind.Door, "timber", true, u0, u1, o.Y0, top, -lt / 2, lt / 2));
            V3 o0 = w.P(0, 0, 0);
            m.Swings.Add(new SwingSpec
            {
                Leaf = leaf,
                Hinge = w.P(dir > 0 ? u0 + lt / 2 : u1 - lt / 2, 0, 0),
                Along = (w.P(1, 0, 0) - o0) * dir, Out = w.P(0, 0, 1) - o0,
                Back = lt / 2 - g, Reach = u1 - u0 - lt / 2 - g,
                Y0 = o.Y0 + g, Y1 = top - g, T = lt, MaxIn = o.SwingIn, MaxOut = o.SwingOut
            });
        }

        // ---------------------------------------------------------------- box shell: plinth, floor, four walls, corner boards

        // the outer walls of an L x Wd rectangle; long walls run the full length, the end walls between them
        public static void Shell(Model m, double L, double Wd, double E, List<Opening> front, List<Opening> back, List<Opening> east, List<Opening> west)
        {
            double hx = L / 2, hz = Wd / 2, t = R.WallT, y0 = -R.FloorT;
            Wall(m, new WallSpec { Name = "front wall", Axis = 'x', Line = hz - t / 2, Out = 1, U0 = -hx, U1 = hx, Y0 = y0, Y1 = E, Exterior = true, Openings = front });
            Wall(m, new WallSpec { Name = "back wall", Axis = 'x', Line = -hz + t / 2, Out = -1, U0 = -hx, U1 = hx, Y0 = y0, Y1 = E, Exterior = true, Openings = back });
            Wall(m, new WallSpec { Name = "east wall", Axis = 'z', Line = hx - t / 2, Out = 1, U0 = -hz + t, U1 = hz - t, Y0 = y0, Y1 = E, Exterior = true, Openings = east });
            Wall(m, new WallSpec { Name = "west wall", Axis = 'z', Line = -hx + t / 2, Out = -1, U0 = -hz + t, U1 = hz - t, Y0 = y0, Y1 = E, Exterior = true, Openings = west });
            m.Add(Part.Box("floor", PartKind.Floor, "floor", true, -hx + t, hx - t, -R.FloorT, 0, -hz + t, hz - t));

            // corner boards on both faces of every corner
            double cb = R.CornerBoard, ct = R.CornerBoardT;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    string n = "corner board " + (sz > 0 ? "front " : "back ") + (sx > 0 ? "east" : "west");
                    m.Add(Part.Box(n + " a", PartKind.Trim, "timber", false, sx * (hx - cb), sx * hx, y0, E, sz * hz, sz * (hz + ct)));
                    m.Add(Part.Box(n + " b", PartKind.Trim, "timber", false, sx * hx, sx * (hx + ct), y0, E, sz * (hz - cb), sz * (hz + ct)));
                }
        }

        // the stone plinth under the walls: from just under the walls down below the lowest ground of its footprint
        public static double Plinth(Model m, double L, double Wd)
        {
            double hx = L / 2 + R.PlinthLedge, hz = Wd / 2 + R.PlinthLedge;
            double low = LowestGround(m, -hx, hx, -hz, hz);
            double bottom = low - R.PlinthDepth;
            m.Add(Part.Box("plinth", PartKind.Plinth, "stone", true, -hx, hx, bottom, -R.FloorT, -hz, hz));
            return bottom;
        }

        public static double LowestGround(Model m, double x0, double x1, double z0, double z1)
        {
            double low = double.MaxValue, s = R.GroundSample;
            int nx = Math.Max(1, (int)Math.Ceiling((x1 - x0) / s)), nz = Math.Max(1, (int)Math.Ceiling((z1 - z0) / s));
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                    low = Math.Min(low, m.GroundRel(x0 + (x1 - x0) * i / nx, z0 + (z1 - z0) * j / nz));
            return low;
        }

        // ---------------------------------------------------------------- the gable roof, computed from the walls

        internal sealed class Roof
        {
            public double L, Wd, E, K, Ridge, Top, Th = R.RoofT, Pitch;   // K = tan(pitch); Top = the slabs' upper surface at the ridge
            public double XEnd { get { return L / 2 + R.GableOver; } }
            public double UpperAt(double z) { return Top - K * Math.Abs(z); }   // upper surface height
            public double LowerAt(double z) { return Ridge - K * Math.Abs(z); }
        }

        // pitch in degrees; the ridge height follows from the wall width. "noOverhang": x ranges of the FRONT slope that end
        // at the wall face (e.g. where a porch roof joins). Also the wall plates, the two end gables, barge boards, fascias, ridge cap.
        public static Roof GableRoof(Model m, double L, double Wd, double E, double pitchDeg, List<double[]> noOverhang)
        {
            var r = new Roof { L = L, Wd = Wd, E = E, Pitch = pitchDeg, K = Math.Tan(pitchDeg * Math.PI / 180) };
            double hz = Wd / 2, cos = Math.Cos(pitchDeg * Math.PI / 180), sin = Math.Sin(pitchDeg * Math.PI / 180);
            r.Ridge = E + hz * r.K;
            r.Top = r.Ridge + r.Th / cos;
            double xe = r.XEnd;
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s > 0 ? "front" : "back";
                // the x ranges of this slope, each with its overhang
                var ranges = new List<double[]>();
                if (s > 0 && noOverhang != null && noOverhang.Count > 0)
                {
                    double x = -xe;
                    var sorted = new List<double[]>(noOverhang);
                    sorted.Sort((a, b) => a[0].CompareTo(b[0]));
                    foreach (double[] g in sorted)
                    {
                        if (g[0] > x) ranges.Add(new[] { x, g[0], R.EaveOver });
                        ranges.Add(new[] { g[0], g[1], 0.0 });
                        x = g[1];
                    }
                    if (x < xe) ranges.Add(new[] { x, xe, R.EaveOver });
                }
                else ranges.Add(new[] { -xe, xe, R.EaveOver });

                foreach (double[] rg in ranges)
                {
                    double ov = rg[2], zl = hz + ov, yl = E - ov * r.K;
                    // profile in (z, y): lower ridge, lower eave, upper eave, upper ridge
                    double[] prof = { 0, r.Ridge, s * zl, yl, s * (zl + r.Th * sin), yl + r.Th * cos, 0, r.Top };
                    Part slab = Part.Prism("roof " + side + " " + rg[0].ToString("F2") + ".." + rg[1].ToString("F2"), PartKind.Roof, "roof", true,
                                           V3.Zero, V3.Z, V3.Y, prof, V3.X, rg[0], rg[1]);
                    slab.Group = "roof " + side;
                    m.Add(slab);
                    if (ov > 0)
                    {
                        // fascia board on the slab's lower end
                        V3 le = new V3(0, yl, s * zl), dn = new V3(0, -sin, s * cos), nn = new V3(0, cos, s * sin);
                        m.Add(Part.FrameBox("fascia " + side + " " + rg[0].ToString("F2"), PartKind.Fascia, "timber", false, le, V3.X, nn, dn,
                                            rg[0], rg[1], -R.FasciaH, r.Th, 0, R.FasciaT));
                    }
                }
                // barge boards under the slab at both gable ends
                double zl0 = hz + R.EaveOver, yl0 = E - R.EaveOver * r.K, bh = R.BargeH / cos;
                double[] bp = { 0, r.Ridge, s * zl0, yl0, s * zl0, yl0 - bh, 0, r.Ridge - bh };
                m.Add(Part.Prism("barge board " + side + " east", PartKind.Barge, "timber", false, V3.Zero, V3.Z, V3.Y, bp, V3.X, xe - R.BargeT, xe));
                m.Add(Part.Prism("barge board " + side + " west", PartKind.Barge, "timber", false, V3.Zero, V3.Z, V3.Y, bp, V3.X, -xe, -xe + R.BargeT));
                // wall plate: fills the wedge between the long wall's top and the slab, between the gables
                double t = R.WallT;
                double[] wp = { s * (hz - t), E, s * hz, E, s * (hz - t), E + t * r.K };
                m.Add(Part.Prism("wall plate " + side, PartKind.WallPlate, "timber", false, V3.Zero, V3.Z, V3.Y, wp, V3.X, -L / 2 + t, L / 2 - t));
            }
            // the two end gables: triangles on the end walls up to the slabs' underside
            double[] tri = { -hz, E, hz, E, 0, r.Ridge };
            m.Add(Part.Prism("gable east", PartKind.Gable, "wall", true, V3.Zero, V3.Z, V3.Y, tri, V3.X, L / 2 - R.WallT, L / 2));
            m.Add(Part.Prism("gable west", PartKind.Gable, "wall", true, V3.Zero, V3.Z, V3.Y, tri, V3.X, -L / 2, -L / 2 + R.WallT));
            // ridge cap: two halves whose undersides lie ON the two slopes (a flat underside would let a steep roof
            // poke cw * tan(pitch) into it), its top flat RidgeCapH over the lower edges
            double cw = R.RidgeCapW / 2, cb = r.Top - cw * r.K, ct = cb + R.RidgeCapH;
            for (int s = -1; s <= 1; s += 2)
                m.Add(Part.Prism("ridge cap " + (s > 0 ? "front" : "back"), PartKind.Ridge, "timber", false, V3.Zero, V3.Z, V3.Y,
                                 new[] { 0, r.Top, s * cw, cb, s * cw, ct, 0, ct }, V3.X, -xe, xe));
            return r;
        }

        // an inner gable over a cross wall at x: from the wall plates up to the slabs (closes off a room's roof space)
        public static void InnerGable(Model m, Roof r, double x, string name)
        {
            double hz = r.Wd / 2 - R.WallT, y = r.E + R.WallT * r.K;
            double[] pent = { -hz, r.E, hz, r.E, hz, y, 0, r.Ridge, -hz, y };
            m.Add(Part.Prism(name, PartKind.Gable, "wall", true, V3.Zero, V3.Z, V3.Y, pent, V3.X, x - R.WallT / 2, x + R.WallT / 2));
        }

        // an open truss at x: tie beam from wall to wall (its top meets the slabs at the walls), king post up to the ridge beam
        public static void Truss(Model m, Roof r, double x, string name)
        {
            double hz = r.Wd / 2 - R.WallT, top = r.E + R.WallT * r.K, w = R.BeamW / 2;
            m.Add(Part.Box(name + " tie beam", PartKind.Beam, "timber", false, x - w, x + w, top - R.BeamH, top, -hz, hz));
            double rb = RidgeBeamBottom(r);
            m.Add(Part.Box(name + " king post", PartKind.Post, "timber", false, x - 0.08, x + 0.08, top, rb, -0.08, 0.08));
        }

        // the lowest point of the eave trim (fascia) of a slope with the normal overhang
        public static double EaveBottom(Roof r)
        {
            return r.E - R.EaveOver * r.K - R.FasciaH * Math.Cos(r.Pitch * Math.PI / 180);
        }

        // height (house y) of a wall lamp bracket beside a door: 0.35 m over the door, but always clear of the eaves
        public static double WallLampY(Roof r, double doorTop)
        {
            return Math.Min(doorTop + 0.35, EaveBottom(r) - R.GapMax - 0.05 - 0.04);
        }

        public static double RidgeBeamBottom(Roof r) { return r.Ridge - 0.09 * r.K - R.BeamH; }

        // the ridge beam from x0 to x1, its upper edges touching both slabs
        public static void RidgeBeam(Model m, Roof r, double x0, double x1)
        {
            double top = r.Ridge - 0.09 * r.K;
            m.Add(Part.Box("ridge beam", PartKind.Beam, "timber", false, x0, x1, top - R.BeamH, top, -0.09, 0.09));
        }

        // ---------------------------------------------------------------- porch with its own gable roof, joining the main roof

        // a porch in front of the front wall (z = Wd/2), x from -hw to hw, depth d; roof pitch in degrees
        public static void Porch(Model m, Roof r, double hw, double d, double pitchDeg, double over)
        {
            double z0 = r.Wd / 2, z1 = z0 + d, E = r.E, bw = R.BeamW;
            double ledge = z0 + R.PlinthLedge;
            // deck on the plinth ledge and a stone base under it
            m.Add(Part.Box("porch deck", PartKind.Deck, "deck", true, -hw, hw, -R.FloorT, 0, z0, z1));
            double low = LowestGround(m, -hw, hw, ledge, z1);
            m.Add(Part.Box("porch base", PartKind.PorchBase, "stone", true, -hw, hw, low - R.PlinthDepth, -R.FloorT, ledge, z1));
            // posts at the front corners, a front beam, side beams to the wall
            for (int s = -1; s <= 1; s += 2)
            {
                string sd = s > 0 ? "east" : "west";
                m.Add(Part.Box("porch post " + sd, PartKind.Post, "timber", true, s * (hw - bw), s * hw, 0, E - R.BeamH, z1 - bw, z1));
                m.Add(Part.Box("porch side beam " + sd, PartKind.Beam, "timber", false, s * (hw - bw), s * hw, E - R.BeamH, E, z0, z1 - bw));
            }
            m.Add(Part.Box("porch front beam", PartKind.Beam, "timber", false, -hw, hw, E - R.BeamH, E, z1 - bw, z1));

            // the porch roof: plane through the beams' outer top edges; each slope is cut where it meets the main roof
            double t = Math.Tan(pitchDeg * Math.PI / 180), cos = Math.Cos(pitchDeg * Math.PI / 180), sin = Math.Sin(pitchDeg * Math.PI / 180);
            double PR = E + hw * t, th = R.RoofT, xe = hw + over, eh = PR - xe * t, zf = z1 + over;
            double xStar = (PR - (r.Top - r.K * z0)) / t;     // here the porch surface meets the main roof right at the wall face
            for (int s = -1; s <= 1; s += 2)
            {
                string sd = s > 0 ? "east" : "west";
                double[] prof = { 0, PR, s * xe, eh, s * (xe + th * sin), eh + th * cos, 0, PR + th / cos };
                // x in [0, x*]: sits on the main roof (cut by its upper surface); [x*, hw]: ends at the wall face; [hw, ...]: sits on the main roof's overhang
                double[][] bands = { new[] { 0, xStar }, new[] { xStar, hw }, new[] { hw, 99 } };
                for (int b = 0; b < 3; b++)
                {
                    Part p = Part.Prism("porch roof " + sd + " " + b, PartKind.Roof, "roof", true, V3.Zero, V3.X, V3.Y, prof, V3.Z, 0, zf);
                    p = p.Cut(new V3(s, 0, 0), s * s * bands[b][1]);                    // s*x <= band end
                    if (p != null && bands[b][0] > 0) p = p.Cut(new V3(-s, 0, 0), -bands[b][0]);   // s*x >= band start
                    if (p == null) continue;
                    if (b == 1) p = p.Cut(new V3(0, 0, -1), -z0);                         // z >= wall face
                    else p = p.Cut(new V3(0, -1, -r.K), -r.Top);                         // y + K z >= main roof's upper surface
                    if (p == null) continue;
                    p.Group = "porch roof";
                    m.Add(p);
                }
            }
            // the main roof's fascias end where the porch roof starts (else they hang just in front of its eaves)
            double outX = xe + th * sin + R.GapMax + 0.01;   // clear of the porch roof's corner (no 10 cm slit under it)
            for (int i = 0; i < m.Parts.Count; i++)
            {
                Part f = m.Parts[i];
                if (f.Kind != PartKind.Fascia || f.Max.z < z0 || f.Max.x < -outX || f.Min.x > outX) continue;
                Part cut = f.Max.x > outX ? f.Cut(new V3(-1, 0, 0), -outX) : f.Cut(new V3(1, 0, 0), -outX);
                if (cut == null) { m.Parts.RemoveAt(i); i--; } else m.Parts[i] = cut;
            }
            // the open front gable: boards on the front beam up to the roof
            double[] tri = { -hw, E, hw, E, 0, PR };
            m.Add(Part.Prism("porch gable", PartKind.Gable, "wall", false, V3.Zero, V3.X, V3.Y, tri, V3.Z, z1 - 0.05, z1));
            // ridge cap from where it clears the main roof to the front
            double top = PR + th / cos, cw = R.RidgeCapW / 2, cb = top - cw * t;
            double zr = (r.Top - cb) / r.K;       // here the cap's underside meets the main roof
            m.Add(Part.Box("porch ridge cap", PartKind.Ridge, "timber", false, -cw, cw, cb, cb + R.RidgeCapH, zr, zf));
            m.Notes.Add("porch roof ridge " + PR.ToString("F2") + " m, joins the main roof at z " + zr.ToString("F2"));
        }

        // ---------------------------------------------------------------- lean-to porch along the front wall (its own sloping roof)

        // A porch along the front wall (z = Wd/2) from x0 to x1, depth d. Its roof leans against the wall: it lies on a ledger
        // beam on the wall (top at wallY) and on the front beam over the posts (postX: the posts' middles, clamped to the ends);
        // the plane through the ledger's and the front beam's outer top edges falls at pitchDeg. Returns the front beam's top.
        public static double ShedPorch(Model m, Roof r, double x0, double x1, double d, double wallY, double pitchDeg, double over, double[] postX)
        {
            double z0 = r.Wd / 2, z1 = z0 + d, bw = R.BeamW, bh = R.BeamH, lt = R.LedgerT;
            double tan = Math.Tan(pitchDeg * Math.PI / 180), cos = Math.Cos(pitchDeg * Math.PI / 180);
            double zl = z0 + lt, ef = wallY - (z1 - zl) * tan;
            m.Add(Part.Box("porch deck", PartKind.Deck, "deck", true, x0, x1, -R.FloorT, 0, z0, z1));
            double ledge = z0 + R.PlinthLedge, low = LowestGround(m, x0, x1, ledge, z1);
            m.Add(Part.Box("porch base", PartKind.PorchBase, "stone", true, x0, x1, low - R.PlinthDepth, -R.FloorT, ledge, z1));
            m.Add(Part.Box("porch ledger", PartKind.Beam, "timber", false, x0, x1, wallY - bh, wallY, z0, zl));
            foreach (double px in postX)
            {
                double a = Math.Max(x0, px - bw / 2), b = Math.Min(x1, a + bw);
                a = b - bw;
                m.Add(Part.Box("porch post " + px.ToString("F2"), PartKind.Post, "timber", true, a, b, 0, ef - bh, z1 - bw, z1));
            }
            m.Add(Part.Box("porch front beam", PartKind.Beam, "timber", false, x0, x1, ef - bh, ef, z1 - bw, z1));
            // the roof slab: lower surface through the two outer top edges, from the wall face to the front overhang
            double ze = z1 + over, yw = wallY + lt * tan, ye = wallY - (ze - zl) * tan, th = R.RoofT / cos;
            double[] prof = { z0, yw, ze, ye, ze, ye + th, z0, yw + th };
            m.Add(Part.Prism("porch roof", PartKind.Roof, "roof", true, V3.Zero, V3.Z, V3.Y, prof, V3.X, x0 - over, x1 + over));
            m.Notes.Add("porch roof: from " + (yw + th).ToString("F2") + " m at the wall down to the front beam at " + ef.ToString("F2") + " m");
            return ef;
        }

        // ---------------------------------------------------------------- steps

        // steps from a top edge (house point at the edge's middle, its y = the level) going out along dir (unit, horizontal)
        public static StairSpec Steps(Model m, string name, V3 edge, V3 dir, double width)
        {
            var st = new StairSpec { Name = name, TopY = edge.y };
            V3 side = V3.Cross(V3.Y, dir).Norm;
            double tread = R.StepTread;
            // the fewest risers that all fit: more steps reach further out, where a sloping ground is lower or higher,
            // so n grows one by one until the rise onto the ground at THAT foot fits (always stable, never oscillates)
            int n = 1;
            double g = 0;
            for (; n < 40; n++)
            {
                V3 foot = edge + dir * ((n - 1) * tread + 0.15);
                g = m.GroundRel(foot.x, foot.z);
                if ((edge.y - g) / n <= R.StepRiseMax + 1e-9) break;
            }
            st.GroundY = g;
            st.Foot = edge + dir * ((n - 1) * tread + 0.15);
            double rise = (edge.y - g) / n;
            for (int i = 1; i < n; i++)
            {
                double top = edge.y - i * rise;
                V3 a = edge + dir * ((i - 1) * tread), b = edge + dir * (i * tread);
                double low = double.MaxValue;
                foreach (double f in new[] { -0.5, 0, 0.5 })
                    foreach (V3 q in new[] { a, b, (a + b) * 0.5 })
                    {
                        V3 pq = q + side * (f * width);
                        low = Math.Min(low, m.GroundRel(pq.x, pq.z));
                    }
                Part p = Part.FrameBox(name + " step " + i, PartKind.Step, "stone", false, new V3(edge.x, 0, edge.z), side, V3.Y, dir,
                                       -width / 2, width / 2, low - R.StepEmbed, top, (i - 1) * tread, i * tread);
                p.Group = name;
                m.Add(p);
                st.Steps.Add(p);
                st.Tops.Add(top);
            }
            // invisible walking slope over the steps
            double len = (n - 1) * tread + 0.3, drop = edge.y - g;
            if (drop > 0.05)
            {
                V3 down = (dir * len + V3.Y * (-drop)).Norm;
                V3 up = V3.Cross(down, side).Norm;
                if (up.y < 0) up = -up;
                m.Ramps.Add(Part.FrameBox(name + " slope", PartKind.Step, null, true, new V3(edge.x, edge.y, edge.z), side, up, down,
                                          -width / 2, width / 2, -0.12, 0, 0, Math.Sqrt(len * len + drop * drop)));
            }
            m.Stairs.Add(st);
            return st;
        }

        // ---------------------------------------------------------------- lamps (hung from a beam, or on a wall bracket)

        // a lantern hanging on a hook under a beam's underside at point p (house coords of the beam's bottom); indoors, width along x
        public static void HangingLamp(Model m, string name, V3 p, double range)
        {
            HangingLamp(m, name, p, range, V3.X, false);
        }

        // ... with the lantern's width along side, outdoor = under a porch / outside (the Effects thread may treat it differently)
        public static void HangingLamp(Model m, string name, V3 p, double range, V3 side, bool outdoor)
        {
            double hk = R.LampDrop;
            m.Add(Part.Box(name + " hook", PartKind.Hook, "iron", false, p.x - 0.015, p.x + 0.015, p.y - hk, p.y, p.z - 0.015, p.z + 0.015));
            Lantern(m, name, new V3(p.x, p.y - hk, p.z), side, range, outdoor);
        }

        // a wall bracket on a wall face (house point p on the face, out = unit normal of the face) with a lantern hanging from its end
        public static void WallLamp(Model m, string name, V3 p, V3 outDir, double range)
        {
            m.Notes.Add(name + " bracket at " + p.y.ToString("F2") + " m");
            V3 side = V3.Cross(V3.Y, outDir).Norm;
            m.Add(Part.FrameBox(name + " plate", PartKind.Bracket, "iron", false, p, side, V3.Y, outDir, -0.07, 0.07, -0.18, 0.06, 0, 0.02));
            m.Add(Part.FrameBox(name + " arm", PartKind.Bracket, "iron", false, p, side, V3.Y, outDir, -0.02, 0.02, -0.04, 0.04, 0.02, R.BracketReach));
            V3 end = p + outDir * (R.BracketReach - 0.03) + V3.Y * -0.04;
            m.Add(Part.Box(name + " hook", PartKind.Hook, "iron", false, end.x - 0.015, end.x + 0.015, end.y - R.LampDrop, end.y, end.z - 0.015, end.z + 0.015));
            Lantern(m, name, end + V3.Y * -R.LampDrop, side, range, true);
        }

        // the lantern's room (material "lantern": the game draws the game's lantern model there, not this box)
        private static void Lantern(Model m, string name, V3 top, V3 side, double range, bool outdoor)
        {
            V3 s = new V3(side.x, 0, side.z).Norm, f = V3.Cross(s, V3.Y).Norm;
            m.Add(Part.FrameBox(name + " lantern", PartKind.Lamp, "lantern", false, top, s, V3.Y, f,
                                -R.LanternW / 2, R.LanternW / 2, -R.LanternH, 0, -R.LanternD / 2, R.LanternD / 2));
            m.Lights.Add(new LightSpec { Name = name, P = top + V3.Y * (-R.LanternH * 0.55), Top = top, Side = s, Range = range, Outdoor = outdoor });
        }

        // ---------------------------------------------------------------- stove and chimney (the chimney follows the stove)

        public static Part Stove(Model m, string name, double x, double z)
        {
            return m.Add(Part.Box(name, PartKind.Stove, "iron", true, x - 0.3, x + 0.3, 0, 0.8, z - 0.3, z + 0.3));
        }

        // an open fireplace of brick against a wall (a stove-like part, so a chimney may stand on it): x/z the plan, h its height
        public static Part Fireplace(Model m, string name, double x0, double x1, double z0, double z1, double h)
        {
            return m.Add(Part.Box(name, PartKind.Stove, "stone", true, x0, x1, 0, h, z0, z1));
        }

        // a chimney straight over the stove: from the stove's top through the roof to ChimneyAbove over the roof's highest point round it
        public static void Chimney(Model m, Part stove, string name)
        {
            V3 c = stove.Center;
            double h = R.ChimneySize / 2, roofTop = double.MinValue;
            foreach (Part p in m.Parts)
            {
                if (p.Kind != PartKind.Roof) continue;
                foreach (double dx in new[] { -h, h })
                    foreach (double dz in new[] { -h, h })
                    {
                        double y0, y1;
                        if (p.SpanAt(c.x + dx, c.z + dz, out y0, out y1)) roofTop = Math.Max(roofTop, y1);
                    }
            }
            if (roofTop == double.MinValue) { m.Notes.Add(name + ": no roof over the stove, no chimney"); return; }
            m.Add(Part.Box(name, PartKind.Chimney, "stone", false, c.x - h, c.x + h, stove.Max.y, roofTop + R.ChimneyAbove, c.z - h, c.z + h));
            m.Smokes.Add(new SmokeSpec { Name = name, P = new V3(c.x, roofTop + R.ChimneyAbove, c.z), Size = R.ChimneySize });
        }
    }
}
