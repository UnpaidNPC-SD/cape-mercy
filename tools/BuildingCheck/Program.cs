using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // Offline building validator (see BuildingCheck.csproj). The ground: CapeMercy\cm_ground.bin with the same
    // changes the mod makes (bay deepened, land raised 1 m, the ground under the house lowered).
    internal static class Program
    {
        private static int _nx, _nz;
        private static float _g, _x0, _z0;
        private static float[] _h;

        private static int Main(string[] args)
        {
            string dir = Directory.GetCurrentDirectory();
            bool self = false, lamps = false, fish = false, trade = false, boat = false, whale = false, market = false;
            int dwell = 0;
            string exA = null, exB = null;
            for (int k = 0; k < args.Length; k++)
            {
                string a = args[k];
                if (a == "explain" && k + 2 < args.Length) { exA = args[k + 1]; exB = args[k + 2]; k += 2; }
                else if (a == "selftest") self = true;
                else if (a == "lamps") lamps = true;
                else if (a == "fish") fish = true;
                else if (a == "trade") trade = true;
                else if (a == "market") market = true;
                else if (a == "dwelling" || a == "dwelling1") dwell = 1;
                else if (a == "dwelling2") dwell = 2;
                else if (a == "probe" || a == "inndecor" || a == "whaleboat" || a == "villagemap" || a == "grid" || a == "crabtrap" || a == "kingcrab" || a == "beacon" || a == "xmastree" || a == "snowman" || a == "tools" || a == "bench" || a == "plate" || a == "thermometer" || a == "globe" || SnowGlobeDioramas.Find(a) != null) { }
                else if (a == "boat") boat = true;
                else if (a == "whale") whale = true;
                else dir = a;
            }
            if (self) return SelfTest();
            if (Array.IndexOf(args, "whaleboat") >= 0) return BoatPicture(dir);
            if (Array.IndexOf(args, "crabtrap") >= 0)
                return ModelPicture(dir, CrabTrapModel.Build(new TrapOptions()), 300, new V3(0.05, 0.2, 0.2), "rakcsapda.png", "crab trap");
            if (Array.IndexOf(args, "globe") >= 0)
            {
                Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "snow globe: height {0:0} mm, base {1:0} mm, glass {2:0} mm; diorama space {3:0} mm wide x {4:0} mm high, stands at y {5:0.0} mm",
                    SnowGlobeModel.Height * 1000, SnowGlobeModel.BaseR * 2000, SnowGlobeModel.R * 2000, SnowGlobeModel.UsableR * 2000, SnowGlobeModel.UsableH * 1000, SnowGlobeModel.MountY * 1000));
                // "globe" alone: every kind; "globe,<id>": only those
                var kinds = new List<GlobeKind>();
                foreach (string a in args) if (SnowGlobeDioramas.Find(a) != null) kinds.Add(SnowGlobeDioramas.Find(a));
                if (kinds.Count == 0) kinds.AddRange(SnowGlobeDioramas.All);
                int rc = 0;
                foreach (GlobeKind k in kinds)
                {
                    double scale;
                    List<BoatTri> t = SnowGlobeDioramas.Build(k, out scale);
                    if (scale > 0) Console.WriteLine(k.Id + ": diorama 1:" + Math.Round(1 / scale));
                    rc |= ModelPicture(dir, t, 1040, new V3(0, 0.153, 0), k.Id == "empty" ? "hogomb.png" : "hogomb_" + k.Id + ".png", "snow globe " + k.Id, 420);
                }
                return rc;
            }
            if (Array.IndexOf(args, "thermometer") >= 0)
            {
                int rc = 0;
                foreach (bool f in new[] { false, true })
                {
                    List<BoatTri> t = ThermometerModel.Build(f, -12);
                    // the pictures are right-handed, the game left-handed: mirrored, so that the numbers look like in the game
                    foreach (BoatTri q in t)
                    {
                        V3 a = Mirror(q.A), b = Mirror(q.C), c = Mirror(q.B);
                        q.A = a; q.B = b; q.C = c; q.N = Mirror(q.N);
                    }
                    rc |= ModelPicture(dir, t, 2900, new V3(0, ThermometerModel.BoardBottom / 2, 0), f ? "homero_f.png" : "homero_c.png", f ? "thermometer F" : "thermometer C", 900);
                }
                return rc;
            }
            if (Array.IndexOf(args, "bench") >= 0)
                return ModelPicture(dir, BenchModel.Build(), 420, new V3(0, 0.47, 0), "pad.png", "bench", 520);
            if (Array.IndexOf(args, "inndecor") >= 0)
            {
                ModelPicture(dir, InnDecorModels.Chandelier(0.476, 0.676, 0.10), 420, new V3(0, 0.3, 0), "fogado_csillar.png", "chandelier", 620);
                ModelPicture(dir, InnDecorModels.HearthChair(0), 480, new V3(0, 0.48, 0), "fogado_szek.png", "hearth chair", 620);
                ModelPicture(dir, InnDecorModels.Harpoons(), 440, new V3(0, 0, 0.05), "fogado_szigony.png", "harpoons", 520);
                ModelPicture(dir, InnDecorModels.Firewood(0.78, 4, 0.36), 800, new V3(0, 0.2, 0.18), "fogado_tuzifa.png", "firewood", 420);
                var feast = InnDecorModels.Tray();
                foreach (BoatTri t in KingCrabModel.Build(0.55)) feast.Add(new BoatTri { Mat = t.Mat, A = t.A + V3.Y * 0.032, B = t.B + V3.Y * 0.032, C = t.C + V3.Y * 0.032, N = t.N });
                ModelPicture(dir, feast, 430, new V3(0, 0.05, 0), "fogado_lakoma.png", "feast tray", 420);
                ModelPicture(dir, InnDecorModels.BearSkin(), 400, new V3(0, 0.05, 0.08), "fogado_medve.png", "bear skin", 780);
                ModelPicture(dir, InnDecorModels.NarwhalTusk(), 400, new V3(0, 0.06, 0.05), "fogado_narval.png", "narwhal tusk", 420);
                ModelPicture(dir, InnDecorModels.KegStand(), 640, new V3(0, 0.38, 0.25), "fogado_hordo.png", "kegs", 620);
                ModelPicture(dir, InnDecorModels.CrossedOars(), 300, new V3(0, 0, 0.1), "fogado_evezo.png", "oars", 640);
                ModelPicture(dir, InnDecorModels.RopeCoil(), 900, new V3(0, 0.08, 0), "fogado_kotel.png", "rope coil", 420);
                ModelPicture(dir, InnDecorModels.OnTheBeams(), 155, new V3(0, 0.1, 0), "fogado_gerenda.png", "on the beams", 640);
                return ModelPicture(dir, InnDecorModels.MemorialWall(), 340, new V3(0, 1.75, 0.05), "fogado_emlekfal.png", "memorial wall", 620);
            }
            if (Array.IndexOf(args, "plate") >= 0)
                return ModelPicture(dir, PlateModel.Build("timber", 0.32, 0.11), 1400, new V3(0, 0.014, 0), "tanyer.png", "plate", 520);
            if (Array.IndexOf(args, "tools") >= 0)
            {
                // pickaxe, digging shovel, snow shovel side by side
                var all = new List<BoatTri>();
                var set = new[] { ToolModels.Pickaxe(), ToolModels.Shovel(), ToolModels.SnowShovel() };
                for (int i = 0; i < set.Length; i++)
                {
                    var off = new V3(0.62 * (i - 1), 0, 0);
                    Console.WriteLine("tool " + i + ": " + set[i].Count + " triangles");
                    foreach (BoatTri t in set[i]) all.Add(new BoatTri { Mat = t.Mat, A = t.A + off, B = t.B + off, C = t.C + off, N = t.N });
                }
                return ModelPicture(dir, all, 390, new V3(0, 0.66, 0), "szerszamok.png", "tools", 640);
            }
            if (Array.IndexOf(args, "snowman") >= 0)
            {
                ModelPicture(dir, SnowmanModel.Remains(true), 420, new V3(0, 0.1, 0.15), "hoember_nyar_ellenorzes.png", "snowman's things in summer", 520);
                return ModelPicture(dir, SnowmanModel.Build(true), 330, new V3(0, 0.86, 0), "hoember_ellenorzes.png", "snowman", 640);
            }
            if (Array.IndexOf(args, "xmastree") >= 0)
            {
                ChristmasTreeInfo ti;
                List<BoatTri> tt = ChristmasTreeModel.Build(new ChristmasTreeOptions { Preview = true }, out ti);
                Console.WriteLine(ti.Report());
                foreach (string f in ti.Faults) Console.WriteLine("FAULT: " + f);
                ModelPicture(dir, tt, 80, new V3(0, 5.5, 0), "karacsonyfa.png", "christmas tree", 1040);
                return ti.Faults.Count > 0 ? 1 : 0;
            }
            if (Array.IndexOf(args, "beacon") >= 0)
            {
                int rc = 0;
                for (int side = 0; side < 2; side++)
                {
                    BeaconInfo bi;
                    var bo = new BeaconOptions { Seed = 11 + side * 5, Rope = side == 0 ? "ropered" : "rope", Yaw = 90 + side * 40 };
                    List<BoatTri> bt = BeaconModel.Build(bo, out bi);
                    Console.WriteLine((side == 0 ? "west " : "east ") + bi.Report());
                    foreach (string f in bi.Faults) { Console.WriteLine("FAULT: " + f); rc = 1; }
                    ModelPicture(dir, bt, 46, new V3(0, 3.1, 0), side == 0 ? "csontjelzofeny_nyugati.png" : "csontjelzofeny_keleti.png", "beacon");
                    // close-up of the lashing: only the triangles near the contact point
                    var near = bt.FindAll(t => Math.Abs(t.A.y - bi.ContactY) < 0.35 && Math.Abs(t.B.y - bi.ContactY) < 0.35 && Math.Abs(t.C.y - bi.ContactY) < 0.35);
                    ModelPicture(dir, near, 1100, new V3(0, bi.ContactY, 0), side == 0 ? "csontjelzofeny_nyugati_kotes.png" : "csontjelzofeny_keleti_kotes.png", "lashing", 700);
                }
                if (rc == 0) Console.WriteLine("NO FAULTS");
                return rc;
            }
            if (Array.IndexOf(args, "kingcrab") >= 0)
                return ModelPicture(dir, KingCrabModel.Build(1.0), 380, new V3(0, 0.1, 0), "kiralyrak.png", "king crab");

            string map = Path.Combine(dir, "CapeMercy", "cm_ground.bin");
            if (!File.Exists(map)) { Console.WriteLine("map not found: " + map + " (run it from the project folder)"); return 2; }
            LoadMap(map);
            if (Array.IndexOf(args, "villagemap") >= 0) return VillageMap(dir);
            if (Array.IndexOf(args, "probe") >= 0)
            {
                // the natural ground under the boathouse (or "whale": the whale station): local x = towards the water, z = across
                bool wh = whale;
                double bx = wh ? -171 : -44, bz = wh ? 153 : 179.5, a = ((wh ? 53 : 300) - 90) * Math.PI / 180;
                for (double lx = wh ? -12 : -8; lx <= (wh ? 24.01 : 10.01); lx += 1)
                {
                    string row = "x " + lx.ToString("F0").PadLeft(3) + ":";
                    for (double lz = wh ? -6 : -3.5; lz <= (wh ? 6.01 : 3.51); lz += wh ? 2 : 1.75)
                        row += " " + Natural(bx + lx * Math.Cos(a) + lz * Math.Sin(a), bz - lx * Math.Sin(a) + lz * Math.Cos(a)).ToString("F2").PadLeft(6);
                    Console.WriteLine(row);
                }
                return 0;
            }

            // the inn with the mod's default settings ([Inn] X3, Z3, FrontBearing3, FloorHeight = automatic),
            // or ("fish") the fish house ([FishHouse] X, Z, FrontBearing, FloorHeight; ground never below the dock's ice)
            double x, z, yaw, floor;
            Model m;
            string tag, pic;
            if (whale)
            {
                x = -171; z = 153; yaw = 53 - 90; floor = 2.5;
                m = WhaleStationPlan.Build(x, z, yaw, floor, Leveled(x, z, yaw, floor, WhaleStationPlan.SiteX0, WhaleStationPlan.SiteX1, WhaleStationPlan.SiteZ0, WhaleStationPlan.SiteZ1));
                tag = "whale"; pic = "balnaallomas_ellenorzes.png";
            }
            else if (boat)
            {
                x = -44; z = 179.5; yaw = 300 - 90; floor = 2.0;
                m = BoathousePlan.Build(x, z, yaw, floor, Leveled(x, z, yaw, floor, BoathousePlan.SiteX0, BoathousePlan.SiteX1, BoathousePlan.SiteZ0, BoathousePlan.SiteZ1), lamps);
                tag = "boat"; pic = "csonakhaz_ellenorzes.png";
            }
            else if (dwell > 0)
            {
                x = dwell == 1 ? -117 : -75; z = 91; yaw = 0;
                floor = Natural(x, z) + 0.45;
                m = DwellingPlan.Build(dwell, x, z, yaw, floor, Leveled(x, z, yaw, floor, DwellingPlan.SiteX0, DwellingPlan.SiteX1, DwellingPlan.SiteZ0, DwellingPlan.SiteZ1), lamps);
                tag = "dwelling" + dwell; pic = "lakohaz" + dwell + "_ellenorzes.png";
            }
            else if (market)
            {
                x = -96; z = 106; yaw = 0; floor = 2.8;
                Func<double, double, double> lv = Leveled(x, z, yaw, floor, MarketHallPlan.SiteX0, MarketHallPlan.SiteX1, MarketHallPlan.SiteZ0, MarketHallPlan.SiteZ1);
                m = MarketHallPlan.Build(x, z, yaw, floor, (px, pz) => Math.Max(lv(px, pz), MarketHallPlan.IceY), lamps, true);
                tag = "market"; pic = "vasarcsarnok_ellenorzes.png";
            }
            else if (trade)
            {
                x = -115; z = 118; yaw = 90; floor = 2.0;
                Func<double, double, double> lv = Leveled(x, z, yaw, floor, TradeHousePlan.SiteX0, TradeHousePlan.SiteX1, TradeHousePlan.SiteZ0, TradeHousePlan.SiteZ1);
                m = TradeHousePlan.Build(x, z, yaw, floor, (px, pz) => Math.Max(lv(px, pz), TradeHousePlan.IceY), lamps, lamps);
                tag = "trade"; pic = "kereskedohaz_ellenorzes.png";
            }
            else if (fish)
            {
                x = -130; z = 117; yaw = 90; floor = 2.2;
                Func<double, double, double> lv = Leveled(x, z, yaw, floor, FishHousePlan.SiteX0, FishHousePlan.SiteX1, FishHousePlan.SiteZ0, FishHousePlan.SiteZ1);
                m = FishHousePlan.Build(x, z, yaw, floor, (px, pz) => Math.Max(lv(px, pz), FishHousePlan.IceY), lamps, lamps);
                tag = "fish"; pic = "halaszhaz_ellenorzes.png";
            }
            else
            {
                x = -77.75; z = 115; yaw = 270;
                floor = Natural(x, z) + 0.45;
                m = InnPlan.Build(x, z, yaw, floor, Leveled(x, z, yaw, floor, InnPlan.SiteX0, InnPlan.SiteX1, InnPlan.SiteZ0, InnPlan.SiteZ1), lamps);
                tag = "inn"; pic = "fogado_ellenorzes.png";
            }
            if (exA != null)
            {
                Part pa = m.Parts.Find(p => p.Name == exA), pb = m.Parts.Find(p => p.Name == exB);
                if (pa == null || pb == null) { Console.WriteLine("no such part"); return 2; }
                V3 ax;
                double dd = BuildingCheck.Distance(pa, pb, out ax);
                bool fc = BuildingCheck.Facing(pa, pb);
                Console.WriteLine(exA + " " + pa.Min + ".." + pa.Max + "\n" + exB + " " + pb.Min + ".." + pb.Max + "\ndistance " + dd.ToString("F3") + ", facing " + fc + ": " + BuildingCheck.Explain);
                return 0;
            }
            List<BuildingIssue> issues = BuildingCheck.Run(m);
            string rep = BuildingCheck.Report(m, issues);
            Console.WriteLine("floor " + floor.ToString("F2") + " m (natural ground in the middle " + Natural(x, z).ToString("F2") + " m); " + string.Join("; ", m.Notes));
            Console.Write(rep);
            File.WriteAllText(Path.Combine(dir, "tools", "BuildingCheck", "last_" + tag + "_check.txt"), rep);
            string png = Path.Combine(dir, "rajzok", pic);
            File.WriteAllBytes(png, Picture(m, issues));
            Console.WriteLine("drawing: " + png);
            return issues.Count == 0 ? 0 : 1;
        }

        // ---------------------------------------------------------------- a drawing of the model: 4 views, faults as red dots

        private static string Col(string mat)
        {
            switch (mat)
            {
                case "stone": return "#8a9099"; case "floor": return "#9c7a55"; case "deck": return "#a68660"; case "wall": return "#7a3328";
                case "timber": return "#6b4a30"; case "roof": return "#5b4636"; case "trim": return "#d8d2c4"; case "glass": return "#9fc3d6";
                case "dark": return "#1d1a18"; case "iron": return "#2b2b2b"; case "pile": return "#5a4028"; case "bone": return "#d6cdb6"; default: return "#999999";
            }
        }

        private static string Shade(string hex, double f)
        {
            int r = Convert.ToInt32(hex.Substring(1, 2), 16), g = Convert.ToInt32(hex.Substring(3, 2), 16), b = Convert.ToInt32(hex.Substring(5, 2), 16);
            Func<int, int> s = c => Math.Max(0, Math.Min(255, (int)(c * f)));
            return "#" + s(r).ToString("x2") + s(g).ToString("x2") + s(b).ToString("x2");
        }

        private static string Svg(Model m, List<BuildingIssue> issues)
        {
            // views: (right, up, toward the viewer) axes in house coords
            var views = new[]
            {
                new { Name = "front (from the bay)", R = new V3(1, 0, 0), U = new V3(0, 1, 0), D = new V3(0, 0, 1) },
                new { Name = "east side", R = new V3(0, 0, -1), U = new V3(0, 1, 0), D = new V3(1, 0, 0) },
                new { Name = "from above", R = new V3(1, 0, 0), U = new V3(0, 0, -1), D = new V3(0, 1, 0) },
                new { Name = "from the front-east, above", R = new V3(0.7071, 0, -0.7071), U = new V3(-0.3536, 0.866, -0.3536), D = new V3(0.6124, 0.5, 0.6124) },
            };
            double sc = 28, cw = 640, chh = 420;
            var sb = new StringBuilder();
            sb.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"" + (2 * cw) + "\" height=\"" + (2 * chh + 40) + "\" style=\"background:#f4f1ea;font-family:sans-serif\">");
            sb.Append("<text x=\"12\" y=\"26\" font-size=\"18\">" + m.Name + " - " + m.Parts.Count + " parts, " + (issues.Count == 0 ? "validator: NO FAULTS" : "validator: " + issues.Count + " FAULT(S) (red)") + "</text>");
            V3 light = new V3(-0.4, 0.8, 0.45).Norm;
            for (int vi = 0; vi < views.Length; vi++)
            {
                var v = views[vi];
                double ox = (vi % 2) * cw + cw / 2, oy = 40 + (vi / 2) * chh + chh / 2 + (vi < 2 ? 60 : 0);
                if (vi == 2) oy -= 20;
                var faces = new List<Tuple<double, string>>();
                foreach (Part p in m.Parts)
                    for (int f = 0; f < p.Faces.Count; f++)
                    {
                        V3 nrm = p.FaceN[f];
                        if (V3.Dot(nrm, v.D) <= 1e-6) continue;   // back face
                        double depth = 0;
                        var pts = new StringBuilder();
                        foreach (V3 q in p.Faces[f])
                        {
                            depth += V3.Dot(q, v.D);
                            pts.Append((ox + V3.Dot(q, v.R) * sc).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + ","
                                       + (oy - V3.Dot(q, v.U) * sc).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " ");
                        }
                        depth /= p.Faces[f].Length;
                        double lum = 0.55 + 0.45 * Math.Max(0, V3.Dot(nrm, light));
                        faces.Add(Tuple.Create(depth, "<polygon points=\"" + pts + "\" fill=\"" + Shade(Col(p.Mat), lum) + "\" stroke=\"#00000033\" stroke-width=\"0.5\"/>"));
                    }
                faces.Sort((a, b) => a.Item1.CompareTo(b.Item1));
                foreach (var f in faces) sb.Append(f.Item2);
                foreach (BuildingIssue i in issues)
                    sb.Append("<circle cx=\"" + (ox + V3.Dot(i.House, v.R) * sc).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "\" cy=\""
                              + (oy - V3.Dot(i.House, v.U) * sc).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + "\" r=\"5\" fill=\"red\"/>");
                sb.Append("<text x=\"" + ((vi % 2) * cw + 12) + "\" y=\"" + (40 + (vi / 2) * chh + 24) + "\" font-size=\"15\" fill=\"#444\">" + v.Name + "</text>");
            }
            sb.Append("</svg>");
            return sb.ToString();
        }

        // ---------------------------------------------------------------- a picture with real hiding (depth buffer), PNG

        // ---------------------------------------------------------------- the whaleboat (WhaleBoatModel): 6 views -> rajzok\balnavadasz_csonak.png

        private static int BoatPicture(string dir)
        {
            return ModelPicture(dir, WhaleBoatModel.Build(new BoatOptions()), 95, new V3(0, 0.6, 0), "balnavadasz_csonak.png", "whaleboat");
        }

        // 6 views of a small model (x = forward, y = up, z = left): side, top, back, front, two 3/4 views from above
        private static V3 Mirror(V3 p) { return new V3(-p.x, p.y, p.z); }

        private static int ModelPicture(string dir, List<BoatTri> tris, double sc, V3 mid, string file, string what, int ch = 330)
        {
            var views = new[]
            {
                new[] { new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1) },                                   // port side
                new[] { new V3(1, 0, 0), new V3(0, 0, -1), new V3(0, 1, 0) },                                  // from above
                new[] { new V3(0, 0, 1), new V3(0, 1, 0), new V3(-1, 0, 0) },                                  // from astern
                new[] { new V3(0, 0, -1), new V3(0, 1, 0), new V3(1, 0, 0) },                                  // from ahead
                Cam(new V3(-0.6, 0.5, 0.65)),                                                                 // port quarter, above
                Cam(new V3(0.6, 0.5, -0.65)),                                                                 // starboard bow, above
            };
            int cw = 900, cols = 2, rows = 3, W = cw * cols, H = ch * rows;
            var img = new byte[W * H * 3];
            for (int i = 0; i < img.Length; i++) img[i] = (byte)(i % 3 == 0 ? 0xf4 : i % 3 == 1 ? 0xf1 : 0xea);
            V3 light = new V3(-0.4, 0.8, 0.45).Norm;
            for (int vi = 0; vi < views.Length; vi++)
            {
                V3 R = views[vi][0].Norm, U = views[vi][1].Norm, D = views[vi][2].Norm;
                double ox = (vi % cols) * cw + cw / 2.0 - V3.Dot(mid, R) * sc, oy = (vi / cols) * ch + ch / 2.0 + V3.Dot(mid, U) * sc;
                var zb = new double[cw * ch];
                for (int i = 0; i < zb.Length; i++) zb[i] = double.MinValue;
                int bx = (vi % cols) * cw, by = (vi / cols) * ch;
                foreach (BoatTri t in tris)
                {
                    if (V3.Dot(V3.Cross(t.B - t.A, t.C - t.A), D) <= 1e-12) continue;   // the game shows only this side
                    if (t.Mat == "glass") continue;                                       // see-through: drawn after the outlines
                    double lum = 0.45 + 0.55 * Math.Max(0, V3.Dot(t.N, light));
                    string hex = BoatCol(t.Mat);
                    int cr = (int)(Convert.ToInt32(hex.Substring(1, 2), 16) * lum), cg = (int)(Convert.ToInt32(hex.Substring(3, 2), 16) * lum), cb = (int)(Convert.ToInt32(hex.Substring(5, 2), 16) * lum);
                    Tri(img, zb, W, bx, by, cw, ch, ox, oy, sc, R, U, D, t.A, t.B, t.C, cr, cg, cb);
                }
                for (int y = 1; y < ch - 1; y++)
                    for (int x = 1; x < cw - 1; x++)
                    {
                        double z0 = zb[y * cw + x];
                        if (z0 == double.MinValue) continue;
                        double z1 = zb[y * cw + x + 1], z2 = zb[(y + 1) * cw + x];
                        if (Math.Abs(z0 - z1) > 0.05 || Math.Abs(z0 - z2) > 0.05)
                        {
                            int o = ((by + y) * W + bx + x) * 3;
                            img[o] = (byte)(img[o] * 0.55); img[o + 1] = (byte)(img[o + 1] * 0.55); img[o + 2] = (byte)(img[o + 2] * 0.55);
                        }
                    }
                // glass: front faces only, blended over what is behind; more opaque towards the rim (Fresnel-like)
                foreach (BoatTri t in tris)
                {
                    if (t.Mat != "glass" || V3.Dot(V3.Cross(t.B - t.A, t.C - t.A), D) <= 1e-12) continue;
                    double f = 1 - Math.Abs(V3.Dot(t.N, D));
                    double alpha = 0.10 + 0.60 * f * f * f + (V3.Dot(t.N, (light + D).Norm) > 0.985 ? 0.6 : 0);
                    GlassTri(img, zb, W, bx, by, cw, ch, ox, oy, sc, R, U, D, t.A, t.B, t.C, Math.Min(0.9, alpha));
                }
            }
            string png = Path.Combine(dir, "rajzok", file);
            File.WriteAllBytes(png, Png(img, W, H));
            Console.WriteLine(what + ": " + tris.Count + " triangles; drawing: " + png);
            return 0;
        }

        // a view from direction d (towards the viewer), y kept up: (right, up, towards the viewer) with right x up = towards
        private static V3[] Cam(V3 d)
        {
            V3 D = d.Norm, U = (V3.Y - D * V3.Dot(V3.Y, D)).Norm, R = V3.Cross(U, D).Norm;
            return new[] { R, U, D };
        }

        private static string BoatCol(string mat)
        {
            switch (mat)
            {
                case "paint": return "#e2ddd0"; case "sheer": return "#2c3b40"; case "inside": return "#b89a6a";
                case "timber": return "#6b4a30"; case "iron": return "#2b2b2b"; case "rope": return "#c9b48a";
                case "net": return "#8a7a5c"; case "hide": return "#5c4a3b"; case "bear": return "#ccc4b0"; case "bearedge": return "#b3a68a"; case "kelp": return "#2b3317"; case "oar": return "#856645"; case "fishdry": return "#9e855e"; case "fishdark": return "#80694a"; case "netroll": return "#3d3324"; case "trencher": return "#99734a"; case "cork": return "#9e7347"; case "hideedge": return "#9e8f78"; case "oilskin": return "#755724"; case "oilskinedge": return "#57401c";
                case "wool": return "#293340"; case "wooledge": return "#1c242e"; case "capwool": return "#6b2921"; case "leather": return "#2b1c12"; case "leatheredge": return "#4d3621"; case "stone": return "#77787a"; case "buoy": return "#a8322a"; case "buoy2": return "#e8e2d4";
                case "bone": return "#e3dcc6"; case "ropered": return "#a8322a"; case "snow": return "#f2f4f6"; case "oil": return "#1a1208";
                case "shell": return "#8a2219"; case "belly": return "#e6cfa8"; case "spine": return "#d0683a"; case "tip": return "#2a1a14"; case "eye": return "#101010";
                case "coal": return "#232126"; case "branch": return "#7a6650"; case "carrot": return "#e07b28"; case "hat": return "#4a3626"; case "hatband": return "#8a6a48";
                case "brass": return "#b08a3e"; case "log": return "#6e4a2c"; case "logend": return "#c9a36e";
                case "lanred": return "#d63a30"; case "langreen": return "#3fa046"; case "lanyellow": return "#f2c230"; case "glass": return "#d6e8ee";
                default: { string hex; float mt, gl; if (ThermometerModel.Look(mat, out hex, out mt, out gl)) return hex; return SnowGlobeDioramas.Look(mat, out hex, out mt, out gl) ? hex : "#999999"; }
            }
        }

        private static byte[] Picture(Model m, List<BuildingIssue> issues)
        {
            var views = new[]
            {
                new[] { new V3(1, 0, 0), new V3(0, 1, 0), new V3(0, 0, 1) },                                  // front (from the bay)
                new[] { new V3(0, 0, -1), new V3(0, 1, 0), new V3(1, 0, 0) },                                 // east side
                new[] { new V3(1, 0, 0), new V3(0, 0, -1), new V3(0, 1, 0) },                                 // from above
                new[] { new V3(0.7071, 0, -0.7071), new V3(-0.3536, 0.866, -0.3536), new V3(0.6124, 0.5, 0.6124) },   // front-east, above
                new[] { new V3(-0.7071, 0, 0.7071), new V3(0.3536, 0.866, 0.3536), new V3(-0.6124, 0.5, -0.6124) },   // back-west, above
                new[] { new V3(-1, 0, 0), new V3(0, 1, 0), new V3(0, 0, -1) },                                // back
            };
            int cw = 700, ch = 430, cols = 2, rows = 3, W = cw * cols, H = ch * rows;
            var img = new byte[W * H * 3];
            for (int i = 0; i < img.Length; i++) img[i] = (byte)(i % 3 == 0 ? 0xf4 : i % 3 == 1 ? 0xf1 : 0xea);
            V3 light = new V3(-0.4, 0.8, 0.45).Norm;
            double sc = 30;
            for (int vi = 0; vi < views.Length; vi++)
            {
                V3 R = views[vi][0], U = views[vi][1], D = views[vi][2];
                double ox = (vi % cols) * cw + cw / 2.0, oy = (vi / cols) * ch + ch / 2.0 + (vi == 2 ? 0 : 50);
                var zb = new double[cw * ch];
                for (int i = 0; i < zb.Length; i++) zb[i] = double.MinValue;
                int bx = (vi % cols) * cw, by = (vi / cols) * ch;
                foreach (Part p in m.Parts)
                    for (int f = 0; f < p.Faces.Count; f++)
                    {
                        V3 nrm = p.FaceN[f];
                        V3[] q = Part.DrawOrder(p.Faces[f]);
                        // hide faces exactly as the game does: by the corner order, not by the normal
                        if (q.Length < 3 || V3.Dot(V3.Cross(q[1] - q[0], q[2] - q[0]), D) <= 1e-9) continue;
                        double lum = 0.5 + 0.5 * Math.Max(0, V3.Dot(nrm, light));
                        string hex = Col(p.Mat);
                        int cr = (int)(Convert.ToInt32(hex.Substring(1, 2), 16) * lum), cg = (int)(Convert.ToInt32(hex.Substring(3, 2), 16) * lum), cb = (int)(Convert.ToInt32(hex.Substring(5, 2), 16) * lum);
                        for (int k = 1; k + 1 < q.Length; k++)
                            Tri(img, zb, W, bx, by, cw, ch, ox, oy, sc, R, U, D, q[0], q[k], q[k + 1], cr, cg, cb);
                    }
                // outlines where the depth jumps, so the parts read better
                for (int y = 1; y < ch - 1; y++)
                    for (int x = 1; x < cw - 1; x++)
                    {
                        double z0 = zb[y * cw + x];
                        if (z0 == double.MinValue) continue;
                        double z1 = zb[y * cw + x + 1], z2 = zb[(y + 1) * cw + x];
                        if (Math.Abs(z0 - z1) > 0.08 || Math.Abs(z0 - z2) > 0.08)
                        {
                            int o = ((by + y) * W + bx + x) * 3;
                            img[o] = (byte)(img[o] * 0.55); img[o + 1] = (byte)(img[o + 1] * 0.55); img[o + 2] = (byte)(img[o + 2] * 0.55);
                        }
                    }
                foreach (BuildingIssue i in issues)
                {
                    int cx = (int)(ox + V3.Dot(i.House, R) * sc), cy = (int)(oy - V3.Dot(i.House, U) * sc);
                    for (int dy = -5; dy <= 5; dy++)
                        for (int dx = -5; dx <= 5; dx++)
                            if (dx * dx + dy * dy <= 25 && cx + dx >= bx && cx + dx < bx + cw && cy + dy >= by && cy + dy < by + ch)
                            { int o = ((cy + dy) * W + cx + dx) * 3; img[o] = 230; img[o + 1] = 20; img[o + 2] = 20; }
                }
            }
            return Png(img, W, H);
        }

        private static void Tri(byte[] img, double[] zb, int W, int bx, int by, int cw, int ch, double ox, double oy, double sc, V3 R, V3 U, V3 D,
                                V3 a, V3 b, V3 c, int cr, int cg, int cb)
        {
            double ax = ox + V3.Dot(a, R) * sc - bx, ay = oy - V3.Dot(a, U) * sc - by, az = V3.Dot(a, D);
            double bxx = ox + V3.Dot(b, R) * sc - bx, byy = oy - V3.Dot(b, U) * sc - by, bz = V3.Dot(b, D);
            double cx = ox + V3.Dot(c, R) * sc - bx, cy = oy - V3.Dot(c, U) * sc - by, cz = V3.Dot(c, D);
            double area = (bxx - ax) * (cy - ay) - (byy - ay) * (cx - ax);
            if (Math.Abs(area) < 1e-9) return;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bxx, cx)))), x1 = Math.Min(cw - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bxx, cx))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(byy, cy)))), y1 = Math.Min(ch - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(byy, cy))));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double px = x + 0.5, py = y + 0.5;
                    double w0 = ((bxx - px) * (cy - py) - (byy - py) * (cx - px)) / area;
                    double w1 = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) / area;
                    double w2 = 1 - w0 - w1;
                    if (w0 < -1e-9 || w1 < -1e-9 || w2 < -1e-9) continue;
                    double z = w0 * az + w1 * bz + w2 * cz;
                    int k = y * cw + x;
                    if (z <= zb[k]) continue;
                    zb[k] = z;
                    int o = ((by + y) * W + bx + x) * 3;
                    img[o] = (byte)cr; img[o + 1] = (byte)cg; img[o + 2] = (byte)cb;
                }
        }

        // like Tri, but blends a pale glass tint over the picture and does not write the depth buffer
        private static void GlassTri(byte[] img, double[] zb, int W, int bx, int by, int cw, int ch, double ox, double oy, double sc, V3 R, V3 U, V3 D,
                                     V3 a, V3 b, V3 c, double alpha)
        {
            double ax = ox + V3.Dot(a, R) * sc - bx, ay = oy - V3.Dot(a, U) * sc - by, az = V3.Dot(a, D);
            double bxx = ox + V3.Dot(b, R) * sc - bx, byy = oy - V3.Dot(b, U) * sc - by, bz = V3.Dot(b, D);
            double cx = ox + V3.Dot(c, R) * sc - bx, cy = oy - V3.Dot(c, U) * sc - by, cz = V3.Dot(c, D);
            double area = (bxx - ax) * (cy - ay) - (byy - ay) * (cx - ax);
            if (Math.Abs(area) < 1e-9) return;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bxx, cx)))), x1 = Math.Min(cw - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bxx, cx))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(byy, cy)))), y1 = Math.Min(ch - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(byy, cy))));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double px = x + 0.5, py = y + 0.5;
                    double w0 = ((bxx - px) * (cy - py) - (byy - py) * (cx - px)) / area;
                    double w1 = ((cx - px) * (ay - py) - (cy - py) * (ax - px)) / area;
                    double w2 = 1 - w0 - w1;
                    if (w0 < -1e-9 || w1 < -1e-9 || w2 < -1e-9) continue;
                    if (w0 * az + w1 * bz + w2 * cz <= zb[y * cw + x]) continue;
                    int o = ((by + y) * W + bx + x) * 3;
                    img[o] = (byte)(img[o] * (1 - alpha) + 0xd6 * alpha);
                    img[o + 1] = (byte)(img[o + 1] * (1 - alpha) + 0xe8 * alpha);
                    img[o + 2] = (byte)(img[o + 2] * (1 - alpha) + 0xee * alpha);
                }
        }

        private static byte[] Png(byte[] rgb, int w, int h)
        {
            var raw = new MemoryStream();
            for (int y = 0; y < h; y++) { raw.WriteByte(0); raw.Write(rgb, y * w * 3, w * 3); }
            var z = new MemoryStream();
            using (var zs = new System.IO.Compression.ZLibStream(z, System.IO.Compression.CompressionLevel.Optimal, true)) raw.WriteTo(zs);
            var o = new MemoryStream();
            o.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            var hdr = new byte[13];
            BE(hdr, 0, w); BE(hdr, 4, h); hdr[8] = 8; hdr[9] = 2;
            Chunk(o, "IHDR", hdr); Chunk(o, "IDAT", z.ToArray()); Chunk(o, "IEND", new byte[0]);
            return o.ToArray();
        }

        private static void BE(byte[] b, int at, int v) { b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v; }

        private static void Chunk(Stream o, string type, byte[] data)
        {
            var len = new byte[4]; BE(len, 0, data.Length); o.Write(len, 0, 4);
            byte[] t = Encoding.ASCII.GetBytes(type);
            o.Write(t, 0, 4); o.Write(data, 0, data.Length);
            uint crc = 0xffffffff;
            foreach (byte[] part in new[] { t, data })
                foreach (byte bb in part)
                {
                    crc ^= bb;
                    for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320 : crc >> 1;
                }
            crc ^= 0xffffffff;
            var c = new byte[4]; BE(c, 0, (int)crc); o.Write(c, 0, 4);
        }

        // ---------------------------------------------------------------- top view of the village (heights, houses, village things)

        private static int VillageMap(string dir)
        {
            const double X0 = -200, X1 = -20, Z0 = 95, Z1 = 215, S = 5;
            int w = (int)((X1 - X0) * S), h = (int)((Z1 - Z0) * S);
            var rgb = new byte[w * h * 3];
            var bay = new[] { new V3(-171, 0, 162), new V3(-108, 0, 216), new V3(-54, 0, 171), new V3(-135, 0, 171) };
            for (int py = 0; py < h; py++)
                for (int px = 0; px < w; px++)
                {
                    double x = X0 + (px + 0.5) / S, z = Z1 - (py + 0.5) / S;
                    double g = Natural(x, z);
                    double r, gg, b;
                    if (g < 1.15)
                    {
                        bool open = InPoly(bay, x, z);
                        if (open) { double d = Math.Min(1, -g / 9); r = 0.25 - 0.15 * d; gg = 0.45 - 0.2 * d; b = 0.75 - 0.25 * d; }
                        else { r = 0.80; gg = 0.86; b = 0.92; }   // (dock) ice
                    }
                    else
                    {
                        double t = Math.Min(1, (g - 1.15) / 12);
                        r = 0.55 + 0.35 * t; gg = 0.62 + 0.25 * t; b = 0.45 + 0.4 * t;
                        double c = g * 2, f = c - Math.Floor(c);   // contour every 0.5 m, thicker every 2 m
                        bool major = Math.Abs(g / 2 - Math.Round(g / 2)) * 2 < 0.03 * (1 + Slope(x, z));
                        if (f < 0.04 * (1 + Slope(x, z)) || major) { r *= 0.7; gg *= 0.7; b *= 0.7; }
                    }
                    int k = (py * w + px) * 3;
                    rgb[k] = (byte)(255 * r); rgb[k + 1] = (byte)(255 * gg); rgb[k + 2] = (byte)(255 * b);
                }
            Action<double, double, byte, byte, byte> dot = (x, z, cr, cg, cb) =>
            {
                int px = (int)((x - X0) * S), py = (int)((Z1 - z) * S);
                if (px < 0 || py < 0 || px >= w || py >= h) return;
                int k = (py * w + px) * 3; rgb[k] = cr; rgb[k + 1] = cg; rgb[k + 2] = cb;
            };
            // a rectangle (lx0..lx1, lz0..lz1) in a frame at (fx, fz) turned by yaw, filled
            Action<double, double, double, double, double, double, double, byte, byte, byte> rect = (fx, fz, yaw, lx0, lx1, lz0, lz1, cr, cg, cb) =>
            {
                double a = yaw * Math.PI / 180;
                for (double lx = lx0; lx <= lx1; lx += 0.1)
                    for (double lz = lz0; lz <= lz1; lz += 0.1)
                        dot(fx + lx * Math.Cos(a) + lz * Math.Sin(a), fz - lx * Math.Sin(a) + lz * Math.Cos(a), cr, cg, cb);
            };
            rect(-58.8, 130.8, 315, -9, 9, -4.5, 6.3, 140, 60, 50);                 // inn (+ porch)
            rect(-99, 122, 0, -9, 9, -4.5, 7, 140, 60, 50);                         // trading house (+ porch, steps)
            rect(-135, 121, 0, -10, 10, -4.5, 7.5, 140, 60, 50);                    // fish house (+ front steps)
            rect(-44, 179.5, 210, -6, 9.5, -3.5, 3.5, 140, 60, 50);                 // boathouse
            rect(-171, 153, -37, -5, 5, -4.5, 4.5, 140, 90, 50);                    // whale station deck
            rect(-171, 153, -37, 5, 22.5, -3.5, 3.5, 160, 120, 70);                 // slipway
            foreach (var s in new[] { new[] { -48.1, 130.7, 315 }, new[] { -92.5, 114.4, 0 }, new[] { -126.5, 113.4, 0 } })
                rect(s[0], s[1], s[2], -1.5, 1.5, -0.65, 0.65, 110, 80, 40);         // woodsheds
            foreach (var s in new[] { new[] { -177.1, 167.9, 53 }, new[] { -56.3, 170.1, 328 }, new[] { -62.5, 166.3, 328 } })
                rect(s[0], s[1], s[2] - 90, -4.3, 4.3, -0.9, 0.9, 240, 240, 240);   // upturned boats
            foreach (var s in new[] { new[] { -116.5, 134.0 }, new[] { -84, 134.0 } })
                rect(s[0], s[1], 0, -0.4, 0.4, -0.4, 0.4, 255, 200, 0);              // lantern posts
            // racks: from args file racks.txt if present ("net|fish x,z,yaw" per line), else the current config
            string rf = Path.Combine(dir, "tools", "BuildingCheck", "racks.txt");
            var racks = new List<string>();
            if (File.Exists(rf)) racks.AddRange(File.ReadAllLines(rf));
            else racks.AddRange(new[] { "net -171,135,45", "net -162,126,30", "net -153,126,20", "fish -144,135,0", "fish -135,135,0", "fish -126,135,0" });
            foreach (string line in racks)
            {
                string[] p = line.Trim().Split(' ');
                if (p.Length < 2) continue;
                string[] f = p[1].Split(',');
                double rx = double.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture), rz = double.Parse(f[1], System.Globalization.CultureInfo.InvariantCulture), ry = double.Parse(f[2], System.Globalization.CultureInfo.InvariantCulture);
                if (p[0] == "net") { rect(rx, rz, ry, -3.35, 3.35, -0.35, 0.35, 30, 30, 120); rect(rx, rz, ry, -0.3, 0.3, 0.35, 1.2, 255, 255, 0); }
                else if (p[0] == "trap") rect(rx, rz, ry, -0.45, 0.45, -0.28, 0.8, 200, 120, 40);
                else if (p[0] == "crab") rect(rx, rz, ry, -0.4, 0.4, -0.4, 0.4, 220, 30, 30);
                else rect(rx, rz, ry, -3.4, 3.4, -0.95, 0.95, 150, 40, 150);
                Console.WriteLine(p[0] + " at " + rx + "," + rz + " ground " + Natural(rx, rz).ToString("F2"));
            }
            // a 10 m grid
            for (double gx = Math.Ceiling(X0 / 10) * 10; gx <= X1; gx += 10) for (double gz = Z0; gz <= Z1; gz += 0.4) dot(gx, gz, 90, 90, 90);
            for (double gz = Math.Ceiling(Z0 / 10) * 10; gz <= Z1; gz += 10) for (double gx = X0; gx <= X1; gx += 0.4) dot(gx, gz, 90, 90, 90);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "grid") >= 0)
                for (double gz = 125; gz >= 90; gz -= 5)
                {
                    string row = "z " + gz + ":";
                    for (double gx = -190; gx <= -105; gx += 5) row += " " + Natural(gx, gz).ToString("F1").PadLeft(5) + "/" + (Slope(gx, gz) / 4 * 100).ToString("F0").PadLeft(2);
                    Console.WriteLine(row);
                }
            string outp = Path.Combine(dir, "rajzok", "falu_terkep.png");
            File.WriteAllBytes(outp, Png(rgb, w, h));
            Console.WriteLine("village map: " + outp + " (x " + X0 + ".." + X1 + ", z " + Z0 + ".." + Z1 + ", 10 m grid)");
            return 0;
        }

        private static double Slope(double x, double z)
        {
            double dx = Natural(x + 0.5, z) - Natural(x - 0.5, z), dz = Natural(x, z + 0.5) - Natural(x, z - 0.5);
            return Math.Sqrt(dx * dx + dz * dz) * 4;
        }

        private static bool InPoly(V3[] q, double x, double z)
        {
            bool inside = false;
            for (int i = 0, j = q.Length - 1; i < q.Length; j = i++)
                if ((q[i].z > z) != (q[j].z > z) && x < (q[j].x - q[i].x) * (z - q[i].z) / (q[j].z - q[i].z) + q[i].x) inside = !inside;
            return inside;
        }

        // ---------------------------------------------------------------- the map (as Island.cs loads it)

        private static void LoadMap(string file)
        {
            using (var br = new BinaryReader(File.OpenRead(file)))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "CMG1") throw new Exception("unknown map format " + magic);
                _nx = br.ReadInt32(); _nz = br.ReadInt32();
                _g = br.ReadSingle(); _x0 = br.ReadSingle(); _z0 = br.ReadSingle();
                _h = new float[_nx * _nz];
                for (int k = 0; k < _h.Length; k++) _h[k] = br.ReadSingle();
            }
            // Island.DeepenBay
            for (int j = 0; j < _nz; j++)
            {
                float zz = _z0 + j * _g;
                if (zz < 60f) continue;
                for (int i = 0; i < _nx; i++)
                {
                    float xx = _x0 + i * _g;
                    if (xx < -250f || xx > 10f) continue;
                    int k = j * _nx + i;
                    float h = _h[k];
                    if (h >= 0f) continue;
                    float w = C01((xx + 250f) / 20f) * C01((10f - xx) / 20f) * C01((zz - 60f) / 20f);
                    float target = Math.Min(h, -9f * C01(-h / 2.5f));
                    float nh = h + (target - h) * w;
                    if (nh < h - 0.01f) _h[k] = nh;
                }
            }
            // Island.RaiseLand (default 1 m)
            for (int k = 0; k < _h.Length; k++)
            {
                float t = C01((_h[k] + 1.5f) / 2f);
                _h[k] += t * t * (3f - 2f * t);
            }
        }

        private static float C01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        // bilinear ground height at island-local (x, z)
        private static double Natural(double x, double z)
        {
            double fi = (x - _x0) / _g, fj = (z - _z0) / _g;
            int i = (int)Math.Floor(fi), j = (int)Math.Floor(fj);
            double u = fi - i, v = fj - j;
            return H(i, j) * (1 - u) * (1 - v) + H(i + 1, j) * u * (1 - v) + H(i, j + 1) * (1 - u) * v + H(i + 1, j + 1) * u * v;
        }

        private static double H(int i, int j)
        {
            i = Math.Max(0, Math.Min(_nx - 1, i)); j = Math.Max(0, Math.Min(_nz - 1, j));
            return _h[j * _nx + i];
        }

        // the ground after the mod lowers the house's site (TradeHouse.LowerRect: never raises, blends over SiteBlend)
        private static Func<double, double, double> Leveled(double x, double z, double yaw, double floor, double sx0, double sx1, double sz0, double sz1)
        {
            var frame = new Model { X = x, Z = z, Yaw = yaw, FloorY = floor };
            double cx = (sx0 + sx1) / 2, cz = (sz0 + sz1) / 2;
            double hx = (sx1 - sx0) / 2, hz = (sz1 - sz0) / 2;
            V3 c = frame.ToIsland(new V3(cx, 0, cz));
            double target = floor - R.SiteDrop, a = yaw * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
            return (px, pz) =>
            {
                double h = Natural(px, pz);
                double dx = px - c.x, dz = pz - c.z;
                double lx = dx * ca - dz * sa, lz = dx * sa + dz * ca;      // inverse turn
                double ex = Math.Max(0, Math.Abs(lx) - hx), ez = Math.Max(0, Math.Abs(lz) - hz);
                double dist = Math.Sqrt(ex * ex + ez * ez);
                if (dist >= R.SiteBlend) return h;
                double t = dist / R.SiteBlend; t = t * t * (3 - 2 * t);
                return Math.Min(h, target + (h - target) * t);
            };
        }

        // ---------------------------------------------------------------- self test: every rule must catch its fault

        private static Model TestHouse(Func<double, double, double> ground, bool stove)
        {
            var m = new Model { Name = "test house", X = 0, Z = 0, Yaw = 30, FloorY = 0, Ground = ground };
            K.Plinth(m, 6, 4);
            K.Shell(m, 6, 4, 2.5,
                new List<Opening> { K.Window(-2, -1, 1, 2, false, "w1"), K.Door(0, 1, 2, DoorState.Open, "door") },
                new List<Opening> { K.Window(0.5, 1.5, 1, 2, false, "w2") },
                new List<Opening>(), new List<Opening>());
            K.Roof roof = K.GableRoof(m, 6, 4, 2.5, 30, null);
            K.Truss(m, roof, 0, "truss");
            K.RidgeBeam(m, roof, -2.8, 2.8);
            if (stove) { Part s = K.Stove(m, "stove", -2, -1); K.Chimney(m, s, "chimney"); }
            K.Steps(m, "steps", new V3(0.5, -R.FloorT, 2 + R.PlinthLedge), V3.Z, 1.5);
            K.HangingLamp(m, "lamp", new V3(0, roof.E + R.WallT * roof.K - R.BeamH, 1.0), 3);
            K.WallLamp(m, "wall lamp", new V3(-0.5, 1.8, 2), V3.Z, 3);
            return m;
        }

        private static int SelfTest()
        {
            Func<double, double, double> flat = (x, z) => -0.45;
            int fails = 0;

            List<BuildingIssue> good = BuildingCheck.Run(TestHouse(flat, true));
            Console.WriteLine((good.Count == 0 ? "PASS" : "FAIL") + "  a correct house (stove, chimney, lamps, steps) has no faults");
            if (good.Count > 0) { fails++; foreach (var i in good) Console.WriteLine("        " + i); }

            var cases = new List<Tuple<string, string, Action<Model>>>
            {
                Case("FLOATING", "loose beam", m => m.Add(Part.Box("loose beam", PartKind.Beam, "timber", false, -1, 1, 1.5, 1.7, 0, 0.2))),
                Case("GAP", "shelf near the wall", m => m.Add(Part.Box("shelf near the wall", PartKind.Beam, "timber", false, -1, 1, 0, 0.1, 1.62, 1.72))),
                Case("OVERLAP", "post in the wall", m => m.Add(Part.Box("post in the wall", PartKind.Post, "timber", false, 2.5, 2.9, 0, 2, 1.6, 2.0))),
                Case("CHIMNEY", "stray chimney", m => m.Add(Part.Box("stray chimney", PartKind.Chimney, "stone", false, 1.7, 2.3, 0, 4.4, -0.3, 0.3))),
                Case("CHIMNEY", "low chimney", m => { Part s = K.Stove(m, "stove 2", 1.5, -1); m.Add(Part.Box("low chimney", PartKind.Chimney, "stone", false, 1.2, 1.8, 0.8, 3.2, -1.3, -0.7)); }),
                Case("CHIMNEY", "3 chimneys", m => { for (int i = 0; i < 2; i++) { Part s = K.Stove(m, "extra stove " + i, 0.8 * i - 0.4, 1); K.Chimney(m, s, "extra chimney " + i); } }),
                Case("OPENING", "corner window", m => K.Wall(m, new WallSpec { Name = "test wall", Axis = 'z', Line = 0, U0 = -1.8, U1 = 1.8, Y0 = 0, Y1 = 2.5, Openings = { K.Window(-1.6, -0.6, 1, 2, false, "corner window") } })),
                Case("OPENING", "off-grid window", m => K.Wall(m, new WallSpec { Name = "test wall", Axis = 'z', Line = 0, U0 = -1.8, U1 = 1.8, Y0 = 0, Y1 = 2.5, Openings = { K.Window(-0.4, 0.43, 1, 2, false, "off-grid window") } })),
                Case("OPENING", "test wall b", m => K.Wall(m, new WallSpec { Name = "test wall", Axis = 'z', Line = 0, U0 = -1.8, U1 = 1.8, Y0 = 0, Y1 = 2.5, Openings = { K.Window(-1, 0, 1, 2, false, "a"), K.Window(0.25, 1, 1, 2.5, false, "b") } })),
                Case("SWING", "post in the arc", m =>
                {
                    K.Wall(m, new WallSpec { Name = "test wall", Axis = 'z', Line = 0, U0 = -1.8, U1 = 1.8, Y0 = 0, Y1 = 2.5, Openings = { K.Door(0, 1, 2, DoorState.Swing, "swing door") } });
                    m.Add(Part.Box("post in the arc", PartKind.Post, "timber", false, 0.4, 0.5, 0, 1, 0.4, 0.5));
                }),
                Case("GRID", "odd length", m => m.OnGrid("odd length", 6.1)),
                Case("GROUND", "shallow plinth", m => m.Add(Part.Box("shallow plinth", PartKind.Plinth, "stone", true, 4, 5, -0.4, -0.1, 0, 1))),
                Case("STEPS", "short step", m => m.Add(Part.Box("short step", PartKind.Step, "stone", false, 4, 5, -0.3, -0.1, 3, 3.3))),
                Case("STEPS", "steep stair", m => m.Stairs.Add(new StairSpec { Name = "steep stair", TopY = 0, Foot = new V3(5, 0, 3) })),
                Case("PILE", "short pile", m => m.Add(Part.Box("short pile", PartKind.Pile, "timber", false, 4, 4.2, -0.5, 0.5, 0, 0.2))),
                Case("SUNK", "buried beam", m => m.Add(Part.Box("buried beam", PartKind.Beam, "timber", false, 4, 5, -1.0, -0.2, 0, 0.2))),
                Case("LAMP", "lamp on nothing", m => m.Add(Part.Box("lamp on nothing", PartKind.Lamp, "iron", false, 0, 0.2, 1.5, 1.8, 0, 0.2))),
                Case("MESH", "inside-out box", m => { Part b = m.Add(Part.Box("inside-out box", PartKind.Beam, "timber", false, -1, 1, 0, 0.2, 0, 0.2)); Array.Reverse(b.Faces[0]); }),
                Case("LAMP", "lamp on a floor", m => m.Add(Part.Box("lamp on a floor", PartKind.Lamp, "iron", false, 0, 0.2, 0, 0.3, 0, 0.2))),
            };
            foreach (var c in cases)
            {
                Model m = TestHouse(flat, true);
                c.Item3(m);
                List<BuildingIssue> found = BuildingCheck.Run(m);
                Predicate<BuildingIssue> mine = i => i.Type == c.Item1 && (i.Part.Contains(c.Item2) || i.Detail.Contains(c.Item2));
                bool hit = found.Exists(mine);
                Console.WriteLine((hit ? "PASS" : "FAIL") + "  " + c.Item1.PadRight(9) + (hit ? found.Find(mine).ToString().Substring(10) : "not found: " + c.Item2));
                if (!hit) { fails++; foreach (var i in found) Console.WriteLine("        " + i); }
            }

            // the sunk house: ground above the floor
            List<BuildingIssue> sunk = BuildingCheck.Run(TestHouse((x, z) => 0.1, false));
            bool s1 = sunk.Exists(i => i.Type == "GROUND" && i.Detail.Contains("sinks"));
            Console.WriteLine((s1 ? "PASS" : "FAIL") + "  GROUND    a floor under the snow is caught");
            if (!s1) fails++;

            Console.WriteLine(fails == 0 ? "SELF TEST OK" : "SELF TEST: " + fails + " FAILED");
            return fails;
        }

        private static Tuple<string, string, Action<Model>> Case(string type, string key, Action<Model> a) { return Tuple.Create(type, key, a); }
    }
}
