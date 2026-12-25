using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Stones and boulders on the island. Irregular, flat-sided rocks built in code (as in Tamarack),
    // with the island's own rock texture. The layout is fixed ("random" computed from the grid points), so
    // they are in the same place at every start. Denser on rocky parts and the shore, rare and in groups on the tundra.
    internal static class IslandRocks
    {
        private const byte SEA = 0, SHORE = 1, TUNDRA = 2, ROCK = 3, SNOW = 4, LAKE = 5, VILLAGE = 6;

        private static ConfigEntry<bool> _cfgOn;
        private static ConfigEntry<float> _cfgDensity, _cfgSize, _cfgTile;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("Rocks", "Enabled", true, "Stones and boulders on the island.");
            _cfgDensity = cfg.Bind("Rocks", "Density", 1f, "Density of the stones (1 = default, 0.5 = half as many, 2 = twice as many).");
            _cfgSize = cfg.Bind("Rocks", "Size", 1f, "Multiplier for the size of the stones (1 = default).");
            _cfgTile = cfg.Bind("Rocks", "TextureSize", 2.5f, "The rock picture repeats on the stone every this many metres.");
        }

        internal struct Stone
        {
            public float x, z, r, sy, yaw, sink;   // r = horizontal half-diameter, sy = flatness (height / r)
            public byte kind;                      // ground type under it
            public int shape;
        }

        // ------------------------------------------------------------ where stones go (from the map data)

        private static float Hash(int i, int j, int salt)
        {
            unchecked
            {
                uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        // the area of the dock and the warehouse (island-local) where no stone may be
        private static bool NearDock(float x, float z)
        {
            return x > -165f && x < -55f && z > 95f && z < 175f;
        }

        internal static List<Stone> Place(int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat, float density, float sizeMul)
        {
            var list = new List<Stone>();
            const float Cell = 3f;
            Func<float, float, float> H = (x, z) =>
            {
                float gx = Mathf.Clamp((x - x0) / g, 0f, nx - 1.001f), gz = Mathf.Clamp((z - z0) / g, 0f, nz - 1.001f);
                int i0 = (int)gx, j0 = (int)gz; float fx = gx - i0, fz = gz - j0;
                float a = h[j0 * nx + i0], b = h[j0 * nx + i0 + 1], c = h[(j0 + 1) * nx + i0], d = h[(j0 + 1) * nx + i0 + 1];
                return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
            };
            float wx = (nx - 1) * g, wz = (nz - 1) * g;
            int ci = (int)(wx / Cell), cj = (int)(wz / Cell);
            for (int j = 0; j < cj; j++)
                for (int i = 0; i < ci; i++)
                {
                    // grid point + jitter, so they do not stand in rows
                    float x = x0 + (i + 0.15f + 0.7f * Hash(i, j, 1)) * Cell;
                    float z = z0 + (j + 0.15f + 0.7f * Hash(i, j, 2)) * Cell;
                    if (NearDock(x, z) || Lighthouse.Blocks(x, z) || Igloo.Blocks(x, z) || Snowman.Blocks(x, z) || Beacon.Blocks(x, z) || TradeHouse.BlocksAny(x, z) || WhaleSkeleton.Blocks(x, z)) continue;
                    if (TrailPaths.Distance(x, z) < 2.5f) continue;   // Climate thread: no stones on the trodden paths
                    int gi = Mathf.RoundToInt((x - x0) / g), gj = Mathf.RoundToInt((z - z0) / g);
                    if (gi < 0 || gj < 0 || gi >= nx || gj >= nz) continue;
                    byte k = mat[gj * nx + gi];
                    float y = H(x, z);
                    if (k == SEA || k == LAKE || k == VILLAGE) continue;
                    if (y < -0.6f) continue;   // in the water only along the shore, in the shallows
                    float slope = new Vector2(H(x + 1.5f, z) - H(x - 1.5f, z), H(x, z + 1.5f) - H(x, z - 1.5f)).magnitude / 3f;

                    // groups: denser in big, irregular patches
                    float cl = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.68f, IslandTerrain.Fbm(x / 45f + 17f, z / 45f - 5f)));
                    float p, rMax;
                    switch (k)
                    {
                        case ROCK: p = 0.16f + 0.10f * cl; rMax = 2.4f; break;
                        case SHORE: p = 0.05f + 0.12f * cl; rMax = 2.0f; break;
                        case SNOW: p = 0.004f + 0.02f * cl; rMax = 1.3f; break;
                        default: p = 0.003f + 0.045f * cl * cl; rMax = 1.5f; break;   // tundra
                    }
                    if (slope > 0.5f) p *= 1.4f;   // more stones sticking out on steep sides
                    if (Hash(i, j, 3) > p * density) continue;

                    float u = Hash(i, j, 4);
                    float r = 0.22f + Mathf.Pow(u, 3f) * rMax;
                    // rare big boulders on the rocky parts and on the shore
                    if ((k == ROCK || k == SHORE) && Hash(i, j, 5) < 0.025f) r = 2.4f + 1.6f * Hash(i, j, 6);
                    r *= sizeMul;
                    list.Add(new Stone
                    {
                        x = x, z = z, r = r,
                        sy = 0.45f + 0.35f * Hash(i, j, 7),
                        yaw = Hash(i, j, 8) * 360f,
                        sink = 0.22f + 0.2f * Hash(i, j, 9) + Mathf.Min(0.35f, slope * 0.6f),
                        kind = k,
                        shape = (int)(Hash(i, j, 10) * 1000f)
                    });
                }
            return list;
        }

        // ------------------------------------------------------------ stone shapes

        private struct Shape { public Vector3[] v; public Vector3[] n; }

        private static float VNoise(Vector3 p, int seed)
        {
            int xi = Mathf.FloorToInt(p.x), yi = Mathf.FloorToInt(p.y), zi = Mathf.FloorToInt(p.z);
            float fx = p.x - xi, fy = p.y - yi, fz = p.z - zi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            Func<int, int, int, float> c = (a, b, d) => Hash(a * 31 + d * 7 + seed, b + d * 131, seed + d);
            float x00 = Mathf.Lerp(c(xi, yi, zi), c(xi + 1, yi, zi), fx), x10 = Mathf.Lerp(c(xi, yi + 1, zi), c(xi + 1, yi + 1, zi), fx);
            float x01 = Mathf.Lerp(c(xi, yi, zi + 1), c(xi + 1, yi, zi + 1), fx), x11 = Mathf.Lerp(c(xi, yi + 1, zi + 1), c(xi + 1, yi + 1, zi + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz);
        }

        private static void Icosphere(int subdiv, out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                                   3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdiv; s++)
            {
                var cache = new Dictionary<long, int>();
                var vl = verts;
                Func<int, int, int> Mid = (a, b) =>
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int idx;
                    if (cache.TryGetValue(key, out idx)) return idx;
                    idx = vl.Count; vl.Add(((vl[a] + vl[b]) * 0.5f).normalized); cache[key] = idx; return idx;
                };
                var nt = new List<int>(tris.Count * 4);
                for (int q = 0; q < tris.Count; q += 3)
                {
                    int a = tris[q], b = tris[q + 1], c = tris[q + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nt.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = nt;
            }
        }

        // an irregular, flat-sided stone (unit size, centred at 0), split into faces (sharp edges)
        private static Shape MakeShape(int subdiv, int seed)
        {
            List<Vector3> sv; List<int> st;
            Icosphere(subdiv, out sv, out st);
            var rnd = new System.Random(seed);
            // a few cutting planes: the flat, broken surfaces of the stone
            int nPl = 5 + rnd.Next(4);
            var pn = new Vector3[nPl]; var pd = new float[nPl];
            for (int q = 0; q < nPl; q++)
            {
                pn[q] = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 1.6f - 0.6f, (float)rnd.NextDouble() * 2f - 1f).normalized;
                pd[q] = 0.72f + 0.2f * (float)rnd.NextDouble();
            }
            var pos = new Vector3[sv.Count];
            for (int i = 0; i < sv.Count; i++)
            {
                Vector3 d = sv[i];
                float r = 1f + 0.22f * (VNoise(d * 1.6f + Vector3.one * seed, seed) - 0.5f) + 0.07f * (VNoise(d * 4.5f, seed + 7) - 0.5f);
                for (int q = 0; q < nPl; q++)
                {
                    float c = Vector3.Dot(d, pn[q]);
                    if (c > 0.05f) r = Mathf.Min(r, pd[q] / c);
                }
                pos[i] = d * r;
            }
            // split into faces, with face normals: sharp, rocky look
            var v = new Vector3[st.Count]; var n = new Vector3[st.Count];
            for (int q = 0; q < st.Count; q += 3)
            {
                Vector3 a = pos[st[q]], b = pos[st[q + 1]], c = pos[st[q + 2]];
                Vector3 fn = Vector3.Cross(b - a, c - a).normalized;
                // the face should look outwards (Unity draws it as seen from the face normal)
                if (Vector3.Dot(fn, a + b + c) < 0f) { Vector3 tmp = b; b = c; c = tmp; fn = -fn; }
                v[q] = a; v[q + 1] = b; v[q + 2] = c;
                n[q] = fn; n[q + 1] = fn; n[q + 2] = fn;
            }
            return new Shape { v = v, n = n };
        }

        // ------------------------------------------------------------ building

        private sealed class Layout { internal List<Stone> stones; internal Shape[] small, big; }

        // where the stones go and their shapes (any thread, after the snow cover's sums: no stones on the paths)
        private static Layout Compute(int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat)
        {
            var o = new Layout { stones = Place(nx, nz, g, x0, z0, h, mat, Mathf.Max(0f, _cfgDensity.Value), Mathf.Clamp(_cfgSize.Value, 0.2f, 4f)) };
            // shapes: simpler for small ones, more detailed for big ones
            o.small = new Shape[NSmall]; o.big = new Shape[NBig];
            for (int q = 0; q < NSmall; q++) o.small[q] = MakeShape(1, 101 + q * 17);
            for (int q = 0; q < NBig; q++) o.big[q] = MakeShape(2, 503 + q * 29);
            return o;
        }
        private const int NSmall = 10, NBig = 8;

        internal static void Prepare(int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat)
        {
            if (_cfgOn != null && _cfgOn.Value) MenuPrep.AddStep("stones", () => Compute(nx, nz, g, x0, z0, h, mat));
        }

        internal static string Build(Transform root, int nx, int nz, float g, float x0, float z0, float[] h, byte[] mat)
        {
            if (_cfgOn == null || !_cfgOn.Value) return "rocks: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = root.GetComponentInChildren<Terrain>();
            if (ter == null) return "rocks: no terrain, skipped";
            TerrainData td = ter.terrainData;
            TerrainLayer rockL = td.terrainLayers != null && td.terrainLayers.Length > 1 ? td.terrainLayers[1] : null;

            var laps = new Laps();
            Layout lay = MenuPrep.Take("stones", () => Compute(nx, nz, g, x0, z0, h, mat));
            List<Stone> stones = lay.stones;
            Shape[] small = lay.small, big = lay.big;
            laps.Mark("places");
            RockSnow.Reset();   // Climate thread: seasonal snow on the stones (only with [Season] SnowCover + RockSnow)

            Shader std = Shader.Find("Standard");
            var mat0 = new Material(std) { name = "cape mercy rock" };
            if (rockL != null && rockL.diffuseTexture != null) mat0.mainTexture = rockL.diffuseTexture;
            else mat0.color = new Color(0.33f, 0.33f, 0.34f);
            if (mat0.HasProperty("_Glossiness")) mat0.SetFloat("_Glossiness", 0.08f);
            if (mat0.HasProperty("_Metallic")) mat0.SetFloat("_Metallic", 0f);
            if (rockL != null && rockL.normalMapTexture != null && mat0.HasProperty("_BumpMap"))
            {
                mat0.SetTexture("_BumpMap", rockL.normalMapTexture);
                mat0.EnableKeyword("_NORMALMAP");
            }

            float tile = Mathf.Max(0.3f, _cfgTile.Value);
            Vector3 tpos = ter.transform.position;
            const float ChunkM = 96f;
            var chunks = new Dictionary<long, ChunkData>();
            int nRock = 0, nShore = 0, nTundra = 0, nSnow = 0, nBig = 0, tris = 0;
            foreach (Stone s in stones)
            {
                // the real terrain height and slope there
                Vector3 wp = root.TransformPoint(new Vector3(s.x, 0f, s.z));
                float gy = ter.SampleHeight(wp) + tpos.y - root.position.y;
                Vector3 tn = td.GetInterpolatedNormal((wp.x - tpos.x) / td.size.x, (wp.z - tpos.z) / td.size.z);
                if (gy < -0.6f) continue;

                bool isBig = s.r >= 0.75f;
                Shape sh = isBig ? big[s.shape % NBig] : small[s.shape % NSmall];
                float hgt = s.r * s.sy;
                // leans a little with the slope, and sinks enough not to float on its upper side
                Quaternion rot = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, tn), 0.6f)
                                 * Quaternion.Euler(0f, s.yaw, 0f);
                Vector3 center = new Vector3(s.x, gy - hgt * s.sink + hgt * 0.05f, s.z);
                Vector3 scl = new Vector3(s.r, hgt, s.r * (0.75f + 0.25f * ((s.shape >> 3) % 5) / 4f));

                int kx = Mathf.FloorToInt(s.x / ChunkM), kz = Mathf.FloorToInt(s.z / ChunkM);
                long key = ((long)kx << 32) ^ (uint)kz;
                ChunkData cd;
                if (!chunks.TryGetValue(key, out cd)) { cd = new ChunkData(kx * ChunkM, kz * ChunkM); chunks[key] = cd; }
                cd.Add(sh, center, rot, scl, tile, isBig && s.r >= 0.6f);
                RockSnow.Collect(key, sh.v, sh.n, center, rot, scl, tile, gy, s.x, s.z);
                tris += sh.v.Length / 3;
                if (isBig) nBig++;
                switch (s.kind) { case ROCK: nRock++; break; case SHORE: nShore++; break; case SNOW: nSnow++; break; default: nTundra++; break; }
            }

            laps.Mark("stones");
            var parent = new GameObject("Cape Mercy rocks");
            parent.transform.SetParent(root, false);
            int nCh = 0;
            foreach (KeyValuePair<long, ChunkData> kv in chunks)
            {
                ChunkData cd = kv.Value;
                var go = new GameObject("rocks " + nCh);
                go.layer = 14; go.tag = "Stone";   // the game's island layer (it can be stood on)
                go.transform.SetParent(parent.transform, false);
                go.transform.localPosition = cd.origin;
                Mesh m = cd.ToMesh("cape mercy rocks " + nCh);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat0;
                mr.shadowCastingMode = ShadowCastingMode.On;
                Mesh col = cd.ColliderMesh("cape mercy rocks collider " + nCh);
                if (col != null) go.AddComponent<MeshCollider>().sharedMesh = col;
                // not drawn from far away (smaller than 1.2% of the screen)
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[] { new LOD(0.012f, new Renderer[] { mr }) });
                lg.RecalculateBounds();
                RockSnow.ChunkMade(kv.Key, go, cd.origin, lg);
                nCh++;
            }
            laps.Mark("meshes");
            string snowInfo = null;
            try { snowInfo = RockSnow.Finish(ter, root); } catch (Exception e) { Plugin.Note("ERROR in the rock snow: " + e); }
            return (snowInfo != null ? snowInfo + "; " : "") + "rocks: " + (nRock + nShore + nTundra + nSnow) + " (rocky part " + nRock + ", shore " + nShore + ", tundra " + nTundra
                   + ", snow " + nSnow + "; of these " + nBig + " larger, with colliders), " + tris + " triangles, in " + nCh + " chunks; "
                   + "picture: " + (rockL != null && rockL.diffuseTexture != null ? rockL.diffuseTexture.name : "plain grey") + "; " + laps + "; " + sw.ElapsedMilliseconds + " ms";
        }

        private sealed class ChunkData
        {
            internal readonly Vector3 origin;
            private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> t = new List<int>();
            private readonly List<Vector3> cv = new List<Vector3>();
            private readonly List<int> ct = new List<int>();

            internal ChunkData(float ox, float oz) { origin = new Vector3(ox, 0f, oz); }

            internal void Add(Shape sh, Vector3 center, Quaternion rot, Vector3 scl, float tile, bool collide)
            {
                int b = v.Count;
                for (int q = 0; q < sh.v.Length; q++)
                {
                    Vector3 p = rot * Vector3.Scale(sh.v[q], scl) + center;          // island-local
                    Vector3 fn = (rot * new Vector3(sh.n[q].x / scl.x, sh.n[q].y / scl.y, sh.n[q].z / scl.z)).normalized;
                    v.Add(p - origin);
                    n.Add(fn);
                    // texture projected from three directions: by the face's steepest direction (no stretching)
                    float ax = Mathf.Abs(fn.x), ay = Mathf.Abs(fn.y), az = Mathf.Abs(fn.z);
                    Vector2 w = ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    uv.Add(w / tile);
                    t.Add(b + q);
                }
                if (!collide) return;
                int cb = cv.Count;
                for (int q = 0; q < sh.v.Length; q++) { cv.Add(rot * Vector3.Scale(sh.v[q], scl) + center - origin); ct.Add(cb + q); }
            }

            internal Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }

            internal Mesh ColliderMesh(string name)
            {
                if (cv.Count == 0) return null;
                var m = new Mesh { name = name };
                if (cv.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(cv); m.SetTriangles(ct, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
