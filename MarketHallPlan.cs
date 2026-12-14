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
    //  3 m, a ridge beam; an iron stove in the aisle with its chimney through the front slope (optional).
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
        public const double StoveX = 4.5, StoveZ = 2.25;
        public const double IceY = 1.15;                 // the dock's ice in front: the ground is never lower

        public const double SiteX0 = -L / 2 - R.PlinthLedge - 0.5, SiteX1 = L / 2 + R.PlinthLedge + 0.5;
        public const double SiteZ0 = -Wd / 2 - R.PlinthLedge - 0.5, SiteZ1 = Wd / 2 + PorchD + 0.5;

        public static Model Build(double x, double z, double yaw, double floorY, Func<double, double, double> ground, bool lamps, bool stove)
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
                K.Door(-1.0, 1.0, DoorY1, DoorState.OpenDouble, "door"),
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
            var east = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, false, "window"), K.Door(2.0, 3.0, DoorY1, DoorState.Open, "end door") };
            var west = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, false, "window"), K.Door(2.0, 3.0, DoorY1, DoorState.Open, "end door") };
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

            if (stove)
            {
                Part st = K.Stove(m, "stove", StoveX, StoveZ);
                K.Chimney(m, st, "chimney");
            }
            if (lamps)
            {
                double tie = E + t * roof.K - R.BeamH;
                foreach (double lx in new[] { -6.0, 0.0, 6.0 }) K.HangingLamp(m, "stall lamp " + lx.ToString("F0"), new V3(lx, tie, -1.5), 6);
                K.HangingLamp(m, "aisle lamp", new V3(-3.0, tie, 2.5), 7);
            }
            m.Notes.Add("roof: pitch " + Pitch.ToString("F0") + " deg, ridge " + roof.Ridge.ToString("F2") + " m over the floor");
            return m;
        }
    }
}
