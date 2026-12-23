using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  A plain plate (wooden trencher or pewter; the game has no plates). Pure C#, no Unity: the game and the offline
    //  picture (tools\BuildingCheck "plate" -> rajzok\tanyer.png) use the same triangles.
    //  Frame: y 0 = the table top, the middle at x = z = 0; rx / rz = half sizes over the rim (oval when they differ).
    // ==========================================================================================
    internal static class PlateModel
    {
        public const double Floor = 0.012, Height = 0.028;   // the food stands at Floor; the rim's top
        private const double Rim = 0.022, Foot = 0.045;      // the rim's width and how far the foot stands back from the edge
        private const int Sides = 28;

        public static List<BoatTri> Build(string mat, double rx, double rz)
        {
            var m = new WhaleBoatModel.Mesh();
            // the outline from the foot out over the rim and down to the inner floor: inset from the edge, height
            double[] inset = { Foot, 0.004, 0, 0.004, Rim, Rim + 0.018 };
            double[] y = { 0, Height - 0.008, Height - 0.004, Height, Height, Floor };
            for (int i = 0; i < Sides; i++)
            {
                double a0 = 2 * Math.PI * i / Sides, a1 = 2 * Math.PI * (i + 1) / Sides, am = (a0 + a1) / 2;
                V3 dir = new V3(Math.Cos(am), 0, Math.Sin(am));
                for (int k = 0; k + 1 < inset.Length; k++)
                {
                    V3 outward = k < 2 ? dir - V3.Y * 0.3 : k == 2 ? dir + V3.Y : k == 3 ? V3.Y : V3.Y - dir * 0.5;
                    m.Quad(mat, P(rx, rz, inset[k], y[k], a0), P(rx, rz, inset[k], y[k], a1), P(rx, rz, inset[k + 1], y[k + 1], a1), P(rx, rz, inset[k + 1], y[k + 1], a0), outward);
                }
                double last = inset[inset.Length - 1];
                m.Tri(mat, new V3(0, Floor, 0), P(rx, rz, last, Floor, a0), P(rx, rz, last, Floor, a1), V3.Y);
            }
            return m.T;
        }

        private static V3 P(double rx, double rz, double inset, double y, double a)
        {
            return new V3((rx - inset) * Math.Cos(a), y, (rz - inset) * Math.Sin(a));
        }
    }
}
