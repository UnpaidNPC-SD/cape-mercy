using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // Seasonal snow on the roofs: TradeHouse's mesh builder hands over every finished "roof" mesh; the faces that look
    // up are copied, lifted by the current thickness and given a vertical rim. No collider. Bare in summer.
    internal static class RoofSnow
    {
        private const float WinterDepthM = 0.18f;
        private const float MinUp = 0.6f;          // normal.y of a face that can hold snow (not the slab ends and eaves)
        private const float TileM = 5f;

        private sealed class Rec
        {
            public GameObject go;                  // the snow object, child of the roof mesh's object
            public Mesh mesh;
            public Vector3[] basePos, work;
            public float[] lift;                   // 1 = the vertex rises with the snow, 0 = stays on the roof
        }

        private static readonly List<Rec> _roofs = new List<Rec>();
        private static Material _mat;
        private static bool _textured;
        private static float _depth = -1f;

        private static bool Wanted()
        {
            return CapeMercySnow.CfgOn != null && CapeMercySnow.CfgOn.Value && CapeMercySnow.CfgRoofSnow.Value
                && CapeMercySeason.CfgOn != null && CapeMercySeason.CfgOn.Value;
        }

        private static float DepthNow()
        {
            return WinterDepthM * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.9f, CapeMercySeason.Snow));
        }

        internal static void Add(GameObject roof, Mesh src)
        {
            if (!Wanted()) return;
            Vector3[] v = src.vertices, n = src.normals;
            int[] t = src.triangles;

            var pos = new List<Vector3>();
            var nrm = new List<Vector3>();
            var uv = new List<Vector2>();
            var lift = new List<float>();
            var tris = new List<int>();
            System.Func<Vector3, Vector3, float, Vector2, int> vert = (p, normal, up, at) =>
            {
                pos.Add(p); nrm.Add(normal); lift.Add(up);
                uv.Add(at / TileM);
                return pos.Count - 1;
            };

            // the upper surface; an edge used by one triangle only is the outline and gets the rim
            var edges = new Dictionary<string, int[]>();
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                if (n[t[k]].y < MinUp) continue;
                int first = pos.Count;
                for (int c = 0; c < 3; c++) { Vector3 p = v[t[k + c]]; tris.Add(vert(p, n[t[k + c]], 1f, new Vector2(p.x, p.z))); }
                for (int c = 0; c < 3; c++)
                {
                    int a = first + c, b = first + (c + 1) % 3;
                    string ka = pos[a].ToString("F3"), kb = pos[b].ToString("F3");
                    string key = string.CompareOrdinal(ka, kb) < 0 ? ka + kb : kb + ka;
                    if (edges.ContainsKey(key)) edges[key] = null;
                    else edges[key] = new[] { a, b };
                }
            }
            if (tris.Count == 0) return;

            foreach (int[] e in edges.Values)
            {
                if (e == null) continue;
                Vector3 a = pos[e[0]], b = pos[e[1]];
                Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized;      // outwards
                // the rim has its own picture coordinates (along the edge, up): the top view's would smear into stripes
                Vector3 along = (b - a).normalized;
                float ua = Vector3.Dot(a, along), ub = Vector3.Dot(b, along), h = WinterDepthM;
                int at = vert(a, side, 1f, new Vector2(ua, h)), ab = vert(a, side, 0f, new Vector2(ua, 0f));
                int bb = vert(b, side, 0f, new Vector2(ub, 0f)), bt = vert(b, side, 1f, new Vector2(ub, h));
                tris.Add(at); tris.Add(ab); tris.Add(bb);
                tris.Add(at); tris.Add(bb); tris.Add(bt);
            }

            var r = new Rec { basePos = pos.ToArray(), work = new Vector3[pos.Count], lift = lift.ToArray() };
            r.mesh = new Mesh { name = "cape mercy roof snow" };
            if (pos.Count > 65000) r.mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            // tangents are taken at full depth: a rim of zero height would give broken ones
            for (int i = 0; i < r.work.Length; i++) r.work[i] = r.basePos[i] + Vector3.up * (r.lift[i] * WinterDepthM);
            r.mesh.vertices = r.work;
            r.mesh.SetNormals(nrm);
            r.mesh.SetUVs(0, uv);
            r.mesh.SetTriangles(tris, 0);
            r.mesh.RecalculateTangents();

            if (_mat == null)
            {
                _mat = new Material(Shader.Find("Standard")) { name = "cape mercy roof snow" };
                _mat.color = new Color(0.82f, 0.84f, 0.88f);
                _mat.SetFloat("_Glossiness", 0.1f);
                _mat.SetFloat("_Metallic", 0f);
                _textured = false;
            }
            r.go = new GameObject("roof snow");
            r.go.layer = roof.layer;
            r.go.transform.SetParent(roof.transform, false);
            r.go.AddComponent<MeshFilter>().sharedMesh = r.mesh;
            var mr = r.go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _roofs.Add(r);
            Apply(r, DepthNow());
        }

        private static void Apply(Rec r, float depth)
        {
            r.go.SetActive(depth > 0.005f);
            for (int i = 0; i < r.work.Length; i++)
            {
                r.work[i] = r.basePos[i];
                r.work[i].y += r.lift[i] * (depth + 0.01f);
            }
            r.mesh.vertices = r.work;
            r.mesh.RecalculateBounds();
        }

        /// <summary>Called every frame (from CapeMercySeason.Tick).</summary>
        internal static void Tick()
        {
            if (_roofs.Count == 0) return;
            // the ground's snow picture, once the terrain is there
            TerrainData td = CapeMercySnow.TerrainData;
            if (!_textured && td != null && td.terrainLayers != null && td.terrainLayers.Length > 2)
            {
                _textured = true;
                TerrainLayer l = td.terrainLayers[2];
                if (l.diffuseTexture != null)
                {
                    _mat.color = Color.white;
                    _mat.mainTexture = l.diffuseTexture;
                    if (l.normalMapTexture != null) { _mat.SetTexture("_BumpMap", l.normalMapTexture); _mat.EnableKeyword("_NORMALMAP"); }
                }
            }
            float depth = DepthNow();
            // small steps are skipped, but never the last one to bare: else a thin layer stays on all summer
            if (depth == _depth || (depth > 0f && Mathf.Abs(depth - _depth) < 0.01f)) return;
            _depth = depth;
            _roofs.RemoveAll(r => r.go == null);       // the island was rebuilt
            foreach (Rec r in _roofs) Apply(r, depth);
        }
    }
}
