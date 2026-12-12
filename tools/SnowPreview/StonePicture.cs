using System;
using System.Collections.Generic;
using System.IO;

namespace LampOilIsland
{
    // rajzok\ko_hosapka.png: a big and a small stand-in stone on sloping ground, summer (left) and winter (right),
    // with RockSnowGeom's cap, skirt and burial. Faces are drawn only from the side Cross(b - a, c - a) points to
    // (like the game), so a wrongly wound snow face would show as a hole.
    internal static class StonePicture
    {
        struct Tri { public SV3 a, b, c; public float[] col; }

        const float Depth = 0.2f;
        static float Ground(float x, float z) { return 0.08f * x + 0.03f * z; }

        internal static void Make(string png)
        {
            const int W = 520, H = 420, Gap = 10;
            var img = new byte[(2 * W + 3 * Gap) * (H + 2 * Gap) * 3];
            int IW = 2 * W + 3 * Gap, IH = H + 2 * Gap;
            for (int q = 0; q < img.Length; q++) img[q] = 40;
            for (int panel = 0; panel < 2; panel++)
            {
                bool winter = panel == 1;
                var tris = new List<Tri>();
                float[] groundCol = winter ? new[] { 0.9f, 0.92f, 0.96f } : new[] { 0.45f, 0.42f, 0.30f };
                for (int i = -4; i < 4; i++)
                    for (int j = -4; j < 4; j++)
                    {
                        float x0 = i * 0.75f, z0 = j * 0.75f, x1 = x0 + 0.75f, z1 = z0 + 0.75f;
                        SV3 a = P(x0, z0), b = P(x1, z0), c = P(x1, z1), d = P(x0, z1);
                        AddUp(tris, a, b, c, groundCol); AddUp(tris, a, c, d, groundCol);
                    }
                Stone(tris, 0.3f, 0.2f, 1.15f, 0.75f, 0.30f, 5, winter);    // big stone
                Stone(tris, -1.9f, -1.2f, 0.32f, 0.5f, 0.45f, 11, winter);  // small stone: buried in winter
                Stone(tris, 1.9f, -1.6f, 0.55f, 0.7f, 0.30f, 23, winter);   // medium
                Draw(img, IW, IH, Gap + panel * (W + Gap), Gap, W, H, tris);
            }
            File.WriteAllBytes(png, Program.PngPublic(img, IW, IH));
        }

        static SV3 P(float x, float z) { return new SV3(x, Ground(x, z), z); }

        static void Stone(List<Tri> tris, float cx, float cz, float r, float sy, float sink, int seed, bool winter)
        {
            SV3[] st = Shape(seed, cx, cz, r, sy, sink);
            float gy = Ground(cx, cz);
            if (winter && RockSnowGeom.Buried(st, gy, Depth)) return;
            float[] rock = { 0.42f, 0.43f, 0.46f };
            for (int q = 0; q < st.Length; q += 3) tris.Add(new Tri { a = st[q], b = st[q + 1], c = st[q + 2], col = rock });
            if (!winter) return;
            var o = new SnowMeshPart();
            RockSnowGeom.Cap(st, Depth, o);
            RockSnowGeom.Skirt(st, cx, cz, gy, Depth, Ground, o);
            float[] snow = { 0.93f, 0.95f, 0.98f };
            for (int q = 0; q < o.Tri.Count; q += 3)
                tris.Add(new Tri { a = o.Pos[o.Tri[q]], b = o.Pos[o.Tri[q + 1]], c = o.Pos[o.Tri[q + 2]], col = snow });
        }

        // a stand-in for IslandRocks.MakeShape: an icosphere cut by a few planes, scaled, sunk into the ground
        static SV3[] Shape(int seed, float cx, float cz, float r, float sy, float sink)
        {
            var rnd = new Random(seed);
            float t = (1f + (float)Math.Sqrt(5)) / 2f;
            var v = new List<SV3> { new SV3(-1,t,0), new SV3(1,t,0), new SV3(-1,-t,0), new SV3(1,-t,0), new SV3(0,-1,t), new SV3(0,1,t),
                                   new SV3(0,-1,-t), new SV3(0,1,-t), new SV3(t,0,-1), new SV3(t,0,1), new SV3(-t,0,-1), new SV3(-t,0,1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].Normalized;
            var tr = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                     3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < 2; s++)
            {
                var cache = new Dictionary<long, int>(); var nt = new List<int>();
                Func<int, int, int> Mid = (a, b) =>
                {
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int idx; if (cache.TryGetValue(k, out idx)) return idx;
                    idx = v.Count; v.Add(((v[a] + v[b]) * 0.5f).Normalized); cache[k] = idx; return idx;
                };
                for (int q = 0; q < tr.Count; q += 3)
                {
                    int a = tr[q], b = tr[q + 1], c = tr[q + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tr = nt;
            }
            int nPl = 5 + rnd.Next(4); var pn = new SV3[nPl]; var pd = new float[nPl];
            for (int q = 0; q < nPl; q++)
            {
                pn[q] = new SV3((float)rnd.NextDouble() * 2 - 1, (float)rnd.NextDouble() * 1.6f - 0.6f, (float)rnd.NextDouble() * 2 - 1).Normalized;
                pd[q] = 0.72f + 0.2f * (float)rnd.NextDouble();
            }
            float hgt = r * sy, gy = Ground(cx, cz);
            float cy = gy - hgt * sink + hgt * 0.05f;
            var pos = new SV3[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                float rr = 1f;
                for (int q = 0; q < nPl; q++)
                {
                    float c = v[i].x * pn[q].x + v[i].y * pn[q].y + v[i].z * pn[q].z;
                    if (c > 0.05f) rr = Math.Min(rr, pd[q] / c);
                }
                SV3 d = v[i] * rr;
                pos[i] = new SV3(cx + d.x * r, cy + d.y * hgt, cz + d.z * r * 0.85f);
            }
            var o = new SV3[tr.Count];
            for (int q = 0; q < tr.Count; q += 3)
            {
                SV3 a = pos[tr[q]], b = pos[tr[q + 1]], c = pos[tr[q + 2]];
                SV3 n = SV3.Cross(b - a, c - a);
                SV3 m = (a + b + c) * (1f / 3f) - new SV3(cx, cy, cz);
                if (n.x * m.x + n.y * m.y + n.z * m.z < 0f) { SV3 tmp = b; b = c; c = tmp; }
                o[q] = a; o[q + 1] = b; o[q + 2] = c;
            }
            return o;
        }

        static void AddUp(List<Tri> l, SV3 a, SV3 b, SV3 c, float[] col)
        {
            if (SV3.Cross(b - a, c - a).y < 0f) { SV3 t = b; b = c; c = t; }
            l.Add(new Tri { a = a, b = b, c = c, col = col });
        }

        // orthographic view from the south-east, above; z-buffer; back faces (by winding) are not drawn
        static void Draw(byte[] img, int IW, int IH, int ox, int oy, int w, int h, List<Tri> tris)
        {
            double yaw = 35 * Math.PI / 180, pitch = 32 * Math.PI / 180;
            SV3 fwd = new SV3((float)(-Math.Sin(yaw) * Math.Cos(pitch)), (float)-Math.Sin(pitch), (float)(Math.Cos(yaw) * Math.Cos(pitch)));
            fwd = new SV3(-fwd.x, fwd.y, -fwd.z);   // looking towards north-west, down
            SV3 right = SV3.Cross(new SV3(0, 1, 0), fwd).Normalized;
            SV3 up = SV3.Cross(fwd, right).Normalized;
            float scale = 78f;
            var zb = new float[w * h];
            for (int i = 0; i < zb.Length; i++) zb[i] = float.MaxValue;
            SV3 light = new SV3(-0.4f, 0.8f, -0.45f).Normalized;
            foreach (Tri t in tris)
            {
                SV3 n = SV3.Cross(t.b - t.a, t.c - t.a).Normalized;
                if (n.x * fwd.x + n.y * fwd.y + n.z * fwd.z >= 0f) continue;   // seen from behind: not drawn
                float sh = 0.45f + 0.6f * Math.Max(0f, n.x * light.x + n.y * light.y + n.z * light.z);
                float[] sx = new float[3], sy = new float[3], sz = new float[3];
                SV3[] p = { t.a, t.b, t.c };
                for (int k = 0; k < 3; k++)
                {
                    sx[k] = w / 2f + scale * (p[k].x * right.x + p[k].y * right.y + p[k].z * right.z);
                    sy[k] = h / 2f - scale * (p[k].x * up.x + p[k].y * up.y + p[k].z * up.z) + 40f;
                    sz[k] = p[k].x * fwd.x + p[k].y * fwd.y + p[k].z * fwd.z;
                }
                int minx = Math.Max(0, (int)Math.Floor(Math.Min(sx[0], Math.Min(sx[1], sx[2])))), maxx = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(sx[0], Math.Max(sx[1], sx[2]))));
                int miny = Math.Max(0, (int)Math.Floor(Math.Min(sy[0], Math.Min(sy[1], sy[2])))), maxy = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(sy[0], Math.Max(sy[1], sy[2]))));
                float area = (sx[1] - sx[0]) * (sy[2] - sy[0]) - (sx[2] - sx[0]) * (sy[1] - sy[0]);
                if (Math.Abs(area) < 1e-6f) continue;
                for (int y = miny; y <= maxy; y++)
                    for (int x = minx; x <= maxx; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float w0 = ((sx[1] - px) * (sy[2] - py) - (sx[2] - px) * (sy[1] - py)) / area;
                        float w1 = ((sx[2] - px) * (sy[0] - py) - (sx[0] - px) * (sy[2] - py)) / area;
                        float w2 = 1f - w0 - w1;
                        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        float z = w0 * sz[0] + w1 * sz[1] + w2 * sz[2];
                        if (z >= zb[y * w + x]) continue;
                        zb[y * w + x] = z;
                        int o = ((oy + y) * IW + ox + x) * 3;
                        for (int c = 0; c < 3; c++) img[o + c] = (byte)Math.Clamp((int)(t.col[c] * sh * 255f), 0, 255);
                    }
            }
        }
    }
}
