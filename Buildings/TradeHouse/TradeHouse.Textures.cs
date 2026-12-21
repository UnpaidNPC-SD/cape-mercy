using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Real wood pictures (ambientCG packs the user put in CapeMercy\textures) for the harbour buildings:
    // indoor floors, outdoor decks (porches, walkways, slipways, the whale deck), piles (also the dock posts), roofs.
    // Missing pack = the picture drawn in code stays. Piles and roofs are turned 90 degrees: the grain runs up the
    // pile, the shingle rows run along the ridge.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<string> _cfgTexFloor, _cfgTexDeck, _cfgTexPile, _cfgTexRoof;
        private static ConfigEntry<string> _cfgTexWall, _cfgTexStone, _cfgTexTimber, _cfgTexIron, _cfgTexCopper, _cfgTexNet, _cfgTexRope, _cfgTexLogs;
        private static Material _mRope;
        private static bool _timberStrips;
        private static ConfigEntry<int> _cfgStripBoards, _cfgDeckBoards;
        private static ConfigEntry<bool> _cfgFloorsLikeDeck;
        private static ConfigEntry<float> _cfgDeckSeamWidth, _cfgDeckSeamDark, _cfgDeckTile;
        private static Material _mDeck, _mPile;
        private static string _texNotes = "";

        private static void BindTextureConfig(ConfigFile cfg)
        {
            _cfgTexFloor = cfg.Bind("Textures", "FloorTexture", "Planks023A", "Picture of the indoor floors (ambientCG pack name in CapeMercy\\textures; empty = drawn in code).");
            _cfgTexDeck = cfg.Bind("Textures", "DeckTexture", "Planks023B", "Picture of the outdoor planks: porches, walkways, slipways, the whale deck.");
            _cfgDeckBoards = cfg.Bind("Textures", "DeckBoards", 12, "How many boards lie side by side in the deck picture (Planks023B: 12, evenly spaced). A dark seam is painted between them, because the picture's own faint seams vanish in the painterly style; 0 = no painted seams.");
            _cfgDeckSeamWidth = cfg.Bind("Textures", "DeckSeamWidth", 4f, "Width of the painted deck seams, in pixels of a 1024 px picture.");
            _cfgDeckSeamDark = cfg.Bind("Textures", "DeckSeamDarkness", 0.35f, "Brightness left in the middle of a deck seam (0 = black, 1 = no seam).");
            _cfgFloorsLikeDeck = cfg.Bind("Textures", "FloorsLikeDeck", true, "The indoor floors use the deck planks too (same picture, painted seams, board size), so all planks look alike (user's wish). false = FloorTexture.");
            _cfgDeckTile = cfg.Bind("Textures", "DeckTileM", 2f, "One deck picture covers this many metres (Planks023B, 12 boards: 2 m = boards of ~17 cm).");
            _cfgTexPile = cfg.Bind("Textures", "PileTexture", "Wood060", "Picture of the wooden piles and the dock posts.");
            _cfgTexRoof = cfg.Bind("Textures", "RoofTexture", "WoodSiding013", "Picture of the roofs (shingle rows).");
            _cfgTexWall = cfg.Bind("Textures", "WallTexture", "WoodSiding005", "Picture of the red board walls of the houses.");
            _cfgTexStone = cfg.Bind("Textures", "StoneTexture", "Bricks102", "Picture of the stone plinths (houses, woodsheds).");
            _cfgTexTimber = cfg.Bind("Textures", "TimberTexture2", "WoodSiding006",
                "Picture of the beams, posts, doors, frames, furniture. A siding pack (horizontal boards, name with 'Siding') is cut into board strips: the seams between the boards are removed and the grain runs along every beam.");
            _cfgStripBoards = cfg.Bind("Textures", "TimberBoards", 8, "How many boards are stacked in the timber siding picture (WoodSiding006: 8).");
            _cfgTexIron = cfg.Bind("Textures", "IronTexture", "Metal053C", "Picture of the iron (railings, fittings; the lighthouse too).");
            _cfgTexCopper = cfg.Bind("Textures", "CopperTexture", "Metal047B", "Picture of the lighthouse's copper roof.");
            _cfgTexNet = cfg.Bind("Textures", "NetTexture", "Net004B", "Picture of the fishing nets (needs the pack's _Opacity.jpg too).");
            _cfgTexRope = cfg.Bind("Textures", "RopeTexture", "Rope001", "Picture of the ropes and rope coils.");
            _cfgTexLogs = cfg.Bind("Textures", "LogsTexture", "Logs001", "Picture of the stacked firewood in the woodsheds.");
        }

        internal static string PileTexture { get { return _cfgTexPile != null ? _cfgTexPile.Value : ""; } }

        // a material from an ambientCG pack in CapeMercy\textures (null if the pack is missing); turn = rotate 90 degrees
        internal static Material WoodPack(string pack, bool turn, string name)
        {
            return Pack(pack, turn, name, Color.white, 0f, 0.08f);
        }

        internal static string IronTexture { get { return _cfgTexIron != null ? _cfgTexIron.Value : ""; } }
        internal static string CopperTexture { get { return _cfgTexCopper != null ? _cfgTexCopper.Value : ""; } }
        internal static string TimberTexture { get { return _cfgTexTimber != null ? _cfgTexTimber.Value : ""; } }

        internal static string TexDir()
        {
            return Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(TradeHouse).Assembly.Location), "CapeMercy"), "textures");
        }

        /// <summary>Main menu: the buildings' pictures in the background (the same packs as UseWoodPictures, the lighthouse and the woodsheds).</summary>
        internal static void PreparePictures()
        {
            if (_cfgTexFloor == null) return;
            string dir = TexDir(), timber = _cfgTexTimber.Value;
            string[] packs = { _cfgTexIron.Value, _cfgTexCopper.Value, timber, _cfgTexFloor.Value, _cfgTexDeck.Value, _cfgTexPile.Value, _cfgTexRoof.Value,
                               _cfgTexWall.Value, _cfgTexRope.Value, _cfgTexLogs.Value };
            foreach (string p in packs) PreparePack(dir, p, 0f);
            PreparePack(dir, _cfgTexStone.Value, IslandTerrain.StoneCold);
            if (string.IsNullOrEmpty(timber) || timber.IndexOf("siding", System.StringComparison.OrdinalIgnoreCase) < 0) return;
            int boards = Mathf.Clamp(_cfgStripBoards.Value, 1, 32);
            string cf = IslandTerrain.FindFile(dir, timber, "_Color.jpg"), nf = IslandTerrain.FindFile(dir, timber, "_NormalGL.jpg");
            MenuPrep.AddPicture(StripKey(cf, boards, false), cf, false, false, (px, w, h) => StripPixels(px, w, h, boards, false));
            MenuPrep.AddPicture(StripKey(nf, boards, true), nf, true, false, (px, w, h) => StripPixels(px, w, h, boards, true));
        }

        private static void PreparePack(string dir, string pack, float cold)
        {
            if (string.IsNullOrEmpty(pack)) return;
            IslandTerrain.PrepColor(IslandTerrain.FindFile(dir, pack, "_Color.jpg"), cold > 0f ? 0.9f : 1f, IslandTerrain.StoneHue, cold, true);
            IslandTerrain.PrepNormal(IslandTerrain.FindFile(dir, pack, "_NormalGL.jpg"), true);
        }

        // tint multiplies the picture (e.g. darker iron); metallic / gloss as the Standard shader takes them
        internal static Material Pack(string pack, bool turn, string name, Color tint, float metallic, float gloss, float cold = 0f)
        {
            if (string.IsNullOrEmpty(pack)) return null;
            string dir = Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(TradeHouse).Assembly.Location), "CapeMercy"), "textures");
            string cf = IslandTerrain.FindFile(dir, pack, "_Color.jpg");
            if (cf == null) return null;
            Texture2D col = IslandTerrain.LoadColor(cf, cold > 0f ? 0.9f : 1f, Color.grey, name, IslandTerrain.StoneHue, cold, true);
            Texture2D nrm = IslandTerrain.LoadNormal(IslandTerrain.FindFile(dir, pack, "_NormalGL.jpg"), name, true);
            if (turn)
            {
                col = Turn(col, false);
                if (nrm != null) nrm = Turn(nrm, true);
            }
            Material m = Lighthouse.Plain(name, tint, metallic, gloss);
            m.name = "cape mercy " + name;
            m.mainTexture = col;
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            return m;
        }

        // the net picture with its see-through holes (alpha from the pack's _Opacity.jpg); null if missing
        private static Material NetPack(out string from)
        {
            from = null;
            string pack = _cfgTexNet != null ? _cfgTexNet.Value : "";
            if (string.IsNullOrEmpty(pack)) return null;
            string dir = TexDir();
            string cf = IslandTerrain.FindFile(dir, pack, "_Color.jpg"), of = IslandTerrain.FindFile(dir, pack, "_Opacity.jpg");
            if (cf == null || of == null) return null;
            var c = new Texture2D(2, 2, TextureFormat.RGBA32, false); c.LoadImage(File.ReadAllBytes(cf));
            var o = new Texture2D(2, 2, TextureFormat.RGBA32, false); o.LoadImage(File.ReadAllBytes(of));
            if (c.width != o.width || c.height != o.height) { Object.Destroy(c); Object.Destroy(o); return null; }
            Color32[] cp = c.GetPixels32(), op = o.GetPixels32();
            for (int i = 0; i < cp.Length; i++) cp[i].a = op[i].r;
            var tex = new Texture2D(c.width, c.height, TextureFormat.RGBA32, true) { name = "cape mercy net " + pack, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, mipMapBias = -0.5f };
            tex.SetPixels32(cp); tex.Apply(true, false);
            Object.Destroy(c); Object.Destroy(o);
            from = pack;
            return new Material(Shader.Find("Standard")) { name = "cape mercy net", mainTexture = tex };
        }

        // Timber from a siding picture (n boards stacked, the grain along u): every board is cut out without the dark
        // seam (the middle half of its height: the boards are rounded, their edges dark) and stretched back to its full height, so a beam shows one board's grain
        // and no mossy groove; the joins between boards are blended over a few pixels.
        private static Material TimberStrips(string pack)
        {
            if (string.IsNullOrEmpty(pack) || pack.IndexOf("siding", System.StringComparison.OrdinalIgnoreCase) < 0) return null;
            string dir = TexDir();
            string cf = IslandTerrain.FindFile(dir, pack, "_Color.jpg");
            if (cf == null) return null;
            int boards = Mathf.Clamp(_cfgStripBoards.Value, 1, 32);
            Texture2D col = Strip(cf, boards, false);
            string nf = IslandTerrain.FindFile(dir, pack, "_NormalGL.jpg");
            Texture2D nrm = nf != null ? Strip(nf, boards, true) : null;
            Material m = Lighthouse.Plain("timber strips", Color.white, 0f, 0.08f);
            m.name = "cape mercy timber strips";
            m.mainTexture = col;
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            return m;
        }

        private static Texture2D Strip(string file, int boards, bool normal)
        {
            MenuPrep.Pixels p = MenuPrep.TakePicture(StripKey(file, boards, normal), file, normal, (px, pw, ph) => StripPixels(px, pw, ph, boards, normal));
            var tex = new Texture2D(p.W, p.H, TextureFormat.RGBA32, true, normal) { name = "cape mercy timber strips" + (normal ? " normal" : ""), wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            tex.SetPixels32(p.Px);
            tex.Apply(true, false);
            return tex;
        }

        private static string StripKey(string file, int boards, bool normal) { return "strip|" + file + "|" + boards + "|" + normal; }

        private static MenuPrep.Pixels StripPixels(Color32[] s, int w, int h, int boards, bool normal)
        {
            var o = new Color32[w * h];
            float bh = h / (float)boards;
            // Unity rows go bottom-up; the seams sit at the board edges either way
            for (int y = 0; y < h; y++)
            {
                int k = (int)(y / bh);
                float f = (y - k * bh) / bh;                   // 0..1 inside the output board
                float sy = k * bh + bh * (0.25f + 0.5f * f);  // the clean middle half of the source board
                int y0 = Mathf.Clamp((int)sy, 0, h - 1), y1 = Mathf.Min(y0 + 1, h - 1);
                float t = sy - (int)sy;
                // near the join, blend with the neighbouring board (wraps) so the change of board is soft
                float edge = Mathf.Min(f, 1f - f) * bh;
                int kn = f < 0.5f ? (k - 1 + boards) % boards : (k + 1) % boards;
                float fn = f < 0.5f ? 0.75f : 0.25f;
                int yn = Mathf.Clamp((int)(kn * bh + bh * fn), 0, h - 1);
                float wn = edge < 5f ? 0.5f * (1f - edge / 5f) : 0f;
                for (int x = 0; x < w; x++)
                {
                    Color32 a = s[y0 * w + x], b = s[y1 * w + x], c = s[yn * w + x];
                    float r = Mathf.Lerp(a.r, b.r, t), g = Mathf.Lerp(a.g, b.g, t), bl = Mathf.Lerp(a.b, b.b, t), al = Mathf.Lerp(a.a, b.a, t);
                    r = Mathf.Lerp(r, c.r, wn); g = Mathf.Lerp(g, c.g, wn); bl = Mathf.Lerp(bl, c.b, wn);
                    o[y * w + x] = new Color32((byte)r, (byte)g, (byte)bl, (byte)al);
                }
            }
            int nw = w, nh = h;
            if (normal)
            {
                o = IslandTerrain.SoftNormal(o, ref nw, ref nh);
                for (int i = 0; i < o.Length; i++) { byte x = o[i].r, y = o[i].g; o[i] = new Color32(255, y, y, x); }
            }
            else
            {
                for (int i = 0; i < o.Length; i++) o[i].a = 0;
                o = IslandTerrain.SoftBuilding(o, ref nw, ref nh);
            }
            return new MenuPrep.Pixels { Px = o, W = nw, H = nh };
        }

        // transposes the picture (u <-> v); a normal map (packed 1, y, y, x) gets its x and y swapped too
        internal static bool FloorsLikeDeck { get { return _cfgFloorsLikeDeck == null || _cfgFloorsLikeDeck.Value; } }
        internal static float DeckTile { get { return _cfgDeckTile != null ? Mathf.Max(0.25f, _cfgDeckTile.Value) : 1f; } }

        // Paints a dark seam between the boards of the deck picture (the boards are rows of the picture, evenly
        // spaced; their own seams are too faint once the painterly style has softened the picture).
        private static string DeckSeams(Material m)
        {
            int n = _cfgDeckBoards != null ? _cfgDeckBoards.Value : 0;
            var t = m.mainTexture as Texture2D;
            if (n <= 0 || t == null) return "";
            int w = t.width, h = t.height;
            Color32[] px = t.GetPixels32();
            float period = h / (float)n, half = Mathf.Max(0.75f, _cfgDeckSeamWidth.Value * h / 1024f * 0.5f), dark = Mathf.Clamp01(_cfgDeckSeamDark.Value);
            for (int y = 0; y < h; y++)
            {
                float d = Mathf.Repeat(y + 0.5f, period);
                d = Mathf.Min(d, period - d);                 // distance to the nearest seam (the picture's edge is one)
                if (d >= half * 1.6f) continue;
                float f = d <= half ? dark : Mathf.Lerp(dark, 1f, Mathf.SmoothStep(0f, 1f, (d - half) / (half * 0.6f)));
                for (int x = 0; x < w; x++)
                {
                    Color32 c = px[y * w + x];
                    px[y * w + x] = new Color32((byte)(c.r * f), (byte)(c.g * f), (byte)(c.b * f), c.a);
                }
            }
            t.SetPixels32(px);
            t.Apply(true, false);
            return " (" + n + " painted seams)";
        }

        private static Texture2D Turn(Texture2D t, bool normal)
        {
            int w = t.width, h = t.height;
            Color32[] src = t.GetPixels32();
            var dst = new Color32[w * h];
            for (int y = 0; y < w; y++)
                for (int x = 0; x < h; x++)
                {
                    Color32 c = src[x * w + y];
                    if (normal) c = new Color32(255, c.a, c.a, c.g);
                    dst[y * h + x] = c;
                }
            var r = new Texture2D(h, w, TextureFormat.RGBA32, true, normal) { name = t.name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            r.SetPixels32(dst);
            r.Apply(true, false);
            Object.Destroy(t);
            return r;
        }

        // called at the end of MakeMaterials: the real pictures replace the drawn ones where there are any
        private static void UseWoodPictures()
        {
            _texNotes = "";
            _mWall = _mFloor = _mTimber = _mRoof = _mStone = _mDeck = _mPile = null;   // DrawMissing makes what stays null
            Material m;
            if (_cfgTexFloor == null) return;
            if ((m = WoodPack(_cfgTexFloor.Value, false, "floor planks")) != null) { _mFloor = m; _texNotes += " floors " + _cfgTexFloor.Value; }
            if ((m = WoodPack(_cfgTexDeck.Value, false, "deck planks")) != null) { _mDeck = m; _texNotes += ", decks " + _cfgTexDeck.Value + DeckSeams(m); }
            if ((m = WoodPack(_cfgTexPile.Value, true, "piles")) != null) { _mPile = m; _texNotes += ", piles " + _cfgTexPile.Value; }
            if ((m = WoodPack(_cfgTexRoof.Value, true, "roof")) != null) { _mRoof = m; _texNotes += ", roofs " + _cfgTexRoof.Value; }
            if ((m = WoodPack(_cfgTexWall.Value, false, "walls")) != null) { _mWall = m; _texNotes += ", walls " + _cfgTexWall.Value; }
            if ((m = Pack(_cfgTexStone.Value, false, "stone", Color.white, 0f, 0.08f, IslandTerrain.StoneCold)) != null) { _mStone = m; _texNotes += ", stone " + _cfgTexStone.Value; }
            _timberStrips = false;
            if ((m = TimberStrips(_cfgTexTimber.Value)) != null) { _mTimber = m; _timberStrips = true; _texNotes += ", timber strips cut from " + _cfgTexTimber.Value; }
            else if ((m = WoodPack(_cfgTexTimber.Value, false, "timber")) != null) { _mTimber = m; _texNotes += ", timber " + _cfgTexTimber.Value; }
            if ((m = Pack(_cfgTexIron.Value, false, "iron", new Color(0.55f, 0.52f, 0.5f), 0.45f, 0.3f)) != null) { _mIron = m; _texNotes += ", iron " + _cfgTexIron.Value; }
            _mRope = WoodPack(_cfgTexRope.Value, false, "rope");
            if (_mRope != null) _texNotes += ", rope " + _cfgTexRope.Value;
            else _mRope = Lighthouse.Plain("rope", new Color(0.42f, 0.36f, 0.26f), 0f, 0.05f);
            if (_texNotes.Length == 0) _texNotes = " none (drawn in code)";
        }
    }
}
