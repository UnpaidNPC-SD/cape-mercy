using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The ice pressure ridge round the wreck (Wreck thread): a closed ring of snowy rubble mound that follows the hull's outline,
    // highest at the bow and on the low (listing) side, low at the stern. One mesh with a collider on the island layer, snow texture
    // like the floes' mounds. The mound's inner edge lies under the hull (hidden), its outer edge fades into the ice.
    internal static class WreckIce
    {
        // across: positive = the ship's right. Everything in island-local metres.
        internal static string Build(Transform parent, Transform ignore, Material snow, Vector2 centre, float headingDeg,
                                     float[] alongPos, float[] wRight, float[] wLeft, float[] cRight, float[] cLeft, float lowSide, float maxH, float width, int seed)
        {
            float cx = centre.x, cz = centre.y;
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(hr), Mathf.Cos(hr)), right = new Vector2(Mathf.Cos(hr), -Mathf.Sin(hr));

            const int N = 128;
            float[] profU = { 0f, 0.12f, 0.25f, 0.40f, 0.58f, 0.78f, 1f };
            float[] profH = { 0.60f, 1.00f, 0.95f, 0.72f, 0.42f, 0.16f, 0f };
            int K = profU.Length, M = alongPos.Length;

            // the outline (along, across) = the hull's MEASURED widest extent at the ice, stern (index 0) .. bow (M-1)
            // Where the hull overhangs the ice a lot (stern counter, bow flare: outer width - width at the ice contact > Overhang),
            // the ridge starts at the ICE CONTACT line and stays low under the overhang; else it leans on the outermost planks.
            const float Overhang = 0.8f, UnderCap = 0.45f;
            var outline = new Vector2[N];
            var under = new float[N];   // how far the overhang reaches out beyond the ridge's inner edge
            for (int i = 0; i < N; i++)
            {
                float th = i * 2f * Mathf.PI / N;
                float s = Mathf.Cos(th);
                bool rt = Mathf.Sin(th) >= 0f;
                float f = (s + 1f) * 0.5f * (M - 1);
                int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, M - 2);
                float fr = f - i0;
                float al = Mathf.Lerp(alongPos[i0], alongPos[i0 + 1], fr);
                float[] wt = rt ? wRight : wLeft;
                float w = Mathf.Lerp(wt[i0], wt[i0 + 1], fr);
                float[] ct = rt ? cRight : cLeft;
                float wc = Mathf.Lerp(ct[i0], ct[i0 + 1], fr);
                if (w - wc > Overhang) { under[i] = w - wc; w = wc; }
                outline[i] = new Vector2(al, rt ? w : -w);   // (along, across)
            }

            var verts = new List<Vector3>(N * K);
            var uvs = new List<Vector2>(N * K);
            float seedX = seed * 13.7f, seedZ = seed * 7.3f;
            for (int i = 0; i < N; i++)
            {
                Vector2 a = outline[(i + N - 2) % N], b = outline[(i + 2) % N];
                Vector2 t = b - a;                                   // (along, across)
                if (t.sqrMagnitude < 1e-6f) t = new Vector2(0f, 1f);
                t.Normalize();
                // the path runs bow -> starboard -> stern -> port, so the outward normal (along, across) = (t.across, -t.along)
                Vector2 nOut = new Vector2(t.y, -t.x);
                float th = i * 2f * Mathf.PI / N;
                float s = Mathf.Cos(th);
                float side = outline[i].y >= 0f ? 1f : -1f;
                bool low = side * lowSide > 0f;
                // strength: bow 1, low side 0.7, other side 0.45, stern 0.3
                float strength = 0.3f + 0.7f * Mathf.Pow(Mathf.Max(0f, s), 2f);
                if (low) strength += 0.4f * (1f - Mathf.Abs(s));
                else strength += 0.15f * (1f - Mathf.Abs(s));
                float nz = 0.55f + 0.9f * Mathf.PerlinNoise(Mathf.Cos(th) * 1.7f + seedX, Mathf.Sin(th) * 1.7f + seedZ);
                float H = maxH * strength * Mathf.Clamp(nz, 0.4f, 1.4f);
                float W = Mathf.Max(3.8f, width * (0.7f + 0.6f * Mathf.PerlinNoise(Mathf.Cos(th) * 2.3f + seedZ, Mathf.Sin(th) * 2.3f + seedX)) * (0.6f + 0.6f * strength));

                for (int k = 0; k < K; k++)
                {
                    float d = -0.05f + (W + 0.05f) * profU[k];   // starts on the hull's outermost planks: no gap, no snow inside
                    Vector2 p2 = outline[i] + nOut * d;              // (along, across)
                    Vector2 wp = new Vector2(cx, cz) + fwd * p2.x + right * p2.y;
                    float h = H * profH[k];
                    if (k == 0) h = Mathf.Min(h, 0.9f);              // the inner edge touches the hull: low, no poking into it
                    if (d < under[i] + 0.3f) h = Mathf.Min(h, UnderCap);   // under the overhang: low, the hull is above it
                    if (k > 0 && k < K - 1)
                        h *= 0.8f + 0.4f * Mathf.PerlinNoise(wp.x * 0.45f + seedX, wp.y * 0.45f + seedZ);
                    float ice = IceAt(parent, ignore, wp.x, wp.y);
                    float y = ice + h - (k == K - 1 ? 0.05f : 0f);
                    verts.Add(new Vector3(wp.x, y, wp.y));
                    uvs.Add(new Vector2(wp.x / 8f, wp.y / 8f));
                }
            }

            var tris = new List<int>(N * (K - 1) * 6);
            for (int i = 0; i < N; i++)
            {
                int i2 = (i + 1) % N;
                for (int k = 0; k < K - 1; k++)
                {
                    int a = i * K + k, b = i2 * K + k, c = i * K + k + 1, d = i2 * K + k + 1;
                    // the surface must face up: ring i is further along the clockwise path, k grows outwards
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }
            var mesh = new Mesh { name = "cape mercy wreck ridge" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            // normals must point up: flip the triangles if the first one faces down
            if (mesh.normals.Length > 0 && mesh.normals[1].y < 0f)
            {
                for (int i = 0; i < tris.Count; i += 3) { int tmp = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = tmp; }
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject("wreck ice pressure ridge");
            go.layer = 14;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = snow;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return "pressure ridge: " + verts.Count + " vertices, up to " + maxH.ToString("F1") + " m high, about " + width.ToString("F1")
                + " m wide, hull outline measured " + (alongPos[M - 1] - alongPos[0]).ToString("F1") + " m long, "
                + Array.FindAll(under, u => u > 0f).Length + "/" + N + " points start at the ice contact (overhang)";
        }

        // Removes the ice sheet's triangles whose middle lies inside the hull outline (+ margin): no ice shows inside the hull.
        // (Vertices are NOT moved: that left a sloped open-water gap round the hull.) The ridge (min width 3.8 m) covers the hole's edge.
        internal static string CutIce(Transform root, Transform wreck, Vector2 centre, float headingDeg, float[] alongPos, float[] wRight, float[] wLeft, float margin)
        {
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(hr), Mathf.Cos(hr)), right = new Vector2(Mathf.Cos(hr), -Mathf.Sin(hr));
            int M = alongPos.Length;
            float a0 = alongPos[0], a1 = alongPos[M - 1], reach = (a1 - a0) * 0.5f + 12f;
            Func<float, float, bool> Under = (x, z) =>
            {
                Vector2 d = new Vector2(x, z) - centre;
                float a = Vector2.Dot(d, fwd), c = Vector2.Dot(d, right);
                if (a < a0 || a > a1) return false;
                float f = (a - a0) / Mathf.Max(0.01f, a1 - a0) * (M - 1);
                int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, M - 2);
                float[] wt = c >= 0f ? wRight : wLeft;
                float w = Mathf.Lerp(wt[i0], wt[i0 + 1], f - i0);
                return Mathf.Abs(c) <= w + margin;
            };
            int chunks = 0, removed = 0;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.name.StartsWith("ice ") || mf.transform.IsChildOf(wreck)) continue;
                Mesh m = mf.sharedMesh;
                Transform t = mf.transform;
                Vector3 lc = root.InverseTransformPoint(t.TransformPoint(m.bounds.center));
                Vector3 ext = m.bounds.extents;
                if (Mathf.Abs(lc.x - centre.x) > ext.x + reach || Mathf.Abs(lc.z - centre.y) > ext.z + reach) continue;
                if (!m.isReadable) continue;
                Vector3[] v = m.vertices;
                var loc = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) loc[i] = root.InverseTransformPoint(t.TransformPoint(v[i]));
                int hit = 0;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    int[] tr = m.GetTriangles(sm);
                    var keep = new List<int>(tr.Length);
                    for (int i = 0; i < tr.Length; i += 3)
                    {
                        Vector3 c = (loc[tr[i]] + loc[tr[i + 1]] + loc[tr[i + 2]]) / 3f;
                        if (Under(c.x, c.z)) { hit++; continue; }
                        keep.Add(tr[i]); keep.Add(tr[i + 1]); keep.Add(tr[i + 2]);
                    }
                    if (keep.Count != tr.Length) m.SetTriangles(keep, sm);
                }
                if (hit == 0) continue;
                MeshCollider mc = mf.GetComponent<MeshCollider>();
                if (mc != null) { mc.sharedMesh = null; mc.sharedMesh = m; }
                chunks++; removed += hit;
            }
            return "ice under the hull: " + removed + " triangles removed in " + chunks + " chunk(s)";
        }

        // the ice top at an island-local point (anything on the island layer except the wreck itself)
        private static float IceAt(Transform root, Transform ignore, float x, float z)
        {
            Vector3 o = root.TransformPoint(new Vector3(x, 60f, z));
            float best = float.MaxValue, y = 1.0f;
            foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 120f, 1 << 14, QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (h.distance < best) { best = h.distance; y = root.InverseTransformPoint(h.point).y; }
            }
            return y;
        }
    }

}
