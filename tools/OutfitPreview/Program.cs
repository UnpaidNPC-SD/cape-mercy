using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;

namespace LampOilIsland
{
    internal static class Program
    {
        struct Face { public O3 a, b, c, n; public float r, g, bl; }
        const int W = 460, H = 900, SS = 2;

        // the figure bent at the hips, knees, shoulders and elbows (degrees forwards; right, left), to see how the clothes follow
        static float _pitch = 0.08f;   // the camera's height; below 0 = seen from below
        static float[] _hip = { 0f, 0f }, _knee = { 0f, 0f }, _arm = { 0f, 0f }, _elbow = { 0f, 0f };

        static O3 RotX(O3 p, O3 at, float deg)
        {
            float a = -deg * MathF.PI / 180f, c = MathF.Cos(a), s = MathF.Sin(a); O3 d = p - at;
            return at + new O3(d.x, d.y * c - d.z * s, d.y * s + d.z * c);
        }

        static O3 By(O3 p, string bone)
        {
            int i = bone.EndsWith("_L") ? 1 : 0;
            if (bone.StartsWith("LowerLeg") || bone.StartsWith("Ankle") || bone.StartsWith("Ball")) return RotX(RotX(p, InuitOutfitGeom.LowerLeg, _knee[i]), InuitOutfitGeom.UpperLeg, _hip[i]);
            if (bone.StartsWith("UpperLeg")) return RotX(p, InuitOutfitGeom.UpperLeg, _hip[i]);
            if (bone.StartsWith("Elbow") || bone.StartsWith("Hand")) return RotX(RotX(p, InuitOutfitGeom.Elbow, _elbow[i]), InuitOutfitGeom.Shoulder, _arm[i]);
            if (bone.StartsWith("Shoulder")) return RotX(p, InuitOutfitGeom.Shoulder, _arm[i]);
            return p;
        }

        static O3 Posed(O3 p, OWeight w) { return By(p, w.a) * (1f - w.t - w.u) + By(p, w.b) * w.t + By(p, w.c) * w.u; }

        static void Main(string[] args)
        {
            if (args.Length > 4) _pitch = float.Parse(args[4], CultureInfo.InvariantCulture);
            if (args.Length > 3)
            {
                if (args[3] == "walk") { _hip = new[] { 30f, -25f }; _knee = new[] { -10f, -35f }; _arm = new[] { -25f, 30f }; _elbow = new[] { 15f, 25f }; }
                if (args[3] == "sit") { _hip = new[] { 88f, 88f }; _knee = new[] { -88f, -88f }; _arm = new[] { 35f, 60f }; _elbow = new[] { 50f, 70f }; }
            }
            Run(args);
        }

        static void Run(string[] args)
        {
            var faces = new List<Face>();
            List<OTri> tris = InuitOutfitGeom.Build();
            foreach (OTri t in tris)
            {
                float k = InuitOutfitGeom.ShadeK[t.shade];
                faces.Add(new Face { a = Posed(t.a, t.wa), b = Posed(t.b, t.wb), c = Posed(t.c, t.wc), n = args.Length > 3 ? new O3(0f, 0f, 0f) : t.n, r = InuitOutfitGeom.Palette[t.color, 0] * k, g = InuitOutfitGeom.Palette[t.color, 1] * k, bl = InuitOutfitGeom.Palette[t.color, 2] * k });
            }
            if (args.Length > 0 && File.Exists(args[0]))
            {
                string part = "";
                foreach (string l in File.ReadLines(args[0]))
                {
                    string[] q = l.Split(' ');
                    if (q[0] == "P") part = q[1];
                    if (q[0] != "T" || !(part.StartsWith("Head") || part.StartsWith("Eyebrow") || part.StartsWith("Facial"))) continue;
                    var v = new float[9];
                    for (int i = 0; i < 9; i++) v[i] = float.Parse(q[i + 1], CultureInfo.InvariantCulture);
                    bool skin = part.StartsWith("Head");
                    faces.Add(new Face { a = new O3(v[0], v[1], v[2]), b = new O3(v[3], v[4], v[5]), c = new O3(v[6], v[7], v[8]), r = skin ? 0.80f : 0.25f, g = skin ? 0.60f : 0.16f, bl = skin ? 0.48f : 0.10f });
                }
            }
            float[] yaws = { 0f, 40f, 90f, 180f };
            int IW = W * yaws.Length;
            var img = new byte[IW * H * 3];
            for (int i = 0; i < yaws.Length; i++) Draw(faces, yaws[i], img, IW, i * W, 1.95f, 0.92f);
            string png = args.Length > 1 ? args[1] : Path.Combine("rajzok", "inuit_ruha_ellenorzes.png");
            File.WriteAllBytes(png, Png(img, IW, H));
            var head = new byte[IW * H * 3];
            for (int i = 0; i < yaws.Length; i++) Draw(faces, yaws[i], head, IW, i * W, 0.95f, 1.45f);
            if (args.Length > 2) File.WriteAllBytes(args[2], Png(head, IW, H));
            Console.WriteLine(tris.Count + " triangles -> " + png);
        }

        // faces are drawn only from their front (Unity's clockwise side), so a wrongly wound one shows as a hole
        static void Draw(List<Face> faces, float yawDeg, byte[] img, int IW, int ox, float tall, float cy)
        {
            int w = W * SS, h = H * SS;
            var zb = new float[w * h]; var col = new float[w * h * 3];
            for (int i = 0; i < zb.Length; i++) { zb[i] = float.MaxValue; col[i * 3] = 0.52f; col[i * 3 + 1] = 0.60f; col[i * 3 + 2] = 0.66f; }
            float ya = yawDeg * MathF.PI / 180f, s = h / tall;
            // the camera circles the figure; at yaw 0 it stands in front (+z)
            O3 toCam = new O3(MathF.Sin(ya), _pitch, MathF.Cos(ya)).Unit;
            O3 right = O3.Cross(toCam, new O3(0f, 1f, 0f)).Unit * 1f, up = O3.Cross(right, toCam).Unit;
            O3 sun = (toCam * 0.55f + right * -0.5f + new O3(0f, 0.75f, 0f)).Unit;
            foreach (Face f in faces)
            {
                O3 n = O3.Cross(f.b - f.a, f.c - f.a).Unit;
                if (O3.Dot(n, toCam) <= 0f) continue;
                if (O3.Dot(f.n, f.n) > 0f) n = f.n;
                float light = 0.45f + 0.65f * Math.Max(0f, O3.Dot(n, sun));
                var p = new float[9]; int q = 0;
                foreach (O3 v in new[] { f.a, f.b, f.c })
                {
                    p[q++] = w * 0.5f + O3.Dot(v, right) * s; p[q++] = h * 0.5f - (O3.Dot(v, up) - cy) * s; p[q++] = -O3.Dot(v, toCam);
                }
                float ar = (p[3] - p[0]) * (p[7] - p[1]) - (p[6] - p[0]) * (p[4] - p[1]);
                if (Math.Abs(ar) < 1e-6f) continue;
                int x0 = Math.Max(0, (int)Math.Min(p[0], Math.Min(p[3], p[6]))), x1 = Math.Min(w - 1, (int)Math.Max(p[0], Math.Max(p[3], p[6])) + 1);
                int y0 = Math.Max(0, (int)Math.Min(p[1], Math.Min(p[4], p[7]))), y1 = Math.Min(h - 1, (int)Math.Max(p[1], Math.Max(p[4], p[7])) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float px = x + 0.5f, py = y + 0.5f;
                        float b1 = ((px - p[0]) * (p[7] - p[1]) - (p[6] - p[0]) * (py - p[1])) / ar;
                        float b2 = ((p[3] - p[0]) * (py - p[1]) - (px - p[0]) * (p[4] - p[1])) / ar;
                        if (b1 < 0f || b2 < 0f || b1 + b2 > 1f) continue;
                        float z = p[2] + b1 * (p[5] - p[2]) + b2 * (p[8] - p[2]);
                        int k = y * w + x;
                        if (z >= zb[k]) continue;
                        zb[k] = z; col[k * 3] = f.r * light; col[k * 3 + 1] = f.g * light; col[k * 3 + 2] = f.bl * light;
                    }
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    for (int c = 0; c < 3; c++)
                    {
                        float v = 0f;
                        for (int a = 0; a < SS; a++) for (int b = 0; b < SS; b++) v += col[((y * SS + a) * w + x * SS + b) * 3 + c];
                        img[(y * IW + ox + x) * 3 + c] = (byte)Math.Clamp(v / (SS * SS) * 255f, 0f, 255f);
                    }
        }

        static byte[] Png(byte[] rgb, int w, int h)
        {
            using var o = new MemoryStream();
            o.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var hd = new byte[13]; BE(hd, 0, w); BE(hd, 4, h); hd[8] = 8; hd[9] = 2;
            Chunk(o, "IHDR", hd);
            using var raw = new MemoryStream();
            using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
                for (int y = 0; y < h; y++) { z.WriteByte(0); z.Write(rgb, y * w * 3, w * 3); }
            Chunk(o, "IDAT", raw.ToArray());
            Chunk(o, "IEND", new byte[0]);
            return o.ToArray();
        }

        static void Chunk(Stream o, string type, byte[] d)
        {
            var b = new byte[4]; BE(b, 0, d.Length); o.Write(b);
            var td = new byte[4 + d.Length]; for (int i = 0; i < 4; i++) td[i] = (byte)type[i]; d.CopyTo(td, 4); o.Write(td);
            uint c = 0xffffffff;
            foreach (byte x in td) { c ^= x; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ (c >> 1) : c >> 1; }
            BE(b, 0, (int)~c); o.Write(b);
        }

        static void BE(byte[] b, int i, int v) { b[i] = (byte)(v >> 24); b[i + 1] = (byte)(v >> 16); b[i + 2] = (byte)(v >> 8); b[i + 3] = (byte)v; }
    }
}
