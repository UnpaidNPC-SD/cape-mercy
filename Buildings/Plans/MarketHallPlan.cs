using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The market hall ("Vásárcsarnok"), rule-based, from our drawing rajzok\vasarcsarnok_terv.svg (approved by the user):
    //  18 x 10 m, eaves 3.5, pitch 31 deg. Front (+z) = towards the market square and the bay: a gabled porch with an
    //  open double door in the middle, four windows. Both gable ends have an open door into the aisle (the hall can be
    //  walked through) and a window behind the stalls. Inside: the customers' aisle along the front (z -0.25..4.8), three
    //  stalls of 6 m at the back (fish market west, tools & gear middle, firewood & oil east) parted by low 1.2 m board walls
    //  from the back wall to the counter line; high windows in the back wall over the stalls' shelves; open trusses every
    //  3 m, a ridge beam; a brick fireplace on the front wall between windows 3 and 4, its chimney through the front slope (optional).
    //  Counters, shelves and goods are fittings (TradeHouse.MarketProps.cs), not parts.
    //  Pure C#: the game (TradeHouse.Market.cs) and tools\BuildingCheck build it the same way.
    // ==========================================================================================
    internal static class MarketHallPlan
    {
        public const double L = 18, Wd = 10, E = 3.5, Pitch = 31;
        public const double PorchHW = 2, PorchD = 1.75, PorchPitch = 35, PorchOver = 0.125;
        public const double WinY0 = 1.0, WinY1 = 2.25, DoorY1 = 2.25, HighY0 = 2.5, HighY1 = 3.25;
        public const double StallX = 3;                  // the stalls' low partitions at x -3 and +3
        // counter line (fittings): z of its back edge and its front edge. The counters are pushed back so that their front edge
        // lies at the partitions' front end (user: the counter line behind at least as far as the partitions' start).
        public const double CounterZ0 = -1.55, CounterZ1 = -0.9, PartH = 1.25;
        // the fireplace against the front wall's inner face, on the pier between windows 3 and 4 (user's F9: house (5.8, 4.1)); its
        // chimney passes just west of the truss at x 6. The firebox is EMPTY (hollow), like the inn's.
        public const double FireX = 5.6, FireW = 1.4, FireD = 0.6, FireOpenW = 0.8, FireOpenH = 0.9, FireHoodH = 0.4, FireBoxFloor = 0.1;
        public const double IceY = 1.15;                 // the dock's ice in front: the ground is never lower

        public const double SiteX0 = -L / 2 - R.PlinthLedge - 0.5, SiteX1 = L / 2 + R.PlinthLedge + 0.5;
        public const double SiteZ0 = -Wd / 2 - R.PlinthLedge - 0.5, SiteZ1 = Wd / 2 + PorchD + 0.5;

        public static Model Build(double x, double z, double yaw, double floorY, Func<double, double, double> ground, bool lamps, bool fireplace)
        {
            var m = new Model { Name = "Cape Mercy market hall", X = x, Z = z, Yaw = yaw, FloorY = floorY, Ground = ground };
            m.OnGrid("length", L); m.OnGrid("width", Wd); m.OnGrid("eave height", E);
            m.OnGrid("porch width", 2 * PorchHW); m.OnGrid("porch depth", PorchD); m.OnGrid("stall partition", StallX);
            double t = R.WallT, inner = Wd / 2 - t;

            K.Plinth(m, L, Wd);

            var front = new List<Opening>
            {
                K.Window(-7.5, -6.5, WinY0, WinY1, false, "window 1"),
                K.Window(-4.75, -3.75, WinY0, WinY1, false, "window 2"),
                K.Door(-1.0, 1.0, DoorY1, DoorState.SwingDouble, "door"),
                K.Window(3.75, 4.75, WinY0, WinY1, false, "window 3"),
                K.Window(6.5, 7.5, WinY0, WinY1, false, "window 4"),
            };
            var back = new List<Opening>
            {
                K.Window(-6.5, -5.5, HighY0, HighY1, false, "high window 1"),   // over the fish market
                K.Window(-0.5, 0.5, HighY0, HighY1, false, "high window 2"),    // over the tools stall
                K.Window(5.5, 6.5, HighY0, HighY1, false, "high window 3"),     // over the firewood & oil stall
            };
            // the ends: u = z; a door into the aisle, a window behind the stall
            var east = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, false, "window"), K.Door(2.0, 3.0, DoorY1, DoorState.Swing, "end door") };
            var west = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, false, "window"), K.Door(2.0, 3.0, DoorY1, DoorState.Swing, "end door") };
            K.Shell(m, L, Wd, E, front, back, east, west);

            // the stalls' low board walls, from the back wall to the counter line
            foreach (double px in new[] { -StallX, StallX })
                K.Wall(m, new WallSpec { Name = "stall wall " + (px < 0 ? "west" : "east"), Axis = 'z', Line = px, Out = px < 0 ? -1 : 1,
                                         U0 = -inner, U1 = CounterZ1, Y0 = 0, Y1 = PartH });

            K.Roof roof = K.GableRoof(m, L, Wd, E, Pitch, new List<double[]> { new[] { -PorchHW, PorchHW } });
            foreach (double tx in new[] { -6.0, -3.0, 0.0, 3.0, 6.0 }) K.Truss(m, roof, tx, "truss " + tx.ToString("F0"));
            K.RidgeBeam(m, roof, -L / 2 + t, L / 2 - t);
            m.OnGrid("truss spacing", 3.0);

            K.Porch(m, roof, PorchHW, PorchD, PorchPitch, PorchOver);

            // steps: in front of the porch (down to the square), and at both end doors
            K.Steps(m, "front steps", new V3(0, 0, Wd / 2 + PorchD), V3.Z, 3.0);
            K.Steps(m, "west steps", new V3(-L / 2 - R.PlinthLedge, -R.FloorT, 2.5), -V3.X, 1.5);
            K.Steps(m, "east steps", new V3(L / 2 + R.PlinthLedge, -R.FloorT, 2.5), V3.X, 1.5);
            m.OnGrid("front steps width", 3.0); m.OnGrid("end steps width", 1.5);

            // the same build as the inn's: two brick jambs, a hood, a narrower breast that carries the chimney, a hollow firebox,
            // a hearth stone and a small ledge towards the aisle (-z)
            if (fireplace)
            {
                double fz1 = inner, fz0 = fz1 - FireD;
                double fx0 = FireX - FireW / 2, fx1 = FireX + FireW / 2, ox0 = FireX - FireOpenW / 2, ox1 = FireX + FireOpenW / 2;
                double hood0 = FireOpenH, hood1 = FireOpenH + FireHoodH;
                m.Add(Part.Box("fireplace jamb west", PartKind.Stove, "stone", true, fx0, ox0, 0, hood0, fz0, fz1));
                m.Add(Part.Box("fireplace jamb east", PartKind.Stove, "stone", true, ox1, fx1, 0, hood0, fz0, fz1));
                m.Add(Part.Box("fireplace hood", PartKind.Stove, "stone", true, fx0, fx1, hood0, hood1, fz0, fz1));
                Part breast = m.Add(Part.Box("fireplace breast", PartKind.Stove, "stone", true, FireX - 0.45, FireX + 0.45, hood1, hood1 + 0.55, fz0, fz1));
                m.Add(Part.Box("fireplace firebox floor", PartKind.Trim, "stone", false, ox0, ox1, 0, FireBoxFloor, fz0, fz1));
                m.Add(Part.Box("fireplace firebox back", PartKind.Trim, "iron", false, ox0, ox1, FireBoxFloor, hood0, fz1 - 0.03, fz1));
                m.Add(Part.Box("fireplace hearth", PartKind.Trim, "stone", false, fx0 - 0.15, fx1 + 0.15, 0, 0.04, fz0 - 0.5, fz0));
                m.Add(Part.Box("fireplace ledge", PartKind.Trim, "stone", false, fx0 - 0.1, fx1 + 0.1, hood1 - 0.08, hood1, fz0 - 0.1, fz0));
                K.Chimney(m, breast, "fireplace chimney");
            }
            if (lamps)
            {
                double tie = E + t * roof.K - R.BeamH;
                foreach (double lx in new[] { -6.0, 0.0, 6.0 }) K.HangingLamp(m, "stall lamp " + lx.ToString("F0"), new V3(lx, tie, -1.5), 6);
                K.HangingLamp(m, "aisle lamp", new V3(-3.0, tie, 2.5), 7);
                // outside: the same wall lamp as at the inn's entrance, inside the porch, right of the double door
                K.WallLamp(m, "entrance lamp", new V3(1.5, 2.5, Wd / 2), V3.Z, 5);
            }
            m.Notes.Add("roof: pitch " + Pitch.ToString("F0") + " deg, ridge " + roof.Ridge.ToString("F2") + " m over the floor");
            return m;
        }
    }
}
