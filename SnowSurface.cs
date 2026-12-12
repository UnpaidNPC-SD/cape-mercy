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
        private static int _seen = -1;
        private static float _nextLook;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Season", "SnowSurface", true,
                "With SnowCover: a snow surface SnowDepthM above the snowy ground, without a collider, so you walk IN the snow "
                + "(not over the houses and village spots).");
        }

        // the trodden snow layer (Snow006: footprints), like the snow layer a
        private static TerrainLayer Trodden(TerrainLayer like)
        {
            if (!TrailPaths.Ready || TrailPaths.Lines.Count == 0 || CapeMercySnow.DataDir == null) return null;
            string pack = CapeMercySnow.CfgTrodden.Value;
            string cf = IslandTerrain.FindFile(CapeMercySnow.DataDir, pack, "_Color.jpg");
            if (cf == null) { Plugin.Note("Snow surface: the trodden snow picture '" + pack + "' was not found, the paths are plain snow."); return null; }
            string nf = IslandTerrain.FindFile(CapeMercySnow.DataDir, pack, "_NormalGL.jpg");
            var tl = new TerrainLayer { name = "Cape Mercy trodden snow" };
            tl.diffuseTexture = IslandTerrain.LoadColor(cf, 0.8f, new Color(0.62f, 0.64f, 0.68f), "Trodden snow");
            if (nf != null) tl.normalMapTexture = IslandTerrain.LoadNormal(nf, "Trodden snow");
            tl.normalScale = 1f;
            tl.tileSize = new Vector2(2f, 2f);   // footprints at about their real size
            tl.metallic = 0f; tl.smoothness = 0f;
            return tl;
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

        private static void Rebuild()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            TerrainData md = _main.terrainData;
            int hr = md.heightmapResolution;
            float depth = Mathf.Max(0.02f, CapeMercySnow.CfgDepth.Value);
            float packed = Mathf.Clamp(CapeMercySnow.CfgPacked.Value, 0.01f, depth);
            Vector3 size = md.size;
            Vector3 lp = _main.transform.localPosition;   // island-local (the terrain hangs under the island's root)
            float stepX = size.x / (hr - 1), stepZ = size.z / (hr - 1);
            bool first = _snow == null;

            if (_blocked == null)
            {
                _blocked = new bool[hr * hr];
                for (int r = 0; r < hr; r++)
                    for (int c = 0; c < hr; c++)
                    {
                        float x = lp.x + c * stepX, z = lp.z + r * stepZ;
                        _blocked[r * hr + c] = TradeHouse.BlocksAny(x, z) || Lighthouse.Blocks(x, z);
                    }
            }

            // read the ground fresh (the houses lower it under themselves after the terrain is made)
            float[,] h = md.GetHeights(0, 0, hr, hr);
            int snowy = 0;
            for (int r = 0; r < hr; r++)
                for (int c = 0; c < hr; c++)
                {
                    float x = lp.x + c * stepX, z = lp.z + r * stepZ;
                    float cover = _blocked[r * hr + c] ? 0f : CapeMercySnow.CoverAt(x, z);
                    // full depth at full cover; under the ground below about 45% cover (the edge thins out)
                    float thick = depth * cover - 0.25f * (1f - cover);
                    float pw = CapeMercySnow.PathAt(x, z);
                    if (pw > 0f && thick > packed) thick = Mathf.Lerp(thick, packed, pw);   // packed down on the trodden path
                    if (thick > 0.01f) snowy++;
                    h[r, c] = Mathf.Clamp01(h[r, c] + thick / size.y);
                }

            if (first)
            {
                _std = new TerrainData { name = "Cape Mercy snow surface" };
                _std.heightmapResolution = hr;
                _std.size = size;
                // only the snow pictures (layers 2 and 7 of the ground: the snow at two sizes)
                TerrainLayer[] ml = md.terrainLayers;
                TerrainLayer a = ml.Length > 2 ? ml[2] : null, b = ml.Length > 7 ? ml[7] : a;
                if (a == null) throw new Exception("the ground has no snow layer");
                TerrainLayer trod = Trodden(a);
                _std.terrainLayers = trod != null ? new[] { a, b, trod } : new[] { a, b };
                int nl = _std.terrainLayers.Length;
                int AR = TrailPaths.Ready && TrailPaths.Lines.Count > 0 ? 1024 : 256;   // the path needs ~1 m pixels
                _std.alphamapResolution = AR;
                var w = new float[AR, AR, nl];
                for (int r = 0; r < AR; r++)
                    for (int c = 0; c < AR; c++)
                    {
                        float x = lp.x + (c + 0.5f) * size.x / AR, z = lp.z + (r + 0.5f) * size.z / AR;
                        float mix = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, IslandTerrain.Fbm(x / 38f, z / 38f)));
                        float pw = nl > 2 ? CapeMercySnow.PathAt(x, z) : 0f;
                        w[r, c, 0] = (1f - mix) * (1f - pw); w[r, c, 1] = mix * (1f - pw);
                        if (nl > 2) w[r, c, 2] = pw;
                    }
                _std.SetAlphamaps(0, 0, w);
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
            }
            _snow.Flush();
            Plugin.Note("Snow surface " + (first ? "made" : "updated") + ": " + (100f * snowy / (hr * hr)).ToString("0.0")
                + "% of the terrain square is " + depth.ToString("0.00") + " m snow deep at most; " + sw.ElapsedMilliseconds + " ms.");
        }
    }
}
