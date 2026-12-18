using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // CAPE MERCY - the outer ice floe field.
    //
    //  - STATIC, FLOATING floes from the edge of the inner ice sheet out to about 5 km (a 10 km field):
    //    about 2.8 m thick (0.5 m above water), our own mesh: snow top + ice side walls (and bottoms).
    //  - Layout and shapes come from FloeLayout.cs (pure C#, the same code as the offline preview
    //    tools\FloePreview -> rajzok\jegtablak.png): the sea is cut into cells like real pack ice, packed fields and
    //    loose ice between them, lanes and leads of very different widths; three kinds (large smooth / broken /
    //    ridged), ridging on the west-north-west, large calm floes in the south.
    //  - Fixed layout: always the same (hash noise), not random.
    //  - The floes are combined into 600 m chunks (fewer objects); a separate, simpler collider mesh per chunk.
    internal static class IceFloes
    {
        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgOuterR, CfgDensity, CfgThick;
        private static ConfigEntry<string> _cfgSnow, _cfgIce;
        private static ConfigEntry<float> _cfgMixLarge, _cfgMixBroken, _cfgMixRidged, _cfgRidgeSide, _cfgCalmSide,
            _cfgGapMin, _cfgGapMax, _cfgLeads, _cfgPack, _cfgSize;
        private static ConfigEntry<bool> _cfgBlocks, _cfgShadows;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("IceFloes", "Enabled", true, "Whether there is an outer ice floe field.");
            CfgOuterR = cfg.Bind("IceFloes", "FieldRadius", 5000f, "Outer radius of the ice floe field in metres (5000 = a 10 km field).");
            CfgDensity = cfg.Bind("IceFloes", "Density", 0.6f, "Multiplier for the ice cover (0.5 = about half as many floes).");
            CfgThick = cfg.Bind("IceFloes", "Thickness", 5f, "Full thickness of the ice floes in metres (about 0.5 m stands out of the water).");
            _cfgSnow = cfg.Bind("IceFloes", "SnowTexture", "Snow007A", "Picture of the snow on top of the floes.");
            _cfgIce = cfg.Bind("IceFloes", "IceTexture", "Ice002", "Picture of the floes' sides (ice).");
            _cfgMixLarge = cfg.Bind("IceFloes", "MixLarge", 0.40f, "Share of the ice area: large, smooth, gently wavy floes.");
            _cfgMixBroken = cfg.Bind("IceFloes", "MixBroken", 0.35f, "Share of the ice area: broken floes (plates with cracks between them).");
            _cfgMixRidged = cfg.Bind("IceFloes", "MixRidged", 0.25f, "Share of the ice area: ridged / rafted floes (pressure ridges of ice blocks).");
            _cfgRidgeSide = cfg.Bind("IceFloes", "RidgeSideBearing", 295f, "The side where the ice is pressed and ridged (degrees from north, clockwise; 295 = west-north-west).");
            _cfgCalmSide = cfg.Bind("IceFloes", "CalmSideBearing", 180f, "The side with the large calm floes (180 = south).");
            _cfgGapMin = cfg.Bind("IceFloes", "LaneMin", 2.5f, "Narrowest water between floes in the packed fields (m).");
            _cfgGapMax = cfg.Bind("IceFloes", "LaneMax", 30f, "Widest water between floes in the loose ice (m).");
            _cfgLeads = cfg.Bind("IceFloes", "Leads", 1f, "Width of the long open leads through the field (0 = none).");
            _cfgPack = cfg.Bind("IceFloes", "PackLevel", 0.40f, "Lower = more of the field is packed ice, higher = more open water (0.3 .. 0.55).");
            _cfgSize = cfg.Bind("IceFloes", "SizeScale", 1f, "Multiplier for the floe sizes.");
            _cfgBlocks = cfg.Bind("IceFloes", "RidgeBlocks", false, "Tilted ice blocks on the pressure ridges (looks only; costs many vertices). Off = only the snowy ridge mound.");
            _cfgShadows = cfg.Bind("IceFloes", "CastShadows", false, "Whether the floes cast shadows (costly over a 10 km field; they still receive shadows).");
        }

        // the settings for FloeLayout (the Climate thread can later change Extent / Density / SizeScale for summer)
        internal static FloeParams Params(List<Vector2> others, float clearR)
        {
            var p = new FloeParams
            {
                OuterR = CfgOuterR.Value, Density = Mathf.Max(0f, CfgDensity.Value), Extent = 1f,
                MixLarge = Mathf.Max(0f, _cfgMixLarge.Value), MixBroken = Mathf.Max(0f, _cfgMixBroken.Value), MixRidged = Mathf.Max(0f, _cfgMixRidged.Value),
                RidgeBearing = _cfgRidgeSide.Value, CalmBearing = _cfgCalmSide.Value,
                GapMin = Mathf.Clamp(_cfgGapMin.Value, 1f, 20f), GapMax = Mathf.Clamp(_cfgGapMax.Value, 2f, 120f),
                Leads = Mathf.Max(0f, _cfgLeads.Value), PackLevel = Mathf.Clamp(_cfgPack.Value, 0.1f, 0.8f),
                SizeScale = Mathf.Clamp(_cfgSize.Value, 0.3f, 3f), ClearR = clearR,
                InnerEdgeR = IslandIce.InnerEdgeR, ChannelCenter = IslandIce.ChannelCenter,
            };
            foreach (Vector2 o in others) p.Others.Add(new FV2(o.x, o.y));
            return p;
        }

        private const float SnowTile = 8f;
        private static float IceTile { get { return Mathf.Max(1f, IslandIce.WallTile); } }   // the same as the ice sheet's wall

        private static long Key(int i, int j) { return ((long)i << 32) ^ (uint)j; }

        private static List<Vector3> V3(List<FV3> l) { var o = new List<Vector3>(l.Count); foreach (FV3 v in l) o.Add(new Vector3(v.x, v.y, v.z)); return o; }

        // ------------------------------------------------------------ material

        private static Material MakeMat(Texture2D tex, Texture2D nrm, float gloss, string name)
        {
            Material src = null;
            if (Refs.islands != null)
                foreach (Transform t in Refs.islands)
                {
                    if (t == null || src != null) continue;
                    foreach (MeshRenderer mr in t.GetComponentsInChildren<MeshRenderer>(true))
                        if (mr != null && mr.name.StartsWith("island_terrain_original") && mr.sharedMaterial != null
                            && mr.sharedMaterial.mainTexture != null) { src = mr.sharedMaterial; break; }
                }
            Shader std = Shader.Find("Standard");
            Material m = std != null ? new Material(std) : (src != null ? new Material(src) : null);
            if (m == null) return null;
            m.name = "cape mercy " + name;
            m.mainTexture = tex;
            m.mainTextureScale = Vector2.one;
            m.mainTextureOffset = Vector2.zero;
            m.color = Color.white;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_DetailAlbedoMap")) m.SetTexture("_DetailAlbedoMap", null);
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        // the floes' snow material for other builders (the wreck's pressure ridge)
        internal static Material SnowMaterial(string dataDir)
        {
            return MakeMat(IslandTerrain.LoadColor(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_Color.jpg"), 0.85f, new Color(0.8f, 0.82f, 0.86f), "floe snow"),
                           IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_NormalGL.jpg"), "floe snow"), 0.05f, "wreck ridge snow");
        }

        // ------------------------------------------------------------ building

        internal static string Build(Transform root, List<Vector2> others, float clearR, string dataDir)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string layout;
            List<FloeSpot> floes = FloeLayout.Place(Params(others, clearR), out layout);
            long placeMs = sw.ElapsedMilliseconds;

            string sf = IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_Color.jpg");
            string jf = IslandTerrain.FindFile(dataDir, _cfgIce.Value, "_Color.jpg");
            Material snowMat = MakeMat(IslandTerrain.LoadColor(sf, 0.85f, new Color(0.8f, 0.82f, 0.86f), "floe snow"),
                                       IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_NormalGL.jpg"), "floe snow"),
                                       0.05f, "floe snow");
            // the sides use the ice sheet's wall material (the same colour); our own only if there is no ice sheet
            Material iceMat = IslandIce.WallMaterial != null ? IslandIce.WallMaterial : MakeMat(IslandTerrain.LoadColor(jf, 1f, new Color(0.45f, 0.55f, 0.62f), "floe ice",
                                                              new Color(0.70f, 0.86f, 1.0f), 0.85f),
                                      IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgIce.Value, "_NormalGL.jpg"), "floe ice"),
                                      0.45f, "floe ice");
            if (snowMat == null || iceMat == null) throw new Exception("no shader found for the ice floes");

            // 600 m chunks
            const float Chunk = 600f;
            var chunks = new Dictionary<long, List<FloeSpot>>();
            foreach (FloeSpot f in floes)
            {
                long key = Key(Mathf.FloorToInt(f.x / Chunk), Mathf.FloorToInt(f.z / Chunk));
                List<FloeSpot> l;
                if (!chunks.TryGetValue(key, out l)) { l = new List<FloeSpot>(); chunks[key] = l; }
                l.Add(f);
            }

            var parent = new GameObject("Cape Mercy ice floes");
            parent.transform.SetParent(root, false);
            parent.transform.localPosition = Vector3.zero;
            float thick = Mathf.Clamp(CfgThick.Value, 1f, 6f);
            int verts = 0, tris = 0, cverts = 0;
            foreach (var kv in chunks)
            {
                var b = new FloeMeshBuf { SnowTile = SnowTile, IceTile = IceTile, RidgeBlocks = _cfgBlocks.Value };
                Vector3 origin = new Vector3(kv.Value[0].x, 0f, kv.Value[0].z);
                var fo = new FV3(origin.x, 0f, origin.z);
                foreach (FloeSpot f in kv.Value) FloeLayout.AddFloe(b, f, fo, thick);
                var mesh = new Mesh { name = "cape mercy floes" };
                mesh.indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(V3(b.v));
                var uvs = new List<Vector2>(b.uv.Count);
                foreach (FV2 u in b.uv) uvs.Add(new Vector2(u.x, u.z));
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(b.top, 0);
                mesh.SetTriangles(b.side, 1);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                verts += b.v.Count; tris += (b.top.Count + b.side.Count) / 3;

                var go = new GameObject("floes " + kv.Key);
                go.layer = 14;
                go.transform.SetParent(parent.transform, false);
                go.transform.localPosition = origin;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { snowMat, iceMat };
                mr.shadowCastingMode = _cfgShadows.Value ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
                // collider: the plates, mounds and walls only (no blocks, no bottoms)
                var cmesh = new Mesh { name = "cape mercy floes collider" };
                cmesh.indexFormat = b.cv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                cmesh.SetVertices(V3(b.cv));
                cmesh.SetTriangles(b.ct, 0);
                cmesh.RecalculateBounds();
                cverts += b.cv.Count;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = cmesh;
            }
            int small = 0, mid = 0, big = 0;
            foreach (FloeSpot f in floes) { if (f.r >= 25f) big++; else if (f.r >= 13f) mid++; else small++; }
            return "ice floe field: " + layout + "; sizes: radius >= 25 m " + big + ", 13-25 m " + mid + ", < 13 m " + small + "; layout " + placeMs + " ms; "
                + chunks.Count + " chunks, " + verts + " vertices, " + tris + " triangles, collider " + cverts + " vertices; thickness " + thick.ToString("F1") + " m; snow: "
                + (sf != null ? System.IO.Path.GetFileName(sf) : "NONE") + ", ice: " + (jf != null ? System.IO.Path.GetFileName(jf) : "NONE")
                + "; shader: " + snowMat.shader.name + "; " + sw.ElapsedMilliseconds + " ms";
        }
    }
}
