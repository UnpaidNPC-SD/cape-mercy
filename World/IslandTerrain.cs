using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // CAPE MERCY - the ground as a Unity Terrain, with real texture layers.
    //
    //  - The height comes from the fixed map (cm_ground.bin); the surface types decide which layer shows where.
    //  - The layer pictures are in the CapeMercy folder (ambientCG, CC0 licence): for each one a
    //    "..._Color.jpg" (colour) and a "..._NormalGL.jpg" (relief).
    //  - The Terrain handles the far simplification itself, so there are no gaps between pieces.
    //  - The material settings are copied from one of the game's terrains (like the Tamarack Island mod - MIT).
    internal static class IslandTerrain
    {
        // the order of the layers on the terrain (layers 6-7 are the same pictures at another size, against repetition)
        // 0-5: our own pictures; 6-7: a larger version of the tundra and the snow (against repetition)
        private const int L_TUNDRA = 0, L_ROCK = 1, L_SNOW = 2, L_GRAVEL = 3, L_PATCH = 4, L_MOSS = 5;
        private const int L_TUNDRA_BIG = 6, L_SNOW_BIG = 7;
        private const int NBASE = 6, NL = 8;
        private static readonly string[] LayerNames = { "Tundra", "Rock", "Snow", "Gravel", "Patch", "Moss" };
        private static readonly string[] DefaultPacks = { "Ground036", "Rock031", "Snow010A", "Gravel024", "Ground110", "Moss003" };
        private static readonly float[] DefaultBright = { 0.9f, 0.85f, 0.82f, 1.0f, 0.8f, 0.5f };
        private static readonly float[] DefaultTile = { 4f, 6f, 5f, 3f, 4f, 3f };

        private static ConfigEntry<string>[] _cfgPack = new ConfigEntry<string>[NBASE];
        private static ConfigEntry<float>[] _cfgBright = new ConfigEntry<float>[NBASE];
        private static ConfigEntry<float>[] _cfgTile = new ConfigEntry<float>[NBASE];
        private static ConfigEntry<float> _cfgPatchShare, _cfgMossShare, _cfgGray, _cfgLandDark, _cfgMossSat, _cfgMossPatch;
        private static ConfigEntry<bool> _cfgStyleOn;
        private static ConfigEntry<int> _cfgSoftB, _cfgSoftG, _cfgPaintB, _cfgPaintG;
        private static ConfigEntry<float> _cfgContrastB, _cfgContrastG, _cfgSatB, _cfgNormalB, _cfgNormalG, _cfgStoneCold;
        // cold grey-blue: the stone of the buildings matches the island's rocks and snow
        internal static readonly Color StoneHue = new Color(0.52f, 0.56f, 0.6f);
        internal static float StoneCold { get { return _cfgStoneCold != null ? _cfgStoneCold.Value : 0f; } }

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgGray = cfg.Bind("Textures", "Saturation", 0.4f,
                "Colourfulness of the land (except snow): 1 = original colours, 0 = fully grey, above 1 more vivid.");
            _cfgLandDark = cfg.Bind("Textures", "LandBrightness", 0.7f,
                "Overall brightness of the land (except snow), multiplied by each layer's own brightness (smaller = darker).");
            _cfgPatchShare = cfg.Bind("Textures", "PatchShare", 0.5f, "On what share of the tundra the Patch picture shows (0-1).");
            _cfgMossShare = cfg.Bind("Textures", "MossShare2", 0.08f,
                "On what share of the tundra the Moss picture shows (0-1; measured exactly, the report gives the real share).");
            _cfgMossSat = cfg.Bind("Textures", "MossSaturation", 0.85f,
                "Colourfulness of the moss (1 = the picture's own green, 0 = grey); the land's Saturation does not apply to it.");
            _cfgMossPatch = cfg.Bind("Textures", "MossPatchSize", 14f, "Typical size of the moss patches in metres (larger = fewer, bigger patches).");
            _cfgStyleOn = cfg.Bind("Style", "Painterly", true,
                "true = the photo textures are softened towards the game's painted look (blurred detail, softer contrast, flatter relief).");
            _cfgSoftB = cfg.Bind("Style", "BuildingSoftness2", 2, "Buildings, lighthouse, dock: fine detail is averaged over this many pixels of a 1024 picture (1 = off, 2 / 4 / 8 = softer).");
            _cfgPaintB = cfg.Bind("Style", "BuildingPaint2", 3, "Buildings: strength of the painted look (flat colour patches with sharp edges; 0 = off, 1-4).");
            _cfgStoneCold = cfg.Bind("Style", "StoneColdness", 0.85f, "Building stone (plinths, lighthouse base, frames) pulled towards a cold grey (0 = the picture's own warm colour, 1 = fully grey-blue).");
            _cfgPaintG = cfg.Bind("Style", "GroundPaint", 2, "Ground, ice, floes: like BuildingPaint.");
            _cfgContrastB = cfg.Bind("Style", "BuildingContrast", 0.7f, "Buildings: contrast inside the picture (1 = original, smaller = flatter, more painted).");
            _cfgSatB = cfg.Bind("Style", "BuildingSaturation", 0.85f, "Buildings: colourfulness of the pictures (1 = original).");
            _cfgNormalB = cfg.Bind("Style", "BuildingRelief", 0.35f, "Buildings: strength of the relief (normal map; 1 = original, 0 = flat).");
            _cfgSoftG = cfg.Bind("Style", "GroundSoftness", 4, "Ground, ice, floes: like BuildingSoftness.");
            _cfgContrastG = cfg.Bind("Style", "GroundContrast", 0.8f, "Ground, ice, floes: like BuildingContrast.");
            _cfgNormalG = cfg.Bind("Style", "GroundRelief", 0.5f, "Ground, ice, floes: like BuildingRelief.");
            for (int i = 0; i < NBASE; i++)
            {
                string n = LayerNames[i];
                _cfgPack[i] = cfg.Bind("Textures", n + "Texture", DefaultPacks[i],
                    "Picture of the " + n + " layer: the ..._Color.jpg and ..._NormalGL.jpg containing this name in the CapeMercy folder.");
                _cfgBright[i] = cfg.Bind("Textures", n + "Brightness", DefaultBright[i],
                    "Brightness of the " + n + " layer (1 = original, smaller = darker).");
                _cfgTile[i] = cfg.Bind("Textures", n + "Size", DefaultTile[i],
                    "The picture of the " + n + " layer repeats every this many metres.");
            }
        }

        // ------------------------------------------------------------ loading pictures

        internal static string FindFile(string dir, string pack, string suffix)
        {
            if (string.IsNullOrEmpty(pack) || !Directory.Exists(dir)) return null;
            string[] f = Directory.GetFiles(dir, "*" + pack + "*" + suffix, SearchOption.AllDirectories);
            return f.Length > 0 ? f[0] : null;
        }

        // tint: if given, shifts the picture's colours towards it (tintAmount = 0..1, how much):
        // the picture's lightness stays, only its hue changes (e.g. greenish ice -> bluish ice).
        internal static Texture2D LoadColor(string file, float bright, Color fallback, string name,
                                            Color? tint = null, float tintAmount = 0f, bool building = false)
        {
            Texture2D tex;
            if (file != null)
            {
                MenuPrep.Pixels p = MenuPrep.TakePicture(ColorKey(file, bright, tint, tintAmount, building), file, false,
                    (px, w, h) => ColorPixels(px, w, h, bright, tint, tintAmount, building));
                tex = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true);
                tex.SetPixels32(p.Px);
            }
            else
            {
                tex = new Texture2D(4, 4, TextureFormat.RGBA32, true);
                var px = new Color32[16];
                Color32 c = new Color(fallback.r, fallback.g, fallback.b, 0f);
                for (int i = 0; i < 16; i++) px[i] = c;
                tex.SetPixels32(px);
            }
            tex.name = "cape mercy " + name;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 4;
            tex.Apply(true, false);
            return tex;
        }

        // the same picture will be asked for with LoadColor / LoadNormal: worked out in the main menu (MenuPrep).
        // late = used after the island itself is built (snow surface, ice)
        internal static void PrepColor(string file, float bright, Color? tint = null, float tintAmount = 0f, bool building = false, bool late = false)
        {
            MenuPrep.AddPicture(ColorKey(file, bright, tint, tintAmount, building), file, false, late,
                (px, w, h) => ColorPixels(px, w, h, bright, tint, tintAmount, building));
        }

        internal static void PrepNormal(string file, bool building = false, bool late = false)
        {
            MenuPrep.AddPicture(NormalKey(file, building), file, true, late, (px, w, h) => NormalPixels(px, w, h, building));
        }

        private static string ColorKey(string file, float bright, Color? tint, float tintAmount, bool building)
        {
            bool tinted = tint.HasValue && tintAmount != 0f;
            return "c|" + file + "|" + bright.ToString("R") + "|" + building
                + (tinted ? "|" + tint.Value.r.ToString("R") + "," + tint.Value.g.ToString("R") + "," + tint.Value.b.ToString("R") + "|" + tintAmount.ToString("R") : "");
        }

        private static string NormalKey(string file, bool building) { return "n|" + file + "|" + building; }

        // any thread: only arrays and settings
        private static MenuPrep.Pixels ColorPixels(Color32[] px, int w, int h, float bright, Color? tint, float tintAmount, bool building)
        {
                for (int i = 0; i < px.Length; i++)
                {
                    float r = px[i].r, g = px[i].g, b = px[i].b;
                    if (tint.HasValue && tintAmount != 0f)
                    {
                        // white tint + negative amount = more vivid colours (saturation above 1)
                        float lum = 0.3f * r + 0.59f * g + 0.11f * b;
                        Color tc = tint.Value;
                        float tl = 0.3f * tc.r + 0.59f * tc.g + 0.11f * tc.b;
                        r = Mathf.LerpUnclamped(r, lum * tc.r / tl, tintAmount);
                        g = Mathf.LerpUnclamped(g, lum * tc.g / tl, tintAmount);
                        b = Mathf.LerpUnclamped(b, lum * tc.b / tl, tintAmount);
                    }
                    px[i].r = (byte)Mathf.Clamp(r * bright, 0f, 255f);
                    px[i].g = (byte)Mathf.Clamp(g * bright, 0f, 255f);
                    px[i].b = (byte)Mathf.Clamp(b * bright, 0f, 255f);
                    px[i].a = 0; // the terrain shader takes alpha as "smoothness": matt surface
                }
                if (_cfgStyleOn != null && _cfgStyleOn.Value)
                    px = Painterly(px, ref w, ref h, building ? _cfgSoftB.Value : _cfgSoftG.Value,
                                   building ? _cfgContrastB.Value : _cfgContrastG.Value, building ? _cfgSatB.Value : 1f,
                                   building ? _cfgPaintB.Value : _cfgPaintG.Value);
                return new MenuPrep.Pixels { Px = px, W = w, H = h };
        }

        // The game's own look: soft, painted surfaces. The photo is averaged in soft x soft blocks (fine grain and
        // scratches go, the big shapes like plank seams stay as soft lines; the GPU smooths the small picture),
        // then the colours are pulled towards the picture's average (contrast) and towards grey (saturation).
        internal static Color32[] Painterly(Color32[] px, ref int w, ref int h, int soft, float contrast, float sat, int paint = 0)
        {
            if (soft > 1 && w % soft == 0 && h % soft == 0)
            {
                int nw = w / soft, nh = h / soft;
                var o = new Color32[nw * nh];
                float inv = 1f / (soft * soft);
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        float r = 0, g = 0, b = 0, a = 0;
                        for (int j = 0; j < soft; j++)
                        {
                            int row = (y * soft + j) * w + x * soft;
                            for (int i = 0; i < soft; i++) { Color32 c = px[row + i]; r += c.r; g += c.g; b += c.b; a += c.a; }
                        }
                        o[y * nw + x] = new Color32((byte)(r * inv), (byte)(g * inv), (byte)(b * inv), (byte)(a * inv));
                    }
                px = o; w = nw; h = nh;
            }
            if (paint > 0) px = Kuwahara(px, w, h, paint);
            if (contrast < 0.999f || sat < 0.999f)
            {
                double mr = 0, mg = 0, mb = 0;
                for (int i = 0; i < px.Length; i++) { mr += px[i].r; mg += px[i].g; mb += px[i].b; }
                float ar = (float)(mr / px.Length), ag = (float)(mg / px.Length), ab = (float)(mb / px.Length);
                for (int i = 0; i < px.Length; i++)
                {
                    float r = ar + (px[i].r - ar) * contrast, g = ag + (px[i].g - ag) * contrast, b = ab + (px[i].b - ab) * contrast;
                    float l = 0.3f * r + 0.59f * g + 0.11f * b;
                    px[i].r = (byte)Mathf.Clamp(l + (r - l) * sat, 0f, 255f);
                    px[i].g = (byte)Mathf.Clamp(l + (g - l) * sat, 0f, 255f);
                    px[i].b = (byte)Mathf.Clamp(l + (b - l) * sat, 0f, 255f);
                }
            }
            return px;
        }

        // the building style for pictures made elsewhere (e.g. the timber strips)
        internal static Color32[] SoftBuilding(Color32[] px, ref int w, ref int h)
        {
            if (_cfgStyleOn == null || !_cfgStyleOn.Value) return px;
            return Painterly(px, ref w, ref h, _cfgSoftB.Value, _cfgContrastB.Value, _cfgSatB.Value, _cfgPaintB.Value);
        }

        // normal map (x in r, y in g) softened and flattened like a building's
        internal static Color32[] SoftNormal(Color32[] px, ref int w, ref int h)
        {
            if (_cfgStyleOn == null || !_cfgStyleOn.Value) return px;
            px = Painterly(px, ref w, ref h, _cfgSoftB.Value, 1f, 1f);
            float s = Mathf.Clamp01(_cfgNormalB.Value);
            for (int i = 0; i < px.Length; i++)
            {
                px[i].r = (byte)Mathf.Clamp(128f + (px[i].r - 128f) * s, 0f, 255f);
                px[i].g = (byte)Mathf.Clamp(128f + (px[i].g - 128f) * s, 0f, 255f);
            }
            return px;
        }

        // Kuwahara filter: every pixel takes the average of the calmest of its 4 neighbouring squares, so areas become
        // flat patches of colour while the edges (plank seams, stone joints) stay sharp - like a painted picture.
        // Wraps round the edges, so the picture still tiles.
        private static Color32[] Kuwahara(Color32[] px, int w, int h, int r)
        {
            var o = new Color32[px.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float best = float.MaxValue, br = 0, bg = 0, bb = 0;
                    for (int q = 0; q < 4; q++)
                    {
                        int x0 = (q & 1) == 0 ? -r : 0, y0 = (q & 2) == 0 ? -r : 0;
                        float sr = 0, sg = 0, sb = 0, sq = 0; int n = 0;
                        for (int j = y0; j <= y0 + r; j++)
                        {
                            int yy = ((y + j) % h + h) % h;
                            for (int i = x0; i <= x0 + r; i++)
                            {
                                Color32 c = px[yy * w + ((x + i) % w + w) % w];
                                sr += c.r; sg += c.g; sb += c.b;
                                sq += 0.3f * c.r * c.r + 0.59f * c.g * c.g + 0.11f * c.b * c.b;
                                n++;
                            }
                        }
                        sr /= n; sg /= n; sb /= n;
                        float v = sq / n - (0.3f * sr * sr + 0.59f * sg * sg + 0.11f * sb * sb);
                        if (v < best) { best = v; br = sr; bg = sg; bb = sb; }
                    }
                    o[y * w + x] = new Color32((byte)br, (byte)bg, (byte)bb, px[y * w + x].a);
                }
            return o;
        }

        // The game reads the normal map from the green and alpha channels (DXT5nm): (1, y, y, x).
        internal static Texture2D LoadNormal(string file, string name, bool building = false)
        {
            if (file == null) return null;
            MenuPrep.Pixels p = MenuPrep.TakePicture(NormalKey(file, building), file, true, (px, w, h) => NormalPixels(px, w, h, building));
            var tex = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true, true);
            tex.SetPixels32(p.Px);
            tex.name = "cape mercy " + name + " normal";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 4;
            tex.Apply(true, false);
            return tex;
        }

        private static MenuPrep.Pixels NormalPixels(Color32[] px, int w, int h, bool building)
        {
            if (_cfgStyleOn != null && _cfgStyleOn.Value)
            {
                // softened like the colour picture, and the slopes flattened (x, y towards 128)
                px = Painterly(px, ref w, ref h, building ? _cfgSoftB.Value : _cfgSoftG.Value, 1f, 1f);
                float s = Mathf.Clamp01(building ? _cfgNormalB.Value : _cfgNormalG.Value);
                for (int i = 0; i < px.Length; i++)
                {
                    px[i].r = (byte)Mathf.Clamp(128f + (px[i].r - 128f) * s, 0f, 255f);
                    px[i].g = (byte)Mathf.Clamp(128f + (px[i].g - 128f) * s, 0f, 255f);
                }
            }
            for (int i = 0; i < px.Length; i++)
            {
                byte x = px[i].r, y = px[i].g;
                px[i] = new Color32(255, y, y, x);
            }
            return new MenuPrep.Pixels { Px = px, W = w, H = h };
        }

        // ------------------------------------------------------------ one of the game's terrains as a template

        internal static Terrain TemplateTerrain()
        {
            try
            {
                if (Refs.islands != null && Refs.islands.Length > 34 && Refs.islands[34] != null)
                {
                    Terrain t = Refs.islands[34].GetComponentInChildren<Terrain>(true);
                    if (t != null && t.materialTemplate != null) return t;
                }
                foreach (Terrain t in Resources.FindObjectsOfTypeAll<Terrain>())
                    if (t != null && t.materialTemplate != null && t.name.IndexOf("Cape Mercy", StringComparison.Ordinal) < 0) return t;
            }
            catch (Exception) { }
            return null;
        }

        // ------------------------------------------------------------ building

        // The height measured on the map (grid) at any point; outside the map, sea floor.
        private delegate float HeightAt(float x, float z);

        // the ground's sums: heights and layer weights (any thread; only the map and settings)
        internal sealed class Ground
        {
            internal float S, sx0, sz0, baseY, sizeY;
            internal float[,] heights;
            internal float[,,] soft;
            internal int mossPix, tundraPix;
        }
        private const int HR = 1025;
        internal const int AR = 1024;

        // where the square terrain starts and how big it is
        internal static void Square(int nx, int nz, float g, float x0, float z0, out float S, out float sx0, out float sz0)
        {
            float wx = (nx - 1) * g, wz = (nz - 1) * g;
            S = Mathf.Max(wx, wz) + 40f;
            sx0 = x0 + wx * 0.5f - S * 0.5f; sz0 = z0 + wz * 0.5f - S * 0.5f;
        }

        private static Ground Compute(int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat, float hscale)
        {
            const float seabed = -18f;
            float maxH = 0f;
            foreach (float v in h) maxH = Mathf.Max(maxH, v);

            // the terrain is square; the map is in its middle
            float S, sx0, sz0;
            Square(nx, nz, g, x0, z0, out S, out sx0, out sz0);
            float baseY = -seabed + 2f;                       // the terrain's bottom is this far below sea level
            float sizeY = baseY + maxH * hscale + 2f;

            HeightAt sample = (x, z) =>
            {
                float gx = (x - x0) / g, gz = (z - z0) / g;
                if (gx < 0f || gz < 0f || gx > nx - 1 || gz > nz - 1) return seabed;
                int i0 = Mathf.Min((int)gx, nx - 2), j0 = Mathf.Min((int)gz, nz - 2);
                float fx = gx - i0, fz = gz - j0;
                float a = h[j0 * nx + i0], b = h[j0 * nx + i0 + 1], c = h[(j0 + 1) * nx + i0], d = h[(j0 + 1) * nx + i0 + 1];
                return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
            };

            var heights = new float[HR, HR];
            float step = S / (HR - 1);
            for (int r = 0; r < HR; r++)
                for (int c = 0; c < HR; c++)
                {
                    float y = sample(sx0 + c * step, sz0 + r * step) * hscale;
                    heights[r, c] = Mathf.Clamp01((y + baseY) / sizeY);
                }

            float patchShare = Mathf.Clamp01(_cfgPatchShare.Value), mossShare = Mathf.Clamp01(_cfgMossShare.Value);
            // moss threshold: measured on the tundra itself, so MossShare is the real share (the noise's spread is uneven)
            float mossScale = Mathf.Max(2f, _cfgMossPatch.Value) * 0.5f;
            Func<float, float, float> MossNoise = (mx, mz) => Fbm(mx / mossScale - 70f, mz / mossScale + 40f);
            float mc = 2f;
            {
                var vals = new List<float>();
                for (int r = 0; r < 256; r++)
                    for (int c = 0; c < 256; c++)
                    {
                        float x = sx0 + (c + 0.5f) * S / 256f, z = sz0 + (r + 0.5f) * S / 256f;
                        int gi = Mathf.RoundToInt((x - x0) / g), gj = Mathf.RoundToInt((z - z0) / g);
                        if (gi >= 0 && gj >= 0 && gi < nx && gj < nz && mat[gj * nx + gi] == 2) vals.Add(MossNoise(x, z));
                    }
                if (vals.Count > 0 && mossShare > 0f)
                {
                    vals.Sort();
                    mc = vals[Mathf.Clamp(Mathf.RoundToInt((1f - mossShare) * (vals.Count - 1)), 0, vals.Count - 1)];
                }
            }
            int mossPix = 0, tundraPix = 0;

            // which layer where: from the surface types, with a slightly blurred edge
            float astep = S / AR;
            var w = new float[AR, AR, NL];
            for (int r = 0; r < AR; r++)
                for (int c = 0; c < AR; c++)
                {
                    float x = sx0 + (c + 0.5f) * astep, z = sz0 + (r + 0.5f) * astep;
                    // sampling "shaken" by noise, so the edges are not grid-like
                    float jx = (Noise(x * 0.35f, z * 0.35f) - 0.5f) * 3f;
                    float jz = (Noise(x * 0.35f + 31f, z * 0.35f) - 0.5f) * 3f;
                    int gi = Mathf.RoundToInt((x + jx - x0) / g), gj = Mathf.RoundToInt((z + jz - z0) / g);
                    int layer = L_GRAVEL;
                    if (gi >= 0 && gj >= 0 && gi < nx && gj < nz)
                    {
                        switch (mat[gj * nx + gi])
                        {
                            case 2: layer = L_TUNDRA; break;   // tundra
                            case 3: layer = L_ROCK; break;     // rock
                            case 4: case 5: layer = L_SNOW; break; // snow, frozen lake
                            default: layer = L_GRAVEL; break;  // sea, shore, village
                        }
                    }
                    // mixing the two sizes: in large, irregular patches now one, now the other
                    float mix = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, Fbm(x / 38f, z / 38f)));
                    if (layer == L_TUNDRA)
                    {
                        // the noise is about 0.2-0.8: the threshold follows the wanted share
                        float pn = Fbm(x / 16f + 50f, z / 16f - 20f);
                        float pc = 0.8f - 0.6f * patchShare;
                        float patch = Mathf.Clamp01(Mathf.InverseLerp(pc - 0.04f, pc + 0.04f, pn)) * 0.9f; // stony patches
                        float mn = MossNoise(x, z);
                        float moss = Mathf.Clamp01(Mathf.InverseLerp(mc - 0.02f, mc + 0.02f, mn)) * 0.9f; // moss patches
                        tundraPix++; if (moss > 0.45f) mossPix++;
                        float rest = (1f - patch) * (1f - moss);
                        w[r, c, L_TUNDRA] = (1f - mix) * rest;
                        w[r, c, L_TUNDRA_BIG] = mix * rest;
                        w[r, c, L_PATCH] = patch * (1f - moss);
                        w[r, c, L_MOSS] = moss;
                    }
                    else if (layer == L_SNOW)
                    {
                        w[r, c, L_SNOW] = 1f - mix;
                        w[r, c, L_SNOW_BIG] = mix;
                    }
                    else w[r, c, layer] = 1f;
                }
            // soft transition: 3x3 average
            var soft = new float[AR, AR, NL];
            var acc = new float[NL];
            for (int r = 0; r < AR; r++)
                for (int c = 0; c < AR; c++)
                {
                    float sum = 0f;
                    for (int l = 0; l < NL; l++) acc[l] = 0f;
                    for (int dr = -1; dr <= 1; dr++)
                        for (int dc = -1; dc <= 1; dc++)
                        {
                            int rr = Mathf.Clamp(r + dr, 0, AR - 1), cc = Mathf.Clamp(c + dc, 0, AR - 1);
                            for (int l = 0; l < NL; l++) acc[l] += w[rr, cc, l];
                        }
                    for (int l = 0; l < NL; l++) sum += acc[l];
                    for (int l = 0; l < NL; l++) soft[r, c, l] = acc[l] / sum;
                }
            return new Ground { S = S, sx0 = sx0, sz0 = sz0, baseY = baseY, sizeY = sizeY, heights = heights, soft = soft, mossPix = mossPix, tundraPix = tundraPix };
        }

        /// <summary>Main menu: the ground's sums in the background, its pictures too.</summary>
        internal static void Prepare(int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat, float hscale, string dataDir)
        {
            MenuPrep.AddStep("ground", () => Compute(nx, nz, g, x0, z0, h, mat, hscale));
            for (int i = 0; i < NBASE; i++)
            {
                float bright, grey; Color? tint;
                Look(i, out bright, out tint, out grey);
                PrepColor(FindFile(dataDir, _cfgPack[i].Value, "_Color.jpg"), bright, tint, grey);
                PrepNormal(FindFile(dataDir, _cfgPack[i].Value, "_NormalGL.jpg"));
            }
        }

        // every layer except snow is greyer (ash grey) and darker, by the settings
        // the moss keeps its own colour (its own saturation, no overall land darkening), else it vanishes in the tundra
        private static void Look(int i, out float bright, out Color? tint, out float grey)
        {
            bool land = i != L_SNOW, moss = i == L_MOSS;
            grey = !land ? 0f : moss ? 1f - Mathf.Clamp(_cfgMossSat.Value, 0f, 2f) : 1f - Mathf.Clamp(_cfgGray.Value, 0f, 2f);
            bright = _cfgBright[i].Value * (land && !moss ? _cfgLandDark.Value : 1f);
            tint = land ? (Color?)Color.white : null;
        }

        internal static string Build(Transform root, int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat,
                                     float scale, float hscale, string dataDir)
        {
            var laps = new Laps();
            Ground gr = MenuPrep.Take("ground", () => Compute(nx, nz, g, x0, z0, h, mat, hscale));
            float S = gr.S, sx0 = gr.sx0, sz0 = gr.sz0, baseY = gr.baseY, sizeY = gr.sizeY;
            float[,,] soft = gr.soft;
            int mossPix = gr.mossPix, tundraPix = gr.tundraPix;
            laps.Mark("sums");

            var td = new TerrainData { name = "Cape Mercy terrain" };
            const int HR = 1025;
            td.heightmapResolution = HR;
            td.size = new Vector3(S * scale, sizeY, S * scale);
            td.SetHeights(0, 0, gr.heights);
            laps.Mark("heights");

            // layers
            var layers = new TerrainLayer[NL];
            var said = new string[NBASE];
            for (int i = 0; i < NBASE; i++)
            {
                string pack = _cfgPack[i].Value;
                string cf = FindFile(dataDir, pack, "_Color.jpg");
                string nf = FindFile(dataDir, pack, "_NormalGL.jpg");
                Color fb = i == L_TUNDRA || i == L_MOSS ? new Color(0.15f, 0.15f, 0.11f) : i == L_ROCK ? new Color(0.17f, 0.17f, 0.18f)
                         : i == L_SNOW ? new Color(0.7f, 0.72f, 0.76f) : new Color(0.19f, 0.18f, 0.17f);
                var tl = new TerrainLayer();
                tl.name = "Cape Mercy " + LayerNames[i];
                float bright, grey; Color? tint;
                Look(i, out bright, out tint, out grey);
                tl.diffuseTexture = LoadColor(cf, bright, fb, LayerNames[i], tint, grey);
                tl.normalMapTexture = LoadNormal(nf, LayerNames[i]);
                tl.normalScale = 1f;
                tl.tileSize = new Vector2(_cfgTile[i].Value, _cfgTile[i].Value);
                tl.metallic = 0f;
                tl.smoothness = 0f;
                layers[i] = tl;
                said[i] = LayerNames[i] + ": " + (cf != null ? Path.GetFileName(cf) : "NO PICTURE, plain colour")
                        + (nf != null ? " + normal" : "");
            }
            // Against repetition: the same pictures at a larger size, with another offset.
            // Noise mixes them, so the pattern does not form a grid.
            layers[L_TUNDRA_BIG] = Variant(layers[L_TUNDRA], "Tundra big", 2.7f, new Vector2(1.37f, 0.61f));
            layers[L_SNOW_BIG] = Variant(layers[L_SNOW], "Snow big", 2.9f, new Vector2(2.45f, 1.18f));
            td.terrainLayers = layers;

            laps.Mark("pictures");
            td.alphamapResolution = AR;
            td.SetAlphamaps(0, 0, soft);
            laps.Mark("layers");
            // Climate thread: seasonal snow cover (off by default, [Season] SnowCover); it keeps "soft" as today's look
            string snowInfo = null;
            try { snowInfo = CapeMercySnow.Attach(td, soft, sx0, sz0, S, nx, nz, g, x0, z0, h, mat, L_TUNDRA, L_TUNDRA_BIG, L_SNOW, L_SNOW_BIG, L_PATCH, dataDir); }
            catch (Exception e) { Plugin.Note("ERROR in the seasonal snow: " + e); }

            laps.Mark("snow cover");

            // the terrain object
            GameObject go = Terrain.CreateTerrainGameObject(td);
            go.name = "Cape Mercy ground (terrain)";
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(sx0 * scale, -baseY, sz0 * scale);
            go.transform.localRotation = Quaternion.identity;
            go.layer = 14; go.tag = "Terrain";   // the game's island layer
            Terrain t = go.GetComponent<Terrain>();
            t.drawTreesAndFoliage = false;
            t.allowAutoConnect = false;
            t.heightmapPixelError = 4f;
            t.basemapDistance = 400f;
            string matFrom;
            Terrain tpl = TemplateTerrain();
            if (tpl != null)
            {
                t.materialTemplate = tpl.materialTemplate;
                t.shadowCastingMode = tpl.shadowCastingMode;
                t.reflectionProbeUsage = tpl.reflectionProbeUsage;
                t.drawInstanced = tpl.drawInstanced;
                matFrom = "the game's terrain material '" + tpl.materialTemplate.name + "' (" + tpl.name + ")";
            }
            else
            {
                Shader sh = Shader.Find("Nature/Terrain/Standard") ?? Shader.Find("Nature/Terrain/Diffuse");
                if (sh == null) throw new Exception("no terrain shader found");
                t.materialTemplate = new Material(sh) { name = "cape mercy terrain" };
                matFrom = "Unity built-in terrain shader (" + sh.name + ")";
            }
            t.Flush();
            laps.Mark("object");

            return "terrain " + S.ToString("F0") + " m, " + HR + " height points, layers: " + string.Join("; ", said)
                + "; moss on " + (tundraPix > 0 ? 100f * mossPix / tundraPix : 0f).ToString("0.0") + "% of the tundra" + "; material: " + matFrom + (snowInfo != null ? "; " + snowInfo : "") + "; " + laps;
        }

        private static TerrainLayer Variant(TerrainLayer src, string name, float sizeMul, Vector2 offsetFrac)
        {
            var tl = new TerrainLayer();
            tl.name = "Cape Mercy " + name;
            tl.diffuseTexture = src.diffuseTexture;
            tl.normalMapTexture = src.normalMapTexture;
            tl.normalScale = src.normalScale;
            tl.tileSize = src.tileSize * sizeMul;
            tl.tileOffset = Vector2.Scale(tl.tileSize, offsetFrac);
            tl.metallic = 0f;
            tl.smoothness = 0f;
            return tl;
        }

        internal static float Fbm(float x, float z)
        {
            return 0.5f * Noise(x, z) + 0.3f * Noise(x * 2.1f + 17f, z * 2.1f - 5f) + 0.2f * Noise(x * 4.3f - 9f, z * 4.3f + 3f);
        }

        internal static float Noise(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(H(xi, zi), H(xi + 1, zi), fx), Mathf.Lerp(H(xi, zi + 1), H(xi + 1, zi + 1), fx), fz);
        }

        internal static float H(int i, int j)
        {
            uint x = (uint)(i * 73856093) ^ (uint)(j * 19349663);
            x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15;
            return (x & 0xFFFF) / 65535f;
        }
    }
}
