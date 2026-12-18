using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The whale-rib lamp post (the user: "a simple lamp post from a whale rib; a bone with a rope hanging at its end, an
    //  oil lamp hung on it"; 4 lamps). Pure C#, no Unity; shares the rib profile (Wd / Th) with BeaconModel.
    //  Frame: the foot stands at x = z = 0, y = 0 (the placing code sinks it a little into the ice). The rib stands upright
    //  and bends towards +z (north = the water) like a fishing rod; four ropes hang from the bent upper part, long and short
    //  in turn, so the lanterns do not touch. Materials: bone, rope.
    // ==========================================================================================
    internal sealed class BonePostOptions
    {
        public int Seed = 3;
        public double Length = 6.8;                 // length of the rib's arc (m)
        public double Curv = 0.12;                  // curvature (1 / radius, per m)
        public double[] HookS = { 6.4 };          // arc length of the hook(s) (m)
        public double[] RopeLen = { 1.0 };        // rope below each hook to the lantern's top (m)
        public double Yaw = 90;                     // direction the rib bends to (degrees from +x towards +z): 90 = +z
    }

    internal sealed class BonePostInfo
    {
        public double TopY, TipReach, LowestLampTop;
        public List<V3> LampTop = new List<V3>();    // where each lantern's top (handle) hangs, model frame
        public V3 Side;                              // the lanterns' width direction
        public double BlockRadius = 1.5;
    }

    internal static class BonePostModel
    {
        const int Ring = 10, Seg = 30;

        public static List<BoatTri> Build(BonePostOptions o, out BonePostInfo info)
        {
            if (o == null) o = new BonePostOptions();
            info = new BonePostInfo();
            var m = new WhaleBoatModel.Mesh();
            double th = o.Yaw * Math.PI / 180;
            V3 radial = new V3(Math.Cos(th), 0, Math.Sin(th));
            V3 side = new V3(-Math.Sin(th), 0, Math.Cos(th));
            info.Side = side;
            double L = o.Length, K = o.Curv;

            // the rib: upright at the foot, bending more and more (constant curvature)
            Func<double, V3> pos = s => radial * ((1 - Math.Cos(K * s)) / K) + V3.Y * (Math.Sin(K * s) / K);
            Func<double, V3> tan = s => radial * Math.Sin(K * s) + V3.Y * Math.Cos(K * s);

            var rings = new V3[Seg + 1][]; var cen = new V3[Seg + 1]; var tg = new V3[Seg + 1];
            for (int k = 0; k <= Seg; k++)
            {
                double u = (double)k / Seg, s = u * L;
                V3 c = pos(s), t = tan(s), n = V3.Cross(side, t).Norm;
                double hw = BeaconModel.Wd(u) / 2, ht = BeaconModel.Th(u) / 2;
                rings[k] = new V3[Ring];
                for (int j = 0; j < Ring; j++)
                {
                    double a = 2 * Math.PI * j / Ring;
                    rings[k][j] = c + side * (hw * Math.Cos(a)) + n * (ht * Math.Sin(a));
                }
                cen[k] = c; tg[k] = t;
            }
            for (int k = 0; k < Seg; k++)
                for (int j = 0; j < Ring; j++)
                {
                    int j2 = (j + 1) % Ring;
                    V3 mid = (rings[k][j] + rings[k][j2] + rings[k + 1][j] + rings[k + 1][j2]) / 4 - (cen[k] + cen[k + 1]) / 2;
                    m.Quad("bone", rings[k][j], rings[k][j2], rings[k + 1][j2], rings[k + 1][j], mid);
                }
            for (int j = 0; j < Ring; j++)
            {
                int j2 = (j + 1) % Ring;
                m.Tri("bone", cen[0], rings[0][j], rings[0][j2], -tg[0]);
                m.Tri("bone", cen[Seg], rings[Seg][j], rings[Seg][j2], tg[Seg]);
            }
            V3 tip = pos(L);
            info.TopY = tip.y; info.TipReach = Math.Sqrt(tip.x * tip.x + tip.z * tip.z);

            // the four hooks: a rope wrap round the rib, a rope down to the lantern's top
            info.LowestLampTop = double.MaxValue;
            for (int i = 0; i < o.HookS.Length; i++)
            {
                double s = o.HookS[i], u = s / L;
                V3 c = pos(s), t = tan(s), n = V3.Cross(side, t).Norm;
                double hw = BeaconModel.Wd(u) / 2, ht = BeaconModel.Th(u) / 2;
                m.Box("rope", c, t, n, side, 0.05, ht + 0.02, hw + 0.02);                       // the wrap
                V3 hook = c - V3.Y * (ht + 0.02);
                V3 low = hook - V3.Y * o.RopeLen[i];
                m.Rod("rope", hook, low, 0.014, 0.014, 6);
                info.LampTop.Add(low);
                info.LowestLampTop = Math.Min(info.LowestLampTop, low.y);
            }
            return m.T;
        }
    }
}
