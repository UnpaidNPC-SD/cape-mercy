using System;
using System.Collections.Generic;
using R = LampOilIsland.BuildingRules;
using K = LampOilIsland.BuildingKit;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The whale station, rule-based (the user: "only planks, if no better idea"): an outdoor flensing deck of
    //  planks on beams and piles on the bay's western shore, a slipway from its water edge down into the sea
    //  (whales were hauled up on it) with cleats for footing and curbs along both sides, and a whale-jaw arch over
    //  the slipway's head. House frame: x = towards the water (the slipway), z = across; the game turns it with
    //  yaw = SlipwayBearing - 90 (like the boathouse).
    //  The ground (map, 12-12): it falls ~0.1 m per m towards the water, the shore line at x ~9.5, sea floor
    //  -6 m at the slipway's end. The site under the deck is lowered (never raised) so the deck keeps its clearance.
    //  Fittings (capstan, rope, flensing-spade rack, barrels, a lamp post): later, with [Buildings] Furniture.
    //  Pure C#: the game (TradeHouse.Harbour.cs) and tools\BuildingCheck build it the same way.
    // ==========================================================================================
    internal static class WhaleStationPlan
    {
        public const double DL = 10, DW = 9;                    // the deck: along x, across z
        public const double SlipW = 7, SlipDeg = 13, SlipEnd = 22.5, SlipT = 0.14;
        public const double ArchX = 4.5, ArchSpan = 2.9, ArchH = 5.6, BoneT = 0.3;   // bone thickness along x
        public const double CleatStep = 1.0;

        public const double SiteX0 = -DL / 2 - 0.5, SiteX1 = DL / 2 + 0.5;
        public const double SiteZ0 = -DW / 2 - 0.5, SiteZ1 = DW / 2 + 0.5;

        // the slipway's upper surface (house y) at x
        public static double SlipTop(double x) { return -(x - DL / 2) * Math.Tan(SlipDeg * Math.PI / 180); }

        public static Model Build(double x, double z, double yaw, double floorY, Func<double, double, double> ground)
        {
            var m = new Model { Name = "Cape Mercy whale station", X = x, Z = z, Yaw = yaw, FloorY = floorY, Ground = ground };
            m.OnGrid("deck length", DL); m.OnGrid("deck width", DW); m.OnGrid("slipway width", SlipW);
            m.OnGrid("slipway end", SlipEnd); m.OnGrid("cleat spacing", CleatStep);
            double hx = DL / 2, hz = DW / 2, y0 = -R.FloorT, bw = R.BeamW, bh = R.BeamH;
            double rad = SlipDeg * Math.PI / 180, cos = Math.Cos(rad), sin = Math.Sin(rad);

            // ---- the deck: planks on four beams along x, each beam on four piles
            m.Add(Part.Box("flensing deck", PartKind.Deck, "deck", true, -hx, hx, y0, 0, -hz, hz));
            foreach (double bz in new[] { -hz + bw / 2, -1.5, 1.5, hz - bw / 2 })
            {
                string bn = "deck beam " + bz.ToString("F2");
                m.Add(Part.Box(bn, PartKind.Beam, "timber", false, -hx, hx, y0 - bh, y0, bz - bw / 2, bz + bw / 2));
                foreach (double px in new[] { -hx + bw / 2, -1.5, 1.5, hx - bw / 2 })
                    BoathousePlan.Pile(m, bn + " pile " + px.ToString("F2"), px - bw / 2, px + bw / 2, bz - bw / 2, bz + bw / 2, y0 - bh);
            }

            // ---- the slipway from the deck's water edge down into the sea, on piles
            V3 down = new V3(cos, -sin, 0), up = new V3(sin, cos, 0), head = new V3(hx, 0, 0);
            double slipLen = (SlipEnd - hx) / cos, sw = SlipW / 2;
            m.Add(Part.FrameBox("slipway", PartKind.Jetty, "deck", true, head, V3.Z, up, down, -sw, sw, -SlipT, 0, 0, slipLen));
            for (double px = hx + 1.5; px < SlipEnd - 0.5; px += 2.5)
                foreach (double pz in new[] { -sw + 0.5, 0.0, sw - 0.5 })
                    BoathousePlan.Pile(m, "slipway pile " + px.ToString("F1") + " " + pz.ToString("F1"), px - bw / 2, px + bw / 2, pz - bw / 2, pz + bw / 2,
                                       SlipTop(px) - SlipT / cos);
            // curbs along both edges, cleats across for footing (between the curbs)
            const double CurbW = 0.2, CurbH = 0.2, CleatH = 0.08, CleatW = 0.1;
            for (int s = -1; s <= 1; s += 2)
                m.Add(Part.FrameBox("slipway curb " + (s > 0 ? "north" : "south"), PartKind.Trim, "timber", false, head, V3.Z, up, down,
                                    s > 0 ? sw - CurbW : -sw, s > 0 ? sw : -sw + CurbW, 0, CurbH, 0, slipLen));
            int nc = 0;
            for (double u = CleatStep / 2; u + CleatW < slipLen - 0.2; u += CleatStep)
                m.Add(Part.FrameBox("slipway cleat " + (++nc), PartKind.Trim, "timber", false, head, V3.Z, up, down,
                                    -sw + CurbW, sw - CurbW, 0, CleatH, u, u + CleatW));

            // ---- the whale-jaw arch over the slipway's head: two jaw bones (quarter ellipses) meeting at the top
            const int Seg = 10;
            for (int s = -1; s <= 1; s += 2)
            {
                string bn = "jaw bone " + (s > 0 ? "north" : "south");
                double[] pin = null, pout = null;
                for (int k = 0; k <= Seg; k++)
                {
                    double t = k / (double)Seg, a = t * Math.PI / 2;
                    double cz = s * ArchSpan * Math.Cos(a), cy = ArchH * Math.Sin(a);
                    double tz = -s * ArchSpan * Math.Sin(a), ty = ArchH * Math.Cos(a);      // tangent
                    double tl = Math.Sqrt(tz * tz + ty * ty);
                    double nz = ty / tl * s, ny = -tz / tl * s;                              // normal, outwards (away from the arch's middle)
                    double w = 0.34 + (0.18 - 0.34) * t;
                    double[] qi = { cz - nz * w / 2, cy - ny * w / 2 }, qo = { cz + nz * w / 2, cy + ny * w / 2 };
                    if (pin != null)
                        m.Add(Part.Prism(bn + " " + k, PartKind.Post, "bone", true, new V3(ArchX, 0, 0), V3.Z, V3.Y,
                                         new[] { pin[0], pin[1], pout[0], pout[1], qo[0], qo[1], qi[0], qi[1] }, V3.X, -BoneT / 2, BoneT / 2));
                    pin = qi; pout = qo;
                }
            }

            // ---- the way down from the deck's back edge to the (lowered) land behind it
            K.Steps(m, "back steps", new V3(-hx, 0, 0), -V3.X, 3.0);
            m.OnGrid("steps width", 3.0);

            m.Notes.Add("deck " + DL.ToString("F0") + " x " + DW.ToString("F0") + " m at " + floorY.ToString("F2") + " m; slipway " + SlipDeg.ToString("F0")
                        + " deg, its end " + (SlipTop(SlipEnd) + floorY).ToString("F2") + " m over the sea; " + nc + " cleats; arch " + ArchH.ToString("F1") + " m");
            return m;
        }
    }
}
