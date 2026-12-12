using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace LampOilIsland
{
    // Offline preview of the seasonal snow (see SnowPreview.csproj). Panels from left to right:
    //   1 today's look (the map's own snow fields), 2 summer (snow 0), 3 freeze-up / thaw 1/3, 4 2/3,
    //   5 full winter (snow 1), 6 persistence (blue = melts first, red = stays longest).
    // The bar above each panel: how much snow (white part). North is up.
    internal static class Program
    {
        static int _nx, _nz; static float _g, _x0, _z0; static float[] _h; static byte[] _mat;

        static int Main(string[] args)
        {
            string dir = Directory.GetCurrentDirectory();
            var s = new SnowSettings();
            for (int a = 0; a < args.Length; a++)
            {
                if (args[a] == "summer" && a + 1 < args.Length) s.SummerShare = float.Parse(args[++a], System.Globalization.CultureInfo.InvariantCulture);
                else if (args[a] == "wind" && a + 1 < args.Length) s.WindFrom = float.Parse(args[++a], System.Globalization.CultureInfo.InvariantCulture);
                else dir = args[a];
            }
            string map = Path.Combine(dir, "CapeMercy", "cm_ground.bin");
            if (!File.Exists(map)) { Console.WriteLine("map not found: " + map + " (run it from the project folder)"); return 2; }
            LoadMap(map);

            float[] p = SnowMap.Persistence(_nx, _nz, _g, _x0, _z0, _h, _mat, s);
            float[] sorted = SnowMap.SortedValid(p);
            int land = sorted.Length, oldSnow = 0;
            int[] perMat = new int[8];
            for (int k = 0; k < _mat.Length; k++) if (SnowMap.Seasonal(_mat[k])) { perMat[_mat[k]]++; if (_mat[k] == SnowMap.SNOW) oldSnow++; }
            Console.WriteLine("map " + _nx + " x " + _nz + " cells of " + _g + " m, land cells " + land);
            Console.WriteLine("today's snow fields: " + (100f * oldSnow / land).ToString("0.0") + "% of the land; shore "
                + (100f * perMat[1] / land).ToString("0.0") + "%, tundra " + (100f * perMat[2] / land).ToString("0.0") + "%, rock "
                + (100f * perMat[3] / land).ToString("0.0") + "%, village " + (100f * perMat[6] / land).ToString("0.0") + "%");

            Console.WriteLine("trails: " + TrailPaths.Ensure(TrailPaths.DefaultSpec, _nx, _nz, _g, _x0, _z0, _h, _mat, null));
            TrailPicture(Path.Combine(dir, "rajzok", "osveny_torony.png"), p);
            float[] snows = { -1f, 0f, 1f / 3f, 2f / 3f, 1f, -2f };
            int step = Math.Max(1, (int)Math.Ceiling(Math.Max(_nx, _nz) / 380.0));
            int pw = _nx / step, ph = _nz / step, gap = 8, bar = 12;
            int W = snows.Length * pw + (snows.Length + 1) * gap, H = ph + bar + 3 * gap;
            var img = new byte[W * H * 3];
            for (int q = 0; q < img.Length; q++) img[q] = 40;

            float range = sorted.Length > 0 ? sorted[sorted.Length - 1] - sorted[0] : 1f;
            float band = 0.012f * range;
            for (int pi = 0; pi < snows.Length; pi++)
            {
                float snow = snows[pi];
                float cut = snow >= 0f ? SnowMap.Cut(sorted, SnowMap.Share(snow, s)) : 0f;
                int ox = gap + pi * (pw + gap), oy = 2 * gap + bar;
                // the bar
                float fill = snow >= 0f ? SnowMap.Share(snow, s) : snow == -1f ? (float)oldSnow / land : -1f;
                for (int by = 0; by < bar; by++)
                    for (int bx = 0; bx < pw; bx++)
                    {
                        float t = (float)bx / pw;
                        float[] c = fill >= 0f ? (t < fill ? new[] { 0.95f, 0.96f, 0.98f } : new[] { 0.35f, 0.32f, 0.25f }) : Heat(t);
                        Put(img, W, ox + bx, gap + by, c);
                    }
                int covered = 0;
                for (int py = 0; py < ph; py++)
                    for (int px = 0; px < pw; px++)
                    {
                        int i = px * step, j = (_nz - 1) - py * step; // north up
                        int k = j * _nx + i;
                        byte m = _mat[k];
                        float[] col;
                        if (snow == -2f)
                        {
                            col = float.IsNaN(p[k]) ? Base(m, _h[k], false) : Heat(sorted.Length > 0 ? (p[k] - sorted[0]) / range : 0f);
                        }
                        else if (snow == -1f) col = Base(m, _h[k], false);
                        else
                        {
                            col = Base(m, _h[k], true);
                            float cv = SnowMap.Cover(p[k], cut, band);
                            if (cv > 0.5f) covered++;
                            col = Mix(col, SnowCol, cv);
                        }
                        float sh = Shade(i, j);
                        Put(img, W, ox + px, oy + py, new[] { col[0] * sh, col[1] * sh, col[2] * sh });
                    }
                if (snow >= 0f)
                {
                    int sh = 0, shs = 0;
                    for (int k = 0; k < _mat.Length; k++)
                        if (_mat[k] == SnowMap.SHORE) { sh++; if (SnowMap.Cover(p[k], cut, band) > 0.5f) shs++; }
                    int shn = 0; for (int k = 0; k < _mat.Length; k++) if (_mat[k] == SnowMap.SHORE && float.IsNaN(p[k])) shn++;
                    Console.WriteLine("   shore cells snowy: " + (100f * shs / Math.Max(1, sh - shn)).ToString("0") + "% of the shore above the waterline band ("
                        + (100f * shn / Math.Max(1, sh)).ToString("0") + "% of the shore is in the band)");
                }
                if (snow >= 0f)
                    Console.WriteLine("snow " + snow.ToString("0.00") + ": wanted " + (100f * SnowMap.Share(snow, s)).ToString("0") + "% of the land, drawn "
                        + (100f * covered * step * step / land).ToString("0") + "%");
            }
            string png = Path.Combine(dir, "rajzok", "ho_evszakok.png");
            File.WriteAllBytes(png, Png(img, W, H));
            Console.WriteLine("picture: " + png);
            string stone = Path.Combine(dir, "rajzok", "ko_hosapka.png");
            StonePicture.Make(stone);
            Console.WriteLine("picture: " + stone);
            return 0;
        }

        static readonly float[] SnowCol = { 0.92f, 0.94f, 0.97f };

        // the trails at full map resolution (1 px = 1 grid cell), on the summer look; red = the path
        static void TrailPicture(string png, float[] p)
        {
            int W = _nx, H = _nz;
            var img = new byte[W * H * 3];
            for (int py = 0; py < H; py++)
                for (int px = 0; px < W; px++)
                {
                    int i = px, j = (_nz - 1) - py, k = j * _nx + i;
                    float[] col = Base(_mat[k], _h[k], false);
                    float x = _x0 + i * _g, z = _z0 + j * _g;
                    float w = TrailPaths.Weight(x, z);
                    if (w > 0f) col = Mix(col, new[] { 0.85f, 0.15f, 0.1f }, Math.Max(w, 0.6f));
                    float sh = Shade(i, j);
                    Put(img, W, px, py, new[] { col[0] * sh, col[1] * sh, col[2] * sh });
                }
            File.WriteAllBytes(png, Png(img, W, H));
            Console.WriteLine("picture: " + png);
        }

        static float[] Base(byte m, float h, bool noOldSnow)
        {
            switch (m)
            {
                case SnowMap.SHORE: return new[] { 0.50f, 0.47f, 0.42f };
                case SnowMap.TUNDRA: return new[] { 0.45f, 0.42f, 0.30f };
                case SnowMap.ROCK: return new[] { 0.46f, 0.46f, 0.48f };
                case SnowMap.SNOW: return noOldSnow ? new[] { 0.45f, 0.42f, 0.30f } : SnowCol;
                case SnowMap.LAKE: return new[] { 0.62f, 0.72f, 0.80f };
                case SnowMap.VILLAGE: return new[] { 0.45f, 0.37f, 0.28f };
                default:
                    float t = SnowMap.C01(-h / 15f);
                    return new[] { 0.16f - 0.08f * t, 0.30f - 0.14f * t, 0.42f - 0.16f * t };
            }
        }

        static float[] Heat(float t)
        {
            t = SnowMap.C01(t);
            return new[] { SnowMap.C01(1.8f * t - 0.3f), SnowMap.C01(1f - Math.Abs(t - 0.5f) * 1.6f), SnowMap.C01(1.2f - 1.8f * t) };
        }

        static float[] Mix(float[] a, float[] b, float t)
        {
            return new[] { a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t };
        }

        static float Shade(int i, int j)
        {
            float dx = (Hh(i + 1, j) - Hh(i - 1, j)) / (2 * _g), dz = (Hh(i, j + 1) - Hh(i, j - 1)) / (2 * _g);
            // light from the north-west, above
            float nx = -dx, ny = 1f, nz = -dz; float l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            float lx = -0.5f, ly = 0.7f, lz = 0.5f; float ll = (float)Math.Sqrt(lx * lx + ly * ly + lz * lz);
            float d = (nx * lx + ny * ly + nz * lz) / (l * ll);
            return 0.55f + 0.55f * Math.Max(0f, d);
        }

        static float Hh(int i, int j)
        {
            i = Math.Clamp(i, 0, _nx - 1); j = Math.Clamp(j, 0, _nz - 1);
            return Math.Max(0f, _h[j * _nx + i]) * 2f; // a bit exaggerated so the relief reads
        }

        static void Put(byte[] img, int W, int x, int y, float[] c)
        {
            int o = (y * W + x) * 3;
            for (int q = 0; q < 3; q++) img[o + q] = (byte)Math.Clamp((int)(c[q] * 255f), 0, 255);
        }

        // ---------------------------------------------------------------- the map, as the mod loads it

        static void LoadMap(string file)
        {
            using (var br = new BinaryReader(File.OpenRead(file)))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "CMG1") throw new Exception("unknown map format " + magic);
                _nx = br.ReadInt32(); _nz = br.ReadInt32();
                _g = br.ReadSingle(); _x0 = br.ReadSingle(); _z0 = br.ReadSingle();
                _h = new float[_nx * _nz];
                for (int k = 0; k < _h.Length; k++) _h[k] = br.ReadSingle();
                _mat = br.ReadBytes(_nx * _nz);
            }
            // Island.DeepenBay
            for (int j = 0; j < _nz; j++)
            {
                float zz = _z0 + j * _g;
                if (zz < 60f) continue;
                for (int i = 0; i < _nx; i++)
                {
                    float xx = _x0 + i * _g;
                    if (xx < -250f || xx > 10f) continue;
                    int k = j * _nx + i;
                    float h = _h[k];
                    if (h >= 0f) continue;
                    float w = SnowMap.C01((xx + 250f) / 20f) * SnowMap.C01((10f - xx) / 20f) * SnowMap.C01((zz - 60f) / 20f);
                    float target = Math.Min(h, -9f * SnowMap.C01(-h / 2.5f));
                    float nh = h + (target - h) * w;
                    if (nh < h - 0.01f) _h[k] = nh;
                }
            }
            // Island.RaiseLand (default 1 m)
            for (int k = 0; k < _h.Length; k++)
            {
                float t = SnowMap.C01((_h[k] + 1.5f) / 2f);
                _h[k] += t * t * (3f - 2f * t);
            }
        }

        // ---------------------------------------------------------------- minimal PNG (RGB, zlib)

        internal static byte[] PngPublic(byte[] rgb, int w, int h) { return Png(rgb, w, h); }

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
