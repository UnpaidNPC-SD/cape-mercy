using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  A plain plank bench with a back rest, used in several places. Pure C#, no Unity: the game and the offline
    //  picture (tools\BuildingCheck "bench" -> rajzok\pad.png) use the same triangles.
    //  Frame: y 0 = the floor, the middle of the bench at x = z = 0, x = along the bench, +z = where the sitter looks.
    //  Materials: timber, iron (nail heads).
    // ==========================================================================================
    internal static class BenchModel
    {
        public const double Len = 1.60, Depth = 0.52, SeatH = 0.45, Height = 0.94;

        public static List<BoatTri> Build()
        {
            var m = new WhaleBoatModel.Mesh();
            const double Th = 0.040;
            double half = Len / 2, endX = half - 0.14;

            // the seat: three planks with narrow gaps, their top at SeatH
            foreach (double z in new[] { -0.095, 0.045, 0.185 })
                Flat(m, "timber", 0, SeatH - Th / 2, z, half, Th / 2, 0.066);

            // the back rest: two boards, leaning back a little
            V3 up = new V3(0, 1, -0.17).Norm, front = V3.Cross(V3.X, up).Norm;
            V3 foot = new V3(0, SeatH, -0.175);
            foreach (double s in new[] { 0.19, 0.39 })
                m.Box("timber", foot + up * s + front * 0.016, V3.X, up, front, half, 0.075, 0.016);

            foreach (int side in new[] { -1, 1 })
            {
                double x = side * endX;
                // back post from the floor, leaning back above the seat; front leg; bearer under the seat; low stretcher
                m.Beam("timber", new V3(x, 0, -0.175), new V3(x, SeatH, -0.175), 0.065, 0.060, V3.Z);
                V3 post = new V3(x, SeatH, -0.175);
                m.Beam("timber", post, post + up * 0.50, 0.065, 0.050, V3.Z);
                m.Beam("timber", new V3(x, 0, 0.185), new V3(x, SeatH - Th, 0.185), 0.065, 0.065, V3.Z);
                m.Beam("timber", new V3(x, SeatH - Th - 0.035, -0.175), new V3(x, SeatH - Th - 0.035, 0.235), 0.055, 0.070, V3.Y);
                m.Beam("timber", new V3(x, 0.13, -0.175), new V3(x, 0.13, 0.185), 0.035, 0.050, V3.Y);
                // nail heads on the seat and the back boards
                foreach (double z in new[] { -0.095, 0.045, 0.185 })
                    m.Box("iron", new V3(x, SeatH + 0.002, z), V3.X, V3.Y, V3.Z, 0.008, 0.003, 0.008);
                foreach (double s in new[] { 0.19, 0.39 })
                    m.Box("iron", new V3(x, SeatH, -0.175) + up * s + front * 0.034, V3.X, up, front, 0.008, 0.008, 0.003);
            }
            // the long stretcher between the ends
            Flat(m, "timber", 0, 0.13, 0.005, endX, 0.028, 0.018);
            return m.T;
        }

        private static void Flat(WhaleBoatModel.Mesh m, string mat, double x, double y, double z, double hx, double hy, double hz)
        {
            m.Box(mat, new V3(x, y, z), V3.X, V3.Y, V3.Z, hx, hy, hz);
        }
    }
}
