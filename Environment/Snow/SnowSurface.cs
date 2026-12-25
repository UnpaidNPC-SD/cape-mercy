using System;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // CLIMATE AND SEASONS, step 4: A SNOW SURFACE YOU WALK IN ([Season] SnowSurface, needs SnowCover).
    //
    // The user: "the snow stayed a texture, I cannot walk into it". A second Unity Terrain, drawn only (NO collider,
    // default layer, not 14: Crest's depth capture and the lighthouse's ray must not see it), lies over the island's
    // ground: where the ground is snowy it stands SnowDepthM higher, so the player (walking on the real ground)
    // stands in the snow up to the ankles. Where the cover is thin it dips under the ground, so the snow's edge
    // thins out naturally. Not over the houses, the lighthouse and the village spots (TradeHouse.BlocksAny,
    // Lighthouse.Blocks: cleared yards, and no snow can come up through a floor).
    // It follows the season: rebuilt whenever a new cover is written (CapeMercySnow.Version).
    internal static class SnowSurface
    {
        internal static ConfigEntry<bool> CfgOn;

        private static Terrain _main, _snow;
        private static TerrainData _std;
        private static bool[] _blocked;
        private static float[] _edge;          // 0 at a cleared cell .. 1 from EdgeM away: the snow slopes down to the yards
        private const float GapM = 9f, EdgeM = 3f;   // gaps narrower than 2 x GapM between cleared spots are cleared too
        private static int _seen = -1;
        private static float _nextLook;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Season", "SnowSurface", true,
                "With SnowCover: a snow surface SnowDepthM above the snowy ground, without a collider, so you walk IN the snow "
                + "(not over the houses and village spots).");
        }

        // the trodden snow layer (Snow006: footprints), like the snow layer a
        // one layer for the ground's yards and the surface's paths
        private static TerrainLayer _trodden;

        internal static TerrainLayer Trodden()
        {
            if (_trodden != null) return _trodden;
            if (CapeMercySnow.DataDir == null) return null;
            string pack = CapeMercySnow.CfgTrodden.Value;
            string cf = IslandTerrain.FindFile(CapeMercySnow.DataDir, pack, "_Color.jpg");
            if (cf == null) { Plugin.Note("Snow surface: the trodden snow picture '" + pack + "' was not found, the paths are plain snow."); return null; }
            string nf = IslandTerrain.FindFile(CapeMercySnow.DataDir, pack, "_NormalGL.jpg");
            var tl = new TerrainLayer { name = "Cape Mercy trodden snow" };
            tl.diffuseTexture = IslandTerrain.LoadColor(cf, TroddenBright, new Color(0.62f, 0.64f, 0.68f), "Trodden snow");
            if (nf != null) tl.normalMapTexture = IslandTerrain.LoadNormal(nf, "Trodden snow");
            tl.normalScale = 1f;
            tl.tileSize = new Vector2(2f, 2f);   // footprints at about their real size
            tl.metallic = 0f; tl.smoothness = 0f;
            _trodden = tl;
            return tl;
        }

        /// <summary>The snow surface is wanted (it may not be built yet).</summary>
        internal static bool On { get { return CfgOn != null && CfgOn.Value && CapeMercySnow.Active; } }
        /// <summary>Goes up by one every time the surface was made or updated; 0 = not yet.</summary>
        internal static int Built { get { return _snow != null ? _built : 0; } }
        private static int _built;

        /// <summary>Height of the snow surface over the ground at island-local (x, z); under 0 where there is no snow.</summary>
        internal static float Over(float x, float z)
        {
            if (_snow == null || _main == null) return 0f;
            TerrainData md = _main.terrainData;
            Vector3 lp = _main.transform.localPosition;
            float u = (x - lp.x) / md.size.x, v = (z - lp.z) / md.size.z;
            return _std.GetInterpolatedHeight(u, v) - md.GetInterpolatedHeight(u, v);   // both start at the same height
        }

        /// <summary>What one sees at island-local (x, z), the snow or the bare ground: height over the ground at (x0, z0).</summary>
        internal static float Top(float x, float z, float x0, float z0)
        {
            if (_snow == null || _main == null) return 0f;
            TerrainData md = _main.terrainData;
            Vector3 lp = _main.transform.localPosition;
            return md.GetInterpolatedHeight((x - lp.x) / md.size.x, (z - lp.z) / md.size.z) - md.GetInterpolatedHeight((x0 - lp.x) / md.size.x, (z0 - lp.z) / md.size.z)
                + Mathf.Max(0f, Over(x, z));
        }

        // for the F9 key: what the surface really is under the camera, to tell a missing layer from a hidden one
        internal static string Describe()
        {
            if (_snow == null || _main == null) return "Snow surface: not built.";
            Camera cam = Plugin.MainCam;
            if (cam == null) return "Snow surface: no camera.";
            Vector3 w = cam.transform.position;
            Vector3 l = _main.transform.parent.InverseTransformPoint(w);
            // SampleHeight is measured from the terrain's own position: add it, or a moved surface still reads right
            float over = _snow.SampleHeight(w) + _snow.transform.position.y - _main.SampleHeight(w) - _main.transform.position.y;
            return "Snow surface at x " + l.x.ToString("0.0") + ", z " + l.z.ToString("0.0") + ": "
                + over.ToString("0.00") + " m over the ground (terrain y offset "
                + (_snow.transform.position.y - _main.transform.position.y).ToString("0.00") + " m), cover "
                + CapeMercySnow.CoverAt(l.x, l.z).ToString("0.00") + ", snow " + CapeMercySeason.Snow.ToString("0.00")
                + ", active " + _snow.gameObject.activeInHierarchy + ", enabled " + _snow.enabled
                + ", draws heightmap " + _snow.drawHeightmap + ", material " + (_snow.materialTemplate != null);
        }

        internal static void Tick()
        {
            if (CfgOn == null || !CfgOn.Value || !CapeMercySnow.Active) return;
            if (CapeMercySnow.Version == _seen) return;
            if (CapeMercySnow.Version == 0) return;          // no cover written yet
            if (_main == null)
            {
                if (Time.unscaledTime < _nextLook) return;
                _nextLook = Time.unscaledTime + 2f;
                foreach (Terrain t in Terrain.activeTerrains)
                    if (t != null && t.terrainData == CapeMercySnow.TerrainData) { _main = t; break; }
                if (_main == null) return;
            }
            _seen = CapeMercySnow.Version;
            try { Rebuild(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the snow surface: " + e); }
        }

        // is (r, c) a cell of this value with a different one beside it (only these need to stamp their disc)
        private static bool Rim(bool[] m, int n, int r, int c, bool val)
        {
            int k = r * n + c;
            return m[k] == val && ((c > 0 && m[k - 1] != val) || (c < n - 1 && m[k + 1] != val)
                                   || (r > 0 && m[k - n] != val) || (r < n - 1 && m[k + n] != val));
        }

        // every cell within "rad" cells of a cell of value "val" gets that value
        private static bool[] Spread(bool[] m, int n, bool val, float rad)
        {
            var o = (bool[])m.Clone();
            int d = (int)rad;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!Rim(m, n, r, c, val)) continue;
                    for (int i = Math.Max(-d, -r); i <= d && r + i < n; i++)
                        for (int j = Math.Max(-d, -c); j <= d && c + j < n; j++)
                            if (i * i + j * j <= rad * rad) o[(r + i) * n + c + j] = val;
                }
            return o;
        }

        private static float[] Edge(bool[] blocked, int n, float rad)
        {
            var e = new float[n * n];
            for (int k = 0; k < e.Length; k++) e[k] = 1f;
            int d = (int)rad;
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (!Rim(blocked, n, r, c, true)) continue;
                    for (int i = Math.Max(-d, -r); i <= d && r + i < n; i++)
                        for (int j = Math.Max(-d, -c); j <= d && c + j < n; j++)
                        {
                            int k = (r + i) * n + c + j;
                            e[k] = Math.Min(e[k], Mathf.Sqrt(i * i + j * j) / rad);
                        }
                }
            return e;
        }

        private const float TroddenBright = 0.8f;

        private sealed class Sums { internal bool[] blocked; internal float[] edge, path; internal float[,,] w; }

        // the parts that never change: cleared cells, the edges round them, the paths, the snow pictures' shares
        // (any thread, after the snow cover's sums). px, pz: the terrain's corner, island-local
        private static Sums Compute(int hr, float px, float pz, float sizeX, float sizeZ, int nl)
        {
            var o = new Sums { path = new float[hr * hr] };
            float stepX = sizeX / (hr - 1), stepZ = sizeZ / (hr - 1);
            var blocked = new bool[hr * hr];
            for (int r = 0; r < hr; r++)
                for (int c = 0; c < hr; c++)
                {
                    float x = px + c * stepX, z = pz + r * stepZ;
                    blocked[r * hr + c] = TradeHouse.BlocksAny(x, z) || Lighthouse.Blocks(x, z);
                    o.path[r * hr + c] = CapeMercySnow.PathAt(x, z);
                }
            // the yards' rects and circles leave heaps of snow standing between them: grow them, then shrink back
            o.blocked = Spread(Spread(blocked, hr, true, GapM / stepX), hr, false, GapM / stepX);
            o.edge = Edge(o.blocked, hr, EdgeM / stepX);

            int AR = TrailPaths.Ready && TrailPaths.Lines.Count > 0 ? 1024 : 256;   // the path needs ~1 m pixels
            o.w = new float[AR, AR, nl];
            for (int r = 0; r < AR; r++)
                for (int c = 0; c < AR; c++)
                {
                    float x = px + (c + 0.5f) * sizeX / AR, z = pz + (r + 0.5f) * sizeZ / AR;
                    float mix = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, IslandTerrain.Fbm(x / 38f, z / 38f)));
                    float pw = nl > 2 ? CapeMercySnow.PathAt(x, z) : 0f;
                    o.w[r, c, 0] = (1f - mix) * (1f - pw); o.w[r, c, 1] = mix * (1f - pw);
                    if (nl > 2) o.w[r, c, 2] = pw;
                }
            return o;
        }

        /// <summary>Main menu: the unchanging parts and the trodden snow's pictures in the background.</summary>
        internal static void Prepare(float px, float pz, float size, string dataDir)
        {
            if (CfgOn == null || !CfgOn.Value || CapeMercySnow.CfgOn == null || !CapeMercySnow.CfgOn.Value) return;
            string cf = IslandTerrain.FindFile(dataDir, CapeMercySnow.CfgTrodden.Value, "_Color.jpg");
            MenuPrep.AddStep("snow surface", () => Compute(1025, px, pz, size, size, cf != null && TrailPaths.Ready && TrailPaths.Lines.Count > 0 ? 3 : 2));
            IslandTerrain.PrepColor(cf, TroddenBright, late: true);
            IslandTerrain.PrepNormal(IslandTerrain.FindFile(dataDir, CapeMercySnow.CfgTrodden.Value, "_NormalGL.jpg"), late: true);
        }

        private static float[] _path;

        private static void Rebuild()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            TerrainData md = _main.terrainData;
            int hr = md.heightmapResolution;
            float depth = CapeMercySnow.Depth();
            float packed = Mathf.Clamp(CapeMercySnow.CfgPacked.Value, 0.01f, depth);
            Vector3 size = md.size;
            Vector3 lp = _main.transform.localPosition;   // island-local (the terrain hangs under the island's root)
            float stepX = size.x / (hr - 1), stepZ = size.z / (hr - 1);
            bool first = _snow == null;
            var laps = new Laps();
            TerrainLayer[] ml = md.terrainLayers;
            TerrainLayer a = ml.Length > 2 ? ml[2] : null, b = ml.Length > 7 ? ml[7] : a;   // the snow pictures of the ground, at two sizes
            TerrainLayer trod = null; Sums sums = null;
            if (first || _blocked == null)
            {
                if (a == null) throw new Exception("the ground has no snow layer");
                trod = TrailPaths.Ready && TrailPaths.Lines.Count > 0 ? Trodden() : null;
                laps.Mark("pictures");
                int nl = trod != null ? 3 : 2;
                sums = MenuPrep.Take("snow surface", () => Compute(hr, lp.x, lp.z, size.x, size.z, nl));
                if (sums.w.GetLength(2) != nl || sums.blocked.Length != hr * hr) sums = Compute(hr, lp.x, lp.z, size.x, size.z, nl);
                _blocked = sums.blocked; _edge = sums.edge; _path = sums.path;
                laps.Mark("sums");
            }

            // read the ground fresh (the houses lower it under themselves after the terrain is made)
            float[,] h = md.GetHeights(0, 0, hr, hr);
            int snowy = 0;
            for (int r = 0; r < hr; r++)
                for (int c = 0; c < hr; c++)
                {
                    float x = lp.x + c * stepX, z = lp.z + r * stepZ;
                    float cover = _blocked[r * hr + c] ? 0f : CapeMercySnow.CoverAt(x, z) * _edge[r * hr + c];
                    // full depth at full cover; under the ground below about 45% cover (the edge thins out)
                    float thick = depth * cover - 0.25f * (1f - cover);
                    float pw = _path[r * hr + c];
                    if (pw > 0f && thick > packed) thick = Mathf.Lerp(thick, packed, pw);   // packed down on the trodden path
                    if (thick > 0.01f) snowy++;
                    h[r, c] = Mathf.Clamp01(h[r, c] + thick / size.y);
                }

            laps.Mark("heights");
            if (first)
            {
                _std = new TerrainData { name = "Cape Mercy snow surface" };
                _std.heightmapResolution = hr;
                _std.size = size;
                _std.terrainLayers = trod != null ? new[] { a, b, trod } : new[] { a, b };
                _std.alphamapResolution = sums.w.GetLength(0);
                _std.SetAlphamaps(0, 0, sums.w);
                laps.Mark("layers");
            }
            _std.SetHeights(0, 0, h);

            if (first)
            {
                GameObject go = Terrain.CreateTerrainGameObject(_std);
                go.name = "Cape Mercy snow surface (terrain, no collider)";
                var col = go.GetComponent<TerrainCollider>();
                if (col != null) UnityEngine.Object.Destroy(col);
                go.layer = 0;
                go.transform.SetParent(_main.transform.parent, false);
                go.transform.localPosition = lp;
                go.transform.localRotation = _main.transform.localRotation;
                _snow = go.GetComponent<Terrain>();
                _snow.materialTemplate = _main.materialTemplate;
                _snow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _snow.reflectionProbeUsage = _main.reflectionProbeUsage;
                _snow.drawInstanced = _main.drawInstanced;
                _snow.drawTreesAndFoliage = false;
                _snow.allowAutoConnect = false;
                _snow.heightmapPixelError = _main.heightmapPixelError;
                _snow.basemapDistance = _main.basemapDistance;
                // a new save starts far away, with the land sunk under the horizon: lp is then the SUNK height, and the
                // surface stayed under the ground when the land came back up. It must sink and rise with the ground.
                IslandRange.Follow(go.transform, _main.transform);
            }
            _snow.Flush();
            _built++;
            laps.Mark("object");
            Plugin.Note("Snow surface " + (first ? "made" : "updated") + ": " + (100f * snowy / (hr * hr)).ToString("0.0")
                + "% of the terrain square is " + depth.ToString("0.00") + " m snow deep at most; " + laps + "; " + sw.ElapsedMilliseconds + " ms.");
        }
    }
}
