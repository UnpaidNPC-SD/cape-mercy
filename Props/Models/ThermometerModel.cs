using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // ==========================================================================================
    //  A simple mercury thermometer on a wooden back board, with a string to hang it on a lamp hook (docs/thermometer.md).
    //  Pure C#, no Unity: the game and the offline picture (tools\BuildingCheck "thermometer" -> rajzok\homero_*.png)
    //  use the same triangles.
    //  Frame: the origin is the top of the string's loop (the point that sits on the hook), y up, +z = the front.
    //  Unity is left-handed: whoever looks at the front has +x on the LEFT. Everything here is laid out in the viewer's
    //  "right" (vx) and turned into x = -vx by P(), so the numbers read correctly in the game; the picture mirrors x back.
    //  Celsius and Fahrenheit share one geometry: the scale's ends are the same two temperatures (-40 C = -40 F, 50 C = 122 F).
    // ==========================================================================================
    internal static class ThermometerModel
    {
        public const double MinC = -40, MaxC = 50;
        public const double FreezeC = -38.8;                       // mercury freezes: the column goes no lower
        public const double BoardW = 0.080, BoardH = 0.240, BoardT = 0.012;
        public const double BoardTop = -0.048;                     // below the loop
        private const double LowY = BoardTop - 0.188, HighY = BoardTop - 0.046;   // the scale's ends
        private const double BulbY = BoardTop - 0.211, BulbR = 0.0055;
        private const double TubeTop = BoardTop - 0.034, TubeR = 0.0032, ColumnR = 0.0019;
        private const double TubeVx = -0.013;
        private const double Face = BoardT / 2, Plate = Face + 0.0015, Paint = Plate + 0.0007, TubeZ = Plate + 0.0042;

        public const double StringR = 0.0011, ArcR = 0.013;
        public const double BoardBottomY = BoardTop - BoardH;
        public static double BoardBottom { get { return BoardBottomY; } }

        /// <summary>The height of the top of the mercury at this temperature (stops at the scale's ends and at the freezing point).</summary>
        public static double ColumnTop(double tempC)
        {
            double t = Math.Max(FreezeC, Math.Min(MaxC, tempC));
            return LowY + (HighY - LowY) * (t - MinC) / (MaxC - MinC);
        }

        /// <summary>Everything. The "mercury" corners higher than ColumnFoot are the column's top: the game moves only those.</summary>
        public const double ColumnFoot = LowY - 0.002;

        public static bool Look(string mat, out string hex, out float metal, out float gloss)
        {
            metal = 0f; gloss = 0.2f;
            switch (mat)
            {
                case "enamel": hex = "#e9e2cc"; gloss = 0.35f; return true;
                case "ink": hex = "#1d1a17"; gloss = 0.1f; return true;
                case "inkred": hex = "#a3261d"; gloss = 0.1f; return true;
                case "mercury": hex = "#5d666e"; metal = 0.6f; gloss = 0.8f; return true;
                case "string": hex = "#b79c6c"; gloss = 0.05f; return true;
            }
            hex = null;
            return false;
        }

        public static List<BoatTri> Build(bool fahrenheit, double tempC)
        {
            var m = new WhaleBoatModel.Mesh();
            Board(m, "timber", BoardW / 2, BoardTop, BoardBottom, 0.014, -Face, Face);
            Board(m, "enamel", 0.030, BoardTop - 0.024, BoardBottom + 0.012, 0.004, Face - 0.001, Plate);
            foreach (int s in new[] { -1, 1 })                                                   // four brass pins
                foreach (double y in new[] { BoardTop - 0.029, BoardBottom + 0.017 })
                    m.Rod("brass", P(s * 0.0255, y, Plate - 0.001), P(s * 0.0255, y, Plate + 0.0012), 0.0016, 0.0012, 8);

            Scale(m, fahrenheit);

            // the tube with its bulb, held by two brass straps
            m.Rod("mercury", P(TubeVx, BulbY, TubeZ), P(TubeVx, ColumnTop(tempC), TubeZ), ColumnR, ColumnR, 8);
            Ball(m, "mercury", P(TubeVx, BulbY, TubeZ), BulbR * 0.84);
            m.Rod("glass", P(TubeVx, BulbY + BulbR * 0.7, TubeZ), P(TubeVx, TubeTop, TubeZ), TubeR, TubeR, 12);
            Ball(m, "glass", P(TubeVx, BulbY, TubeZ), BulbR);
            foreach (double y in new[] { TubeTop - 0.005, LowY - 0.007 })
            {
                double front = TubeZ + TubeR + 0.0004;
                m.Box("brass", P(TubeVx, y, (Plate + front) / 2), V3.X, V3.Y, V3.Z, TubeR + 0.0008, 0.0014, (front - Plate) / 2);
                m.Box("brass", P(TubeVx, y, Plate + 0.0003), V3.X, V3.Y, V3.Z, TubeR + 0.0040, 0.0014, 0.0005);
            }

            // the string: out of two holes, up and in an arc over the hook's rod (about 2 cm thick: the string must go round it, not through it)
            const double r = StringR, ar = ArcR;
            foreach (int s in new[] { -1, 1 })
            {
                V3 hole = P(s * 0.024, BoardTop - 0.012, Face);
                m.Rod("ink", hole - V3.Z * 0.001, hole + V3.Z * 0.0003, 0.0026, 0.0026, 10);
                Ball(m, "string", hole + V3.Z * 0.0008, 0.0021);
                V3 edge = P(s * 0.022, BoardTop + r * 0.5, Face + r);   // over the front edge of the board
                m.Rod("string", hole + V3.Z * 0.001, edge, r, r, 6);
                m.Rod("string", edge, P(s * ar, -r - ar, 0), r, r, 6);
            }
            const int n = 12;
            for (int i = 0; i < n; i++) m.Rod("string", Arc(i, n), Arc(i + 1, n), r, r, 6);
            return m.T;
        }

        // ---------------------------------------------------------------- parts

        private static V3 P(double vx, double y, double z) { return new V3(-vx, y, z); }

        // half a circle over the hook, its top at y 0 (the rope's middle a rope radius lower)
        private static V3 Arc(int i, int n)
        {
            double a = Math.PI * i / n;
            return new V3(ArcR * Math.Cos(a), -StringR - ArcR + ArcR * Math.Sin(a), 0);
        }

        // a slab with cut corners, lying in the x-y plane between z0 and z1
        private static void Board(WhaleBoatModel.Mesh m, string mat, double hw, double top, double bottom, double cut, double z0, double z1)
        {
            var c = new[]
            {
                new[] { hw - cut, top }, new[] { hw, top - cut }, new[] { hw, bottom + cut * 0.4 }, new[] { hw - cut * 0.4, bottom },
                new[] { -hw + cut * 0.4, bottom }, new[] { -hw, bottom + cut * 0.4 }, new[] { -hw, top - cut }, new[] { -hw + cut, top },
            };
            double my = (top + bottom) / 2;
            for (int i = 0; i < c.Length; i++)
            {
                double[] a = c[i], b = c[(i + 1) % c.Length];
                V3 a0 = new V3(a[0], a[1], z0), a1 = new V3(a[0], a[1], z1), b0 = new V3(b[0], b[1], z0), b1 = new V3(b[0], b[1], z1);
                m.Quad(mat, a0, b0, b1, a1, new V3((a[0] + b[0]) / 2, (a[1] + b[1]) / 2 - my, 0));
                m.Tri(mat, new V3(0, my, z1), a1, b1, V3.Z);
                m.Tri(mat, new V3(0, my, z0), a0, b0, -V3.Z);
            }
        }

        private static void Ball(WhaleBoatModel.Mesh m, string mat, V3 c, double r)
        {
            const int sides = 12, rings = 6;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    V3 a = Dir(i, j, sides, rings), b = Dir(i + 1, j, sides, rings), d = Dir(i, j + 1, sides, rings), e = Dir(i + 1, j + 1, sides, rings);
                    V3 o = a + b + d + e;
                    m.Tri(mat, c + a * r, c + b * r, c + e * r, o);
                    m.Tri(mat, c + a * r, c + e * r, c + d * r, o);
                }
        }

        private static V3 Dir(int i, int j, int sides, int rings)
        {
            double t = 2 * Math.PI * i / sides, f = Math.PI * j / rings;
            return new V3(Math.Sin(f) * Math.Cos(t), Math.Cos(f), Math.Sin(f) * Math.Sin(t));
        }

        // ---------------------------------------------------------------- the painted scale (flat strokes just over the plate)

        private static void Scale(WhaleBoatModel.Mesh m, bool f)
        {
            int lo = -40, hi = f ? 120 : 50, step = f ? 5 : 2, longStep = 10, numberStep = f ? 20 : 10;
            double left = TubeVx + 0.0048;
            for (int v = lo; v <= hi; v++)
            {
                bool big = v % longStep == 0;
                if (!big && v % step != 0) continue;
                double y = ColumnY(v, f);
                Stroke(m, "ink", left, y, left + (big ? 0.0085 : 0.0050), y, big ? 0.0008 : 0.0005);
                if (v % numberStep == 0) Text(m, v.ToString(System.Globalization.CultureInfo.InvariantCulture), 0.0265, y, 0.0088);
            }
            // the freezing point of water in red
            double z = ColumnY(f ? 32 : 0, f);
            Stroke(m, "inkred", TubeVx - 0.0125, z, TubeVx - 0.0048, z, 0.0012);

            // the unit at the top: a small ring and the letter
            double uy = BoardTop - 0.0335;
            Text(m, f ? "F" : "C", 0.0125, uy, 0.0105);
            for (int i = 0; i < 10; i++)
            {
                double a = 2 * Math.PI * i / 10, b = 2 * Math.PI * (i + 1) / 10;
                Stroke(m, "ink", 0.0036 + 0.0014 * Math.Cos(a), uy + 0.0038 + 0.0014 * Math.Sin(a), 0.0036 + 0.0014 * Math.Cos(b), uy + 0.0038 + 0.0014 * Math.Sin(b), 0.0007);
            }
        }

        private static double ColumnY(double v, bool f)
        {
            double c = f ? (v - 32) / 1.8 : v;
            return LowY + (HighY - LowY) * (c - MinC) / (MaxC - MinC);
        }

        private static void Stroke(WhaleBoatModel.Mesh m, string mat, double x0, double y0, double x1, double y1, double w)
        {
            double dx = x1 - x0, dy = y1 - y0, l = Math.Sqrt(dx * dx + dy * dy);
            if (l < 1e-9) return;
            dx *= w / 2 / l; dy *= w / 2 / l;
            // the ends reach a little over, so the corners of a letter close
            x0 -= dx * 0.6; y0 -= dy * 0.6; x1 += dx * 0.6; y1 += dy * 0.6;
            m.Quad(mat, P(x0 - dy, y0 + dx, Paint), P(x1 - dy, y1 + dx, Paint), P(x1 + dy, y1 - dx, Paint), P(x0 + dy, y0 - dx, Paint), V3.Z);
        }

        // right-aligned at vx = right, its middle at y, letters h high
        private static void Text(WhaleBoatModel.Mesh m, string s, double right, double y, double h)
        {
            double w = h * 0.54, pitch = h * 0.76, x = right - w;
            for (int i = s.Length - 1; i >= 0; i--, x -= pitch)
                foreach (double[] g in Glyph(s[i]))
                    for (int k = 0; k + 3 < g.Length; k += 2)
                        Stroke(m, "ink", x + g[k] * w, y + (g[k + 1] - 0.5) * h, x + g[k + 2] * w, y + (g[k + 3] - 0.5) * h, h * 0.13);
        }

        // lines through x, y pairs in a unit box
        private static double[][] Glyph(char c)
        {
            switch (c)
            {
                case '0': return L(new[] { .5, 1, .85, .9, 1, .7, 1, .3, .85, .1, .5, 0, .15, .1, 0, .3, 0, .7, .15, .9, .5, 1 });
                case '1': return L(new[] { .15, .78, .55, 1, .55, 0 });
                case '2': return L(new[] { 0, .75, .15, .93, .5, 1, .85, .93, 1, .73, .9, .52, 0, 0, 1, 0 });
                case '3': return L(new[] { 0, .85, .25, .98, .6, 1, .92, .88, .95, .7, .8, .56, .4, .53 }, new[] { .8, .53, 1, .35, .97, .15, .7, .01, .3, .01, 0, .15 });
                case '4': return L(new[] { .75, 0, .75, 1, 0, .3, 1, .3 });
                case '5': return L(new[] { .92, 1, .12, 1, .06, .55, .45, .63, .85, .53, 1, .32, .9, .1, .5, 0, .15, .03, 0, .13 });
                case '6': return L(new[] { .85, .97, .5, .95, .15, .7, 0, .35, .12, .08, .5, 0, .88, .08, 1, .3, .88, .52, .5, .6, .12, .5, .02, .35 });
                case '8': return L(new[] { .5, .54, .12, .66, .08, .85, .3, .99, .7, .99, .92, .85, .88, .66, .5, .54, .08, .4, 0, .2, .2, .02, .5, 0, .8, .02, 1, .2, .92, .4, .5, .54 });
                case '-': return L(new[] { .1, .5, .9, .5 });
                case 'C': return L(new[] { 1, .8, .8, .96, .5, 1, .18, .9, 0, .65, 0, .35, .18, .1, .5, 0, .8, .04, 1, .2 });
                case 'F': return L(new[] { .05, 0, .05, 1, 1, 1 }, new[] { .05, .53, .8, .53 });
            }
            throw new ArgumentException("thermometer: no glyph for '" + c + "'");
        }

        private static double[][] L(params double[][] lines) { return lines; }
    }
}
