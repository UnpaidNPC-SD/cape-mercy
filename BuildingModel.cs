using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  Geometry of the rule-based buildings: every part is a convex solid (a box, a prism, or a
    //  prism cut by planes). Pure C# without Unity: the game turns the parts into meshes, and
    //  both the game and tools\BuildingCheck run the validator (BuildingCheck.cs) on them.
    //  House-local frame: x along the length, z = front (+z) / back, y up, the floor top is y = 0.
    // ==========================================================================================

    internal struct V3
    {
        public double x, y, z;
        public V3(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static V3 operator -(V3 a) { return new V3(-a.x, -a.y, -a.z); }
        public static V3 operator *(V3 a, double s) { return new V3(a.x * s, a.y * s, a.z * s); }
        public static V3 operator *(double s, V3 a) { return new V3(a.x * s, a.y * s, a.z * s); }
        public static V3 operator /(V3 a, double s) { return new V3(a.x / s, a.y / s, a.z / s); }
        public static double Dot(V3 a, V3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public double Len { get { return Math.Sqrt(x * x + y * y + z * z); } }
        public V3 Norm { get { double l = Len; return l > 1e-12 ? this / l : new V3(0, 0, 0); } }
        public static readonly V3 X = new V3(1, 0, 0), Y = new V3(0, 1, 0), Z = new V3(0, 0, 1), Zero = new V3(0, 0, 0);
        public override string ToString() { return "(" + x.ToString("F2") + ", " + y.ToString("F2") + ", " + z.ToString("F2") + ")"; }
    }

    internal enum PartKind
    {
        Plinth, PorchBase, Step, Pile,                  // stand on / in the ground
        Floor, Deck, Jetty, Wall, Gable, WallPlate, Ceiling,    // carried (Jetty: a deck or slipway on piles over water:
                                                         //  no "stands too high" rule, the sea floor is far below)
        Post, Beam, Roof, Ridge, Barge, Fascia, Trim,
        Frame, Glass, Door,
        Stove, Chimney, Lamp, Hook, Bracket
    }

    // a convex solid, given by its faces (each a convex polygon, counter-clockwise seen from outside)
    internal sealed class Part
    {
        public string Name;
        public PartKind Kind;
        public string Mat;          // "stone", "floor", "deck", "wall", "timber", "roof", "trim", "glass", "dark", "iron"
        public bool Solid;          // the game gives it a collider
        public string Group;        // e.g. the wall or stair it belongs to
        public List<V3[]> Faces = new List<V3[]>();

        // filled by Finish()
        public V3[] Verts;
        public V3 Min, Max;
        public V3[] FaceN;          // outward unit normal per face
        public double[] FaceD;      // plane: FaceN . p <= FaceD inside
        public List<V3> EdgeDirs;

        public V3 Center { get { return (Min + Max) * 0.5; } }

        public Part Finish()
        {
            // drop degenerate faces, orient every face outwards
            var vs = new List<V3>();
            foreach (V3[] f in Faces) foreach (V3 p in f) AddUnique(vs, p);
            V3 c = V3.Zero;
            foreach (V3 p in vs) c = c + p;
            c = c / Math.Max(1, vs.Count);
            var faces = new List<V3[]>();
            foreach (V3[] f in Faces)
            {
                if (f.Length < 3) continue;
                V3 n = Newell(f);
                if (n.Len < 1e-10) continue;
                V3 fc = V3.Zero;
                foreach (V3 p in f) fc = fc + p;
                fc = fc / f.Length;
                if (V3.Dot(n, fc - c) < 0) Array.Reverse(f);
                faces.Add(f);
            }
            Faces = faces;
            Verts = vs.ToArray();
            Min = new V3(double.MaxValue, double.MaxValue, double.MaxValue);
            Max = new V3(double.MinValue, double.MinValue, double.MinValue);
            foreach (V3 p in Verts)
            {
                Min = new V3(Math.Min(Min.x, p.x), Math.Min(Min.y, p.y), Math.Min(Min.z, p.z));
                Max = new V3(Math.Max(Max.x, p.x), Math.Max(Max.y, p.y), Math.Max(Max.z, p.z));
            }
            FaceN = new V3[Faces.Count];
            FaceD = new double[Faces.Count];
            EdgeDirs = new List<V3>();
            for (int i = 0; i < Faces.Count; i++)
            {
                V3[] f = Faces[i];
                FaceN[i] = Newell(f).Norm;
                FaceD[i] = V3.Dot(FaceN[i], f[0]);
                for (int k = 0; k < f.Length; k++)
                {
                    V3 e = (f[(k + 1) % f.Length] - f[k]);
                    if (e.Len < 1e-9) continue;
                    AddDir(EdgeDirs, e.Norm);
                }
            }
            return this;
        }

        internal static V3 Newell(V3[] f)
        {
            V3 n = V3.Zero;
            for (int i = 0; i < f.Length; i++)
            {
                V3 a = f[i], b = f[(i + 1) % f.Length];
                n = n + new V3((a.y - b.y) * (a.z + b.z), (a.z - b.z) * (a.x + b.x), (a.x - b.x) * (a.y + b.y));
            }
            return n;
        }

        private static void AddUnique(List<V3> l, V3 p)
        {
            foreach (V3 q in l) if ((q - p).Len < 1e-7) return;
            l.Add(p);
        }

        internal static void AddDir(List<V3> l, V3 d)
        {
            foreach (V3 q in l) if (Math.Abs(V3.Dot(q, d)) > 0.99999) return;
            l.Add(d);
        }

        // The order in which a face's corners go to the game. Unity draws a triangle (a, b, c) only from the side where
        // Cross(b - a, c - a) points, so that must be the OUTWARD side; our faces already have that order (Finish).
        // Everything that draws (the game, the offline picture) and the MESH check use this one function.
        public static V3[] DrawOrder(V3[] face) { return face; }

        // is p inside (or within tol of) the part?
        public bool Contains(V3 p, double tol)
        {
            for (int i = 0; i < FaceN.Length; i++) if (V3.Dot(FaceN[i], p) > FaceD[i] + tol) return false;
            return true;
        }

        // the part of the line o + t*dir (t in [t0, t1]) that is inside; false if none
        public bool Clip(V3 o, V3 dir, ref double t0, ref double t1)
        {
            for (int i = 0; i < FaceN.Length; i++)
            {
                double nd = V3.Dot(FaceN[i], dir), no = FaceD[i] - V3.Dot(FaceN[i], o);
                if (Math.Abs(nd) < 1e-12) { if (no < -1e-9) return false; continue; }
                double t = no / nd;
                if (nd > 0) { if (t < t1) t1 = t; }
                else { if (t > t0) t0 = t; }
                if (t0 > t1 + 1e-9) return false;
            }
            return true;
        }

        // lowest and highest y of the part on the vertical line through (x, z); false if the line misses it
        public bool SpanAt(double x, double z, out double y0, out double y1)
        {
            double t0 = -1e6, t1 = 1e6;
            bool hit = Clip(new V3(x, 0, z), V3.Y, ref t0, ref t1);
            y0 = t0; y1 = t1;
            return hit && t1 - t0 > 1e-6;
        }

        // ---------------------------------------------------------------- building parts

        // a prism: a convex profile (points a*ax + b*ay round o) pushed along ext from e0 to e1
        public static Part Prism(string name, PartKind kind, string mat, bool solid, V3 o, V3 ax, V3 ay, double[] ab, V3 ext, double e0, double e1)
        {
            int n = ab.Length / 2;
            var bot = new V3[n];
            var top = new V3[n];
            for (int i = 0; i < n; i++)
            {
                V3 p = o + ax * ab[2 * i] + ay * ab[2 * i + 1];
                bot[i] = p + ext * e0;
                top[i] = p + ext * e1;
            }
            var part = new Part { Name = name, Kind = kind, Mat = mat, Solid = solid };
            var b2 = (V3[])bot.Clone(); Array.Reverse(b2);
            part.Faces.Add(b2);
            part.Faces.Add(top);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                part.Faces.Add(new[] { bot[i], bot[j], top[j], top[i] });
            }
            return part.Finish();
        }

        // an axis-aligned box in house coordinates
        public static Part Box(string name, PartKind kind, string mat, bool solid, double x0, double x1, double y0, double y1, double z0, double z1)
        {
            if (x1 < x0) { double t = x0; x0 = x1; x1 = t; }
            if (y1 < y0) { double t = y0; y0 = y1; y1 = t; }
            if (z1 < z0) { double t = z0; z0 = z1; z1 = t; }
            return Prism(name, kind, mat, solid, new V3(0, 0, 0), V3.X, V3.Z, new[] { x0, z0, x1, z0, x1, z1, x0, z1 }, V3.Y, y0, y1);
        }

        // a box in a frame (origin o, unit axes a, b, c), ranges along each axis
        public static Part FrameBox(string name, PartKind kind, string mat, bool solid, V3 o, V3 a, V3 b, V3 c,
                                    double a0, double a1, double b0, double b1, double c0, double c1)
        {
            return Prism(name, kind, mat, solid, o, a, b, new[] { a0, b0, a1, b0, a1, b1, a0, b1 }, c, c0, c1);
        }

        // keeps the half-space n . p <= d (the part may become empty: then null)
        public Part Cut(V3 n, double d)
        {
            var faces = new List<V3[]>();
            var capPts = new List<V3>();
            foreach (V3[] f in Faces)
            {
                var outp = new List<V3>();
                for (int i = 0; i < f.Length; i++)
                {
                    V3 a = f[i], b = f[(i + 1) % f.Length];
                    double da = V3.Dot(n, a) - d, db = V3.Dot(n, b) - d;
                    if (da <= 1e-9) outp.Add(a);
                    if ((da < -1e-9 && db > 1e-9) || (da > 1e-9 && db < -1e-9))
                    {
                        V3 p = a + (b - a) * (da / (da - db));
                        outp.Add(p);
                        capPts.Add(p);
                    }
                    else if (Math.Abs(da) <= 1e-9) capPts.Add(a);
                }
                if (outp.Count >= 3) faces.Add(outp.ToArray());
            }
            if (faces.Count < 3) return null;
            // the new face on the cutting plane: the cut points ordered round their middle
            var cap = new List<V3>();
            foreach (V3 p in capPts) AddUnique(cap, p);
            if (cap.Count >= 3)
            {
                V3 m = V3.Zero;
                foreach (V3 p in cap) m = m + p;
                m = m / cap.Count;
                V3 u = (cap[0] - m).Norm, w = V3.Cross(n.Norm, u);
                cap.Sort((p, q) => Math.Atan2(V3.Dot(p - m, w), V3.Dot(p - m, u)).CompareTo(Math.Atan2(V3.Dot(q - m, w), V3.Dot(q - m, u))));
                faces.Add(cap.ToArray());
            }
            var r = new Part { Name = Name, Kind = Kind, Mat = Mat, Solid = Solid, Group = Group, Faces = faces };
            r.Finish();
            return r.Verts.Length >= 4 ? r : null;
        }
    }

    internal enum OpeningKind { Window, Door }
    internal enum DoorState { Shut, Open, OpenDouble, NoLeaf, Swing, SwingDouble }   // NoLeaf: an open gateway (frame only), e.g. a boathouse gate;
                                                                                     // Swing: pushed open by walking into it, falls shut (TradeHouse.Doors.cs)

    internal sealed class Opening
    {
        public OpeningKind Kind;
        public double U0, U1, Y0, Y1;      // edges along the wall (house coordinate along the wall's axis) and heights above the floor
        public DoorState State;
        public double SwingIn = 90, SwingOut = 90;   // Swing doors: how far (degrees) a leaf goes inwards / outwards (0 = not that way)
        public bool Dark;                  // dark panes (closed rooms behind)
        public string Name;
    }

    // a straight wall: along the x axis (Axis 'x': u = x, Line = z of its middle) or the z axis (u = z, Line = x)
    internal sealed class WallSpec
    {
        public string Name;
        public char Axis;
        public double Line, U0, U1, Y0, Y1, T = BuildingRules.WallT;
        public int Out = 1;                // which side is "outside" (+1: +z or +x)
        public bool Exterior;
        public List<Opening> Openings = new List<Opening>();

        // a house-local point from (u along the wall, y, w = offset from the middle towards Out)
        public V3 P(double u, double y, double w)
        {
            return Axis == 'x' ? new V3(u, y, Line + w * Out) : new V3(Line + w * Out, y, u);
        }
    }

    // one leaf of a swing door; its Part is the closed leaf (checked like any part), the game draws and moves it apart from the house
    internal sealed class SwingSpec
    {
        public Part Leaf;
        public V3 Hinge;                 // the turning axis at the floor, in the middle of the wall's thickness
        public V3 Along, Out;            // unit: from the hinge to the free edge (closed); towards the wall's outside
        public double Back, Reach;       // the leaf runs from Hinge - Back to Hinge + Reach (Along)
        public double Y0, Y1, T;
        public double MaxIn, MaxOut;     // degrees

        // the leaf turned by deg (> 0: outwards)
        public Part At(double deg)
        {
            double a = deg * Math.PI / 180.0;
            V3 d = Along * Math.Cos(a) + Out * Math.Sin(a), n = Out * Math.Cos(a) - Along * Math.Sin(a);
            return Part.FrameBox(Leaf.Name, PartKind.Door, Leaf.Mat, true, Hinge, d, V3.Y, n, -Back, Reach, Y0, Y1, -T / 2, T / 2);
        }
    }

    // a flight of steps from a top edge down to the ground
    internal sealed class StairSpec
    {
        public string Name;
        public double TopY;              // the level it starts from (house y)
        public double GroundY;           // the ground at its foot (house y), as planned
        public List<Part> Steps = new List<Part>();
        public List<double> Tops = new List<double>();
        public V3 Foot;                  // house point just beyond the last step
    }

    // an oil lamp: the lantern hangs with its top at Top, its width along Side; P = the light's middle (Effects thread: TradeHouse.Lamps.cs)
    internal sealed class LightSpec { public string Name; public V3 P, Top, Side; public double Range; public bool Outdoor; }

    // the soft glow in front of a lit window (not a part: light only, the validator does not check it)
    internal sealed class GlowSpec { public string Name; public V3 P, N, Up; public double W, H; }

    // smoke from a chimney top (not a part: an effect only, the validator does not check it)
    internal sealed class SmokeSpec { public string Name; public V3 P; public double Size; }

    // one building: its parts and the specs the validator checks
    internal sealed class Model
    {
        public string Name;
        public double X, Z, Yaw, FloorY;             // island-local position of the house origin, its bearing, the floor height
        public List<Part> Parts = new List<Part>();
        public List<Part> Ramps = new List<Part>();   // invisible walking slopes (colliders only, not checked)
        public List<WallSpec> Walls = new List<WallSpec>();
        public List<SwingSpec> Swings = new List<SwingSpec>();
        public List<StairSpec> Stairs = new List<StairSpec>();
        public List<LightSpec> Lights = new List<LightSpec>();
        public List<GlowSpec> Glows = new List<GlowSpec>();
        public List<SmokeSpec> Smokes = new List<SmokeSpec>();
        public List<KeyValuePair<string, double>> GridValues = new List<KeyValuePair<string, double>>();
        public List<string> Notes = new List<string>();
        public Func<double, double, double> Ground;   // island-local ground height at island-local (x, z)

        public Part Add(Part p) { if (p != null) Parts.Add(p); return p; }
        public void OnGrid(string what, double v) { GridValues.Add(new KeyValuePair<string, double>(what, v)); }

        // house-local -> island-local (same turn as Unity's Quaternion.Euler(0, yaw, 0))
        public V3 ToIsland(V3 p)
        {
            double a = Yaw * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            return new V3(X + p.x * c + p.z * s, FloorY + p.y, Z - p.x * s + p.z * c);
        }

        // the ground under a house-local point, in house y
        public double GroundRel(double x, double z)
        {
            V3 w = ToIsland(new V3(x, 0, z));
            return Ground(w.x, w.z) - FloorY;
        }
    }
}
