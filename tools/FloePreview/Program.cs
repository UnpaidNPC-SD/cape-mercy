using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace LampOilIsland
{
    // Offline preview of the outer ice floe field (see FloePreview.csproj). North is up.
    //   top left : the OLD layout (as IceFloes.cs placed it before), 10 km x 10 km
    //   top right: the NEW layout, coloured by kind: white = large smooth, yellow = broken, red = ridged;
    //              the boxes are the zooms below
    //   bottom   : zooms in natural colours (1 km each): north-west, south, far east; last: one ridged floe close up (200 m)
    internal static class Program
    {
        const float SheetR = 1260f;
        static float InnerEdgeR(float x, float z) { return SheetR * (0.9f + 0.2f * FloeLayout.Fbm(x / 700f + 3f, z / 700f - 8f)); }
        static float ChannelCenter(float z)
        {
            float t = Math.Max(0f, z - 110f);
            float bend = 20f * (float)Math.Sin(t / 140f) + 11f * (float)Math.Sin(t / 63f + 1.3f) - 11f * (float)Math.Sin(1.3f);
            return -120f + bend * FloeLayout.Clamp01(t / 120f);
        }

        static int W, Hh; static byte[] img;

        static int Main(string[] args)
        {
            string dir = Directory.GetCurrentDirectory();
            var p = new FloeParams { InnerEdgeR = InnerEdgeR, ChannelCenter = ChannelCenter };
            string suffix = "";
            for (int a = 0; a < args.Length; a++)
            {
                Func<float> F = () => float.Parse(args[++a], System.Globalization.CultureInfo.InvariantCulture);
                if (args[a] == "extent") p.Extent = F();
                else if (args[a] == "density") p.Density = F();
                else if (args[a] == "size") p.SizeScale = F();
                else if (args[a] == "leads") p.Leads = F();
                else if (args[a] == "seed") { p.Seed = uint.Parse(args[++a], System.Globalization.CultureInfo.InvariantCulture); suffix += "_seed" + p.Seed; }
                else if (args[a] == "step")
                {
                    // the game's seasonal steps (IceFloes.ParamsFor): 0 = summer (2700 m, density x0.5) .. 4 = winter (5000 m)
                    int st = Math.Max(0, Math.Min(4, int.Parse(args[++a], System.Globalization.CultureInfo.InvariantCulture)));
                    float t = st / 4f, radius = 2700f + (p.OuterR - 2700f) * t;
                    p.Extent = (radius - SheetR) / (p.OuterR - SheetR);
                    p.Density *= 0.5f + 0.5f * t;
                    suffix += "_step" + st;
                }
                else if (args[a] != "debug") dir = args[a];
            }
            if (!Directory.Exists(Path.Combine(dir, "rajzok"))) { Console.WriteLine("run it from the project folder (rajzok not found)"); return 2; }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            string stats;
            List<FloeSpot> floes = FloeLayout.Place(p, out stats);
            long placeMs = sw.ElapsedMilliseconds;
            Console.WriteLine("NEW: " + stats + " (" + placeMs + " ms)");
            List<float[]> old = OldPlace(5000f, 1f);
            double oldA = 0; foreach (float[] f in old) oldA += Math.PI * f[2] * f[2];
            Console.WriteLine("OLD: " + old.Count + " floes, ice area " + (oldA / 1e6).ToString("F1") + " km2");

            // mesh cost like the game: 600 m chunks
            sw.Restart();
            var chunks = new Dictionary<long, List<FloeSpot>>();
            foreach (FloeSpot f in floes)
            {
                long key = ((long)(int)Math.Floor(f.x / 600f) << 32) ^ (uint)(int)Math.Floor(f.z / 600f);
                List<FloeSpot> l; if (!chunks.TryGetValue(key, out l)) { l = new List<FloeSpot>(); chunks[key] = l; } l.Add(f);
            }
            long rv = 0, rt = 0, cvv = 0, ctt = 0; int maxV = 0;
            foreach (var kv in chunks)
            {
                var b = new FloeMeshBuf();
                var o = new FV3(kv.Value[0].x, 0f, kv.Value[0].z);
                foreach (FloeSpot f in kv.Value) FloeLayout.AddFloe(b, f, o, 2.8f);
                rv += b.v.Count; rt += (b.top.Count + b.side.Count) / 3; cvv += b.cv.Count; ctt += b.ct.Count / 3;
                maxV = Math.Max(maxV, b.v.Count);
            }
            Console.WriteLine("meshes: " + chunks.Count + " chunks, render " + rv + " vertices / " + rt + " triangles, collider "
                + cvv + " vertices / " + ctt + " triangles, biggest chunk " + maxV + " vertices (" + sw.ElapsedMilliseconds + " ms)");
            Console.WriteLine("OLD meshes (estimate): about " + OldVerts(old) + " vertices");
            long[] kv2 = new long[3], kc2 = new long[3];
            int noBottom = 0, emptyFloes = 0;
            foreach (FloeSpot f in floes)
            {
                var b = new FloeMeshBuf(); FloeLayout.AddFloe(b, f, new FV3(0f, 0f, 0f), 2.8f); kv2[(int)f.kind] += b.v.Count; kc2[(int)f.kind] += b.cv.Count;
                // BOTTOM CHECK: every floe needs downward-facing ice triangles (seen from underwater it must not be see-through)
                float down = 0f;
                for (int t = 0; t < b.side.Count; t += 3)
                {
                    FV3 A = b.v[b.side[t]]; FV3 n = FV3.Cross(b.v[b.side[t + 1]] - A, b.v[b.side[t + 2]] - A);
                    if (n.Length > 1e-6f && n.Normalized.y < -0.9f) down += n.Length * 0.5f;
                }
                if (down < 1f && b.top.Count == 0) { emptyFloes++; continue; }  // empty floe (all plates too small): nothing drawn at all, harmless
                if (down < 1f) { noBottom++; if (noBottom < 4) Console.WriteLine("  NO BOTTOM: kind " + f.kind + " r " + f.r.ToString("F1") + " at " + f.x.ToString("F0") + "," + f.z.ToString("F0")); }
            }
            Console.WriteLine("floes with no geometry at all (all plates too small, nothing drawn): " + emptyFloes); Console.WriteLine(noBottom == 0 ? "bottom check: all floes have a bottom - OK" : "FAULT: " + noBottom + " floes have no bottom");
            Console.WriteLine("render vertices by kind: large " + kv2[0] + ", broken " + kv2[1] + ", ridged " + kv2[2] + "; collider: " + kc2[0] + ", " + kc2[1] + ", " + kc2[2]);

            W = 2000; Hh = 1510;
            img = new byte[W * Hh * 3];
            for (int q = 0; q < img.Length; q++) img[q] = 30;

            // zoom windows: centre x, z, size
            float[][] zooms =
            {
                Polar(295f, 2000f, 1000f), Polar(165f, 1900f, 1000f), Polar(80f, 3800f, 1000f), null,
            };
            // close-up: a big ridged floe near the NW window
            FloeSpot best = null; float bd = 1e9f;
            foreach (FloeSpot f in floes)
                if (f.kind == FloeKind.Ridged && f.r > 22f)
                {
                    float d = (f.x - zooms[0][0]) * (f.x - zooms[0][0]) + (f.z - zooms[0][1]) * (f.z - zooms[0][1]);
                    if (d < bd) { bd = d; best = f; }
                }
            if (best != null) zooms[3] = new[] { best.x, best.z, 110f };
            if (best != null && Array.IndexOf(args, "debug") >= 0)
            {
                var b = new FloeMeshBuf(); FloeLayout.AddFloe(b, best, new FV3(0f, 0f, 0f), 2.8f);
                Console.WriteLine("close-up floe r " + best.r.ToString("F1") + " rough " + best.rough.ToString("F2") + " top tris " + b.top.Count / 3);
                for (int t = 0; t < b.top.Count; t += 3)
                {
                    FV3 A = b.v[b.top[t]], B = b.v[b.top[t + 1]], C = b.v[b.top[t + 2]];
                    FV3 n = FV3.Cross(B - A, C - A).Normalized;
                    Console.WriteLine("  y " + A.y.ToString("F2") + " " + B.y.ToString("F2") + " " + C.y.ToString("F2") + " n " + n.x.ToString("F2") + "," + n.y.ToString("F2") + "," + n.z.ToString("F2"));
                }
            }

            RenderOld(old, 0, 0, 1000, 10000f);
            RenderNew(floes, 0f, 0f, 10000f, 1000, 1000, 0, true);
            foreach (float[] zz in zooms) if (zz != null) Box(1000, 0, 1000, 10000f, zz[0], zz[1], zz[2]);
            for (int i = 0; i < 4; i++)
                if (zooms[i] != null) { Oblique = i == 3; RenderNew(floes, zooms[i][0], zooms[i][1], zooms[i][2], 497, i * 501, 1012, false); }

            string png = Path.Combine(dir, "rajzok", "jegtablak" + suffix + ".png");
            File.WriteAllBytes(png, Png(img, W, Hh));
            Console.WriteLine("picture: " + png);
            return 0;
        }

        static string P(FV3 v) { return "(" + v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2") + ")"; }
        static float PolyArea(List<FV2> p) { float a = 0f; for (int i = 0; i < p.Count; i++) { FV2 u = p[i], w = p[(i + 1) % p.Count]; a += u.x * w.z - w.x * u.z; } return a * 0.5f; }

        static float[] Polar(float bearingDeg, float d, float size)
        {
            float a = bearingDeg * (float)Math.PI / 180f;
            return new[] { (float)Math.Sin(a) * d, (float)Math.Cos(a) * d, size };
        }

        // ---------------------------------------------------------------- drawing

        static void Px(int x, int y, float r, float g, float b)
        {
            if (x < 0 || y < 0 || x >= W || y >= Hh) return;
            int k = (y * W + x) * 3;
            img[k] = (byte)(255 * FloeLayout.Clamp01(r)); img[k + 1] = (byte)(255 * FloeLayout.Clamp01(g)); img[k + 2] = (byte)(255 * FloeLayout.Clamp01(b));
        }

        static void Background(float cx, float cz, float size, int pw, int ox, int oy)
        {
            if (Oblique)
            {
                for (int y = 0; y < pw; y++) for (int x = 0; x < pw; x++) Px(ox + x, oy + y, 0.09f, 0.17f, 0.26f);
                return;
            }
            float s = size / pw;
            for (int y = 0; y < pw; y++)
                for (int x = 0; x < pw; x++)
                {
                    float wx = cx - size / 2 + (x + 0.5f) * s, wz = cz + size / 2 - (y + 0.5f) * s;
                    float d = (float)Math.Sqrt(wx * wx + wz * wz);
                    if (d < 480f) Px(ox + x, oy + y, 0.45f, 0.43f, 0.40f);
                    else if (d < InnerEdgeR(wx, wz) && !(wz > 110f && Math.Abs(wx - ChannelCenter(wz)) < 12.5f)) Px(ox + x, oy + y, 0.78f, 0.82f, 0.88f);
                    else Px(ox + x, oy + y, 0.09f, 0.17f, 0.26f);
                }
        }

        static void Box(int ox, int oy, int pw, float size, float cx, float cz, float bs)
        {
            float s = pw / size;
            int x0 = ox + (int)((cx - bs / 2 + size / 2) * s), x1 = ox + (int)((cx + bs / 2 + size / 2) * s);
            int y0 = oy + (int)((size / 2 - (cz + bs / 2)) * s), y1 = oy + (int)((size / 2 - (cz - bs / 2)) * s);
            for (int x = x0; x <= x1; x++) { Px(x, y0, 0.2f, 1f, 0.3f); Px(x, y1, 0.2f, 1f, 0.3f); }
            for (int y = y0; y <= y1; y++) { Px(x0, y, 0.2f, 1f, 0.3f); Px(x1, y, 0.2f, 1f, 0.3f); }
        }

        // the last panel: seen from the south, 35 degrees down (to show the heights)
        static bool Oblique;
        static readonly float El = 35f * (float)Math.PI / 180f;
        static FV3 Proj(FV3 v, float cx, float cz)
        {
            if (!Oblique) return new FV3(v.x, v.y, v.z);
            float rx = v.x - cx, ry = v.y, rz = v.z - cz;
            float up = ry * (float)Math.Cos(El) + rz * (float)Math.Sin(El);       // screen up
            float depth = -ry * (float)Math.Sin(El) + rz * (float)Math.Cos(El);  // further = bigger
            return new FV3(cx + rx, -depth, cz + up);                             // y = -depth: nearer wins in the z buffer
        }

        static readonly FV3 Light = new FV3(-0.45f, 0.55f, -0.70f).Normalized;

        static void RenderNew(List<FloeSpot> floes, float cx, float cz, float size, int pw, int ox, int oy, bool byKind)
        {
            Background(cx, cz, size, pw, ox, oy);
            var zb = new float[pw * pw];
            for (int i = 0; i < zb.Length; i++) zb[i] = -1e9f;
            float s = pw / size;
            int bad = 0;
            foreach (FloeSpot f in floes)
            {
                float e = f.r * 1.25f + 6f;
                if (f.x + e < cx - size / 2 || f.x - e > cx + size / 2 || f.z + e < cz - size / 2 || f.z - e > cz + size / 2) continue;
                var b = new FloeMeshBuf();
                FloeLayout.AddFloe(b, f, new FV3(0f, 0f, 0f), 2.8f);
                float[] kc = f.kind == FloeKind.Large ? new[] { 0.90f, 0.94f, 1.0f } : f.kind == FloeKind.Broken ? new[] { 1.0f, 0.85f, 0.40f } : new[] { 1.0f, 0.42f, 0.36f };
                for (int sub = 0; sub < 2; sub++)
                {
                    List<int> tl = sub == 0 ? b.top : b.side;
                    float[] col = byKind ? kc : sub == 0 ? new[] { 0.93f, 0.95f, 0.98f } : new[] { 0.52f, 0.70f, 0.82f };
                    for (int t = 0; t < tl.Count; t += 3)
                    {
                        FV3 A = b.v[tl[t]], B = b.v[tl[t + 1]], C = b.v[tl[t + 2]];
                        FV3 n = FV3.Cross(B - A, C - A);
                        FV3 toCam = Oblique ? new FV3(0f, (float)Math.Sin(El), -(float)Math.Cos(El)) : new FV3(0f, 1f, 0f);
                        if (FV3.Dot(n, toCam) <= 0f) continue;  // faces away from the camera (Unity draws only the front)
                        n = n.Normalized;
                        float sh = FloeLayout.Clamp(0.3f + 0.7f * FV3.Dot(n, Light) / Light.y, 0.3f, 1.1f);
                        Tri(zb, pw, ox, oy, cx, cz, size, s, Proj(A, cx, cz), Proj(B, cx, cz), Proj(C, cx, cz), col[0] * sh, col[1] * sh, col[2] * sh);
                    }
                    // winding check: an upward top face must be front-facing
                    if (sub == 0) for (int t = 0; t < tl.Count; t += 3) { FV3 A = b.v[tl[t]]; FV3 n = FV3.Cross(b.v[tl[t + 1]] - A, b.v[tl[t + 2]] - A); if (n.y < -1e-4f && n.Normalized.y < -0.5f) { bad++; if (bad == 1) { Console.WriteLine("  tri " + t + " of " + tl.Count + ": " + P(A) + " " + P(b.v[tl[t + 1]]) + " " + P(b.v[tl[t + 2]]) + " idx " + tl[t] + "," + tl[t+1] + "," + tl[t+2] + " vcount " + b.v.Count); foreach (var q in f.poly) Console.Write(" (" + q.x.ToString("F1") + "," + q.z.ToString("F1") + ")"); Console.WriteLine(); } if (bad < 4) Console.WriteLine("  down: kind " + f.kind + " polyArea " + PolyArea(f.poly).ToString("F1") + " n " + f.poly.Count + " r " + f.r.ToString("F1") + " at " + f.x.ToString("F0") + "," + f.z.ToString("F0")); } }
                }
            }
            if (bad > 0) Console.WriteLine("WARNING: " + bad + " snow triangles face downwards");
        }

        static void Tri(float[] zb, int pw, int ox, int oy, float cx, float cz, float size, float s, FV3 A, FV3 B, FV3 C, float r, float g, float bl)
        {
            float ax = (A.x - cx + size / 2) * s, ay = (cz + size / 2 - A.z) * s;
            float bx = (B.x - cx + size / 2) * s, by = (cz + size / 2 - B.z) * s;
            float qx = (C.x - cx + size / 2) * s, qy = (cz + size / 2 - C.z) * s;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, qx)))), x1 = Math.Min(pw - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, qx))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, qy)))), y1 = Math.Min(pw - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, qy))));
            float area = (bx - ax) * (qy - ay) - (by - ay) * (qx - ax);
            if (Math.Abs(area) < 1e-9f) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((bx - px) * (qy - py) - (by - py) * (qx - px)) / area;
                    float w1 = ((qx - px) * (ay - py) - (qy - py) * (ax - px)) / area;
                    float w2 = 1f - w0 - w1;
                    if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
                    float h = w0 * A.y + w1 * B.y + w2 * C.y;
                    int k = y * pw + x;
                    if (h <= zb[k]) continue;
                    zb[k] = h;
                    Px(ox + x, oy + y, r, g, bl);
                }
        }

        // ---------------------------------------------------------------- the old layout (IceFloes.Place before the rework)

        static List<float[]> OldPlace(float outerR, float density)
        {
            const float Cell = 80f;
            var list = new List<float[]>();
            var grid = new Dictionary<long, List<float[]>>();
            int nc = (int)Math.Ceiling(outerR / Cell);
            Func<int, int, float> H = FloeLayout.H;
            for (int cj = -nc; cj <= nc; cj++)
                for (int ci = -nc; ci <= nc; ci++)
                    for (int k = 0; k < 2; k++)
                    {
                        float rx = H(ci * 7 + k * 31 + 1000, cj * 13 - k * 17 + 2000);
                        float rz = H(ci * 11 - k * 23 + 3000, cj * 5 + k * 29 + 4000);
                        float rp = H(ci * 3 + k * 41 + 5000, cj * 17 - k * 7 + 6000);
                        float rs = H(ci * 19 + k * 3 + 7000, cj * 2 + k * 11 + 8000);
                        float x = (ci + rx) * Cell, z = (cj + rz) * Cell;
                        float d = (float)Math.Sqrt(x * x + z * z);
                        if (d > outerR) continue;
                        float inner = InnerEdgeR(x, z);
                        if (d < inner + 30f) continue;
                        float dens = 0.30f + 0.55f * (FloeLayout.Fbm(x / 1100f + 5f, z / 1100f - 3f) - 0.5f) * 2f;
                        dens += 0.35f * FloeLayout.Clamp01(1f - (d - inner) / 350f);
                        dens *= FloeLayout.Clamp01((outerR - d) / 700f);
                        if (z > 0f)
                        {
                            float lane = Math.Abs(x - ChannelCenter(Math.Min(z, inner)));
                            dens *= FloeLayout.Lerp(0.15f, 1f, FloeLayout.Clamp01((lane - 60f) / 160f));
                        }
                        dens = FloeLayout.Clamp01(dens) * density;
                        if (rp > dens * 0.85f) continue;
                        float rr = H(ci * 23 + k * 5 + 9000, cj * 31 - k * 13 + 9500);
                        float r;
                        if (rs < 0.5f) r = 34f + 34f * rr; else if (rs < 0.7f) r = 17f + 13f * rr; else r = 6f + 8f * rr;
                        float outward = FloeLayout.Clamp01((d - inner) / Math.Max(1f, outerR - inner));
                        r *= FloeLayout.Lerp(1f, 0.4f, (float)Math.Pow(outward, 0.8f));
                        r = Math.Min(r, (d - inner - 12f) / 1.35f);
                        for (int nj = cj - 3; nj <= cj + 3 && r >= 4f; nj++)
                            for (int ni = ci - 3; ni <= ci + 3 && r >= 4f; ni++)
                            {
                                List<float[]> cl;
                                if (!grid.TryGetValue(((long)ni << 32) ^ (uint)nj, out cl)) continue;
                                foreach (float[] f in cl)
                                {
                                    float dd = (float)Math.Sqrt((f[0] - x) * (f[0] - x) + (f[1] - z) * (f[1] - z));
                                    float room = (dd - f[2] * 1.35f - 6f) / 1.35f;
                                    if (room < r) r = room;
                                }
                            }
                        if (r < 4f) continue;
                        var fl = new[] { x, z, r, (ci * 0.37f + cj * 1.13f + k * 2.9f) % 97f };
                        list.Add(fl);
                        List<float[]> c2;
                        long key = ((long)ci << 32) ^ (uint)cj;
                        if (!grid.TryGetValue(key, out c2)) { c2 = new List<float[]>(); grid[key] = c2; }
                        c2.Add(fl);
                    }
            return list;
        }

        static long OldVerts(List<float[]> old)
        {
            long v = 0;
            foreach (float[] f in old) { int n = Math.Max(10, Math.Min(28, (int)Math.Round(f[2] / 2.5f))); v += 1 + 3 * n + 2 * (n + 1) + 1 + n; }
            return v;
        }

        static void RenderOld(List<float[]> old, int ox, int oy, int pw, float size)
        {
            Background(0f, 0f, size, pw, ox, oy);
            float s = pw / size;
            foreach (float[] f in old)
            {
                float e = f[2] * 1.35f;
                int x0 = (int)((f[0] - e + size / 2) * s), x1 = (int)((f[0] + e + size / 2) * s) + 1;
                int y0 = (int)((size / 2 - f[1] - e) * s), y1 = (int)((size / 2 - f[1] + e) * s) + 1;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = (x + 0.5f) / s - size / 2, wz = size / 2 - (y + 0.5f) / s;
                        float dx = wx - f[0], dz = wz - f[1];
                        float a = (float)Math.Atan2(dz, dx);
                        float w = 0.22f * (FloeLayout.Noise((float)Math.Cos(a) * 1.6f + f[3], (float)Math.Sin(a) * 1.6f - f[3]) - 0.5f) * 2f
                                + 0.10f * (FloeLayout.Noise((float)Math.Cos(a) * 4f - f[3], (float)Math.Sin(a) * 4f + f[3] * 0.5f) - 0.5f) * 2f;
                        if (dx * dx + dz * dz <= f[2] * (1f + w) * f[2] * (1f + w)) Px(ox + x, oy + y, 0.92f, 0.94f, 0.97f);
                    }
            }
        }

        // ---------------------------------------------------------------- minimal PNG (RGB, zlib)

        static byte[] Png(byte[] rgb, int w, int h)
        {
            var raw = new MemoryStream();
            for (int y = 0; y < h; y++) { raw.WriteByte(0); raw.Write(rgb, y * w * 3, w * 3); }
            var z = new MemoryStream();
            using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) raw.WriteTo(zs);
            var o = new MemoryStream();
            o.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var ihdr = new byte[13];
            BE(ihdr, 0, w); BE(ihdr, 4, h); ihdr[8] = 8; ihdr[9] = 2;
            Chunk(o, "IHDR", ihdr); Chunk(o, "IDAT", z.ToArray()); Chunk(o, "IEND", new byte[0]);
            return o.ToArray();
        }

        static void BE(byte[] b, int o, int v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

        static void Chunk(Stream s, string type, byte[] data)
        {
            var len = new byte[4]; BE(len, 0, data.Length); s.Write(len);
            var td = new byte[4 + data.Length]; Encoding.ASCII.GetBytes(type).CopyTo(td, 0); data.CopyTo(td, 4);
            s.Write(td);
            var crc = new byte[4]; BE(crc, 0, (int)Crc(td)); s.Write(crc);
        }

        static uint Crc(byte[] d)
        {
            uint c = 0xFFFFFFFF;
            foreach (byte b in d) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
            return ~c;
        }
    }
}
