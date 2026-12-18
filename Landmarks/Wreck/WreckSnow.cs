using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // Snow lying on the wreck's decks (Wreck thread). The decks are found by rays dropped from above onto the wreck's own colliders;
    // wherever a (nearly) flat surface is hit, a thin patchy snow layer is laid on it: ragged edges (noise), deeper on the low side
    // (drift against the rail). One mesh, no collider (it is thin; you keep walking on the deck's own collider).
    internal static class WreckSnow
    {
        // lowness: 1 = the low (listing) side of the ship at that world point, -1 = the high side
        internal static string Build(Transform wreck, Transform hullFrame, Material snow, Vector2 centre, float radius, float step,
                                     float depth, float cover, Func<Vector3, float> lowness, int seed)
        {
            int n = Mathf.CeilToInt(2f * radius / step) + 1;
            var hitY = new float[n, n];
            var valid = new bool[n, n];
            var lowv = new float[n, n];
            float x0 = centre.x - radius, z0 = centre.y - radius;
            int nHit = 0;
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    float x = x0 + i * step, z = z0 + j * step;
                    Vector3 o = wreck.parent.TransformPoint(new Vector3(x, 80f, z));
                    float bestD = float.MaxValue; RaycastHit bh = default(RaycastHit); bool got = false;
                    foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 160f, 1 << 14, QueryTriggerInteraction.Ignore))
                    {
                        if (!h.collider.transform.IsChildOf(hullFrame)) continue;
                        if (h.distance < bestD) { bestD = h.distance; bh = h; got = true; }
                    }
                    if (!got || bh.normal.y < 0.8f) continue;          // not a flat-ish surface (a mast, a wall, a rail)
                    valid[i, j] = true;
                    hitY[i, j] = wreck.parent.InverseTransformPoint(bh.point).y;
                    lowv[i, j] = lowness != null ? lowness(bh.point) : 0f;
                    nHit++;
                }

            // per-vertex snow depth: patchy noise, deeper on the low side
            float sx = seed * 11.3f, sz = seed * 5.9f;
            var depthAt = new float[n, n];
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (!valid[i, j]) continue;
                    float x = x0 + i * step, z = z0 + j * step;
                    float c = 0.6f * Mathf.PerlinNoise(x * 0.22f + sx, z * 0.22f + sz) + 0.4f * Mathf.PerlinNoise(x * 0.85f + sz, z * 0.85f + sx);
                    c += 0.3f * lowv[i, j];                             // more snow on the low side
                    float t = Mathf.Clamp01((c - (1f - cover) * 0.75f) / 0.4f);    // ragged edge: 0 .. 1 over a wide band, so the snow thins out softly
                    t = t * t * (3f - 2f * t);
                    float d = depth * (0.55f + 0.9f * Mathf.PerlinNoise(x * 0.5f + sz, z * 0.5f + sx)) * (1f + 0.5f * Mathf.Max(0f, lowv[i, j]));
                    depthAt[i, j] = t * d;
                }

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var index = new int[n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) index[i, j] = -1;
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < n - 1; j++)
                {
                    if (!(valid[i, j] && valid[i + 1, j] && valid[i, j + 1] && valid[i + 1, j + 1])) continue;
                    float lo = Mathf.Min(Mathf.Min(hitY[i, j], hitY[i + 1, j]), Mathf.Min(hitY[i, j + 1], hitY[i + 1, j + 1]));
                    float hi = Mathf.Max(Mathf.Max(hitY[i, j], hitY[i + 1, j]), Mathf.Max(hitY[i, j + 1], hitY[i + 1, j + 1]));
                    if (hi - lo > 0.3f) continue;                       // a step or a hatch edge between the corners
                    if (depthAt[i, j] + depthAt[i + 1, j] + depthAt[i, j + 1] + depthAt[i + 1, j + 1] < 0.004f) continue;
                    int a = Vtx(i, j), b = Vtx(i + 1, j), c = Vtx(i, j + 1), d = Vtx(i + 1, j + 1);
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            if (tris.Count == 0) return "deck snow: no flat deck found (" + nHit + " ray hits)";

            int Vtx(int i, int j)
            {
                if (index[i, j] >= 0) return index[i, j];
                float x = x0 + i * step, z = z0 + j * step;
                verts.Add(new Vector3(x, hitY[i, j] + 0.02f + depthAt[i, j], z));
                uvs.Add(new Vector2(x / 6f, z / 6f));
                index[i, j] = verts.Count - 1;
                return index[i, j];
            }

            var mesh = new Mesh { name = "cape mercy wreck deck snow" };
            mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            if (mesh.normals[0].y < 0f)
            {
                for (int k = 0; k < tris.Count; k += 3) { int t = tris[k + 1]; tris[k + 1] = tris[k + 2]; tris[k + 2] = t; }
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject("wreck deck snow");
            go.layer = 14;
            go.transform.SetParent(wreck, false);
            go.transform.localPosition = Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = snow;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return "deck snow: " + nHit + " ray hits on flat surfaces, " + verts.Count + " vertices, " + tris.Count / 3 + " triangles, depth about "
                + depth.ToString("F2") + " m";
        }
    }
}
