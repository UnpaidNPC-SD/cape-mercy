using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The snow globe kinds and their dioramas (docs/snowglobes.md). Pure C#, no Unity: the game (SnowGlobe.cs) and the
    //  offline pictures (tools\BuildingCheck "globe" -> rajzok\hogomb_<id>.png) use the same triangles.
    //  Each diorama is built at its real size (metres, y 0 = its ground, front = +z), then Fit() shrinks it into the free
    //  space of the globe (Ø 2*UsableR x UsableH) and stands its ground on the snow floor (MountY).
    //  Item slots: saves store the slot, so a kind keeps its slot for ever (440-449 are kept for the globes).
    // ==========================================================================================
    internal sealed class GlobeKind
    {
        public readonly string Id, Title;
        public readonly int Slot;
        public readonly Func<List<BoatTri>> Diorama;   // null = empty globe
        public GlobeKind(string id, string title, int slot, Func<List<BoatTri>> diorama) { Id = id; Title = title; Slot = slot; Diorama = diorama; }
    }

    internal static class SnowGlobeDioramas
    {
        const int Sides = 24;
        const double Sink = 0.002;   // the diorama's ground goes this far into the snow floor (the floor is not quite flat)

        // 443 wreck and 442 the Thing's ice block: planned, not made yet
        public static readonly GlobeKind[] All =
        {
            new GlobeKind("empty", "snow globe", 449, null),
            new GlobeKind("monolith", "snow globe: The Monolith", 448, Monolith),
            new GlobeKind("lighthouse", "snow globe: Cape Mercy Light", 447, Lighthouse),
            new GlobeKind("kingcrab", "snow globe: King Crab", 446, KingCrab),
            new GlobeKind("skeleton", "snow globe: Whale Bones", 445, Skeleton),
            new GlobeKind("igloo", "snow globe: Igloo", 444, Igloo),
        };

        public static GlobeKind Find(string id)
        {
            foreach (GlobeKind k in All) if (k.Id == id) return k;
            return null;
        }

        // the whole globe with its diorama; scale = how much the diorama was shrunk (0 for the empty globe)
        public static List<BoatTri> Build(GlobeKind k, out double scale)
        {
            List<BoatTri> t = SnowGlobeModel.Build();
            scale = 0;
            if (k.Diorama != null) t.AddRange(Fit(k.Diorama(), out scale));
            return t;
        }

        // colour (#rrggbb), metallic, gloss of the diorama materials (the globe's own ones: SnowGlobe.Mat)
        public static bool Look(string mat, out string hex, out float metal, out float gloss)
        {
            metal = 0f; gloss = 0.3f;
            switch (mat)
            {
                case "black": hex = "#030304"; gloss = 0.55f; return true;
                case "ice": hex = "#bcd6e2"; gloss = 0.7f; return true;
                case "wall": hex = "#cdcac0"; gloss = 0.15f; return true;
                case "red": hex = "#9e211c"; gloss = 0.15f; return true;
                case "granite": hex = "#666360"; gloss = 0.1f; return true;
                case "iron": hex = "#1c1c1d"; metal = 0.35f; gloss = 0.4f; return true;
                case "copper": hex = "#4f7a68"; metal = 0.3f; gloss = 0.35f; return true;
                case "lantern": hex = "#38464e"; gloss = 0.9f; return true;
                case "doorwood": hex = "#3d2b1c"; gloss = 0.12f; return true;
                case "dark": hex = "#101214"; gloss = 0.1f; return true;
                case "snowblock": hex = "#e6ecf1"; gloss = 0.12f; return true;
                case "bone": hex = "#e3dcc6"; gloss = 0.2f; return true;
                case "shell": hex = "#8a2219"; gloss = 0.4f; return true;
                case "belly": hex = "#e6cfa8"; gloss = 0.3f; return true;
                case "spine": hex = "#d0683a"; gloss = 0.4f; return true;
                case "tip": hex = "#2a1a14"; gloss = 0.4f; return true;
                case "eye": hex = "#101010"; gloss = 0.8f; return true;
                case "rope": hex = "#c9b48a"; gloss = 0.1f; return true;
                case "net": hex = "#8a7a5c"; gloss = 0.1f; return true;
                case "stone": hex = "#77787a"; gloss = 0.1f; return true;
                case "buoy": hex = "#a8322a"; gloss = 0.3f; return true;
                case "joint": hex = "#b7c3cc"; gloss = 0.1f; return true;
                default: hex = null; return false;
            }
        }

        // ------------------------------------------------------------ fitting

        // centre the diorama on the axis, shrink it into the free space, put its y 0 (its ground) on the snow floor
        public static List<BoatTri> Fit(List<BoatTri> tris, out double scale)
        {
            double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue, top = 0;
            foreach (BoatTri t in tris)
                foreach (V3 p in new[] { t.A, t.B, t.C })
                {
                    x0 = Math.Min(x0, p.x); x1 = Math.Max(x1, p.x); z0 = Math.Min(z0, p.z); z1 = Math.Max(z1, p.z);
                    top = Math.Max(top, p.y);
                }
            double cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, rmax = 1e-6;
            foreach (BoatTri t in tris)
                foreach (V3 p in new[] { t.A, t.B, t.C })
                    rmax = Math.Max(rmax, Math.Sqrt((p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz)));
            double s = Math.Min(SnowGlobeModel.UsableR / rmax, SnowGlobeModel.UsableH / Math.Max(top, 1e-6));
            scale = s;
            V3 off = new V3(-cx, 0, -cz);
            var r = new List<BoatTri>(tris.Count);
            foreach (BoatTri t in tris)
                r.Add(new BoatTri
                {
                    Mat = t.Mat, N = t.N,
                    A = Place(t.A, off, s), B = Place(t.B, off, s), C = Place(t.C, off, s),
                });
            return r;
        }

        private static V3 Place(V3 p, V3 off, double s)
        {
            V3 q = (p + off) * s;
            return new V3(q.x, q.y + SnowGlobeModel.MountY - Sink, q.z);
        }

        // turned round the y axis by deg (seen from above: positive turns +x towards -z)
        private static List<BoatTri> Turn(List<BoatTri> tris, double deg, V3 move)
        {
            double a = deg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            Func<V3, V3> rot = p => new V3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c);
            var r = new List<BoatTri>(tris.Count);
            foreach (BoatTri t in tris)
                r.Add(new BoatTri { Mat = t.Mat, A = rot(t.A) + move, B = rot(t.B) + move, C = rot(t.C) + move, N = rot(t.N) });
            return r;
        }

        // lowest point to y 0
        private static List<BoatTri> OnGround(List<BoatTri> tris)
        {
            double y0 = double.MaxValue;
            foreach (BoatTri t in tris) y0 = Math.Min(y0, Math.Min(t.A.y, Math.Min(t.B.y, t.C.y)));
            return Turn(tris, 0, new V3(0, -y0, 0));
        }

        // ------------------------------------------------------------ dioramas

        // the black slab (1 : 4 : 9) standing in a patch of ice, its broad face to the front
        private static List<BoatTri> Monolith()
        {
            var m = new WhaleBoatModel.Mesh();
            Lathe(m, "ice", new[] { P(1.75, 0), P(1.75, 0.02), P(1.6, 0.04), P(0, 0.04) }, Sides);
            m.Box("black", new V3(0, 4.9 / 2 - 0.4, 0), V3.X, V3.Y, V3.Z, 1.1, 4.9 / 2, 0.27);
            return m.T;
        }

        // Cape Mercy Light, simplified from Lighthouse.cs (same sizes): granite plinth, white shaft with 3 red bands,
        // corbelled gallery deck, iron rail, lantern, copper roof; door porch and 12 windows. No light.
        private static List<BoatTri> Lighthouse()
        {
            var m = new WhaleBoatModel.Mesh();
            Func<double, double> rs = y => 4.0 + (2.55 - 4.0) * y / 16.0;
            Lathe(m, "granite", new[] { P(4.3, 0), P(4.3, 1.0), P(3.95, 1.28), P(rs(1.28), 1.28) }, 32);
            const int bands = 7;
            for (int k = 0; k < bands; k++)
            {
                double ya = 1.28 + (14.55 - 1.28) * k / bands, yb = 1.28 + (14.55 - 1.28) * (k + 1) / bands;
                Lathe(m, (k & 1) == 1 ? "red" : "wall", new[] { P(rs(ya), ya), P(rs(yb), yb) }, 32);
            }
            Lathe(m, "wall", new[] { P(rs(14.55), 14.55), P(rs(14.55) + 0.1, 14.61), P(rs(14.85) + 0.1, 14.85), P(rs(14.91), 14.91),
                P(rs(15.55), 15.55), P(2.75, 15.82), P(2.75, 16.0), P(3.1, 16.0), P(3.1, 16.5), P(0, 16.5) }, 32);
            // rail: posts and two rings
            for (int k = 0; k < 16; k++)
            {
                double a = (k + 0.5) * Math.PI / 8;
                m.Box("iron", new V3(2.98 * Math.Sin(a), 17.07, 2.98 * Math.Cos(a)), V3.X, V3.Y, V3.Z, 0.06, 0.55, 0.06);
            }
            Ring(m, "iron", 2.93, 3.03, 17.0, 17.1);
            Ring(m, "iron", 2.92, 3.04, 17.55, 17.66);
            // lantern
            Lathe(m, "iron", new[] { P(2.25, 16.5), P(2.25, 17.62), P(2.32, 17.62), P(2.32, 17.75), P(0, 17.75) }, 24);
            Lathe(m, "lantern", new[] { P(2.2, 17.75), P(2.2, 20.3) }, 12);
            for (int k = 0; k < 12; k++)
            {
                double a = k * Math.PI / 6;
                m.Box("iron", new V3(2.21 * Math.Sin(a), 19.025, 2.21 * Math.Cos(a)), V3.X, V3.Y, V3.Z, 0.05, 1.275, 0.05);
            }
            Lathe(m, "copper", new[] { P(2.2, 20.3), P(2.55, 20.3), P(2.55, 20.42), P(2.4, 20.5), P(2.0, 20.78), P(1.5, 21.08),
                P(1.0, 21.33), P(0.5, 21.52), P(0.15, 21.6), P(0, 21.61) }, 24);
            Lathe(m, "iron", new[] { P(0.12, 21.55), P(0.12, 21.75), P(0, 21.75) }, 8);
            // door porch at the front
            m.Box("wall", new V3(0, 1.85, 3.875), V3.X, V3.Y, V3.Z, 1.0, 1.85, 0.575);
            m.Box("doorwood", new V3(0, 1.4, 4.47), V3.X, V3.Y, V3.Z, 0.55, 1.225, 0.03);
            m.Box("granite", new V3(0, 3.38, 4.47), V3.X, V3.Y, V3.Z, 0.95, 0.14, 0.08);
            // windows: 4 sides x 3 floors, dark panes in stone frames
            foreach (double ang in new[] { 0.0, 90, 180, 270 })
                foreach (double wy in new[] { 6.0, 9.6, 13.2 })
                {
                    if (ang == 0 && wy < 7) continue;   // the porch is under the lowest front window
                    double a = ang * Math.PI / 180;
                    V3 o = new V3(Math.Sin(a), 0, Math.Cos(a)), side = new V3(Math.Cos(a), 0, -Math.Sin(a));
                    double r = rs(wy);
                    m.Box("granite", o * (r + 0.02) + V3.Y * wy, side, V3.Y, o, 0.42, 0.75, 0.06);
                    m.Box("dark", o * (r + 0.07) + V3.Y * wy, side, V3.Y, o, 0.31, 0.55, 0.03);
                }
            return m.T;
        }

        // the king crab sitting on top of a crab pot (no rope, buoy, stones), facing the front
        private static List<BoatTri> KingCrab()
        {
            var t = OnGround(CrabTrapModel.Build(new TrapOptions { Rope = false, Buoy = false, Stones = false }));
            t = Turn(t, 15, V3.Zero);
            t.AddRange(Turn(KingCrabModel.Build(1.0), -90, new V3(0, CrabTrapModel.H - 0.10, 0.02)));
            return t;
        }

        // the whale skeleton half sunk in the snow (the same model as on the island, flat ground)
        private static List<BoatTri> Skeleton()
        {
            return Turn(WhaleSkeletonModel.Build((x, z) => 0, 7), 25, V3.Zero);
        }

        // one igloo (sizes from Igloo.cs): a dome of snow blocks and the arched porch at the front with a dark doorway
        private static List<BoatTri> Igloo()
        {
            var m = new WhaleBoatModel.Mesh();
            const double R = 1.9, H = 2.1;
            const int rings = 9;
            var dome = new double[rings + 1][];
            for (int i = 0; i <= rings; i++)
            {
                double a = Math.PI / 2 * i / rings;
                dome[i] = P(R * Math.Cos(a), H * Math.Sin(a));
            }
            Lathe(m, "snowblock", dome, 28);
            // joints: thin darker rings round the dome (the block courses)
            for (int i = 1; i < 6; i++)
            {
                double a = Math.PI / 2 * i / 6.5;
                double r = R * Math.Cos(a) + 0.01, y = H * Math.Sin(a);
                Lathe(m, "joint", new[] { P(r, y - 0.025), P(r, y + 0.025) }, 28);
            }
            // porch: walls to 0.6 m, then a half-round vault; from inside the dome (z 1.2) to z 2.7
            const double hw = 0.6, spring = 0.6, z0 = 1.2, z1 = 2.7, iw = 0.45;
            var arch = new List<V3>();
            arch.Add(new V3(hw, 0, 0));
            for (int i = 0; i <= 10; i++)
            {
                double a = Math.PI * i / 10;
                arch.Add(new V3(hw * Math.Cos(a), spring + hw * Math.Sin(a), 0));
            }
            arch.Add(new V3(-hw, 0, 0));
            for (int i = 0; i + 1 < arch.Count; i++)
            {
                V3 a = arch[i], b = arch[i + 1], mid = (a + b) / 2;
                m.Quad("snowblock", a + V3.Z * z0, b + V3.Z * z0, b + V3.Z * z1, a + V3.Z * z1, new V3(mid.x, mid.y - spring * 0.5, 0));
            }
            // the front face (a ring round the doorway) and the dark doorway
            for (int i = 0; i + 1 < arch.Count; i++)
            {
                V3 a = arch[i], b = arch[i + 1];
                V3 ai = new V3(a.x * iw / hw, a.y > 0 ? spring + (a.y - spring) * iw / hw : 0, 0), bi = new V3(b.x * iw / hw, b.y > 0 ? spring + (b.y - spring) * iw / hw : 0, 0);
                m.Quad("snowblock", a + V3.Z * z1, b + V3.Z * z1, bi + V3.Z * z1, ai + V3.Z * z1, V3.Z);
                m.Tri("dark", ai + V3.Z * (z1 + 0.005), bi + V3.Z * (z1 + 0.005), new V3(0, 0, z1 + 0.005), V3.Z);
            }
            return m.T;
        }

        // ------------------------------------------------------------ helpers

        private static double[] P(double r, double y) { return new[] { r, y }; }

        // a thin ring (rail, band) of rectangular section
        private static void Ring(WhaleBoatModel.Mesh m, string mat, double r0, double r1, double y0, double y1)
        {
            Lathe(m, mat, new[] { P(r1, y0), P(r1, y1), P(r0, y1), P(r0, y0), P(r1, y0) }, 32);
        }

        // a surface of revolution round the y axis; going along the profile the solid lies on the left ((dy, -dr) outward)
        private static void Lathe(WhaleBoatModel.Mesh m, string mat, double[][] prof, int sides)
        {
            for (int k = 0; k + 1 < prof.Length; k++)
            {
                double r0 = prof[k][0], y0 = prof[k][1], r1 = prof[k + 1][0], y1 = prof[k + 1][1];
                double nr = y1 - y0, ny = -(r1 - r0);
                for (int i = 0; i < sides; i++)
                {
                    double t0 = 2 * Math.PI * i / sides, t1 = 2 * Math.PI * (i + 1) / sides, tm = (t0 + t1) / 2;
                    V3 d0 = new V3(Math.Sin(t0), 0, Math.Cos(t0)), d1 = new V3(Math.Sin(t1), 0, Math.Cos(t1));
                    V3 dm = new V3(Math.Sin(tm), 0, Math.Cos(tm));
                    V3 a = d0 * r0 + V3.Y * y0, b = d1 * r0 + V3.Y * y0, c = d1 * r1 + V3.Y * y1, d = d0 * r1 + V3.Y * y1;
                    V3 outw = dm * nr + V3.Y * ny;
                    if (r0 > 1e-9) m.Tri(mat, a, b, c, outw);
                    if (r1 > 1e-9) m.Tri(mat, a, c, d, outw);
                }
            }
        }
    }
}
