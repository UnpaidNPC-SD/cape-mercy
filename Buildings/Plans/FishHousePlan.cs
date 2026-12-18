using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The fish house ("Feldolgozóépület"), rule-based: from the user's 1:100 drawing (20 x 9 m, eaves 4.5 /
    //  ridge 7.2 from the ground), snapped to the 0.25 m grid. Built only from BuildingKit modules; the roof
    //  follows from the walls and the pitch.
    //  East (+x) 12 m: the closed part (tryworks + salting room): NOT walkable, doors shut, dark panes.
    //  West 8 m: the open roofed workshop (walkable): open to the front (+z, the dock) and to the west end;
    //  the back wall runs the full length; posts carry a front beam and a tie beam at the west end, an open
    //  truss in the middle, a ridge beam. Chimney only with a stove (tryworks) and [Buildings] Chimneys.
    //  Pure C#: the game (TradeHouse.Harbour.cs) and tools\BuildingCheck build it the same way.
    // ==========================================================================================
    internal static class FishHousePlan
    {
        public const double L = 20, Wd = 9, E = 4.0, Pitch = 31;
        public const double OpenX = -2;                 // the workshop is west of this line (the partition's outer face)
        public const double WinY0 = 1.0, WinY1 = 2.25, DoorY1 = 2.25, BarnY1 = 2.75;
        public const double IceY = 1.15;                // the dock's ice in front of the house: the ground is never lower

        public const double SiteX0 = -L / 2 - R.PlinthLedge - 0.5, SiteX1 = L / 2 + R.PlinthLedge + 0.5;
        public const double SiteZ0 = -Wd / 2 - R.PlinthLedge - 0.5, SiteZ1 = Wd / 2 + R.PlinthLedge + 0.5;

        public static Model Build(double x, double z, double yaw, double floorY, Func<double, double, double> ground, bool lamps, bool chimneys)
        {
            var m = new Model { Name = "Cape Mercy fish house", X = x, Z = z, Yaw = yaw, FloorY = floorY, Ground = ground };
            m.OnGrid("length", L); m.OnGrid("width", Wd); m.OnGrid("eave height", E); m.OnGrid("workshop line", OpenX);
            double hx = L / 2, hz = Wd / 2, t = R.WallT, y0 = -R.FloorT, bw = R.BeamW, bh = R.BeamH;

            K.Plinth(m, L, Wd);

            // ---- the closed part's walls (front from the workshop line, east end, partition) and the full back wall
            K.Wall(m, new WallSpec { Name = "back wall", Axis = 'x', Line = -hz + t / 2, Out = -1, U0 = -hx, U1 = hx, Y0 = y0, Y1 = E, Exterior = true,
                Openings = {
                    K.Window(-7.5, -6.5, WinY0, WinY1, false, "window 1"),     // workshop
                    K.Window(-4.5, -3.5, WinY0, WinY1, false, "window 2"),     // workshop
                    K.Window(0.0, 1.0, WinY0, WinY1, true, "window 3"),
                    K.Window(3.0, 4.0, WinY0, WinY1, true, "window 4"),
                    K.Door(5.5, 6.5, DoorY1, DoorState.Shut, "back door"),
                    K.Window(8.0, 9.0, WinY0, WinY1, true, "window 5") } });
            K.Wall(m, new WallSpec { Name = "front wall", Axis = 'x', Line = hz - t / 2, Out = 1, U0 = OpenX, U1 = hx, Y0 = y0, Y1 = E, Exterior = true,
                Openings = {
                    K.Window(0.0, 1.0, WinY0, WinY1, true, "window 1"),
                    K.Door(3.0, 6.5, BarnY1, DoorState.Shut, "barn door"),
                    K.Window(8.0, 9.0, WinY0, WinY1, true, "window 2") } });
            K.Wall(m, new WallSpec { Name = "east wall", Axis = 'z', Line = hx - t / 2, Out = 1, U0 = -hz + t, U1 = hz - t, Y0 = y0, Y1 = E, Exterior = true,
                Openings = { K.Window(-2.75, -1.75, WinY0, WinY1, true, "window 1"), K.Window(1.75, 2.75, WinY0, WinY1, true, "window 2") } });
            K.Wall(m, new WallSpec { Name = "partition", Axis = 'z', Line = OpenX + t / 2, Out = -1, U0 = -hz + t, U1 = hz - t, Y0 = y0, Y1 = E, Exterior = true,
                Openings = { K.Door(-1.75, -0.75, DoorY1, DoorState.Shut, "door") } });

            // floors: the closed part between its walls, the workshop from the back wall to the open front edge
            m.Add(Part.Box("floor", PartKind.Floor, "floor", true, OpenX + t, hx - t, y0, 0, -hz + t, hz - t));
            m.Add(Part.Box("workshop floor", PartKind.Floor, "floor", true, -hx, OpenX, y0, 0, -hz + t, hz));

            // corner boards: the closed part's two east corners and its front corner at the workshop
            double cb = R.CornerBoard, ct = R.CornerBoardT;
            for (int sz = -1; sz <= 1; sz += 2)
            {
                string n = "corner board " + (sz > 0 ? "front" : "back") + " east";
                m.Add(Part.Box(n + " a", PartKind.Trim, "timber", false, hx - cb, hx, y0, E, sz * hz, sz * (hz + ct)));
                m.Add(Part.Box(n + " b", PartKind.Trim, "timber", false, hx, hx + ct, y0, E, sz * (hz - cb), sz * (hz + ct)));
            }
            m.Add(Part.Box("corner board front workshop", PartKind.Trim, "timber", false, OpenX, OpenX + cb, y0, E, hz, hz + ct));

            // ---- the open workshop: posts, the front beam, the tie beam at the west end
            foreach (double px in new[] { -hx, -6.0 - bw / 2 })
                m.Add(Part.Box("workshop post front " + px.ToString("F1"), PartKind.Post, "timber", true, px, px + bw, 0, E - bh, hz - bw, hz));
            m.Add(Part.Box("workshop post west", PartKind.Post, "timber", true, -hx, -hx + bw, 0, E - bh, -bw / 2, bw / 2));
            m.Add(Part.Box("workshop front beam", PartKind.Beam, "timber", false, -hx, OpenX, E - bh, E, hz - bw, hz));
            m.Add(Part.Box("workshop west beam", PartKind.Beam, "timber", false, -hx, -hx + bw, E - bh, E, -hz + t, hz - bw));
            m.OnGrid("workshop post", -6.0);

            // ---- the roof from the walls; the partition's gable closes the closed part's roof space
            K.Roof roof = K.GableRoof(m, L, Wd, E, Pitch, null);
            K.InnerGable(m, roof, OpenX + t / 2, "inner gable");
            K.Truss(m, roof, -6.0, "truss -6.00");
            K.RidgeBeam(m, roof, -hx + t, OpenX);

            // ---- steps: the workshop's front (down to the dock's ice), its west end, the back door
            K.Steps(m, "front steps", new V3(-6.0, y0, hz + R.PlinthLedge), V3.Z, 7.5);
            K.Steps(m, "west steps", new V3(-hx - R.PlinthLedge, y0, -2.0), -V3.X, 2.5);
            K.Steps(m, "back steps", new V3(6.0, y0, -hz - R.PlinthLedge), -V3.Z, 1.5);
            m.OnGrid("front steps width", 7.5); m.OnGrid("west steps width", 2.5); m.OnGrid("back steps width", 1.5);

            // ---- the tryworks stove and its chimney (computed from the stove and the roof)
            if (chimneys)
            {
                Part stove = K.Stove(m, "tryworks stove", 8.25, -2.75);
                K.Chimney(m, stove, "chimney");
            }
            if (lamps)
            {
                // over the big fish table in the workshop's middle (truss at x -6), and beside the closed part's barn door
                K.HangingLamp(m, "workshop lamp", new V3(-6.0, E + t * roof.K - bh, 0.0), 7);
                K.WallLamp(m, "barn door lamp", new V3(2.4, K.WallLampY(roof, BarnY1), hz), V3.Z, 6);
            }

            m.Notes.Add("roof: pitch " + Pitch.ToString("F0") + " deg, ridge " + roof.Ridge.ToString("F2") + " m over the floor");
            return m;
        }
    }
}
