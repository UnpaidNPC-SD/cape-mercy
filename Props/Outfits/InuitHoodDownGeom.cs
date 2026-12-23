using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // The hood of the Inuit coat pushed back: its fur lies round the neck, the bag hangs on the upper back. Worn with the same coat.
    // On its own, not in Build(): the stalls and pegs copy all of that.
    internal static partial class InuitOutfitGeom
    {
        internal static List<OTri> BuildHoodDown()
        {
            _t = new List<OTri>(); _seed = 19; _part = OPart.HoodDown;
            const int N = 24;
            OWeight w = new OWeight("Spine_03");   // the head turns freely in it
            // rings from the opening down to the tip: level but for a tilt (rise = how much higher the back is than the middle, per metre)
            Func<float, float, float, float, float, float, Ring> at = (y, z, rx, front, back, rise) =>
                Make(new O3(0f, y, z), X, new O3(0f, -rise, 1f), rx, front, back, N, w);
            var r = new List<Ring>
            {
                at(1.482f, -0.030f, 0.142f, 0.136f, 0.140f, 0.26f),
                at(1.456f, -0.052f, 0.176f, 0.128f, 0.170f, 0.20f),
                at(1.408f, -0.115f, 0.172f, 0.080f, 0.148f, 0.10f),
                at(1.345f, -0.150f, 0.152f, 0.060f, 0.124f, 0f),
                at(1.285f, -0.152f, 0.120f, 0.050f, 0.110f, 0f),
                at(1.238f, -0.150f, 0.078f, 0.040f, 0.082f, 0f),
                at(1.212f, -0.150f, 0.036f, 0.020f, 0.050f, 0f)
            };
            Loft(r, (k, i) => i == 17 || i == 18 ? Pale : Hide, false, true);   // the same pale strip as on the raised hood
            Lining(new[] { r[0], r[1], r[2] }, 0.08f);
            var edge = new O3[34];
            for (int i = 0; i < edge.Length; i++)
            {
                float q = i * (float)N / edge.Length; int k = (int)q;
                edge[i] = O3.Lerp(r[0].p[k], r[0].p[(k + 1) % N], q - k);
            }
            Fur(edge, r[0].mid, new O3(0f, 1f, 0.26f).Unit, 0.026f, 0.034f, new[] { -25f, 5f, 35f, 65f }, new[] { Ruff, Ruff2, Ruff, Ruff2 }, w);
            List<OTri> l = _t; _t = null;
            return l;
        }
    }
}
