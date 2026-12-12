using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // CAPE MERCY - the outer ice floe field.
    //
    //  - STATIC ice floes scattered from the edge of the inner ice sheet out to about 5 km (a 10 km field).
    //  - The floes FLOAT: about 2.5-3 m thick (0.5 m above water, the rest below), with water under them.
    //    So they are made from our own mesh, not a Unity terrain: top (snow) + side wall and bottom (ice).
    //  - Sailable lanes between them; the density varies, denser next to the inner ice (piled-up
    //    ice), thinning outwards. In the north a sparser lane leads towards the channel entrance.
    //  - Fixed layout: always the same "noise" (not random).
    //  - The floes are combined into 600 m chunks (fewer objects), with colliders.
    internal static class IceFloes
    {
        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgOuterR, CfgDensity, CfgThick;
        private static ConfigEntry<string> _cfgSnow, _cfgIce;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("IceFloes", "Enabled", true, "Whether there is an outer ice floe field.");
            CfgOuterR = cfg.Bind("IceFloes", "FieldRadius", 5000f, "Outer radius of the ice floe field in metres (5000 = a 10 km field).");
            CfgDensity = cfg.Bind("IceFloes", "Density", 1f, "Multiplier for the density of the ice floes (0.5 = half as many).");
            CfgThick = cfg.Bind("IceFloes", "Thickness", 2.8f, "Full thickness of the ice floes in metres (about 0.5 m stands out of the water).");
            _cfgSnow = cfg.Bind("IceFloes", "SnowTexture", "Snow007A", "Picture of the snow on top of the floes.");
            _cfgIce = cfg.Bind("IceFloes", "IceTexture", "Ice002", "Picture of the floes' sides (ice).");
        }

        // ------------------------------------------------------------ layout (without Unity objects)

        internal sealed class Floe
        {
            public float x, z, r, seed;
            public int n;                 // number of points on the rim
            public float Radius(int i)    // distance of the rim from the centre at point i
            {
                float a = i * 2f * Mathf.PI / n;
                float w = 0.22f * (IslandTerrain.Noise(Mathf.Cos(a) * 1.6f + seed, Mathf.Sin(a) * 1.6f - seed) - 0.5f) * 2f
                        + 0.10f * (IslandTerrain.Noise(Mathf.Cos(a) * 4f - seed, Mathf.Sin(a) * 4f + seed * 0.5f) - 0.5f) * 2f;
                return r * (1f + w);
            }
        }

        private const float Cell = 80f;

        // Position and size of the floes. others: centres of other islands/ports (relative to the island's centre).
        internal static List<Floe> Place(float outerR, float density, List<Vector2> others, float clearR)
        {
            var list = new List<Floe>();
            var grid = new Dictionary<long, List<Floe>>();
            int nc = Mathf.CeilToInt(outerR / Cell);
            for (int cj = -nc; cj <= nc; cj++)
                for (int ci = -nc; ci <= nc; ci++)
                    for (int k = 0; k < 2; k++)          // at most 2 attempts per cell
                    {
                        float rx = IslandTerrain.H(ci * 7 + k * 31 + 1000, cj * 13 - k * 17 + 2000);
                        float rz = IslandTerrain.H(ci * 11 - k * 23 + 3000, cj * 5 + k * 29 + 4000);
                        float rp = IslandTerrain.H(ci * 3 + k * 41 + 5000, cj * 17 - k * 7 + 6000);
                        float rs = IslandTerrain.H(ci * 19 + k * 3 + 7000, cj * 2 + k * 11 + 8000);
                        float x = (ci + rx) * Cell, z = (cj + rz) * Cell;
                        float d = Mathf.Sqrt(x * x + z * z);
                        if (d > outerR) continue;
                        float inner = IslandIce.InnerEdgeR(x, z);
                        if (d < inner + 30f) continue;

                        // density: slow, big patches + denser next to the inner ice + thinning outwards
                        float dens = 0.30f + 0.55f * (IslandTerrain.Fbm(x / 1100f + 5f, z / 1100f - 3f) - 0.5f) * 2f;
                        dens += 0.35f * Mathf.Clamp01(1f - (d - inner) / 350f);
                        dens *= Mathf.Clamp01((outerR - d) / 700f);
                        // northern entrance lane: sparser towards the channel's mouth
                        if (z > 0f)
                        {
                            float lane = Mathf.Abs(x - IslandIce.ChannelCenter(Mathf.Min(z, inner)));
                            dens *= Mathf.Lerp(0.15f, 1f, Mathf.Clamp01((lane - 60f) / 160f));
                        }
                        dens = Mathf.Clamp01(dens) * density;
                        if (rp > dens * 0.85f) continue;

                        // size: 50% large, 20% medium, 30% small floes (as the user asked),
                        // and smaller and smaller outwards from the inner ice (they break off the edge of the piled-up ice)
                        float rr = IslandTerrain.H(ci * 23 + k * 5 + 9000, cj * 31 - k * 13 + 9500);
                        float r;
                        if (rs < 0.5f) r = 34f + 34f * rr;        // large: 34-68 m radius
                        else if (rs < 0.7f) r = 17f + 13f * rr;   // medium: 17-30 m
                        else r = 6f + 8f * rr;                    // small: 6-14 m
                        float outward = Mathf.Clamp01((d - inner) / Mathf.Max(1f, outerR - inner));
                        r *= Mathf.Lerp(1f, 0.4f, Mathf.Pow(outward, 0.8f));

                        // not near other islands
                        bool bad = false;
                        foreach (Vector2 o in others)
                            if (Vector2.Distance(o, new Vector2(x, z)) < clearR + r) { bad = true; break; }
                        if (bad) continue;
                        // must not grow into the inner ice
                        r = Mathf.Min(r, (d - inner - 12f) / 1.35f);
                        // at least a 6 m gap to the neighbours (it may shrink meanwhile)
                        for (int nj = cj - 3; nj <= cj + 3 && r >= 4f; nj++)
                            for (int ni = ci - 3; ni <= ci + 3 && r >= 4f; ni++)
                            {
                                List<Floe> cellList;
                                if (!grid.TryGetValue(Key(ni, nj), out cellList)) continue;
                                foreach (Floe f in cellList)
                                {
                                    float dd = Mathf.Sqrt((f.x - x) * (f.x - x) + (f.z - z) * (f.z - z));
                                    float room = (dd - f.r * 1.35f - 6f) / 1.35f;
                                    if (room < r) r = room;
                                }
                            }
                        if (r < 4f) continue;
                        var fl = new Floe { x = x, z = z, r = r, seed = (ci * 0.37f + cj * 1.13f + k * 2.9f) % 97f };
                        fl.n = Mathf.Clamp(Mathf.RoundToInt(r / 2.5f), 10, 28);
                        list.Add(fl);
                        List<Floe> cl;
                        if (!grid.TryGetValue(Key(ci, cj), out cl)) { cl = new List<Floe>(); grid[Key(ci, cj)] = cl; }
                        cl.Add(fl);
                    }
            return list;
        }

        private static long Key(int i, int j) { return ((long)i << 32) ^ (uint)j; }

        // ------------------------------------------------------------ mesh

        private sealed class MeshBuf
        {
            public List<Vector3> v = new List<Vector3>();
            public List<Vector2> uv = new List<Vector2>();
            public List<int> top = new List<int>(), side = new List<int>();
        }

        private const float SnowTile = 8f;
        private static float IceTile { get { return Mathf.Max(1f, IslandIce.WallTile); } }   // the same as the ice sheet's wall

        private static void AddFloe(MeshBuf b, Floe f, Vector3 origin, float thick)
        {
            int n = f.n;
            float topY = 0.5f, botY = topY - thick;
            var rim = new float[n];
            for (int i = 0; i < n; i++) rim[i] = f.Radius(i);
            float hum = Mathf.Clamp01(f.r / 40f);    // bigger floe, bigger bumps
            Func<float, float, float> hgt = (x, z) =>
                topY + 0.08f + hum * 0.55f * (IslandTerrain.Fbm(x / 9f + f.seed, z / 9f) - 0.4f);

            // --- top: centre + 2 inner rings + rim (slightly sloping at the rim)
            int c0 = b.v.Count;
            float cx = f.x, cz = f.z;
            b.v.Add(new Vector3(cx, hgt(cx, cz), cz) - origin);
            float[] fr = { 0.5f, 0.85f, 1f };
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * Mathf.PI / n, rr = rim[i] * fr[ring];
                    float x = cx + Mathf.Cos(a) * rr, z = cz + Mathf.Sin(a) * rr;
                    float y = ring == 2 ? topY : hgt(x, z);
                    b.v.Add(new Vector3(x, y, z) - origin);
                }
            for (int k = c0; k < b.v.Count; k++)
            {
                Vector3 p = b.v[k] + origin;
                b.uv.Add(new Vector2(p.x / SnowTile, p.z / SnowTile));
            }
            for (int i = 0; i < n; i++)
            {
                int i1 = (i + 1) % n;
                b.top.Add(c0); b.top.Add(c0 + 1 + i1); b.top.Add(c0 + 1 + i);
                for (int ring = 0; ring < 2; ring++)
                {
                    int a0 = c0 + 1 + ring * n, a1 = a0 + n;
                    b.top.Add(a0 + i); b.top.Add(a0 + i1); b.top.Add(a1 + i);
                    b.top.Add(a0 + i1); b.top.Add(a1 + i1); b.top.Add(a1 + i);
                }
            }

            // --- side wall (facing outwards), a little further in at the bottom (rounded ice floe)
            int s0 = b.v.Count;
            float per = 0f;
            for (int i = 0; i <= n; i++)
            {
                int ii = i % n;
                float a = i * 2f * Mathf.PI / n;
                float x = cx + Mathf.Cos(a) * rim[ii], z = cz + Mathf.Sin(a) * rim[ii];
                float xb = cx + Mathf.Cos(a) * rim[ii] * 0.9f, zb = cz + Mathf.Sin(a) * rim[ii] * 0.9f;
                if (i > 0)
                {
                    Vector3 prev = b.v[b.v.Count - 2] + origin;
                    per += Vector2.Distance(new Vector2(prev.x, prev.z), new Vector2(x, z));
                }
                b.v.Add(new Vector3(x, topY, z) - origin);
                b.v.Add(new Vector3(xb, botY, zb) - origin);
                b.uv.Add(new Vector2(per / IceTile, topY / IceTile));
                b.uv.Add(new Vector2(per / IceTile, botY / IceTile));
            }
            for (int i = 0; i < n; i++)
            {
                int t0 = s0 + i * 2, b0 = t0 + 1, t1 = t0 + 2, b1 = t0 + 3;
                b.side.Add(t0); b.side.Add(t1); b.side.Add(b0);
                b.side.Add(t1); b.side.Add(b1); b.side.Add(b0);
            }

            // --- bottom (facing down)
            int u0 = b.v.Count;
            b.v.Add(new Vector3(cx, botY - 0.2f, cz) - origin);
            b.uv.Add(new Vector2(cx / IceTile, cz / IceTile));
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n;
                float x = cx + Mathf.Cos(a) * rim[i] * 0.9f, z = cz + Mathf.Sin(a) * rim[i] * 0.9f;
                b.v.Add(new Vector3(x, botY, z) - origin);
                b.uv.Add(new Vector2(x / IceTile, z / IceTile));
            }
            for (int i = 0; i < n; i++)
            {
                int i1 = (i + 1) % n;
                b.side.Add(u0); b.side.Add(u0 + 1 + i); b.side.Add(u0 + 1 + i1);
            }
        }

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

        // ------------------------------------------------------------ building

        internal static string Build(Transform root, List<Vector2> others, float clearR, string dataDir)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            List<Floe> floes = Place(CfgOuterR.Value, Mathf.Max(0f, CfgDensity.Value), others, clearR);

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
            var chunks = new Dictionary<long, List<Floe>>();
            foreach (Floe f in floes)
            {
                long key = Key(Mathf.FloorToInt(f.x / Chunk), Mathf.FloorToInt(f.z / Chunk));
                List<Floe> l;
                if (!chunks.TryGetValue(key, out l)) { l = new List<Floe>(); chunks[key] = l; }
                l.Add(f);
            }

            var parent = new GameObject("Cape Mercy ice floes");
            parent.transform.SetParent(root, false);
            parent.transform.localPosition = Vector3.zero;
            float thick = Mathf.Clamp(CfgThick.Value, 1f, 6f);
            int verts = 0, tris = 0;
            double area = 0;
            foreach (var kv in chunks)
            {
                var b = new MeshBuf();
                Vector3 origin = new Vector3((kv.Value[0].x), 0f, (kv.Value[0].z));
                foreach (Floe f in kv.Value) { AddFloe(b, f, origin, thick); area += Math.PI * f.r * f.r; }
                var mesh = new Mesh { name = "cape mercy floes" };
                mesh.indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(b.v);
                mesh.SetUVs(0, b.uv);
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
                mr.shadowCastingMode = ShadowCastingMode.On;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
            int big = 0, mid = 0, small = 0;
            foreach (Floe f in floes) { if (f.r >= 25f) big++; else if (f.r >= 13f) mid++; else small++; }
            return "ice floe field: " + floes.Count + " floes (large " + big + ", medium " + mid + ", small " + small + "; about " + (area / 1e6).ToString("F1") + " km2), " + chunks.Count + " chunks, "
                + verts + " vertices, " + tris + " triangles; thickness " + thick.ToString("F1") + " m; snow: "
                + (sf != null ? System.IO.Path.GetFileName(sf) : "NONE") + ", ice: " + (jf != null ? System.IO.Path.GetFileName(jf) : "NONE")
                + "; shader: " + snowMat.shader.name + "; " + sw.ElapsedMilliseconds + " ms";
        }
    }
}
