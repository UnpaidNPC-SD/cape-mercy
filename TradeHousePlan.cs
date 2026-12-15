using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The trading house and warehouse ("Kereskedőház és raktár"), rule-based: from the user's 1:100 drawing
    //  (18 x 9 m, eaves 4.5 / ridge 7.2 from the ground, a porch along the long front facing the dock), snapped
    //  to the 0.25 m grid. Built in the FINAL orientation (the old version was drawn and then mirrored): seen from
    //  the dock (+z) the trading room (7.25 m) is on the LEFT = east (+x), the warehouse (10.25 m) on the right = west.
    //  Both rooms can be walked into (all panes glass, doors open, the barn door's leaves folded inside); each room
    //  is open to its roof (trusses, inner gable over the partition). The lean-to porch runs the full length.
    //  The barn door has wide steps (the old cart ramp comes back later as a validated module).
    //  Pure C#: the game (TradeHouse.cs) and tools\BuildingCheck build it the same way.
    // ==========================================================================================
    internal static class TradeHousePlan
    {
        public const double L = 18, Wd = 9, E = 4.0, Pitch = 31;
        public const double PartX = 1.5;                       // the partition's axis: trading room east of it
        public const double PorchD = 2.5, PorchWallY = 3.25, PorchPitch = 15, PorchOver = 0.25;
        public const double WinY0 = 1.0, WinY1 = 2.25, DoorY1 = 2.25, BarnY1 = 2.75;
        public const double CounterZ = -2.35;                  // the shop counter's middle line (TradeHouse.TradeProps.cs)
        public const double IceY = 1.15;
        public const double FireZ = 2.5, FireW = 1.5, FireD = 0.6, FireH = 1.2;   // the fireplace (user's F9 at house z 2.4)                       // the dock's ice in front: the ground is never lower

        public const double SiteX0 = -L / 2 - R.PlinthLedge - 0.5, SiteX1 = L / 2 + R.PlinthLedge + 0.5;
        public const double SiteZ0 = -Wd / 2 - R.PlinthLedge - 0.5, SiteZ1 = Wd / 2 + PorchD + 0.5;

        public static Model Build(double x, double z, double yaw, double floorY, Func<double, double, double> ground, bool lamps, bool chimneys, bool fireplace = true)
        {
            var m = new Model { Name = "Cape Mercy trading house", X = x, Z = z, Yaw = yaw, FloorY = floorY, Ground = ground };
            m.OnGrid("length", L); m.OnGrid("width", Wd); m.OnGrid("eave height", E); m.OnGrid("partition axis", PartX);
            m.OnGrid("porch depth", PorchD); m.OnGrid("porch ledger top", PorchWallY);
            double t = R.WallT, inner = Wd / 2 - t;

            K.Plinth(m, L, Wd);

            var front = new List<Opening>
            {
                K.Window(-8.25, -7.25, WinY0, WinY1, false, "window 1"),           // warehouse
                K.Door(-5.5, -3.0, BarnY1, DoorState.OpenDouble, "barn door"),
                K.Window(-1.0, 0.0, WinY0, WinY1, false, "window 2"),
                K.Window(2.25, 3.25, WinY0, WinY1, false, "window 3"),             // trading room
                K.Door(4.25, 5.25, DoorY1, DoorState.Swing, "door"),
                K.Window(6.75, 7.75, WinY0, WinY1, false, "window 4"),
            };
            var back = new List<Opening>
            {
                K.Window(-8.0, -7.0, WinY0, WinY1, false, "window 1"),
                K.Door(-6.0, -5.0, DoorY1, DoorState.Open, "back door"),
                K.Window(-3.75, -2.75, WinY0, WinY1, false, "window 2"),
                K.Window(-0.25, 0.75, WinY0, WinY1, false, "window 3"),
                K.Window(5.25, 6.25, WinY0, WinY1, false, "window 4"),
            };
            var east = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, false, "window 1"), K.Window(1.75, 2.75, WinY0, WinY1, false, "window 2") };
            var west = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, false, "window 1"), K.Window(1.75, 2.75, WinY0, WinY1, false, "window 2") };
            K.Shell(m, L, Wd, E, front, back, east, west);

            // the partition between the warehouse and the trading room, with an open door (the leaf folds into the warehouse)
            K.Wall(m, new WallSpec { Name = "partition", Axis = 'z', Line = PartX, Out = 1, U0 = -inner, U1 = inner, Y0 = 0, Y1 = E,
                                     Openings = { K.Door(0.0, 1.0, DoorY1, DoorState.Open, "door") } });

            K.Roof roof = K.GableRoof(m, L, Wd, E, Pitch, null);
            K.InnerGable(m, roof, PartX, "inner gable");
            foreach (double tx in new[] { -6.25, -3.75, -1.25, 3.75, 6.25 }) K.Truss(m, roof, tx, "truss " + tx.ToString("F2"));
            K.RidgeBeam(m, roof, -L / 2 + t, PartX - t / 2);
            K.RidgeBeam(m, roof, PartX + t / 2, L / 2 - t);
            m.OnGrid("truss spacing", 2.5);

            double ef = K.ShedPorch(m, roof, -L / 2, L / 2, PorchD, PorchWallY, PorchPitch, PorchOver, new[] { -9.0, -6.0, -3.0, 0.0, 3.0, 6.0, 9.0 });
            m.OnGrid("porch post spacing", 3.0);

            // steps: from the porch to the door and to the barn door (down to the dock's ice), and at the back door
            double z1 = Wd / 2 + PorchD;
            K.Steps(m, "door steps", new V3(4.75, 0, z1), V3.Z, 2.0);
            K.Steps(m, "barn steps", new V3(-4.25, 0, z1), V3.Z, 2.5);
            K.Steps(m, "back steps", new V3(-5.5, -R.FloorT, -Wd / 2 - R.PlinthLedge), -V3.Z, 1.5);
            m.OnGrid("door steps width", 2.0); m.OnGrid("barn steps width", 2.5); m.OnGrid("back steps width", 1.5);

            if (chimneys)
            {
                Part stove = K.Stove(m, "stove", 8.0, 1.5);
                K.Chimney(m, stove, "chimney");
            }
            // the fireplace in the trading room (user's F9: right of the partition door, seen from the room): brick against the
            // partition's east face, a glowing firebox, a mantel shelf, a hearth stone, its chimney up through the front roof slope
            if (fireplace)
            {
                double fx0 = PartX + t / 2, fx1 = fx0 + FireD, fz0 = FireZ - FireW / 2, fz1 = FireZ + FireW / 2;
                // a hollow firebox (empty, no glow): two brick jambs, a hood over the opening, the chimney on the hood
                const double OpenZ = 0.4, OpenTop = 0.72;
                m.Add(Part.Box("fireplace jamb north", PartKind.Stove, "stone", true, fx0, fx1, 0, OpenTop, fz0, FireZ - OpenZ));
                m.Add(Part.Box("fireplace jamb south", PartKind.Stove, "stone", true, fx0, fx1, 0, OpenTop, FireZ + OpenZ, fz1));
                Part fp = m.Add(Part.Box("fireplace", PartKind.Stove, "stone", true, fx0, fx1, OpenTop, FireH, fz0, fz1));
                m.Add(Part.Box("fireplace firebox floor", PartKind.Trim, "stone", false, fx0, fx1, 0, 0.04, FireZ - OpenZ, FireZ + OpenZ));
                m.Add(Part.Box("fireplace firebox back", PartKind.Trim, "iron", false, fx0, fx0 + 0.03, 0.04, OpenTop, FireZ - OpenZ, FireZ + OpenZ));
                m.Add(Part.Box("fireplace mantel", PartKind.Trim, "stone", false, fx1, fx1 + 0.14, FireH - 0.08, FireH, fz0 - 0.1, fz1 + 0.1));
                m.Add(Part.Box("fireplace hearth", PartKind.Trim, "stone", false, fx1, fx1 + 0.5, 0, 0.04, fz0 + 0.1, fz1 - 0.1));
                K.Chimney(m, fp, "fireplace chimney");
            }
            if (lamps)
            {
                // inside: two over the shop counter (CounterZ, the trade ledger lies on it), one in the warehouse's middle;
                // outside: a wall lamp beside the front door and one beside the barn door, under the porch roof
                // (bracket at 2.75: clear of the porch ledger's underside at 3.05 by more than the GAP band)
                double tie = E + t * roof.K - R.BeamH;
                K.HangingLamp(m, "counter lamp west", new V3(3.75, tie, CounterZ), 6);
                K.HangingLamp(m, "counter lamp east", new V3(6.25, tie, CounterZ), 6);
                K.HangingLamp(m, "warehouse lamp", new V3(-3.75, tie, 0.5), 8);
                double py = PorchWallY - R.BeamH - 0.3;
                K.WallLamp(m, "door lamp", new V3(5.75, py, Wd / 2), V3.Z, 6);
                K.WallLamp(m, "barn door lamp", new V3(-2.5, py, Wd / 2), V3.Z, 6);
            }
            m.Notes.Add("roof: pitch " + Pitch.ToString("F0") + " deg, ridge " + roof.Ridge.ToString("F2") + " m over the floor");
            return m;
        }
    }
}
