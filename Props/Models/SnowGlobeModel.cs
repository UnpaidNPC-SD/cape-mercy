using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  An EMPTY snow globe (collectable shell): turned wooden base, brass collar, glass dome, snow floor inside, a small
    //  brass name plate on the front. Pure C#, no Unity: the game and the offline picture (tools\BuildingCheck "globe"
    //  -> rajzok\hogomb.png) use the same triangles. The diorama (a shrunken model) stands on MountY, inside the
    //  free space Ø 2*UsableR x UsableH.
    //  Frame: y 0 = the table, the axis at x = z = 0, +z = the front (name plate).
    //  Materials: timber (base), brass (collar, plate), snow (floor), glass (dome; drawn see-through).
    // ==========================================================================================
    internal static class SnowGlobeModel
    {
        // The shape is laid out for a Ø130 glass (the d.. values and the profile numbers below); all of it is scaled by
        // S, so GlassD is the one number that sets the size.
        public const double GlassD = 0.250;             // glass diameter
        private const double S = GlassD / 0.130;
        private const double dBaseH = 0.044, dCollarTop = 0.052, dR = 0.065, dCenterY = dBaseH + 0.050, dMountY = 0.0605;

        public const double BaseR = 0.076 * S;          // base radius (the widest part)
        public const double R = dR * S;                 // glass radius
        public const double CenterY = dCenterY * S;     // glass centre
        public const double MountY = dMountY * S;       // snow floor top in the middle: the diorama stands here
        public const double Margin = 0.004 * S;         // free gap between the diorama and the glass
        public const double UsableR = 0.035 * S;        // diorama footprint radius
        public const int Sides = 32;

        public static double Height { get { return CenterY + R; } }
        // the free height above MountY inside the cylinder of radius UsableR
        public static double UsableH
        {
            get { double r = R - Margin; return CenterY + Math.Sqrt(r * r - UsableR * UsableR) - MountY; }
        }

        public static List<BoatTri> Build()
        {
            var m = new WhaleBoatModel.Mesh();

            // turned wooden base: foot bead, cove (waist), upper bead, flat top (profile: solid on the left going up)
            Lathe(m, "timber", new[]
            {
                P(0, 0), P(0.074, 0), P(0.076, 0.004), P(0.076, 0.012), P(0.071, 0.016), P(0.066, 0.022),
                P(0.066, 0.030), P(0.069, 0.034), P(0.069, 0.040), P(0.060, 0.044), P(0.050, 0.044),
            });

            // brass collar: holds the glass, its inner lip covers the cut rim of the dome
            Lathe(m, "brass", new[]
            {
                P(0.050, 0.044), P(0.051, 0.047), P(0.049, dCollarTop), P(0.046, dCollarTop), P(0.043, 0.049),
            });

            // snow floor: a low mound, highest in the middle (MountY)
            Lathe(m, "snow", new[] { P(0.050, 0.052), P(0.046, 0.0545), P(0.040, 0.0590), P(0.030, 0.0601), P(0.015, 0.0604), P(0, dMountY) });

            // glass dome: the sphere above the base top, cut flat at BaseH
            double cut = Math.Asin((dBaseH - dCenterY) / dR);              // angle of the cut plane (negative)
            const int rings = 16;
            var arc = new double[rings + 1][];
            for (int i = 0; i <= rings; i++)
            {
                double a = cut + (Math.PI / 2 - cut) * i / rings;
                arc[i] = P(dR * Math.Cos(a), dCenterY + dR * Math.Sin(a));
            }
            Lathe(m, "glass", arc);

            // brass name plate on the front of the cove, tilted back a little like the cove
            V3 up = new V3(0, 1, -0.10).Norm, fr = V3.Cross(V3.X, up).Norm;
            m.Box("brass", new V3(0, 0.026, 0.0668) * S, V3.X, up, fr, 0.020 * S, 0.0065 * S, 0.0012 * S);
            return m.T;
        }

        private static double[] P(double r, double y) { return new[] { r, y }; }

        // a surface of revolution around the y axis; going along the profile the solid lies on the left,
        // so (dy, -dr) points outward
        private static void Lathe(WhaleBoatModel.Mesh m, string mat, double[][] prof)
        {
            for (int k = 0; k + 1 < prof.Length; k++)
            {
                double r0 = prof[k][0] * S, y0 = prof[k][1] * S, r1 = prof[k + 1][0] * S, y1 = prof[k + 1][1] * S;
                double nr = y1 - y0, ny = -(r1 - r0);
                for (int i = 0; i < Sides; i++)
                {
                    double t0 = 2 * Math.PI * i / Sides, t1 = 2 * Math.PI * (i + 1) / Sides, tm = (t0 + t1) / 2;
                    V3 d0 = new V3(Math.Sin(t0), 0, Math.Cos(t0)), d1 = new V3(Math.Sin(t1), 0, Math.Cos(t1));
                    V3 dm = new V3(Math.Sin(tm), 0, Math.Cos(tm));
                    V3 a = d0 * r0 + V3.Y * y0, b = d1 * r0 + V3.Y * y0, c = d1 * r1 + V3.Y * y1, d = d0 * r1 + V3.Y * y1;
                    V3 outw = dm * nr + V3.Y * ny;
                    if (r0 > 1e-9) m.Tri(mat, a, b, c, outw);
                    if (r1 > 1e-9) m.Tri(mat, a, c, d, outw);
                }
            }
        }
    }
}
