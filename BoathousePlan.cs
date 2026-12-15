using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The boathouse, rule-based: from our drawing rajzok\csonakhaz_terv.svg (12 x 7 m, eaves 3.2 / ridge 6.1 over
    //  the floor, ~40 deg, no chimney), snapped to the 0.25 m grid. House frame: x = along the house, the GATE at
    //  +x (the water), z = across; the game turns it with yaw = GateBearing - 90.
    //  Back part (x -6 .. -3.5): the workshop on a stone plinth (land). From x -3.5 a slipway runs down at 10 deg
    //  across the boat bay, out through the gate into the water (stone base on land, piles in the water). On both
    //  sides of the bay a walkway (stone strip on land, beams on piles over the water) carries the long walls.
    //  The gate is an open gateway (no leaves); side and back doors swing. Walkable everywhere.
    //  The ground line under it (map, 12-12): land back to x ~2, water from x ~2.5 (sea floor -2 m at the gate).
    //  Pure C#: the game (TradeHouse.Boathouse.cs) and tools\BuildingCheck build it the same way.
    // ==========================================================================================
    internal static class BoathousePlan
    {
        public const double L = 12, Wd = 7, E = 3.25, Pitch = 40;
        public const double ShopX = -3.5;          // the workshop floor ends here; the slipway starts
        public const double WetX = 1.0;            // stone (land) behind this, piles in front of it
        public const double BayHW = 1.75;          // half width of the boat bay / slipway
        public const double SlipDeg = 10, SlipEnd = 9.5, SlipT = 0.14;
        public const double WinY0 = 1.0, WinY1 = 2.25, DoorY1 = 2.25, GateY1 = 3.0;

        public const double SiteX0 = -L / 2 - R.PlinthLedge - 0.5, SiteX1 = WetX + 0.5;
        public const double SiteZ0 = -Wd / 2 - R.PlinthLedge - 0.5, SiteZ1 = Wd / 2 + R.PlinthLedge + 0.5;

        // the slipway's upper surface (house y) at x
        public static double SlipTop(double x) { return -(x - ShopX) * Math.Tan(SlipDeg * Math.PI / 180); }

        public static Model Build(double x, double z, double yaw, double floorY, Func<double, double, double> ground, bool lamps)
        {
            var m = new Model { Name = "Cape Mercy boathouse", X = x, Z = z, Yaw = yaw, FloorY = floorY, Ground = ground };
            m.OnGrid("length", L); m.OnGrid("width", Wd); m.OnGrid("eave height", E);
            m.OnGrid("workshop edge", ShopX); m.OnGrid("land / water line", WetX); m.OnGrid("boat bay half width", BayHW);
            double hx = L / 2, hz = Wd / 2, t = R.WallT, y0 = -R.FloorT, pl = R.PlinthLedge, bw = R.BeamW, bh = R.BeamH;
            double cos = Math.Cos(SlipDeg * Math.PI / 180), tan = Math.Tan(SlipDeg * Math.PI / 180);

            // ---- foundations on land: the workshop plinth, a strip under each walkway, the slipway's stone base
            double low = K.LowestGround(m, -hx - pl, ShopX, -hz - pl, hz + pl);
            m.Add(Part.Box("plinth workshop", PartKind.Plinth, "stone", true, -hx - pl, ShopX, low - R.PlinthDepth, y0, -hz - pl, hz + pl));
            for (int s = -1; s <= 1; s += 2)
            {
                string sd = s > 0 ? "north" : "south";
                double za = s > 0 ? BayHW : -hz - pl, zb = s > 0 ? hz + pl : -BayHW;
                double lw = K.LowestGround(m, ShopX, WetX, za, zb);
                m.Add(Part.Box("plinth walkway " + sd, PartKind.Plinth, "stone", true, ShopX, WetX, lw - R.PlinthDepth, y0, za, zb));
            }
            double ls = K.LowestGround(m, ShopX, WetX, -BayHW, BayHW) - R.PlinthDepth;
            double ub0 = SlipTop(ShopX) - SlipT / cos, ub1 = SlipTop(WetX) - SlipT / cos;
            m.Add(Part.Prism("slipway base", PartKind.Plinth, "stone", true, V3.Zero, V3.X, V3.Y, new[] { ShopX, ub0, WetX, ub1, WetX, ls, ShopX, ls }, V3.Z, -BayHW, BayHW));

            // ---- over the water: beams on piles under each walkway (bay edge, wall) and a sill beam under the gate wall
            for (int s = -1; s <= 1; s += 2)
            {
                string sd = s > 0 ? "north" : "south";
                foreach (double[] bz in new[] { new[] { BayHW, BayHW + bw, 0.0 }, new[] { hz - t, hz, 1.0 } })
                {
                    double z0 = s > 0 ? bz[0] : -bz[1], z1 = s > 0 ? bz[1] : -bz[0];
                    string bn = (bz[2] > 0 ? "wall beam " : "bay edge beam ") + sd;
                    m.Add(Part.Box(bn, PartKind.Beam, "timber", false, WetX, hx - t, y0 - bh, y0, z0, z1));
                    foreach (double px in new[] { 1.75, 3.75, 5.5 })
                        Pile(m, bn + " pile " + px.ToString("F2"), px - bw / 2, px + bw / 2, z0, z1, y0 - bh);
                }
            }
            m.Add(Part.Box("gate sill beam", PartKind.Beam, "timber", false, hx - t, hx, y0 - bh, y0, -hz, hz));

            // ---- floors: the workshop, the two walkways (land and water), the slipway on its base and piles
            m.Add(Part.Box("workshop floor", PartKind.Floor, "floor", true, -hx + t, ShopX, y0, 0, -hz + t, hz - t));
            for (int s = -1; s <= 1; s += 2)
                m.Add(Part.Box("walkway " + (s > 0 ? "north" : "south"), PartKind.Jetty, "deck", true, ShopX, hx - t, y0, 0,
                               s > 0 ? BayHW : -hz + t, s > 0 ? hz - t : -BayHW));
            V3 down = new V3(cos, -Math.Sin(SlipDeg * Math.PI / 180), 0), up = new V3(Math.Sin(SlipDeg * Math.PI / 180), cos, 0);
            double slipLen = (SlipEnd - ShopX) / cos;
            m.Add(Part.FrameBox("slipway", PartKind.Jetty, "deck", true, new V3(ShopX, 0, 0), V3.Z, up, down, -BayHW, BayHW, -SlipT, 0, 0, slipLen));
            foreach (double px in new[] { 3.5, 5.5, 7.5, 9.0 })
                foreach (double pz in new[] { -1.0, 1.0 })
                    Pile(m, "slipway pile " + px.ToString("F1") + (pz > 0 ? " n" : " s"), px - bw / 2, px + bw / 2, pz - bw / 2, pz + bw / 2, SlipTop(px) - SlipT / cos);
            m.OnGrid("slipway end", SlipEnd);

            // ---- walls: the long walls the full length, the back wall and the gate wall between them
            K.Wall(m, new WallSpec { Name = "north wall", Axis = 'x', Line = hz - t / 2, Out = 1, U0 = -hx, U1 = hx, Y0 = y0, Y1 = E, Exterior = true,
                Openings = { K.Door(-4.75, -3.75, DoorY1, DoorState.Swing, "side door"),
                             K.Window(-1.5, -0.5, WinY0, WinY1, false, "window 1"), K.Window(2.5, 3.5, WinY0, WinY1, false, "window 2") } });
            K.Wall(m, new WallSpec { Name = "south wall", Axis = 'x', Line = -hz + t / 2, Out = -1, U0 = -hx, U1 = hx, Y0 = y0, Y1 = E, Exterior = true,
                Openings = { K.Window(-5.0, -4.0, WinY0, WinY1, false, "window 1"), K.Window(-1.5, -0.5, WinY0, WinY1, false, "window 2"),
                             K.Window(2.5, 3.5, WinY0, WinY1, false, "window 3") } });
            K.Wall(m, new WallSpec { Name = "back wall", Axis = 'z', Line = -hx + t / 2, Out = -1, U0 = -hz + t, U1 = hz - t, Y0 = y0, Y1 = E, Exterior = true,
                Openings = { K.Window(-2.25, -1.25, WinY0, WinY1, false, "window"), K.Door(0.75, 1.75, DoorY1, DoorState.Swing, "back door") } });
            K.Wall(m, new WallSpec { Name = "gate wall", Axis = 'z', Line = hx - t / 2, Out = 1, U0 = -hz + t, U1 = hz - t, Y0 = y0, Y1 = E, Exterior = true,
                Openings = { K.Door(-2.25, 2.25, GateY1, DoorState.NoLeaf, "gate") } });
            double cb = R.CornerBoard, ct = R.CornerBoardT;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    string n = "corner board " + (sz > 0 ? "north " : "south ") + (sx > 0 ? "gate" : "back");
                    m.Add(Part.Box(n + " a", PartKind.Trim, "timber", false, sx * (hx - cb), sx * hx, y0, E, sz * hz, sz * (hz + ct)));
                    m.Add(Part.Box(n + " b", PartKind.Trim, "timber", false, sx * hx, sx * (hx + ct), y0, E, sz * (hz - cb), sz * (hz + ct)));
                }

            // ---- the roof from the walls, open trusses, the ridge beam
            K.Roof roof = K.GableRoof(m, L, Wd, E, Pitch, null);
            foreach (double tx in new[] { -3.0, 0.0, 3.0 }) K.Truss(m, roof, tx, "truss " + tx.ToString("F2"));
            K.RidgeBeam(m, roof, -hx + t, hx - t);
            m.OnGrid("truss spacing", 3.0);

            // ---- steps at the side and back doors; two mooring piles in front of the gate
            K.Steps(m, "side steps", new V3(-4.25, y0, hz + pl), V3.Z, 1.5);
            K.Steps(m, "back steps", new V3(-hx - pl, y0, 1.25), -V3.X, 1.5);
            m.OnGrid("steps width", 1.5);
            foreach (double pz in new[] { -3.0, 3.0 })
                Pile(m, "mooring pile " + (pz > 0 ? "north" : "south"), hx + 0.6, hx + 0.6 + 0.25, pz - 0.125, pz + 0.125, 0.75);

            if (lamps)
            {
                double tie = E + t * roof.K - bh;
                K.HangingLamp(m, "walkway lamp", new V3(0.0, tie, 2.5), 7, V3.Z, false);
                K.HangingLamp(m, "workshop lamp", new V3(-3.0, tie, -2.5), 6, V3.Z, false);
                // outside: beside the side door (the way in from land) and on the gate wall north of the gate (for boats)
                K.WallLamp(m, "side door lamp", new V3(-3.25, K.WallLampY(roof, DoorY1), hz), V3.Z, 5);
                K.WallLamp(m, "gate lamp", new V3(hx, GateY1 + 0.2, 2.85), V3.X, 7);
            }
            m.Notes.Add("roof: pitch " + Pitch.ToString("F0") + " deg, ridge " + roof.Ridge.ToString("F2") + " m over the floor; slipway " + SlipDeg.ToString("F0")
                        + " deg, its end " + (SlipTop(SlipEnd) + floorY).ToString("F2") + " m over the sea");
            return m;
        }

        // a square timber pile from its top down into the ground (PileEmbedMin + 10 cm under the lowest ground of its footprint)
        internal static void Pile(Model m, string name, double x0, double x1, double z0, double z1, double top)
        {
            double low = K.LowestGround(m, x0, x1, z0, z1);
            m.Add(Part.Box(name, PartKind.Pile, "pile", true, x0, x1, low - R.PileEmbedMin - 0.1, top, z0, z1));
        }
    }
}
