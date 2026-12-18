using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The dwelling ("Lakóépület"), rule-based, from the user's drawing "Vintage Hungarian Residence Blueprint" (1:100):
    //  one storey, 14 x 8 m, eaves 3.0 (drawing 3.2, snapped to the 0.25 m grid), pitch 35 deg, a gabled porch 3 x 1.5 m
    //  with a single door in the middle of the front, a stone plinth, a brick chimney over the living-room fireplace.
    //  NOT walkable (user): the door is shut, the panes are dark (they glow in the evening: lit windows), the rooms are
    //  not modelled - only the shell, the roof, the roof trusses and the fireplace that carries the chimney.
    //  Front = +z (the porch). Variant 1 is the drawing as it is, variant 2 is its mirror image (windows, fireplace and
    //  chimney at the other side) so the two houses do not look like copies.
    //  Pure C#: the game (TradeHouse.Dwelling.cs) and tools\BuildingCheck build it the same way.
    // ==========================================================================================
    internal static class DwellingPlan
    {
        public const double L = 14, Wd = 8, E = 3.0, Pitch = 35;
        public const double PorchHW = 1.5, PorchD = 1.5, PorchPitch = 35, PorchOver = 0.125;
        public const double WinY0 = 1.0, WinY1 = 2.25, DoorY1 = 2.25;
        public const double HearthX = 0, HearthZ = -3.0;     // the living-room fireplace on the back wall (variant 1)

        public const double SiteX0 = -L / 2 - R.PlinthLedge - 0.5, SiteX1 = L / 2 + R.PlinthLedge + 0.5;
        public const double SiteZ0 = -Wd / 2 - R.PlinthLedge - 0.5, SiteZ1 = Wd / 2 + PorchD + 0.5;

        private static Opening Win(double u0, double u1, double s, string name)
        {
            // s = +1 as drawn, -1 mirrored (u -> -u)
            return s > 0 ? K.Window(u0, u1, WinY0, WinY1, true, name) : K.Window(-u1, -u0, WinY0, WinY1, true, name);
        }

        public static Model Build(int variant, double x, double z, double yaw, double floorY, Func<double, double, double> ground, bool lamps)
        {
            double s = variant == 2 ? -1 : 1;
            var m = new Model { Name = "Cape Mercy dwelling " + variant, X = x, Z = z, Yaw = yaw, FloorY = floorY, Ground = ground };
            m.OnGrid("length", L); m.OnGrid("width", Wd); m.OnGrid("eave height", E);
            m.OnGrid("porch width", 2 * PorchHW); m.OnGrid("porch depth", PorchD);
            double t = R.WallT;

            K.Plinth(m, L, Wd);

            // front (u = x): bedroom II, entrance hall, bathroom / pantry as in the plan; the door is shut
            var front = new List<Opening>
            {
                Win(-5.5, -4.5, s, "window 1"),
                Win(-3.5, -2.5, s, "window 2"),
                K.Door(-0.5, 0.5, DoorY1, DoorState.Shut, "door"),
                Win(2.5, 3.5, s, "window 3"),
                Win(5.0, 6.0, s, "window 4"),
            };
            var back = new List<Opening>
            {
                Win(-5.5, -4.5, s, "window 1"),
                Win(-2.5, -1.5, s, "window 2"),
                Win(1.5, 2.5, s, "window 3"),
                Win(4.5, 5.5, s, "window 4"),
            };
            // the gable ends (u = z): one window each
            var east = new List<Opening> { K.Window(-0.5, 0.5, WinY0, WinY1, true, "window") };
            var west = new List<Opening> { K.Window(-0.5, 0.5, WinY0, WinY1, true, "window") };
            K.Shell(m, L, Wd, E, front, back, east, west);

            K.Roof roof = K.GableRoof(m, L, Wd, E, Pitch, new List<double[]> { new[] { -PorchHW, PorchHW } });
            foreach (double tx in new[] { -4.5, -1.5, 1.5, 4.5 }) K.Truss(m, roof, tx, "truss " + tx.ToString("F1"));
            K.RidgeBeam(m, roof, -L / 2 + t, L / 2 - t);
            m.OnGrid("truss spacing", 3.0);

            K.Porch(m, roof, PorchHW, PorchD, PorchPitch, PorchOver);
            K.Steps(m, "front steps", new V3(0, 0, Wd / 2 + PorchD), V3.Z, 3.0);
            m.OnGrid("front steps width", 3.0);

            // the living-room fireplace on the back wall carries the chimney (the room itself is not modelled)
            double hx = HearthX * s;
            Part fp = K.Fireplace(m, "fireplace", hx - 0.75, hx + 0.75, HearthZ - 0.5, HearthZ + 0.5, 1.2);
            K.Chimney(m, fp, "chimney");

            if (lamps)
            {
                // a lantern on the porch's right post wall side: beside the door, clear of the eaves
                K.WallLamp(m, "entrance lamp", new V3(1.0, 2.5, Wd / 2), V3.Z, 5);
            }
            m.Notes.Add("roof: pitch " + Pitch.ToString("F0") + " deg, ridge " + roof.Ridge.ToString("F2") + " m over the floor");
            return m;
        }
    }
}
