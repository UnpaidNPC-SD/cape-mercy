using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // CAPE MERCY - the island's ground.
    //
    //  - The fixed map (CapeMercy\cm_ground.bin) was made by the tools\CapeMercyGen program:
    //    height and surface type (sea, shore, tundra, rock, snow, lake, village) for every grid point.
    //  - The ground is a Unity Terrain with real textures (IslandTerrain.cs). Fallback: the old mesh
    //    ground in 256 m chunks with levels of detail, collision, on the game's island layer (14).
    //    (Like the Tamarack Island mod - MIT.)
    //  - F9: tells how far and in which direction the island is from the player.
    //
    // Place -> world coordinates (by the game's map): x = longitude * 9000, z = (latitude - 36) * 9000,
    // then FloatingOriginManager.RealPosToShiftingPos, and it goes under "shiftingWorld".
    internal static class Island
    {
        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgLat;
        internal static ConfigEntry<float> CfgLon;
        internal static ConfigEntry<KeyCode> CfgWhereKey;
        internal static ConfigEntry<float> CfgScale;
        internal static ConfigEntry<float> CfgHeightScale;
        internal static ConfigEntry<bool> CfgTerrain;

        // surface types (the same as in the generator)
        private const byte SEA = 0, SHORE = 1, TUNDRA = 2, ROCK = 3, SNOW = 4, LAKE = 5, VILLAGE = 6;

        private const int Chunk = 64;          // one mesh chunk is this many grid cells
        private const int FarStep = 4;         // the far level uses every 4th point
        private const float SkipBelow = -19f;  // deeper sea floor is not built

        private static GameObject _root;
        internal static Transform RootTransform { get { return _root != null ? _root.transform : null; } }
        private static bool _failed;
        /// <summary>The island stands or will be built in this game (switched on, no error).</summary>
        internal static bool WillStand { get { return _root != null || (CfgOn != null && CfgOn.Value && !_failed); } }
        private static float _nextTry;

        // the loaded map
        private static int _nx, _nz;
        private static float _g, _x0, _z0;
        private static float[] _h;
        private static byte[] _mat;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Island", "Enabled", true, "Whether the island is created.");
            // Relocated 2026-12-18. To restore the previous location, set these defaults to 50.75f and 3f.
            CfgLat = cfg.Bind("Island", "Latitude", 51f, "Centre of the island: north latitude (degrees).");
            CfgLon = cfg.Bind("Island", "Longitude", -3f, "Centre of the island: east longitude (degrees; west = minus).");
            CfgWhereKey = cfg.Bind("Island", "WhereKey", KeyCode.F9, "This key tells how far away and in which direction the island is.");
            CfgScale = cfg.Bind("Island", "Scale", 1f,
                "For testing: the island's horizontal size is this many times the designed size (1 = unchanged; 0.1 = a tenth).");
            CfgHeightScale = cfg.Bind("Island", "HeightScale", 1f,
                "For testing: the island's height is this many times the designed height (1 = unchanged).");
            CfgTerrain = cfg.Bind("Island", "TerrainWithTextures", true,
                "true = Unity terrain with the textures of the CapeMercy folder; false = the old single-coloured mesh ground.");
            CfgRaise = cfg.Bind("Island", "LandRaiseM", 1f, "The land is raised by this many metres (the ice sheet joins it at this height).");
            IslandTerrain.BindConfig(cfg);
            IslandRocks.BindConfig(cfg);
            CapeMercyDock.BindConfig(cfg);
            Lighthouse.BindConfig(cfg);
            Igloo.BindConfig(cfg);
            Snowman.BindConfig(cfg);
            Monolith.BindConfig(cfg);
            Thing.BindConfig(cfg);
            PointRandy.BindConfig(cfg);
            Beacon.BindConfig(cfg);
            TradeHouse.BindConfig(cfg);
            IslandIce.BindConfig(cfg);
            IceFloes.BindConfig(cfg);
            CapeMercyEnv.BindConfig(cfg);
            IceTide.BindConfig(cfg);
            PerfMeter.BindConfig(cfg);
            WaveCalm.BindConfig(cfg);
            CapeMercyPort.BindConfig(cfg);
            Wreck.BindConfig(cfg);
            CapeMercySfx.BindConfig(cfg);
            WreckSilence.BindConfig();
        }

        internal static Vector3 RealCenter()
        {
            return new Vector3(CfgLon.Value * 9000f, 0f, (CfgLat.Value - 36f) * 9000f);
        }

        // Called by Plugin.Update every frame.
        internal static void Tick()
        {
            if (_root != null)
            {
                PerfMeter.Begin();
                try { TickIce(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the late ice build: " + e); }
                PerfMeter.Mark("TickIce");
                try { CapeMercyEnv.Tick(_root.transform); } catch (Exception e) { Plugin.NoteOnce("ERROR in the island region: " + e); }
                PerfMeter.Mark("CapeMercyEnv");
                try { CapeMercyPort.Tick(_root.transform); } catch (Exception e) { Plugin.NoteOnce("ERROR in the port: " + e); }
                PerfMeter.Mark("CapeMercyPort");
                try { TradeHouse.TickWindows(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the lit windows: " + e); }
                PerfMeter.Mark("TradeHouse");
                try { TradeHouse.TickLamps(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the oil lamps: " + e); }
                PerfMeter.Mark("TradeHouse");
                try { TradeHouse.TickFires(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the fireplace fires: " + e); }
                PerfMeter.Mark("TradeHouse");
                try { Lighthouse.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the lighthouse light: " + e); }
                PerfMeter.Mark("Lighthouse");
                try { Beacon.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the beacon fires: " + e); }
                PerfMeter.Mark("Beacon");
                try { CapeMercySfx.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the ice sounds: " + e); }
                PerfMeter.Mark("CapeMercySfx");
                try { Wreck.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the wreck: " + e); }
                PerfMeter.Mark("Wreck");
                try { Monolith.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the monolith: " + e); }
                PerfMeter.Mark("Monolith");
                try { PointRandy.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in Point Randy: " + e); }
                PerfMeter.Mark("PointRandy");
                try { SnowGlobeSpots.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the snow globe places: " + e); }
                PerfMeter.Mark("SnowGlobeSpots");
                try { Thing.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the Thing: " + e); }
                PerfMeter.Mark("Thing");
                try { IceFloes.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the seasonal floe field: " + e); }
                PerfMeter.Mark("IceFloes");
                // after the wreck: a wreck built this frame is found with the ice's current move
                try { IslandRange.Tick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the island range: " + e); }
                PerfMeter.Mark("IslandRange");
                try { IceTide.Tick(_root.transform); } catch (Exception e) { Plugin.NoteOnce("ERROR in the ice tide: " + e); }
                PerfMeter.Mark("IceTide");
                try { WaveCalm.Tick(_root.transform); } catch (Exception e) { Plugin.NoteOnce("ERROR in the wave calm: " + e); }
                PerfMeter.Mark("WaveCalm");
                PerfMeter.End();
            }
            // not a Dev key: the user marks places with it, DevMode on or off
            if (CfgWhereKey.Value != KeyCode.None && Input.GetKeyDown(CfgWhereKey.Value))
            {
                try { SayWhere(); }
                catch (Exception e) { Plugin.Note("ERROR while telling the island's position: " + e); }
            }

            if (!CfgOn.Value || _failed || _root != null) return;
            if (!_prepared) PrepareInMenu();
            if (Time.unscaledTime < _nextTry) return;
            _nextTry = Time.unscaledTime + 2f;
            if (!GameState.playing || GameState.currentlyLoading) return;
            if (Refs.shiftingWorld == null || FloatingOriginManager.instance == null) return;

            try { Build(); }
            catch (Exception e)
            {
                _failed = true;
                if (_root != null) UnityEngine.Object.Destroy(_root);
                _root = null;
                Plugin.Note("ERROR: the island was not built: " + e);
            }
        }

        // Main menu: the sums and pictures of the island are begun on background threads (Core/MenuPrep.cs). Nothing is put
        // into the scene: Build places everything at the same time and in the same order, it only finds the results ready.
        // The steps' order matters: the stones and the snow surface use the trodden paths that the snow cover's sums find.
        private static bool _prepared;
        private static void PrepareInMenu()
        {
            _prepared = true;
            if (!MenuPrep.On || GameState.playing || !CfgTerrain.Value) return;
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                LoadMap();
                string dir = DataDir();
                float s = Mathf.Clamp(CfgScale.Value, 0.02f, 1f), sv = Mathf.Clamp(CfgHeightScale.Value, 0.02f, 1f);
                float S, sx0, sz0;
                IslandTerrain.Square(_nx, _nz, _g, _x0, _z0, out S, out sx0, out sz0);
                IslandTerrain.Prepare(_nx, _nz, _g, _x0, _z0, _h, _mat, sv, dir);
                CapeMercySnow.Prepare(IslandTerrain.AR, sx0, sz0, S, _nx, _nz, _g, _x0, _z0, _h, _mat);
                IslandRocks.Prepare(_nx, _nz, _g, _x0, _z0, _h, _mat);
                Lighthouse.Prepare(dir);
                TradeHouse.PreparePictures();
                SnowSurface.Prepare(sx0 * s, sz0 * s, S * s, dir);
                IslandIce.PreparePictures(dir);
                IceFloes.PreparePictures(dir);
                MenuPrep.Start();
                Plugin.Note("Cape Mercy: preparation begun in the main menu (" + sw.ElapsedMilliseconds + " ms).");
            }
            catch (Exception e) { Plugin.Note("ERROR in the menu preparation (the island is then built as before): " + e); }
        }

        // ------------------------------------------------------------ loading the map

        private static string DataDir()
        {
            return Path.Combine(Path.GetDirectoryName(typeof(Island).Assembly.Location), "CapeMercy");
        }

        private static void LoadMap()
        {
            if (_h != null) return;
            try { ReadMap(); }
            catch { _h = null; throw; }   // no half-read map for the next try
        }

        private static void ReadMap()
        {
            string file = Path.Combine(DataDir(), "cm_ground.bin");
            if (!File.Exists(file)) throw new Exception("map not found: " + file);
            using (var br = new BinaryReader(File.OpenRead(file)))
            {
                string magic = Encoding.ASCII.GetString(br.ReadBytes(4));
                if (magic != "CMG1") throw new Exception("unknown map format: " + magic);
                _nx = br.ReadInt32(); _nz = br.ReadInt32();
                _g = br.ReadSingle(); _x0 = br.ReadSingle(); _z0 = br.ReadSingle();
                _h = new float[_nx * _nz];
                for (int k = 0; k < _h.Length; k++) _h[k] = br.ReadSingle();
                _mat = br.ReadBytes(_nx * _nz);
                if (_mat.Length != _nx * _nz) throw new Exception("the map file is truncated");
            }
            DeepenBay();
            RaiseLand();
        }

        // The land is raised (by default 1 m; the ice sheet joins it at this height), so the waves
        // do not show through the island and the ice. In the shore band (-1.5..+0.5 m) it is gradual,
        // so the shore has no step; deep water does not change.
        private static void RaiseLand()
        {
            float up = CfgRaise != null ? CfgRaise.Value : 1f;
            if (up <= 0f) return;
            for (int k = 0; k < _h.Length; k++)
            {
                float t = Mathf.Clamp01((_h[k] + 1.5f) / 2f);
                _h[k] += up * t * t * (3f - 2f * t);
            }
        }
        internal static ConfigEntry<float> CfgRaise;

        // The water of the north bay (the harbour) and the channel is naturally shallow: we deepen it to about 9 m,
        // so ships can sail in. Along the shore with a short, steep "quay" slope.
        // Area: x -250..10 m, z from 60 m to the north edge of the map, with a 20 m transition at the edges.
        private static void DeepenBay()
        {
            const float Deep = -9f;
            int changed = 0;
            for (int j = 0; j < _nz; j++)
            {
                float z = _z0 + j * _g;
                if (z < 60f) continue;
                for (int i = 0; i < _nx; i++)
                {
                    float x = _x0 + i * _g;
                    if (x < -250f || x > 10f) continue;
                    int k = j * _nx + i;
                    float h = _h[k];
                    if (h >= 0f) continue;
                    float wgt = Mathf.Clamp01((x + 250f) / 20f) * Mathf.Clamp01((10f - x) / 20f) * Mathf.Clamp01((z - 60f) / 20f);   // the transition falls on land: no straight edge along the shore
                    float target = Mathf.Min(h, Deep * Mathf.Clamp01(-h / 2.5f));
                    float nh = Mathf.Lerp(h, target, wgt);
                    if (nh < h - 0.01f) { _h[k] = nh; changed++; }
                }
            }
            Plugin.Note("Cape Mercy: bay deepened (" + changed + " points, about " + (-Deep).ToString("F0") + " m).");
        }

        private static float H(int i, int j)
        {
            return _h[Mathf.Clamp(j, 0, _nz - 1) * _nx + Mathf.Clamp(i, 0, _nx - 1)];
        }

        // ------------------------------------------------------------ colours (fallback ground)

        private static Color MatColor(byte m, float y)
        {
            switch (m)
            {
                // dark, greyish shades (the game's lights warm the colours, so they are kept muted)
                case SHORE: return new Color(0.19f, 0.18f, 0.17f);   // dark gravel
                case TUNDRA: return new Color(0.15f, 0.15f, 0.11f);  // (the pattern gives moss and dry grass)
                case ROCK: return new Color(0.17f, 0.17f, 0.18f);    // dark grey rock
                case SNOW: return new Color(0.70f, 0.72f, 0.76f);    // dull, greyish snow
                case LAKE: return new Color(0.48f, 0.57f, 0.64f);    // frozen lake
                case VILLAGE: return new Color(0.18f, 0.16f, 0.14f); // trodden earth
                default:                                             // sea floor: dark gravel
                    float t = Mathf.InverseLerp(0f, -15f, y);
                    return Color.Lerp(new Color(0.19f, 0.18f, 0.17f), new Color(0.10f, 0.11f, 0.11f), t);
            }
        }

        // a simple "random" that always gives the same value for a grid point (for small colour changes)
        private static float Hash(int i, int j)
        {
            uint x = (uint)(i * 73856093) ^ (uint)(j * 19349663);
            x ^= x >> 13; x *= 0x5bd1e995; x ^= x >> 15;
            return (x & 0xFFFF) / 65535f;
        }

        // value noise (0..1) measured in world metres, always the same
        private static float VNoise(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            float a = Hash(xi, zi), b = Hash(xi + 1, zi), c = Hash(xi, zi + 1), d = Hash(xi + 1, zi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }

        private static float Fbm(float x, float z)
        {
            return 0.5f * VNoise(x, z) + 0.3f * VNoise(x * 2.1f + 17f, z * 2.1f - 5f) + 0.2f * VNoise(x * 4.3f - 9f, z * 4.3f + 3f);
        }

        // The surface pattern per ground type (the colour is already the type's base colour).
        private static Color Detail(byte m, Color c, float x, float z)
        {
            float big = Fbm(x / 9f, z / 9f);          // big patches (~10 m)
            float mid = Fbm(x / 2.2f + 40f, z / 2.2f); // medium (~2 m)
            float fine = Hash(Mathf.FloorToInt(x * 2.5f), Mathf.FloorToInt(z * 2.5f)); // fine grain
            switch (m)
            {
                case TUNDRA:
                {
                    // patches of moss (dark green) and dry grass (brown), here and there pale lichen
                    Color moss = new Color(0.11f, 0.13f, 0.08f), dry = new Color(0.19f, 0.16f, 0.11f);
                    Color t = Color.Lerp(moss, dry, Mathf.SmoothStep(0.25f, 0.75f, big));
                    t *= 0.85f + 0.3f * mid;
                    if (fine > 0.93f) t = Color.Lerp(t, new Color(0.28f, 0.28f, 0.22f), 0.6f);
                    if (fine < 0.05f) t *= 0.7f;
                    return t;
                }
                case ROCK:
                {
                    Color r = c * (0.75f + 0.5f * big) * (0.9f + 0.2f * mid);
                    float crack = Mathf.Abs(Fbm(x / 3.5f - 11f, z / 1.8f + 7f) - 0.5f); // layered cracks
                    if (crack < 0.025f) r *= 0.55f;
                    return r * (0.93f + 0.14f * fine);
                }
                case SHORE:
                {
                    // gravel: small stones of different shades
                    float peb = Hash(Mathf.FloorToInt(x * 4f), Mathf.FloorToInt(z * 4f));
                    return c * (0.7f + 0.6f * peb) * (0.9f + 0.2f * big);
                }
                case SNOW:
                {
                    Color s = c * (0.94f + 0.08f * mid + 0.03f * fine);
                    // the dark ground shows through the thin snow here and there
                    float thin = Mathf.SmoothStep(0.72f, 0.82f, big);
                    return Color.Lerp(s, MatColor(ROCK, 1f) * 0.9f, thin * 0.8f);
                }
                case LAKE:
                    return c * (0.95f + 0.1f * big);
                default:
                    return c * (0.85f + 0.3f * mid) * (0.95f + 0.1f * fine);
            }
        }

        private const int TexPerCell = 3; // the colour map has this many pixels per grid cell

        private static Texture2D MakeColorMap()
        {
            int w = _nx * TexPerCell, hgt = _nz * TexPerCell;
            var tex = new Texture2D(w, hgt, TextureFormat.RGB24, true);
            tex.name = "cape mercy ground colours";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 8;
            var px = new Color32[w * hgt];
            for (int ty = 0; ty < hgt; ty++)
            {
                float gy = (ty + 0.5f) / TexPerCell - 0.5f;
                int j0 = Mathf.Clamp(Mathf.FloorToInt(gy), 0, _nz - 1), j1 = Mathf.Min(j0 + 1, _nz - 1);
                float fy = Mathf.Clamp01(gy - j0);
                for (int tx = 0; tx < w; tx++)
                {
                    float gx = (tx + 0.5f) / TexPerCell - 0.5f;
                    int i0 = Mathf.Clamp(Mathf.FloorToInt(gx), 0, _nx - 1), i1 = Mathf.Min(i0 + 1, _nx - 1);
                    float fx = Mathf.Clamp01(gx - i0);
                    float x = _x0 + gx * _g, z = _z0 + gy * _g;
                    // the type of the four neighbouring grid points, with a noise-blurred edge
                    float jx = fx + (VNoise(x * 0.7f, z * 0.7f) - 0.5f) * 0.8f;
                    float jz = fy + (VNoise(x * 0.7f + 31f, z * 0.7f) - 0.5f) * 0.8f;
                    int ii = jx < 0.5f ? i0 : i1, jj = jz < 0.5f ? j0 : j1;
                    int k = jj * _nx + ii;
                    float y = Mathf.Lerp(Mathf.Lerp(_h[j0 * _nx + i0], _h[j0 * _nx + i1], fx),
                                         Mathf.Lerp(_h[j1 * _nx + i0], _h[j1 * _nx + i1], fx), fy);
                    Color c = Detail(_mat[k], MatColor(_mat[k], y), x, z);
                    px[ty * w + tx] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Material MakeMaterial(Texture2D colors, out string from)
        {
            Material src = null;
            from = "Standard (the game's island material was not found)";
            if (Refs.islands != null)
            {
                foreach (Transform t in Refs.islands)
                {
                    if (t == null || src != null) continue;
                    foreach (MeshRenderer mr in t.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (mr != null && mr.name.StartsWith("island_terrain_original") && mr.sharedMaterial != null
                            && mr.sharedMaterial.mainTexture != null)
                        {
                            src = mr.sharedMaterial;
                            from = "the game's island material '" + src.name + "' (shader " + src.shader.name + ", " + t.name + ")";
                            break;
                        }
                    }
                }
            }
            Material m = src != null ? new Material(src) : new Material(Shader.Find("Standard"));
            m.name = "cape mercy ground";
            m.mainTexture = colors;
            m.mainTextureScale = Vector2.one;
            m.mainTextureOffset = Vector2.zero;
            m.color = Color.white;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_DetailAlbedoMap")) m.SetTexture("_DetailAlbedoMap", null);
            return m;
        }

        // ------------------------------------------------------------ building the ground (fallback)

        private static Mesh MakeChunkMesh(int ci, int cj, int w, int d, int step, string name, bool skirt = true)
        {
            int vw = w / step + 1, vd = d / step + 1;
            var verts = new List<Vector3>(vw * vd);
            var norms = new List<Vector3>(vw * vd);
            var uvs = new List<Vector2>(vw * vd);
            var idx = new List<int>((vw - 1) * (vd - 1) * 6);
            for (int b = 0; b < vd; b++)
            {
                int j = Mathf.Min(cj + b * step, cj + d);
                for (int a = 0; a < vw; a++)
                {
                    int i = Mathf.Min(ci + a * step, ci + w);
                    float x = _x0 + i * _g, z = _z0 + j * _g;
                    float dx = (H(i + 1, j) - H(i - 1, j)) / (2f * _g);
                    float dz = (H(i, j + 1) - H(i, j - 1)) / (2f * _g);
                    verts.Add(new Vector3(x, H(i, j), z));
                    norms.Add(new Vector3(-dx, 1f, -dz).normalized);
                    uvs.Add(new Vector2((i + 0.5f) / _nx, (j + 0.5f) / _nz));
                }
            }
            for (int b = 0; b < vd - 1; b++)
                for (int a = 0; a < vw - 1; a++)
                {
                    int p = b * vw + a, q = p + 1, r = p + vw, s = r + 1;
                    if (Mathf.Max(Mathf.Max(verts[p].y, verts[q].y), Mathf.Max(verts[r].y, verts[s].y)) < SkipBelow) continue;
                    idx.Add(p); idx.Add(r); idx.Add(s);
                    idx.Add(p); idx.Add(s); idx.Add(q);
                }
            if (idx.Count == 0) return null;

            // "Skirt": a short band hanging down along the chunk's edges. If the neighbouring chunk is shown
            // at another level of detail, it hides the thin gaps that open between them.
            if (skirt)
            {
                float drop = 0.6f + 0.5f * step * _g;
                var edges = new List<int[]>();
                var e0 = new int[vw]; var e1 = new int[vw];
                for (int a = 0; a < vw; a++) { e0[a] = a; e1[a] = (vd - 1) * vw + a; }
                var e2 = new int[vd]; var e3 = new int[vd];
                for (int b = 0; b < vd; b++) { e2[b] = b * vw; e3[b] = b * vw + vw - 1; }
                edges.Add(e0); edges.Add(e1); edges.Add(e2); edges.Add(e3);
                foreach (int[] e in edges)
                {
                    int start = verts.Count;
                    for (int n = 0; n < e.Length; n++)
                    {
                        Vector3 v = verts[e[n]];
                        verts.Add(new Vector3(v.x, v.y - drop, v.z));
                        norms.Add(norms[e[n]]);
                        uvs.Add(uvs[e[n]]);
                    }
                    for (int n = 0; n < e.Length - 1; n++)
                    {
                        if (Mathf.Max(verts[e[n]].y, verts[e[n + 1]].y) < SkipBelow) continue;
                        int p = e[n], q = e[n + 1], r = start + n, s = start + n + 1;
                        // visible from both sides
                        idx.Add(p); idx.Add(q); idx.Add(s); idx.Add(p); idx.Add(s); idx.Add(r);
                        idx.Add(p); idx.Add(s); idx.Add(q); idx.Add(p); idx.Add(r); idx.Add(s);
                    }
                }
            }

            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void Build()
        {
            LoadMap();

            Vector3 pos = FloatingOriginManager.instance.RealPosToShiftingPos(RealCenter());
            pos.y = 0f;

            _root = new GameObject("Cape Mercy");
            _root.transform.SetParent(Refs.shiftingWorld, true);
            _root.transform.position = pos;
            _root.transform.rotation = Quaternion.identity;
            float s = Mathf.Clamp(CfgScale.Value, 0.02f, 1f);
            float sv = Mathf.Clamp(CfgHeightScale.Value, 0.02f, 1f);
            _root.transform.localScale = Vector3.one;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            Vector3 globe0 = FloatingOriginManager.instance.GetGlobeCoords(_root.transform);
            // 1) Unity Terrain with real textures (this is the normal way)
            if (CfgTerrain.Value)
            {
                try
                {
                    IslandRange.Reset(_root.transform);
                    string info = null;
                    IslandRange.Land(() => info = IslandTerrain.Build(_root.transform, _nx, _nz, _g, _x0, _z0, _h, _mat, s, sv, DataDir()), true);
                    LogNearbyIslands();
                    Plugin.Note("Cape Mercy built (terrain): " + CfgLat.Value.ToString("F3") + " N, " + CfgLon.Value.ToString("F3") + " E (the game reads "
                        + globe0.z.ToString("F3") + " N, " + globe0.x.ToString("F3") + " E); " + info + "; " + sw.ElapsedMilliseconds + " ms.");
                    // the lighthouse first: it levels the ground under itself, the stones come after it
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + Lighthouse.Build(_root.transform, DataDir()) + "."), true); }
                    catch (Exception le) { Plugin.Note("ERROR: the lighthouse was not built: " + le); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + IslandRocks.Build(_root.transform, _nx, _nz, _g, _x0, _z0, _h, _mat) + ".")); }
                    catch (Exception re) { Plugin.Note("ERROR: the rocks were not built: " + re); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.Build(_root.transform) + ".")); }
                    catch (Exception te) { Plugin.Note("ERROR: the trading house was not built: " + te); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildFishHouse(_root.transform) + ".")); }
                    catch (Exception fe) { Plugin.Note("ERROR: the fish house was not built: " + fe); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildWhaleStation(_root.transform) + ".")); }
                    catch (Exception we) { Plugin.Note("ERROR: the whale station was not built: " + we); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildInn(_root.transform) + ".")); }
                    catch (Exception ie) { Plugin.Note("ERROR: the inn was not built: " + ie); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildMarketHall(_root.transform) + ".")); }
                    catch (Exception mhe) { Plugin.Note("ERROR: the market hall was not built: " + mhe); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildDwellings(_root.transform) + ".")); }
                    catch (Exception dwe) { Plugin.Note("ERROR: the dwellings were not built: " + dwe); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildBoathouse(_root.transform) + ".")); }
                    catch (Exception be) { Plugin.Note("ERROR: the boathouse was not built: " + be); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildVillage(_root.transform) + ".")); }
                    catch (Exception ve) { Plugin.Note("ERROR: the village things were not built: " + ve); }
                    try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildLampPosts(_root.transform) + "; " + TradeHouse.LampReport() + "; " + TradeHouse.FireReport() + ".")); }
                    catch (Exception lpe) { Plugin.Note("ERROR: the lamp posts were not built: " + lpe); }
                    BuildShoreThings();
                    // The dock's bollards must exist when the game ties a saved boat to them, so the dock is built now, not with the ice.
                    try { IslandIce.Prepare(_nx, _nz, _g, _x0, _z0, _h, IceOthers()); BuildDock(); }
                    catch (Exception de) { Plugin.Note("ERROR: the dock was not built: " + de); }
                    Plugin.Note("Cape Mercy: the island itself (land, houses, shore things) was built in " + sw.ElapsedMilliseconds + " ms; the ice waits for the player. " + MenuPrep.Report() + ".");
                    MenuPrep.IslandDone();
                    _iceSteps.Clear(); _iceNames.Clear(); _iceRun = null; _icePending = true; _iceSave = null; _iceCheck = 0f;
                    TickIce();
                    return;
                }
                catch (Exception e)
                {
                    Plugin.Note("The terrain failed, building the old mesh ground instead. Error: " + e);
                    foreach (Transform ch in _root.transform) UnityEngine.Object.Destroy(ch.gameObject);
                    IslandRange.Reset(null);   // the fallback ground is not streamed
                }
            }
            // 2) fallback: the old ground made of mesh chunks
            _root.transform.localScale = new Vector3(s, sv, s);
            Texture2D colors = MakeColorMap();
            long texMs = sw.ElapsedMilliseconds;
            string matFrom;
            Material mat = MakeMaterial(colors, out matFrom);

            GameObject ground = new GameObject("ground");
            ground.transform.SetParent(_root.transform, false);

            int chunks = 0, nearTris = 0, farTris = 0;
            for (int cj = 0; cj < _nz - 1; cj += Chunk)
            {
                for (int ci = 0; ci < _nx - 1; ci += Chunk)
                {
                    int w = Mathf.Min(Chunk, _nx - 1 - ci);
                    int d = Mathf.Min(Chunk, _nz - 1 - cj);
                    Mesh near = MakeChunkMesh(ci, cj, w, d, 1, "cape mercy ground " + ci + "," + cj);
                    if (near == null) continue;
                    Mesh mid = MakeChunkMesh(ci, cj, w, d, 2, "cape mercy ground mid " + ci + "," + cj);
                    Mesh far = MakeChunkMesh(ci, cj, w, d, FarStep, "cape mercy ground far " + ci + "," + cj);

                    GameObject piece = new GameObject("ground " + ci + "," + cj);
                    piece.transform.SetParent(ground.transform, false);
                    piece.layer = 14; piece.tag = "Terrain"; // the game's island layer
                    // the collider needs a mesh without the skirt; it overlaps the neighbours by one cell,
                    // so nobody can slip through at the chunk edges
                    int ki = Mathf.Max(0, ci - 1), kj = Mathf.Max(0, cj - 1);
                    int kw = Mathf.Min(_nx - 1, ci + w + 1) - ki, kd = Mathf.Min(_nz - 1, cj + d + 1) - kj;
                    piece.AddComponent<MeshCollider>().sharedMesh =
                        MakeChunkMesh(ki, kj, kw, kd, 1, "cape mercy collider " + ci + "," + cj, false);

                    GameObject g0 = new GameObject("near");
                    g0.transform.SetParent(piece.transform, false);
                    g0.layer = 14;
                    g0.AddComponent<MeshFilter>().sharedMesh = near;
                    MeshRenderer r0 = g0.AddComponent<MeshRenderer>();
                    r0.sharedMaterial = mat;
                    r0.shadowCastingMode = ShadowCastingMode.TwoSided;

                    // three levels of detail: near, medium and far grid
                    var lods = new List<LOD>();
                    lods.Add(new LOD(0.25f, new Renderer[] { r0 }));
                    if (mid != null)
                    {
                        GameObject gm = new GameObject("mid");
                        gm.transform.SetParent(piece.transform, false);
                        gm.layer = 14;
                        gm.AddComponent<MeshFilter>().sharedMesh = mid;
                        MeshRenderer rm = gm.AddComponent<MeshRenderer>();
                        rm.sharedMaterial = mat;
                        rm.shadowCastingMode = ShadowCastingMode.On;
                        lods.Add(new LOD(0.06f, new Renderer[] { rm }));
                    }
                    if (far != null)
                    {
                        GameObject g1 = new GameObject("far");
                        g1.transform.SetParent(piece.transform, false);
                        g1.layer = 14;
                        g1.AddComponent<MeshFilter>().sharedMesh = far;
                        MeshRenderer r1 = g1.AddComponent<MeshRenderer>();
                        r1.sharedMaterial = mat;
                        r1.shadowCastingMode = ShadowCastingMode.On;
                        lods.Add(new LOD(0f, new Renderer[] { r1 })); // 0 = never disappears
                        farTris += far.triangles.Length / 3;
                    }
                    LODGroup lg = piece.AddComponent<LODGroup>();
                    lg.SetLODs(lods.ToArray());
                    lg.RecalculateBounds();

                    chunks++;
                    nearTris += near.triangles.Length / 3;
                }
            }

            LogNearbyIslands();

            Vector3 globe = FloatingOriginManager.instance.GetGlobeCoords(_root.transform);
            Plugin.Note("Cape Mercy built: " + CfgLat.Value.ToString("F2") + " N, " + CfgLon.Value.ToString("F2") + " E (the game reads "
                + globe.z.ToString("F3") + " N, " + globe.x.ToString("F3") + " E); scale " + s + ", height scale " + sv + "; map " + _nx + " x " + _nz + " points (" + _g + " m); "
                + chunks + " mesh chunks, near " + nearTris + " / far " + farTris + " triangles; colour map "
                + colors.width + " x " + colors.height + " (" + texMs + " ms), total " + sw.ElapsedMilliseconds + " ms; material: " + matFrom + ".");
            _icePending = false;
            BuildShoreThings();
            BuildIce();
        }

        // Things on the bare LAND (Point Randy). What stands on the dock ice (tree, skeleton, props, bone posts) is built
        // after the ice in QueueIce: a ray finds the ice top only then.
        private static void BuildShoreThings()
        {
            // Point Randy sits on the land rocks
            try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + PointRandy.Build(_root.transform) + ".")); }
            catch (Exception e) { Plugin.Note("ERROR: Point Randy was not built: " + e); }
        }

        // The ice and what stands on it takes long to build: not at the start of a game far away, only when the player
        // comes near (at once if the save already has the player, their boat or their things there).
        private const float IceBuildDistance = 6000f, IceKeepDistance = 3000f, IceNowDistance = 2500f;
        private static bool _icePending;
        private static object _iceSave;
        private static float _iceCheck;

        private static void TickIce()
        {
            if (_iceRun != null || _iceSteps.Count > 0)
            {
                // the game has just put the passed out player here (Recovery): the rest at once, they must not fall into the water
                if (GameState.recovering && Plugin.MainCam != null && Flat(Plugin.MainCam.transform.position) < IceNowDistance)
                {
                    RunIceSteps();
                    MenuPrep.IceDone();
                    Plugin.Note("Cape Mercy: the rest of the ice was built at once (recovery at the island).");
                    return;
                }
                // one step a frame: a stall of a second or two instead of one long freeze
                if (Time.unscaledTime < _iceWait) return;   // after a heavy step the game gets a breather
                bool sheet = _iceRun != null;   // the ice sheet reads no land: no need to lift the land every frame
                if (!sheet) _iceName = _iceNames.Dequeue();
                Action step = sheet ? () => { if (!_iceRun.MoveNext()) _iceRun = null; } : _iceSteps.Dequeue();
                float t0 = Time.realtimeSinceStartup;
                try { if (sheet) step(); else IslandRange.AtFullHeight(step); }
                catch (Exception e) { _iceRun = null; Plugin.Note("ERROR: a late ice step failed: " + e); }
                int ms = (int)((Time.realtimeSinceStartup - t0) * 1000f);
                if (ms > 60 && !sheet) _iceWait = Time.unscaledTime + 0.4f;
                if (ms > 60) Plugin.Note("Cape Mercy: a late ice step (" + (sheet ? "ice sheet slice" : _iceName) + ") took " + ms + " ms.");
                if (_iceRun == null && _iceSteps.Count == 0) MenuPrep.IceDone();
                if (_iceRun == null && _iceSteps.Count == 0) Plugin.Note("Cape Mercy: the ice and what stands on it was built in " + (long)((Time.realtimeSinceStartup - _iceStart) * 1000f) + " ms (over several frames).");
                return;
            }
            if (!_icePending || (Time.unscaledTime < _iceCheck && !GameState.recovering)) return;
            _iceCheck = Time.unscaledTime + 1f;
            if (!GameState.playing || GameState.currentlyLoading) return;
            bool newSave = !ReferenceEquals(_iceSave, GameState.modData);
            _iceSave = GameState.modData;
            Camera cam = Plugin.MainCam;
            bool near = cam != null && Flat(cam.transform.position) < IceBuildDistance;
            // on a loaded save (or a teleport) the player or the boat is at the island at once: everything is built in one go
            // (a freeze, but nobody falls into the water or is hit by ice that appears later)
            bool close = cam != null && Flat(cam.transform.position) < IceNowDistance;
            bool own = newSave && OwnThingsNear();
            if (!near && !own) return;
            _icePending = false;
            _iceStart = Time.realtimeSinceStartup; _iceN = 0;
            if (close || own)
            {
                BuildIce();
                MenuPrep.IceDone();
                Plugin.Note("Cape Mercy ice: " + MenuPrep.Report() + ".");
                Plugin.Note("Cape Mercy: the ice and what stands on it was built at once in " + (long)((Time.realtimeSinceStartup - _iceStart) * 1000f) + " ms (" + (close ? "you are at the island" : "your boat or things are near") + ").");
                return;
            }
            QueueIce();
        }

        private static readonly Queue<Action> _iceSteps = new Queue<Action>();
        private static System.Collections.IEnumerator _iceRun;   // a step that spreads itself over frames (the ice sheet)
        private static float _iceStart, _iceWait; private static int _iceN;

        // the late build in order (each step may use the ones before it), one step per frame
        private static readonly Queue<string> _iceNames = new Queue<string>();
        private static string _iceName = "";
        private static void Q(string name, Action a) { _iceNames.Enqueue(name); _iceSteps.Enqueue(a); }

        private static void QueueIce()
        {
            _iceSteps.Clear(); _iceNames.Clear(); _iceRun = null;
            if (!IslandIce.CfgOn.Value) return;   // no ice: nothing stands on it
            Q("ice sheet", () => _iceRun = BuildIceSheet());
            Q("floes", BuildFloes);
            Q("beacons", () => { try { Plugin.Note("Cape Mercy " + Beacon.Build(_root.transform) + "."); } catch (Exception e) { Plugin.Note("ERROR: the beacons were not built: " + e); } });
            Q("wreck", () => { try { Plugin.Note("Cape Mercy " + Wreck.Build(_root.transform) + "."); } catch (Exception e) { Plugin.Note("ERROR: the wreck was not built: " + e); } });
            Q("monolith", () => { try { Plugin.Note("Cape Mercy " + Monolith.Build(_root.transform) + "."); } catch (Exception e) { Plugin.Note("ERROR: the monolith was not built: " + e); } });
            Q("thing", () => { try { Plugin.Note("Cape Mercy " + Thing.Build(_root.transform) + "."); } catch (Exception e) { Plugin.Note("ERROR: the Thing was not built: " + e); } });
            Q("igloo", () => { try { Plugin.Note("Cape Mercy " + Igloo.Build(_root.transform) + "."); } catch (Exception e) { Plugin.Note("ERROR: the igloo was not built: " + e); } });
            // all these stand on the dock ice (the tree and its presents, the whale skeleton, the prop showroom): after the ice
            Q("christmas tree", () => { try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildChristmasTree(_root.transform) + ".")); } catch (Exception e) { Plugin.Note("ERROR: the christmas tree was not built: " + e); } });
            Q("snowman", () => { try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + Snowman.Build(_root.transform) + ".")); } catch (Exception e) { Plugin.Note("ERROR: the snowman was not built: " + e); } });
            Q("whale skeleton", () => { try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + WhaleSkeleton.Build(_root.transform) + ".")); } catch (Exception e) { Plugin.Note("ERROR: the whale skeleton was not built: " + e); } });
            Q("props", () => { try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildProps(_root.transform) + ".")); } catch (Exception e) { Plugin.Note("ERROR: the prop catalogue failed: " + e); } });
            // the bone lamp posts stand on the dock ice: after the ice (a ray finds its top)
            Q("bone posts", () => { try { IslandRange.Land(() => Plugin.Note("Cape Mercy " + TradeHouse.BuildBonePost(_root.transform) + ".")); } catch (Exception e) { Plugin.Note("ERROR: the bone lamp post was not built: " + e); } });
            Q("wave shelter", () => { try { Plugin.Note("Cape Mercy " + CapeMercyEnv.BuildWaveShelter(_root.transform) + "."); } catch (Exception e) { Plugin.Note("ERROR: the wave shelter was not created: " + e); } });
        }

        private static float Flat(Vector3 p)
        {
            Vector3 d = p - _root.transform.position;
            d.y = 0f;
            return d.magnitude;
        }

        // a bought boat or a bought item near the island: it needs the ice and the dock under it
        private static bool OwnThingsNear()
        {
            foreach (PurchasableBoat b in UnityEngine.Object.FindObjectsOfType<PurchasableBoat>())
                if (b.isPurchased() && Flat(b.transform.position) < IceKeepDistance) return true;
            foreach (ShipItem i in UnityEngine.Object.FindObjectsOfType<ShipItem>())
                if (i.sold && Flat(i.transform.position) < IceKeepDistance) return true;
            return false;
        }

        // The ice sheet round the island, the dock, the floe field and the wave shelter.
        // If one of them fails, the island itself still stays.
        private static void BuildIce()
        {
            QueueIce();
            RunIceSteps();
        }

        private static void RunIceSteps()
        {
            while (_iceSteps.Count > 0 || _iceRun != null)
            {
                if (_iceRun != null) { if (!_iceRun.MoveNext()) _iceRun = null; }
                else { _iceNames.Dequeue(); IslandRange.AtFullHeight(_iceSteps.Dequeue()); }
            }
        }

        // The ice sheet (spread over frames), then the dock and the floe field. If one of them fails, the island itself still stays.
        private static System.Collections.IEnumerator BuildIceSheet()
        {
            if (!IslandIce.CfgOn.Value) yield break;
            IEnumerator<string> ice = null;
            List<Vector2> others = null;
            try
            {
                others = _iceOthers = IceOthers();
                ice = IslandIce.BuildSteps(_root.transform, _nx, _nz, _g, _x0, _z0, _h, others, DataDir());
            }
            catch (Exception e) { Plugin.Note("ERROR: the ice sheet was not built: " + e); yield break; }
            bool failed = false;
            while (!failed)
            {
                bool more = false;
                try
                {
                    more = ice.MoveNext();
                    if (more && ice.Current != null) Plugin.Note("Cape Mercy " + ice.Current + ".");
                }
                catch (Exception e) { Plugin.Note("ERROR: the ice sheet was not built: " + e); failed = true; }
                if (!more) break;
                yield return null;
            }
        }

        private static List<Vector2> _iceOthers = new List<Vector2>();

        // The centres of the other islands and ports relative to ours (no ice round them).
        private static List<Vector2> IceOthers()
        {
            var others = new List<Vector2>();
            Vector3 c = RealCenter();
            if (Refs.islands != null)
                foreach (Transform t in Refs.islands)
                {
                    if (t == null) continue;
                    Vector3 p = FloatingOriginManager.instance.ShiftingPosToRealPos(t.position) - c;
                    others.Add(new Vector2(p.x, p.z));
                }
            if (Port.ports != null)
                foreach (Port pt in Port.ports)
                {
                    if (pt == null) continue;
                    Vector3 p = FloatingOriginManager.instance.ShiftingPosToRealPos(pt.transform.position) - c;
                    if (p.magnitude < 1500f) continue;   // no hole round our own port
                    others.Add(new Vector2(p.x, p.z));
                }
            return others;
        }

        private static void BuildDock()
        {
            try { Plugin.Note("Cape Mercy " + CapeMercyDock.Build(_root.transform) + "."); }
            catch (Exception de) { Plugin.Note("ERROR: the dock was not built: " + de); }
        }

        private static void BuildFloes()
        {
            if (!IceFloes.CfgOn.Value) return;
            try { Plugin.Note("Cape Mercy " + IceFloes.Build(_root.transform, _iceOthers, IslandIce.CfgClearAround.Value, DataDir()) + "."); }
            catch (Exception e) { Plugin.Note("ERROR: the floe field was not built: " + e); }
        }

        // Cape Mercy's world is about 10 x 10 km: we log the nearest islands and ports,
        // to see whether the ice field reaches into anything.
        private static void LogNearbyIslands()
        {
            Vector3 c = RealCenter();
            var found = new List<KeyValuePair<float, string>>();
            if (Refs.islands != null)
            {
                foreach (Transform t in Refs.islands)
                {
                    if (t == null) continue;
                    Vector3 p = FloatingOriginManager.instance.ShiftingPosToRealPos(t.position) - c;
                    p.y = 0f;
                    found.Add(new KeyValuePair<float, string>(p.magnitude, "island '" + t.name + "' " + Dir(p)));
                }
            }
            if (Port.ports != null)
            {
                foreach (Port pt in Port.ports)
                {
                    if (pt == null) continue;
                    Vector3 p = FloatingOriginManager.instance.ShiftingPosToRealPos(pt.transform.position) - c;
                    p.y = 0f;
                    found.Add(new KeyValuePair<float, string>(p.magnitude, "port [" + pt.portIndex + "] " + pt.GetPortName() + " " + Dir(p)));
                }
            }
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            var sb = new StringBuilder("Nearest islands/ports from the island's centre:");
            for (int i = 0; i < found.Count && i < 8; i++)
                sb.Append("\n    ").Append((found[i].Key / 1000f).ToString("F1")).Append(" km  ").Append(found[i].Value);
            Plugin.Note(sb.ToString());
        }

        // bearing from the island's centre (degrees, north = 0, east = 90)
        private static string Dir(Vector3 p)
        {
            float b = Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
            if (b < 0f) b += 360f;
            return "(bearing " + b.ToString("F0") + " deg)";
        }

        // ------------------------------------------------------------ where is it? (F9)

        // game clock for the F9 report: "HH:MM, day N of the year" (Sun.sun.localTime is in hours)
        private static string GameClock()
        {
            if (Sun.sun == null) return "n/a";
            float h = Sun.sun.localTime;
            int hh = Mathf.FloorToInt(h) % 24, mm = Mathf.FloorToInt((h - Mathf.Floor(h)) * 60f);
            return hh.ToString("00") + ":" + mm.ToString("00") + ", day " + CapeMercySeason.DayOfYear.ToString("F1");
        }

        private static void SayWhere()
        {
            if (FloatingOriginManager.instance == null || Plugin.MainCam == null) return;
            Vector3 me = FloatingOriginManager.instance.ShiftingPosToRealPos(Plugin.MainCam.transform.position);
            Vector3 to = RealCenter() - me;
            to.y = 0f;
            float km = to.magnitude / 1000f;
            float bearing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            if (bearing < 0f) bearing += 360f;
            float myLat = me.z / 9000f + 36f, myLon = me.x / 9000f;
            string text = "Cape Mercy: " + km.ToString("F1") + " km, bearing " + bearing.ToString("F0") + " deg"
                + (_root == null ? " (not built yet)" : "");
            Vector3 loc = me - RealCenter();
            Vector3 fwd = Plugin.MainCam.transform.forward;
            float facing = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            if (facing < 0f) facing += 360f;
            Plugin.Note(text + "  | you are at: " + myLat.ToString("F3") + " N, " + myLon.ToString("F3") + " E"
                        + "  | island-local x " + loc.x.ToString("F1") + ", z " + loc.z.ToString("F1") + " m"
                        + "  | you face " + facing.ToString("F0") + " deg"
                        + "  | game time " + GameClock());
            SayLookingAt();
            if (NotificationUi.instance != null) NotificationUi.instance.ShowNotification(text, 6f);
        }

        // F9, second line: the drawn meshes under the middle of the screen (no colliders needed), the nearest first,
        // to name whatever the user is looking at. Only meshes whose data can be read; the terrains are not meshes.
        private static void SayLookingAt()
        {
            Ray ray = new Ray(Plugin.MainCam.transform.position, Plugin.MainCam.transform.forward);
            var hits = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<float, string>>();
            foreach (MeshFilter f in UnityEngine.Object.FindObjectsOfType<MeshFilter>())
            {
                MeshRenderer r = f.GetComponent<MeshRenderer>();
                Mesh m = f.sharedMesh;
                float box;
                if (r == null || !r.enabled || m == null || (Plugin.MainCam.cullingMask & (1 << f.gameObject.layer)) == 0
                    || !r.bounds.IntersectRay(ray, out box) || box > 60f) continue;
                if (!m.isReadable)
                {
                    // no triangles to test: a small one is still worth naming, by its box
                    if (r.bounds.size.magnitude < 40f)
                        hits.Add(new System.Collections.Generic.KeyValuePair<float, string>(box, box.ToString("0.0") + " m (box only): '"
                            + f.name + "', mesh '" + m.name + "', material '" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + "'"));
                    continue;
                }
                Matrix4x4 inv = f.transform.worldToLocalMatrix;
                Vector3 o = inv.MultiplyPoint3x4(ray.origin), d = inv.MultiplyVector(ray.direction);   // t stays in world metres
                Vector3[] v = m.vertices;
                int[] t = m.triangles;
                float best = float.MaxValue;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Vector3 e1 = v[t[i + 1]] - v[t[i]], e2 = v[t[i + 2]] - v[t[i]], p = Vector3.Cross(d, e2);
                    float det = Vector3.Dot(e1, p);
                    if (det == 0f) continue;
                    Vector3 s = o - v[t[i]], q = Vector3.Cross(s, e1);
                    float a = Vector3.Dot(s, p) / det, b = Vector3.Dot(d, q) / det, dist = Vector3.Dot(e2, q) / det;
                    if (a >= 0f && b >= 0f && a + b <= 1f && dist > 0f && dist < best) best = dist;
                }
                if (best > 60f) continue;
                Transform up = f.transform.parent;
                hits.Add(new System.Collections.Generic.KeyValuePair<float, string>(best, best.ToString("0.0") + " m: '" + f.name + "' in '"
                    + (up != null ? up.name : "-") + "', mesh '" + m.name + "', material '"
                    + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + "', size " + r.bounds.size.ToString("F1")));
            }
            hits.Sort((x, y) => x.Key.CompareTo(y.Key));
            string said = "";
            for (int i = 0; i < hits.Count && i < 4; i++) said += " | " + hits[i].Value;
            Plugin.Note("Looking at" + (said.Length > 0 ? said : ": no mesh within 60 m"));
            // and the ground there: what the ray meets first, its height, and every terrain's height at that point
            RaycastHit hit;
            if (_root == null || !Physics.Raycast(ray, out hit, 60f, Plugin.MainCam.cullingMask, QueryTriggerInteraction.Ignore))
            {
                Plugin.Note("Aim: no collider within 60 m");
                return;
            }
            Vector3 l = _root.transform.InverseTransformPoint(hit.point);
            string g = "Aim: " + hit.distance.ToString("0.0") + " m, collider '" + hit.collider.name + "' (layer " + hit.collider.gameObject.layer
                + "), island-local " + l.ToString("F2");
            foreach (Terrain ter in Terrain.activeTerrains)
            {
                if (ter == null || ter.terrainData == null) continue;
                Vector3 c = ter.transform.InverseTransformPoint(hit.point), size = ter.terrainData.size;
                if (c.x < 0f || c.z < 0f || c.x > size.x || c.z > size.z) continue;
                float y = ter.SampleHeight(hit.point) + ter.transform.position.y;
                g += " | '" + ter.name + "' " + _root.transform.InverseTransformPoint(new Vector3(hit.point.x, y, hit.point.z)).y.ToString("0.00") + " m";
            }
            Plugin.Note(g);
        }
    }
}
