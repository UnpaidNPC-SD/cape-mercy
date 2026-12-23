using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace LampOilIsland
{
    internal static class Program
    {
        struct Face { public O3 a, b, c, n; public float r, g, bl; }
        const int SS = 2;
        static int W = 460, H = 900;

        // the figure bent at the hips, knees, shoulders and elbows (degrees forwards; right, left), to see how the clothes follow
        internal static bool Two = Environment.GetEnvironmentVariable("TWO_BONES") != null;   // as a game set to two bones per corner drops the third
        static float _pitch = 0.08f;   // the camera's height; below 0 = seen from below
        static float[] _hip = { 0f, 0f }, _knee = { 0f, 0f }, _arm = { 0f, 0f }, _elbow = { 0f, 0f };

        static O3 RotX(O3 p, O3 at, float deg)
        {
            float a = -deg * MathF.PI / 180f, c = MathF.Cos(a), s = MathF.Sin(a); O3 d = p - at;
            return at + new O3(d.x, d.y * c - d.z * s, d.y * s + d.z * c);
        }

        static O3 By(O3 p, string bone)
        {
            int i = bone.EndsWith("_L") ? 1 : 0;
            if (bone.StartsWith("LowerLeg") || bone.StartsWith("Ankle") || bone.StartsWith("Ball")) return RotX(RotX(p, InuitOutfitGeom.LowerLeg, _knee[i]), InuitOutfitGeom.UpperLeg, _hip[i]);
            if (bone.StartsWith("UpperLeg")) return RotX(p, InuitOutfitGeom.UpperLeg, _hip[i]);
            if (bone.StartsWith("Elbow") || bone.StartsWith("Hand")) return RotX(RotX(p, InuitOutfitGeom.Elbow, _elbow[i]), InuitOutfitGeom.Shoulder, _arm[i]);
            if (bone.StartsWith("Shoulder")) return RotX(p, InuitOutfitGeom.Shoulder, _arm[i]);
            return p;
        }

        static O3 Posed(O3 p, OWeight w) { if (Two && w.t + w.u < 1f) { float k = 1f - w.u; return By(p, w.a) * ((1f - w.t - w.u) / k) + By(p, w.b) * (w.t / k); } return By(p, w.a) * (1f - w.t - w.u) + By(p, w.b) * w.t + By(p, w.c) * w.u; }

        // The Player Model mod's own walk (28 degrees at the hip, up to 40 at the knee): how far do the trousers come through the coat?
        // A trouser corner is outside if a ray from it, straight away from the thigh's middle line, meets no coat although it is above the hem there.
        static void WalkCheck()
        {
            List<OTri> tris = InuitOutfitGeom.Build();
            for (int step = 0; step < 16; step++)
            {
                double ph = step * Math.PI / 8;
                for (int i = 0; i < 2; i++)
                {
                    double q = ph + (i == 0 ? Math.PI : 0);   // the right leg is half a turn behind
                    _hip[i] = (float)(-28 * Math.Sin(q)); _knee[i] = (float)(-40 * Math.Max(0, Math.Sin(q + 1.1)));
                }
                var coat = new List<O3[]>();
                foreach (OTri t in tris) if (t.part == OPart.Coat && t.color != InuitOutfitGeom.Dark) coat.Add(new[] { Posed(t.a, t.wa), Posed(t.b, t.wb), Posed(t.c, t.wc) });
                var worst = new float[2]; var at = new O3[2]; var count = new int[2];
                foreach (OTri t in tris)
                {
                    if (t.part != OPart.Trousers) continue;
                    foreach (O3 p in new[] { Posed(t.a, t.wa), Posed(t.b, t.wb), Posed(t.c, t.wc) })
                    {
                        // along the level line from the body's axis through p: where is the coat?
                        float len = MathF.Sqrt(p.x * p.x + p.z * p.z); if (len < 0.05f) continue;
                        float far = -1f;
                        foreach (O3[] c in coat) far = Math.Max(far, Hit(p.y, p.x / len, p.z / len, c));
                        if (far < 0f || len <= far + 0.001f) continue;
                        int s = p.x < 0f ? 1 : 0; count[s]++;
                        if (len - far > worst[s]) { worst[s] = len - far; at[s] = p; }
                    }
                }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "step {0,2} hip R {1,4:0} L {2,4:0} | out R {3} {4:0.000} at {5:0.00},{6:0.00},{7:0.00} | out L {8} {9:0.000} at {10:0.00},{11:0.00},{12:0.00}",
                    step, _hip[0], _hip[1], count[0], worst[0], at[0].x, at[0].y, at[0].z, count[1], worst[1], at[1].x, at[1].y, at[1].z));
            }
        }

        // distance from the axis at which the level ray (dx, dz) at height y goes through the triangle; -1 = not at all
        static float Hit(float y, float dx, float dz, O3[] c)
        {
            float far = -1f; var cut = new List<O3>();
            for (int i = 0; i < 3; i++)
            {
                O3 a = c[i], b = c[(i + 1) % 3];
                if ((a.y > y) == (b.y > y)) continue;
                cut.Add(a + (b - a) * ((y - a.y) / (b.y - a.y)));
            }
            if (cut.Count < 2) return far;
            float s0 = cut[0].x * dz - cut[0].z * dx, s1 = cut[1].x * dz - cut[1].z * dx;
            if (s0 * s1 > 0f || s0 == s1) return far;
            O3 h = cut[0] + (cut[1] - cut[0]) * (s0 / (s0 - s1));
            return h.x * dx + h.z * dz;
        }

        static void Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "walkcheck") { WalkCheck(); return; }
            if (args.Length > 0 && args[0] == "stall") { Stall(args.Length > 1 ? args[1] : Path.Combine("rajzok", "ruhastand_ellenorzes.png"), false); return; }
            if (args.Length > 0 && args[0] == "pegs") { Pegs(args.Length > 1 ? args[1] : Path.Combine("rajzok", "fogas_ellenorzes.png")); return; }
            if (args.Length > 0 && args[0] == "fish") { FishStall(args.Length > 1 ? args[1] : Path.Combine("rajzok", "halasstand_ellenorzes.png"), args.Length > 2 ? args[2] : null); return; }
            if (args.Length > 0 && args[0] == "lamps") { Stall(args.Length > 1 ? args[1] : Path.Combine("rajzok", "lampasmuhely_ellenorzes.png"), true); return; }
            if (args.Length > 4) _pitch = float.Parse(args[4], CultureInfo.InvariantCulture);
            if (args.Length > 3)
            {
                if (args[3] == "walk") { _hip = new[] { 30f, -25f }; _knee = new[] { -10f, -35f }; _arm = new[] { -25f, 30f }; _elbow = new[] { 15f, 25f }; }
                if (args[3] == "sit") { _hip = new[] { 88f, 88f }; _knee = new[] { -88f, -88f }; _arm = new[] { 35f, 60f }; _elbow = new[] { 50f, 70f }; }
            }
            Run(args);
        }

        // the inn's coat pegs, from the front and from both sides; prints how much room each thing takes (z 0 = the wall)
        static void Pegs(string png)
        {
            var faces = new List<Face>();
            foreach (OTri t in InuitOutfitGeom.BuildPegs())
            {
                float k = InuitOutfitGeom.ShadeK[t.shade];
                faces.Add(new Face { a = t.a, b = t.b, c = t.c, n = t.n, r = InuitOutfitGeom.Palette[t.color, 0] * k, g = InuitOutfitGeom.Palette[t.color, 1] * k, bl = InuitOutfitGeom.Palette[t.color, 2] * k });
            }
            foreach (bool low in new[] { false, true })
            {
                O3 lo = new O3(9f, 9f, 9f), hi = new O3(-9f, -9f, -9f);
                foreach (Face f in faces)
                    if (f.a.y < 0.45f == low)
                        foreach (O3 p in new[] { f.a, f.b, f.c })
                        {
                            lo = new O3(Math.Min(lo.x, p.x), Math.Min(lo.y, p.y), Math.Min(lo.z, p.z)); hi = new O3(Math.Max(hi.x, p.x), Math.Max(hi.y, p.y), Math.Max(hi.z, p.z));
                        }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0}: x {1:0.000}..{2:0.000}, y {3:0.000}..{4:0.000}, z {5:0.000}..{6:0.000}", low ? "boots" : "coats", lo.x, hi.x, lo.y, hi.y, lo.z, hi.z));
            }
            W = 500; H = 700; _pitch = 0.12f;
            var img = new byte[1500 * H * 3];
            for (int i = 0; i < 3; i++) Draw(faces, new[] { 0f, 40f, -80f }[i], img, 1500, i * 500, 2.1f, 0.95f);
            File.WriteAllBytes(png, Png(img, 1500, H));
        }

        // the game props' sizes (PROPS_list.md), standing
        static readonly Dictionary<string, O3> Size = new Dictionary<string, O3>
        {
            { "lantern m", new O3(0.28f, 0.51f, 0.19f) }, { "lantern m big", new O3(0.35f, 0.56f, 0.28f) }, { "lantern oil bottle", new O3(0.20f, 0.35f, 0.21f) }, { "empty bottle", new O3(0.25f, 0.36f, 0.23f) },
            { "bucket", new O3(0.34f, 0.27f, 0.30f) }, { "oakum", new O3(0.40f, 0.43f, 0.40f) }, { "barrel water", new O3(1.00f, 1.07f, 1.01f) }, { "crate of firewood", new O3(1.06f, 0.46f, 0.63f) }
        };

        static O3 SizeOf(InuitOutfitGeom.StallProp p)
        {
            O3 s = Size[p.key];
            if (p.pose == InuitOutfitGeom.Pose.Barrel) s = new O3(s.x, s.z, s.y);
            if (p.pose == InuitOutfitGeom.Pose.Flat) { float a = Math.Min(s.x, Math.Min(s.y, s.z)), c = Math.Max(s.x, Math.Max(s.y, s.z)); s = new O3(c, a, s.x + s.y + s.z - a - c); }
            return Math.Abs(p.yaw % 180f) > 45f ? new O3(s.z, s.y, s.x) : s;
        }

        static void LampCheck(List<InuitOutfitGeom.StallProp> props, List<OTri> tris)
        {
            int faults = 0;
            var lo = new List<O3>(); var hi = new List<O3>();
            foreach (var p in props) { O3 s = SizeOf(p); float y = p.pose == InuitOutfitGeom.Pose.Hang ? p.at.y - s.y : p.at.y; lo.Add(new O3(p.at.x - s.x / 2, y, p.at.z - s.z / 2)); hi.Add(new O3(p.at.x + s.x / 2, y + s.y, p.at.z + s.z / 2)); }
            Action<string> bad = m => { faults++; Console.WriteLine("FAULT " + m); };
            for (int i = 0; i < props.Count; i++)
            {
                string me = props[i].key + " " + i;
                if (lo[i].z < InuitOutfitGeom.WallZ || hi[i].x > 8.8f) bad(me + " in the wall");
                if (props[i].on == "shelf")
                {
                    bool ok = false; float[] d = InuitOutfitGeom.LsDivs, l = InuitOutfitGeom.ShLevels;
                    for (int k = 0; k + 1 < d.Length; k++) for (int q = 0; q < l.Length; q++)
                        if (lo[i].x >= d[k] + 0.02f && hi[i].x <= d[k + 1] - 0.02f && lo[i].y >= l[q] + 0.014f && hi[i].y <= (q + 1 < l.Length ? l[q + 1] - 0.015f : 2.3f) && lo[i].z >= -4.78f && hi[i].z <= -4.3f) ok = true;
                    if (!ok) bad(me + " out of its bay");
                }
                for (int j = i + 1; j < props.Count; j++)
                    if (lo[i].x < hi[j].x - 0.002f && lo[j].x < hi[i].x - 0.002f && lo[i].y < hi[j].y - 0.002f && lo[j].y < hi[i].y - 0.002f && lo[i].z < hi[j].z - 0.002f && lo[j].z < hi[i].z - 0.002f) bad(me + " overlaps " + props[j].key + " " + j);
                int inside = 0;
                if (props[i].pose != InuitOutfitGeom.Pose.Barrel) foreach (OTri t in tris) { O3 c = (t.a + t.b + t.c) * (1f / 3f); if (c.x > lo[i].x + 0.01f && c.x < hi[i].x - 0.01f && c.y > lo[i].y + 0.01f && c.y < hi[i].y - 0.02f && c.z > lo[i].z + 0.01f && c.z < hi[i].z - 0.01f) inside++; }
                if (inside > 0) bad(me + " has " + inside + " of our own triangles inside");
            }
            Console.WriteLine(faults == 0 ? "lamp stall props: NO FAULTS" : faults + " fault(s)");
        }

        // the market stall's clothes corner: from the customers' side, then the left and the right half larger and from an angle
        static void FishStall(string png, string propFile)
        {
            var faces = new List<Face>();
            Action<O3, O3, float> box = (at, size, k) => BoxFaces(faces, at, size, 0.40f * k, 0.29f * k, 0.20f * k);
            foreach (InuitOutfitGeom.Board b in InuitOutfitGeom.FishBoards()) box(b.at, b.size, 1f);
            box(new O3(-5.95f, 1.3f, -4.83f), new O3(5.8f, 2.6f, 0.04f), 1.35f);
            var over = new List<Face>();                                                                          // the counter, drawn on its own
            BoxFaces(over, new O3(-5.425f, 0.5f, -1.165f), new O3(4.69f, 1f, 0.77f), 0.36f, 0.27f, 0.19f);
            foreach (float x in new[] { InuitOutfitGeom.CrabMidX, InuitOutfitGeom.FishMidX })
            {
                foreach (int s in new[] { -1, 1 }) { BoxFaces(over, new O3(x + s * 1.03f, 1.06f, -1.165f), new O3(0.04f, 0.10f, 0.68f), 0.40f, 0.29f, 0.20f); BoxFaces(over, new O3(x, 1.06f, -1.165f + s * 0.32f), new O3(2.1f, 0.10f, 0.04f), 0.40f, 0.29f, 0.20f); }
                BoxFaces(over, new O3(x, 1.06f, -1.165f), new O3(2.02f, 0.04f, 0.60f), 0.78f, 0.88f, 0.93f);
            }
            Action<List<Face>, List<OTri>> add = (l, tris) =>
            {
                Console.WriteLine(tris.Count + " triangles");
                foreach (OTri t in tris) { float k = InuitOutfitGeom.ShadeK[t.shade]; l.Add(new Face { a = t.a, b = t.b, c = t.c, n = t.n, r = InuitOutfitGeom.Palette[t.color, 0] * k, g = InuitOutfitGeom.Palette[t.color, 1] * k, bl = InuitOutfitGeom.Palette[t.color, 2] * k }); }
            };
            add(faces, InuitOutfitGeom.BuildFishStall()); add(over, InuitOutfitGeom.BuildFishIce());
            Action<List<Face>, List<BoatTri>, Func<O3, O3>> model = (l, tris, f) =>
            {
                foreach (BoatTri t in tris)
                {
                    float r = 0.42f, g = 0.31f, b = 0.21f;
                    if (t.Mat == "shell" || t.Mat == "buoy") { r = 0.52f; g = 0.12f; b = 0.08f; } else if (t.Mat == "belly" || t.Mat == "buoy2") { r = 0.86f; g = 0.75f; b = 0.58f; } else if (t.Mat == "spine") { r = 0.78f; g = 0.36f; b = 0.18f; }
                    else if (t.Mat == "tip" || t.Mat == "eye") { r = g = b = 0.08f; } else if (t.Mat == "rope" || t.Mat == "net") { r = 0.6f; g = 0.5f; b = 0.35f; }
                    Func<V3, O3> v = p => f(new O3((float)p.x, (float)p.y, (float)p.z));
                    l.Add(new Face { a = v(t.A), b = v(t.B), c = v(t.C), r = r, g = g, bl = b });
                }
            };
            List<BoatTri> crab = KingCrabModel.Build(1.0);
            foreach (InuitOutfitGeom.Crab c in InuitOutfitGeom.Crabs)
                model(over, crab, p => InuitOutfitGeom.TurnY(InuitOutfitGeom.TurnZ(p * (0.6f * InuitOutfitGeom.CrabFit * c.size), -c.tilt), c.yaw) + new O3(InuitOutfitGeom.CrabMidX + c.x, InuitOutfitGeom.TrayIce + c.y, InuitOutfitGeom.TrayMidZ + c.z));
            model(faces, CrabTrapModel.Build(new TrapOptions()), p => InuitOutfitGeom.TurnY(p, 90f) + new O3(InuitOutfitGeom.PotX, 0f, InuitOutfitGeom.PotZ));

            Dictionary<string, List<O3>> shapes = Shapes(propFile);
            foreach (InuitOutfitGeom.StallProp p in InuitOutfitGeom.FishStallProps())
            {
                List<O3> v; if (!shapes.TryGetValue(p.key, out v)) { Console.WriteLine("not drawn: " + p.key); continue; }
                Func<O3, O3> q = Turned(p, v);
                O3 lo, hi; Around(Corners(v), q, out lo, out hi);
                bool top = p.pose == InuitOutfitGeom.Pose.Tail || p.pose == InuitOutfitGeom.Pose.Hang;
                O3 move = p.at - new O3((lo.x + hi.x) * 0.5f, top ? hi.y : lo.y, (lo.z + hi.z) * 0.5f);
                bool fish = !p.key.Contains("crate") && !p.key.Contains("barrel") && !p.key.Contains("bucket") && !p.key.Contains("basket");
                for (int i = 0; i < v.Count; i += 3)
                    (p.on == "sale" ? over : faces).Add(new Face { a = q(v[i]) + move, b = q(v[i + 1]) + move, c = q(v[i + 2]) + move, r = fish ? 0.55f : 0.5f, g = fish ? 0.60f : 0.37f, bl = fish ? 0.62f : 0.26f });
            }
            W = 1500; H = 660; _pitch = 0.12f;
            var img = new byte[W * H * 3 * 3];
            Func<List<Face>, O3, List<Face>> about = (l, o) => { var r = new List<Face>(); foreach (Face f in l) { Face g = f; g.a -= o; g.b -= o; g.c -= o; r.Add(g); } return r; };
            Draw(about(faces, new O3(-5.95f, 0f, -4.4f)), 0f, img, W, 0, 2.6f, 1.2f);
            var low = new byte[W * H * 3]; W = 750;
            Draw(about(faces, new O3(-4.3f, 0f, -4.3f)), -20f, low, 1500, 0, 1.6f, 0.75f);
            _pitch = 0.25f;
            Draw(about(faces, new O3(-7.3f, 0f, -4.0f)), 22f, low, 1500, 750, 2.6f, 1.1f);
            Array.Copy(low, 0, img, 1500 * H * 3, low.Length);
            W = 1500; _pitch = 0.75f; var top3 = new byte[W * H * 3];
            Draw(about(over, new O3(-5.42f, 1f, -1.165f)), 0f, top3, W, 0, 2.15f, 0f);
            Array.Copy(top3, 0, img, 1500 * H * 3 * 2, top3.Length);
            File.WriteAllBytes(png, Png(img, 1500, H * 3));
            Console.WriteLine("-> " + png);
        }

        static Dictionary<string, List<O3>> Shapes(string file)
        {
            var d = new Dictionary<string, List<O3>>(); List<O3> l = null;
            if (file == null || !File.Exists(file)) return d;
            foreach (string s in File.ReadLines(file))
            {
                if (s.StartsWith("P ")) { d[s.Substring(2)] = l = new List<O3>(); continue; }
                string[] q = s.Split(' '); var v = new float[9];
                for (int i = 0; i < 9; i++) v[i] = float.Parse(q[i + 1], CultureInfo.InvariantCulture);
                for (int i = 0; i < 9; i += 3) l.Add(new O3(v[i], v[i + 1], v[i + 2]));
            }
            return d;
        }

        static void Around(List<O3> v, Func<O3, O3> f, out O3 lo, out O3 hi)
        {
            lo = new O3(99f, 99f, 99f); hi = lo * -1f;
            foreach (O3 a in v) { O3 p = f(a); lo = new O3(Math.Min(lo.x, p.x), Math.Min(lo.y, p.y), Math.Min(lo.z, p.z)); hi = new O3(Math.Max(hi.x, p.x), Math.Max(hi.y, p.y), Math.Max(hi.z, p.z)); }
        }

        static List<O3> Corners(List<O3> v)   // as RotBounds in the mod: the box is turned, not the shape
        {
            O3 lo, hi; Around(v, p => p, out lo, out hi); var c = new List<O3>();
            for (int i = 0; i < 8; i++) c.Add(new O3((i & 1) == 0 ? lo.x : hi.x, (i & 2) == 0 ? lo.y : hi.y, (i & 4) == 0 ? lo.z : hi.z));
            return c;
        }

        // the turns of PlaceProps (TradeHouse.MarketProps.cs) and LayFlat
        static Func<O3, O3> Turned(InuitOutfitGeom.StallProp p, List<O3> v)
        {
            O3 lo, hi; Around(v, q => q, out lo, out hi); O3 s = hi - lo;
            Func<O3, O3> flat = s.y <= s.x && s.y <= s.z ? (s.z > s.x ? q => InuitOutfitGeom.TurnY(q, 90f) : (Func<O3, O3>)(q => q)) : s.x <= s.z ? q => InuitOutfitGeom.TurnY(InuitOutfitGeom.TurnZ(q, 90f), 90f) : (Func<O3, O3>)(q => InuitOutfitGeom.TurnX(q, 90f));
            switch (p.pose)
            {
                case InuitOutfitGeom.Pose.Flat: return q => InuitOutfitGeom.TurnY(flat(q), p.yaw);
                case InuitOutfitGeom.Pose.Barrel: return q => InuitOutfitGeom.TurnY(InuitOutfitGeom.TurnX(q, 90f), p.yaw);
                case InuitOutfitGeom.Pose.Tail: return q => InuitOutfitGeom.TurnY(InuitOutfitGeom.TurnZ(q, -90f), p.yaw);
                case InuitOutfitGeom.Pose.Tray: return q => InuitOutfitGeom.TurnY(InuitOutfitGeom.TurnX(InuitOutfitGeom.TurnY(flat(q), 180f), InuitOutfitGeom.TrayTilt), p.yaw);
                default: return q => InuitOutfitGeom.TurnY(q, p.yaw);
            }
        }

        static void BoxFaces(List<Face> to, O3 at, O3 size, float r, float g, float bl)
        {
            for (int ax = 0; ax < 3; ax++)
                for (int s = -1; s <= 1; s += 2)
                {
                    O3 h = size * 0.5f, n = ax == 0 ? new O3(s, 0, 0) : ax == 1 ? new O3(0, s, 0) : new O3(0, 0, s);
                    O3 u = ax == 0 ? new O3(0, h.y, 0) : new O3(h.x, 0, 0), v = ax == 2 ? new O3(0, h.y, 0) : new O3(0, 0, h.z);
                    O3 c = at + new O3(n.x * h.x, n.y * h.y, n.z * h.z);
                    O3[] q = { c - u - v, c + u - v, c + u + v, c - u + v };
                    if (O3.Dot(O3.Cross(q[1] - q[0], q[2] - q[0]), n) < 0f) Array.Reverse(q);
                    to.Add(new Face { a = q[0], b = q[1], c = q[2], r = r, g = g, bl = bl }); to.Add(new Face { a = q[0], b = q[2], c = q[3], r = r, g = g, bl = bl });
                }
        }

        static void Stall(string png, bool lamps)
        {
            float mid = lamps ? 5.95f : 0f;
            var faces = new List<Face>();
            Action<O3, O3, float> box = (at, size, k) =>
            {
                for (int ax = 0; ax < 3; ax++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        O3 h = size * 0.5f;
                        O3 n = ax == 0 ? new O3(s, 0, 0) : ax == 1 ? new O3(0, s, 0) : new O3(0, 0, s);
                        O3 u = ax == 0 ? new O3(0, h.y, 0) : new O3(h.x, 0, 0), v = ax == 2 ? new O3(0, h.y, 0) : new O3(0, 0, h.z);
                        O3 c = at + new O3(n.x * h.x, n.y * h.y, n.z * h.z);
                        O3[] q = { c - u - v, c + u - v, c + u + v, c - u + v };
                        if (O3.Dot(O3.Cross(q[1] - q[0], q[2] - q[0]), n) < 0f) Array.Reverse(q);
                        faces.Add(new Face { a = q[0], b = q[1], c = q[2], r = 0.40f * k, g = 0.29f * k, bl = 0.20f * k });
                        faces.Add(new Face { a = q[0], b = q[2], c = q[3], r = 0.40f * k, g = 0.29f * k, bl = 0.20f * k });
                    }
            };
            foreach (InuitOutfitGeom.Board b in lamps ? InuitOutfitGeom.LampBoards() : InuitOutfitGeom.StallBoards()) box(b.at, b.size, 1f);
            box(new O3(mid, 1.3f, -4.83f), new O3(5.8f, 2.6f, 0.04f), 1.35f);                                         // the wall
            List<OTri> tris = lamps ? InuitOutfitGeom.BuildLampStall() : InuitOutfitGeom.BuildStall();
            if (lamps)
            {
                LampCheck(InuitOutfitGeom.LampProps(), tris);
                foreach (var p in InuitOutfitGeom.LampProps()) { O3 z = SizeOf(p); box(new O3(p.at.x, p.at.y + (p.pose == InuitOutfitGeom.Pose.Hang ? -0.5f : 0.5f) * z.y, p.at.z), z, p.key.StartsWith("lantern m") ? 2.2f : p.key == "empty bottle" ? 0.9f : 1.6f); }
            }
            O3 lo = new O3(9f, 9f, 9f), hi = new O3(-9f, -9f, -9f);
            foreach (OTri t in tris)
            {
                float k = InuitOutfitGeom.ShadeK[t.shade];
                faces.Add(new Face { a = t.a, b = t.b, c = t.c, n = t.n, r = InuitOutfitGeom.Palette[t.color, 0] * k, g = InuitOutfitGeom.Palette[t.color, 1] * k, bl = InuitOutfitGeom.Palette[t.color, 2] * k });
                foreach (O3 p in new[] { t.a, t.b, t.c })
                {
                    lo = new O3(Math.Min(lo.x, p.x), Math.Min(lo.y, p.y), Math.Min(lo.z, p.z)); hi = new O3(Math.Max(hi.x, p.x), Math.Max(hi.y, p.y), Math.Max(hi.z, p.z));
                }
            }
            W = 1500; H = 660; _pitch = 0.12f;
            var img = new byte[W * H * 2 * 3];
            Func<float, List<Face>> about = x => { var l = new List<Face>(); O3 o = new O3(x, 0f, -4.4f); foreach (Face f in faces) { Face g = f; g.a -= o; g.b -= o; g.c -= o; l.Add(g); } return l; };
            Draw(about(mid), 0f, img, W, 0, 2.6f, 1.2f);
            var low = new byte[W * H * 3]; W = 750;
            Draw(about(mid + 1.75f), -22f, low, 1500, 0, 2.5f, 1.15f);
            Draw(about(mid - 1.5f), 22f, low, 1500, 750, 2.5f, 1.05f);
            Array.Copy(low, 0, img, 1500 * H * 3, low.Length);
            File.WriteAllBytes(png, Png(img, 1500, H * 2));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0} triangles, x {1:0.00}..{2:0.00}, y {3:0.00}..{4:0.00}, z {5:0.00}..{6:0.00} -> {7}", tris.Count, lo.x, hi.x, lo.y, hi.y, lo.z, hi.z, png));
        }

        static void Run(string[] args)
        {
            var faces = new List<Face>();
            List<OTri> tris = InuitOutfitGeom.Build();
            if (Environment.GetEnvironmentVariable("HOOD_DOWN") != null) { tris.RemoveAll(t => t.part == OPart.Hood); tris.AddRange(InuitOutfitGeom.BuildHoodDown()); }
            foreach (OTri t in tris)
            {
                float k = InuitOutfitGeom.ShadeK[t.shade];
                faces.Add(new Face { a = Posed(t.a, t.wa), b = Posed(t.b, t.wb), c = Posed(t.c, t.wc), n = args.Length > 3 ? new O3(0f, 0f, 0f) : t.n, r = InuitOutfitGeom.Palette[t.color, 0] * k, g = InuitOutfitGeom.Palette[t.color, 1] * k, bl = InuitOutfitGeom.Palette[t.color, 2] * k });
            }
            if (args.Length > 0 && File.Exists(args[0]))
            {
                string part = "";
                foreach (string l in File.ReadLines(args[0]))
                {
                    string[] q = l.Split(' ');
                    if (q[0] == "P") part = q[1];
                    if (q[0] != "T" || !(part.StartsWith("Head") || part.StartsWith("Eyebrow") || part.StartsWith("Facial"))) continue;
                    var v = new float[9];
                    for (int i = 0; i < 9; i++) v[i] = float.Parse(q[i + 1], CultureInfo.InvariantCulture);
                    bool skin = part.StartsWith("Head");
                    faces.Add(new Face { a = new O3(v[0], v[1], v[2]), b = new O3(v[3], v[4], v[5]), c = new O3(v[6], v[7], v[8]), r = skin ? 0.80f : 0.25f, g = skin ? 0.60f : 0.16f, bl = skin ? 0.48f : 0.10f });
                }
            }
            float[] yaws = { 0f, 40f, 90f, 180f };
            int IW = W * yaws.Length;
            var img = new byte[IW * H * 3];
            for (int i = 0; i < yaws.Length; i++) Draw(faces, yaws[i], img, IW, i * W, 1.95f, 0.92f);
            string png = args.Length > 1 ? args[1] : Path.Combine("rajzok", "inuit_ruha_ellenorzes.png");
            File.WriteAllBytes(png, Png(img, IW, H));
            var head = new byte[IW * H * 3];
            for (int i = 0; i < yaws.Length; i++) Draw(faces, yaws[i], head, IW, i * W, 0.95f, 1.45f);
            if (args.Length > 2) File.WriteAllBytes(args[2], Png(head, IW, H));
            Console.WriteLine(tris.Count + " triangles -> " + png);
        }

        // faces are drawn only from their front (Unity's clockwise side), so a wrongly wound one shows as a hole
        static void Draw(List<Face> faces, float yawDeg, byte[] img, int IW, int ox, float tall, float cy)
        {
            int w = W * SS, h = H * SS;
            var zb = new float[w * h]; var col = new float[w * h * 3];
            for (int i = 0; i < zb.Length; i++) { zb[i] = float.MaxValue; col[i * 3] = 0.52f; col[i * 3 + 1] = 0.60f; col[i * 3 + 2] = 0.66f; }
            float ya = yawDeg * MathF.PI / 180f, s = h / tall;
            // the camera circles the figure; at yaw 0 it stands in front (+z)
            O3 toCam = new O3(MathF.Sin(ya), _pitch, MathF.Cos(ya)).Unit;
            O3 right = O3.Cross(toCam, new O3(0f, 1f, 0f)).Unit * 1f, up = O3.Cross(right, toCam).Unit;
            O3 sun = (toCam * 0.55f + right * -0.5f + new O3(0f, 0.75f, 0f)).Unit;
            foreach (Face f in faces)
            {
                O3 n = O3.Cross(f.b - f.a, f.c - f.a).Unit;
                if (O3.Dot(n, toCam) <= 0f) continue;
                if (O3.Dot(f.n, f.n) > 0f) n = f.n;
                float light = 0.45f + 0.65f * Math.Max(0f, O3.Dot(n, sun));
                var p = new float[9]; int q = 0;
                foreach (O3 v in new[] { f.a, f.b, f.c })
                {
                    p[q++] = w * 0.5f + O3.Dot(v, right) * s; p[q++] = h * 0.5f - (O3.Dot(v, up) - cy) * s; p[q++] = -O3.Dot(v, toCam);
                }
                float ar = (p[3] - p[0]) * (p[7] - p[1]) - (p[6] - p[0]) * (p[4] - p[1]);
                if (Math.Abs(ar) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)Math.Min(p[0], Math.Min(p[3], p[6]))), x1 = Math.Min(w - 1, (int)Math.Max(p[0], Math.Max(p[3], p[6])) + 1);
                int y0 = Math.Max(0, (int)Math.Min(p[1], Math.Min(p[4], p[7]))), y1 = Math.Min(h - 1, (int)Math.Max(p[1], Math.Max(p[4], p[7])) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float b1 = ((px - p[0]) * (p[7] - p[1]) - (p[6] - p[0]) * (py - p[1])) / ar;
                        float b2 = ((p[3] - p[0]) * (py - p[1]) - (px - p[0]) * (p[4] - p[1])) / ar;
                        if (b1 < 0f || b2 < 0f || b1 + b2 > 1f) continue;
                        float z = p[2] + b1 * (p[5] - p[2]) + b2 * (p[8] - p[2]);
                        int k = y * w + x;
                        if (z >= zb[k]) continue;
                        zb[k] = z; col[k * 3] = f.r * light; col[k * 3 + 1] = f.g * light; col[k * 3 + 2] = f.bl * light;
                    }
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    for (int c = 0; c < 3; c++)
                    {
                        float v = 0f;
                        for (int a = 0; a < SS; a++) for (int b = 0; b < SS; b++) v += col[((y * SS + a) * w + x * SS + b) * 3 + c];
                        img[(y * IW + ox + x) * 3 + c] = (byte)Math.Clamp(v / (SS * SS) * 255f, 0f, 255f);
                    }
        }

        static byte[] Png(byte[] rgb, int w, int h)
        {
            using var o = new MemoryStream();
            o.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var hd = new byte[13]; BE(hd, 0, w); BE(hd, 4, h); hd[8] = 8; hd[9] = 2;
            Chunk(o, "IHDR", hd);
            using var raw = new MemoryStream();
            using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
                for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); }
            Chunk(o, "IDAT", raw.ToArray());
            Chunk(o, "IEND", new byte[0]);
            return o.ToArray();
        }

        static void Chunk(Stream o, string type, byte[] d)
        {
            var b = new byte[4]; BE(b, 0, d.Length); o.Write(b);
            var td = new byte[4 + d.Length]; for (int i = 0; i < 4; i++) td[i] = (byte)type[i]; d.CopyTo(td, 4); o.Write(td);
            uint c = 0xffffffff;
            foreach (byte x in td) { c ^= x; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1; }
            BE(b, 0, (int)~c); o.Write(b);
        }

        static void BE(byte[] b, int i, int v) { b[i] = (byte)(v >> 24); b[i + 1] = (byte)(v >> 16); b[i + 2] = (byte)(v >> 8); b[i + 3] = (byte)v; }
    }
}
