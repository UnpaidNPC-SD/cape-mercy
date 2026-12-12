using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The inn ("Fogadó"), rule-based: from the user's 1:100 drawing (18 x 9 m, eaves 3.2 / ridge 5.6
    //  from the ground, a gabled entrance porch in the middle of the front, double door), snapped to
    //  the 0.25 m grid. Built only from BuildingKit modules; the roof follows from the walls and the
    //  pitch. No chimney (no stove in the house). No furniture yet (it comes later, validated too).
    //  Only the guest hall can be walked into; the kitchen (east) and the two guest rooms (west) are
    //  closed rooms (shut doors, dark panes). Front = +z (towards the bay), kitchen side = +x.
    //  Pure C#: the game (TradeHouse.Inn.cs) and tools\BuildingCheck build it the same way.
    // ==========================================================================================
    internal static class InnPlan
    {
        public const double L = 18, Wd = 9, E = 2.75, Pitch = 28;
        public const double PorchHW = 2, PorchD = 1.75, PorchPitch = 35, PorchOver = 0.125;
        public const double KitchenX = 3, HallEastX = 4.75, GuestX = -4.5, KitchenZ = -0.5;
        public const double WinY0 = 1.0, WinY1 = 2.25, DoorY1 = 2.25;

        // the rectangle (house-local) whose ground is lowered to the floor minus SiteDrop: house, porch, plinth, + 0.5 m
        public const double SiteX0 = -L / 2 - R.PlinthLedge - 0.5, SiteX1 = L / 2 + R.PlinthLedge + 0.5;
        public const double SiteZ0 = -Wd / 2 - R.PlinthLedge - 0.5, SiteZ1 = Wd / 2 + PorchD + 0.5;

        public static Model Build(double x, double z, double yaw, double floorY, Func<double, double, double> ground, bool lamps)
        {
            var m = new Model { Name = "Cape Mercy inn", X = x, Z = z, Yaw = yaw, FloorY = floorY, Ground = ground };
            m.OnGrid("length", L); m.OnGrid("width", Wd); m.OnGrid("eave height", E);
            m.OnGrid("porch width", 2 * PorchHW); m.OnGrid("porch depth", PorchD);
            m.OnGrid("kitchen wall axis", KitchenX); m.OnGrid("hall east wall axis", HallEastX);
            m.OnGrid("guest wall axis", GuestX); m.OnGrid("kitchen corner wall axis", KitchenZ);

            K.Plinth(m, L, Wd);

            // outer walls (u = x on the long walls, u = z on the ends)
            var front = new List<Opening>
            {
                K.Window(-7.25, -6.25, WinY0, WinY1, true, "window 1"),     // guest room
                K.Window(-3.75, -2.75, WinY0, WinY1, false, "window 2"),    // hall
                K.Door(-0.75, 0.75, DoorY1, DoorState.OpenDouble, "door"),
                K.Window(3.0, 4.0, WinY0, WinY1, false, "window 3"),        // hall
                K.Window(6.25, 7.25, WinY0, WinY1, true, "window 4"),       // kitchen
            };
            var back = new List<Opening>
            {
                K.Window(-7.0, -6.0, WinY0, WinY1, true, "window 1"),
                K.Window(-3.0, -2.0, WinY0, WinY1, false, "window 2"),
                K.Window(0.5, 1.5, WinY0, WinY1, false, "window 3"),
                K.Window(3.75, 4.75, WinY0, WinY1, true, "window 4"),
                K.Door(5.25, 6.25, DoorY1, DoorState.Shut, "kitchen door"),
                K.Window(7.25, 8.25, WinY0, WinY1, true, "window 5"),
            };
            var east = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, true, "window 1"), K.Window(1.75, 2.75, WinY0, WinY1, true, "window 2") };
            var west = new List<Opening> { K.Window(-2.75, -1.75, WinY0, WinY1, true, "window 1"), K.Window(1.75, 2.75, WinY0, WinY1, true, "window 2") };
            K.Shell(m, L, Wd, E, front, back, east, west);

            // inner walls: the kitchen corner juts into the hall at the back; the guest rooms are behind the west wall
            double t = R.WallT, inner = Wd / 2 - t;
            K.Wall(m, new WallSpec { Name = "kitchen wall", Axis = 'z', Line = KitchenX, Out = -1, U0 = -inner, U1 = KitchenZ + t / 2, Y0 = 0, Y1 = E,
                                     Openings = { K.Door(-2.75, -1.75, DoorY1, DoorState.Shut, "door") } });
            K.Wall(m, new WallSpec { Name = "kitchen corner wall", Axis = 'x', Line = KitchenZ, Out = 1, U0 = KitchenX + t / 2, U1 = HallEastX - t / 2, Y0 = 0, Y1 = E });
            K.Wall(m, new WallSpec { Name = "hall east wall", Axis = 'z', Line = HallEastX, Out = -1, U0 = KitchenZ - t / 2, U1 = inner, Y0 = 0, Y1 = E });
            K.Wall(m, new WallSpec { Name = "guest wall", Axis = 'z', Line = GuestX, Out = 1, U0 = -inner, U1 = inner, Y0 = 0, Y1 = E,
                                     Openings = { K.Door(-2.75, -1.75, DoorY1, DoorState.Shut, "door 1"), K.Door(1.0, 2.0, DoorY1, DoorState.Shut, "door 2") } });

            // the roof from the walls; the front slope ends at the wall where the porch roof joins it
            K.Roof roof = K.GableRoof(m, L, Wd, E, Pitch, new List<double[]> { new[] { -PorchHW, PorchHW } });
            // the hall is open to the roof: inner gables close it off from the other rooms' roof space
            K.InnerGable(m, roof, HallEastX, "inner gable east");
            K.InnerGable(m, roof, GuestX, "inner gable west");
            // the kitchen corner inside the hall gets a ceiling (on the kitchen walls, under the roof)
            m.Add(Part.Box("kitchen corner ceiling", PartKind.Ceiling, "floor", false, KitchenX - t / 2, HallEastX - t / 2, E, E + 0.1, -inner, KitchenZ + t / 2));
            foreach (double tx in new[] { 2.25, 0.0, -2.25 }) K.Truss(m, roof, tx, "truss " + tx.ToString("F2"));
            K.RidgeBeam(m, roof, GuestX + t / 2, HallEastX - t / 2);
            m.OnGrid("truss spacing", 2.25);

            K.Porch(m, roof, PorchHW, PorchD, PorchPitch, PorchOver);

            // steps: in front of the porch, and from the plinth at the kitchen's back door
            K.Steps(m, "front steps", new V3(0, 0, Wd / 2 + PorchD), V3.Z, 2.5);
            K.Steps(m, "back steps", new V3(5.75, -R.FloorT, -Wd / 2 - R.PlinthLedge), -V3.Z, 1.5);
            m.OnGrid("front steps width", 2.5); m.OnGrid("back steps width", 1.5);

            if (lamps)
            {
                // the guest hall: two lamps on the trusses either side of the door; the entrance: a wall lamp inside the porch,
                // right of the double door (the main roof has no eave there, the porch roof is high above it)
                double tie = E + t * roof.K - R.BeamH;
                K.HangingLamp(m, "hall lamp west", new V3(-2.25, tie, 0.0), 6);
                K.HangingLamp(m, "hall lamp east", new V3(2.25, tie, 0.0), 6);
                K.WallLamp(m, "entrance lamp", new V3(1.3, 2.5, Wd / 2), V3.Z, 5);
            }
            m.Notes.Add("roof: pitch " + Pitch.ToString("F0") + " deg, ridge " + roof.Ridge.ToString("F2") + " m over the floor");
            return m;
        }
    }
}
