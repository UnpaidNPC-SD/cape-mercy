using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // CLIMATE AND SEASONS, step 3: THE SNOW LAYER ON THE STONES ([Season] RockSnow, needs SnowCover).
    //
    // IslandRocks hands over every stone (Collect) and every chunk it made (ChunkMade). When the seasonal snow
    // cover changes (CapeMercySnow.Version), each stone is snowy if the ground under it is (CoverAt > 0.5).
    // Then, chunk by chunk (one per frame):
    //   - the chunk's rock mesh is rebuilt WITHOUT the snowy stones that stick out less than SnowDepthM (buried);
    //   - a "snow" child mesh gets a cap on every other snowy stone + a ring at its foot (RockSnowGeom),
    //     with the terrain's own snow picture, no collider (20 cm does not matter for walking).
    // The rock colliders are never changed (small stones have none).
    internal static class RockSnow
    {
        private sealed class StoneRec
        {
            public SV3[] tri;          // island-local triangle corners (3 per triangle)
            public Vector3[] nrm;     // face normal per corner (for the rock mesh)
            public float x, z, gy;
            public bool snowy, buried;
        }

        private sealed class ChunkRec
        {
            public GameObject go;
            public Vector3 origin;
            public LODGroup lod;
            public MeshRenderer rockR;
            public Mesh ownRock;      // a rock mesh we made (destroyed when replaced)
            public GameObject snowGo;
            public Mesh snowMesh;
            public readonly List<StoneRec> stones = new List<StoneRec>();
            public bool dirty;
        }

        private static readonly Dictionary<long, ChunkRec> _chunks = new Dictionary<long, ChunkRec>();
        private static readonly List<ChunkRec> _queue = new List<ChunkRec>();
        private static Terrain _ter;
        private static Transform _root;
        private static Material _snowMat;
        private static float _tile = 2.5f, _snowTile = 5f;
        private static int _seenVersion = -1;
        private static float _builtDepth = -1f;
        private static bool _on;

        private static bool Wanted()
        {
            return CapeMercySnow.CfgOn != null && CapeMercySnow.CfgOn.Value && CapeMercySnow.CfgRockSnow.Value
                && CapeMercySeason.CfgOn != null && CapeMercySeason.CfgOn.Value;
        }

        internal static void Reset()
        {
            _chunks.Clear(); _queue.Clear(); _ter = null; _root = null; _seenVersion = -1; _builtDepth = -1f;
            _on = Wanted();
        }

        internal static void Collect(long key, Vector3[] shapeV, Vector3[] shapeN, Vector3 center, Quaternion rot, Vector3 scl,
                                     float tile, float gy, float x, float z)
        {
            if (!_on) return;
            _tile = tile;
            var s = new StoneRec { tri = new SV3[shapeV.Length], nrm = new Vector3[shapeV.Length], x = x, z = z, gy = gy };
            for (int q = 0; q < shapeV.Length; q++)
            {
                Vector3 p = rot * Vector3.Scale(shapeV[q], scl) + center;
                s.tri[q] = new SV3(p.x, p.y, p.z);
                s.nrm[q] = (rot * new Vector3(shapeN[q].x / scl.x, shapeN[q].y / scl.y, shapeN[q].z / scl.z)).normalized;
            }
            ChunkRec c;
            if (!_chunks.TryGetValue(key, out c)) { c = new ChunkRec(); _chunks[key] = c; }
            c.stones.Add(s);
        }

        internal static void ChunkMade(long key, GameObject go, Vector3 origin, LODGroup lod)
        {
            if (!_on) return;
            ChunkRec c;
            if (!_chunks.TryGetValue(key, out c)) return;
            c.go = go; c.origin = origin; c.lod = lod; c.rockR = go.GetComponent<MeshRenderer>();
        }

        internal static string Finish(Terrain ter, Transform root)
        {
            if (!_on) return null;
            _ter = ter; _root = root;
            TerrainLayer snowL = ter.terrainData.terrainLayers != null && ter.terrainData.terrainLayers.Length > 2 ? ter.terrainData.terrainLayers[2] : null;
            _snowMat = new Material(Shader.Find("Standard")) { name = "cape mercy rock snow" };
            if (snowL != null && snowL.diffuseTexture != null)
            {
                _snowMat.mainTexture = snowL.diffuseTexture;
                _snowTile = Mathf.Max(0.5f, snowL.tileSize.x);
                if (snowL.normalMapTexture != null) { _snowMat.SetTexture("_BumpMap", snowL.normalMapTexture); _snowMat.EnableKeyword("_NORMALMAP"); }
            }
            else _snowMat.color = new Color(0.7f, 0.72f, 0.76f);
            if (_snowMat.HasProperty("_Glossiness")) _snowMat.SetFloat("_Glossiness", 0.1f);
            if (_snowMat.HasProperty("_Metallic")) _snowMat.SetFloat("_Metallic", 0f);
            int n = 0; foreach (ChunkRec c in _chunks.Values) n += c.stones.Count;
            return "rock snow ready (" + n + " stones in " + _chunks.Count + " chunks, depth " + CapeMercySnow.Depth().ToString("0.00") + " m)";
        }

        /// <summary>Called every frame (from CapeMercySeason.Tick).</summary>
        internal static void Tick()
        {
            if (!_on || _ter == null) return;
            if (CapeMercySnow.Version != _seenVersion && _queue.Count == 0)
            {
                _seenVersion = CapeMercySnow.Version;
                float depth = CapeMercySnow.Depth();
                // the caps are as thick as the depth: rebuild the snowy chunks when it moved by 2 cm or more
                bool thick = Mathf.Abs(depth - _builtDepth) >= 0.02f;
                if (thick) _builtDepth = depth;
                int snowy = 0, buried = 0;
                foreach (ChunkRec c in _chunks.Values)
                {
                    if (c.go == null) continue;
                    foreach (StoneRec s in c.stones)
                    {
                        bool sn = CapeMercySnow.CoverAt(s.x, s.z) > 0.5f && !PointRandy.KeepsRock(s.x, s.z);
                        bool bu = sn && RockSnowGeom.Buried(s.tri, s.gy, depth);
                        if (sn != s.snowy || bu != s.buried) { s.snowy = sn; s.buried = bu; c.dirty = true; }
                        else if (thick && sn) c.dirty = true;
                        if (sn) snowy++; if (bu) buried++;
                    }
                    if (c.dirty) _queue.Add(c);
                }
                if (_queue.Count > 0)
                    Plugin.Note("Rock snow: " + snowy + " snowy stones (" + buried + " buried), " + _queue.Count + " chunks to rebuild.");
            }
            if (_queue.Count == 0) return;
            ChunkRec ch = _queue[_queue.Count - 1];
            _queue.RemoveAt(_queue.Count - 1);
            try { Rebuild(ch); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the rock snow: " + e); }
        }

        private static void Rebuild(ChunkRec c)
        {
            c.dirty = false;
            if (c.go == null) return;
            float depth = CapeMercySnow.Depth();
            Vector3 o = c.origin;

            // the rock mesh without the buried stones (same vertices / triplanar uvs as IslandRocks.ChunkData)
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            foreach (StoneRec s in c.stones)
            {
                if (s.buried) continue;
                for (int q = 0; q < s.tri.Length; q++)
                {
                    Vector3 p = new Vector3(s.tri[q].x, s.tri[q].y, s.tri[q].z);
                    Vector3 fn = s.nrm[q];
                    float ax = Mathf.Abs(fn.x), ay = Mathf.Abs(fn.y), az = Mathf.Abs(fn.z);
                    Vector2 w = ay >= ax && ay >= az ? new Vector2(p.x, p.z) : ax >= az ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
                    t.Add(v.Count); v.Add(p - o); n.Add(fn); uv.Add(w / _tile);
                }
            }
            var mf = c.go.GetComponent<MeshFilter>();
            var rock = new Mesh { name = c.go.name + " (season)" };
            if (v.Count > 65000) rock.indexFormat = IndexFormat.UInt32;
            rock.SetVertices(v); rock.SetNormals(n); rock.SetUVs(0, uv); rock.SetTriangles(t, 0); rock.RecalculateBounds();
            mf.sharedMesh = rock;
            if (c.ownRock != null) UnityEngine.Object.Destroy(c.ownRock);
            c.ownRock = rock;

            // the snow: caps + rings of the snowy stones that are not buried
            var part = new SnowMeshPart();
            Vector3 tpos = _ter.transform.position;
            Func<float, float, float> ground = (x, z) =>
            {
                Vector3 wp = _root.TransformPoint(new Vector3(x, 0f, z));
                return _ter.SampleHeight(wp) + tpos.y - _root.position.y;
            };
            bool ring = CapeMercySnow.CfgSkirt.Value;
            foreach (StoneRec s in c.stones)
            {
                if (!s.snowy || s.buried) continue;
                RockSnowGeom.Cap(s.tri, depth, part);
                if (ring) RockSnowGeom.Skirt(s.tri, s.x, s.z, s.gy, depth, ground, part);
            }
            if (c.snowMesh != null) { UnityEngine.Object.Destroy(c.snowMesh); c.snowMesh = null; }
            Renderer snowR = null;
            if (part.Tri.Count > 0)
            {
                var sv = new List<Vector3>(part.Pos.Count); var su = new List<Vector2>(part.Pos.Count);
                foreach (SV3 p in part.Pos) { sv.Add(new Vector3(p.x, p.y, p.z) - o); su.Add(new Vector2(p.x, p.z) / _snowTile); }
                var sm = new Mesh { name = c.go.name + " snow" };
                if (sv.Count > 65000) sm.indexFormat = IndexFormat.UInt32;
                sm.SetVertices(sv); sm.SetUVs(0, su); sm.SetTriangles(part.Tri, 0);
                sm.RecalculateNormals(); sm.RecalculateTangents(); sm.RecalculateBounds();
                c.snowMesh = sm;
                if (c.snowGo == null)
                {
                    c.snowGo = new GameObject("snow");
                    c.snowGo.layer = c.go.layer;
                    c.snowGo.transform.SetParent(c.go.transform, false);
                    c.snowGo.AddComponent<MeshFilter>();
                    var r = c.snowGo.AddComponent<MeshRenderer>();
                    r.sharedMaterial = _snowMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;   // a thin layer: only receives shadows
                }
                c.snowGo.GetComponent<MeshFilter>().sharedMesh = sm;
                c.snowGo.SetActive(true);
                snowR = c.snowGo.GetComponent<MeshRenderer>();
            }
            else if (c.snowGo != null) c.snowGo.SetActive(false);

            if (c.lod != null && c.rockR != null)
            {
                c.lod.SetLODs(new[] { new LOD(0.012f, snowR != null ? new Renderer[] { c.rockR, snowR } : new Renderer[] { c.rockR }) });
                c.lod.RecalculateBounds();
            }
        }
    }
}
