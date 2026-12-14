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
                                     float[] alongPos, float[] wRight, float[] wLeft, float lowSide, float maxH, float width, int seed)
        {
            float cx = centre.x, cz = centre.y;
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(hr), Mathf.Cos(hr)), right = new Vector2(Mathf.Cos(hr), -Mathf.Sin(hr));

            const int N = 128;
            float[] profU = { 0f, 0.12f, 0.25f, 0.40f, 0.58f, 0.78f, 1f };
            float[] profH = { 0.30f, 1.00f, 0.95f, 0.72f, 0.42f, 0.16f, 0f };
            int K = profU.Length, M = alongPos.Length;

            // the outline (along, across) = the hull's MEASURED widest extent at the ice, stern (index 0) .. bow (M-1)
            var outline = new Vector2[N];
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
                float W = width * (0.7f + 0.6f * Mathf.PerlinNoise(Mathf.Cos(th) * 2.3f + seedZ, Mathf.Sin(th) * 2.3f + seedX)) * (0.6f + 0.6f * strength);

                for (int k = 0; k < K; k++)
                {
                    float d = -0.1f + (W + 0.1f) * profU[k];
                    Vector2 p2 = outline[i] + nOut * d;              // (along, across)
                    Vector2 wp = new Vector2(cx, cz) + fwd * p2.x + right * p2.y;
                    float h = H * profH[k];
                    if (k == 0) h = Mathf.Min(h, 0.5f);              // the inner edge touches the hull: low, no poking into it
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
                + " m wide, hull outline measured " + (alongPos[M - 1] - alongPos[0]).ToString("F1") + " m long";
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

    // The white band round the wreck's hull (Wreck thread), like the white wale stripe of a navy ship model.
    // A thin ribbon on each side that follows the hull outline at one height. The outline is measured with rays
    // from outside (like the ice ridge does), so the band hugs the hull's shape and is lifted a few cm off it.
    // (Kept in this file: WreckStripe.cs is not yet in the wreck area of .claude/ownership.json.)
    internal static class WreckStripe
    {
        internal const float HeightAboveWaterline = 1.1f;   // band centre, metres above the waterline
        internal const float HalfHeight = 0.11f;            // half the band's height, metres
        internal const float Outset = 0.04f;                // lifted off the hull, metres

        // parent: the wreck (same local space as the ridge code). frame: the hull's own transform (the only colliders hit).
        // Returns a note for the log.
        internal static string Build(Transform parent, Transform frame, float x, float z, float bandY, float headingDeg)
        {
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector3 fw = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr)), rt = new Vector3(Mathf.Cos(hr), 0f, -Mathf.Sin(hr));
            Transform root = parent;
            Func<Vector3, Vector3, float, float> Cast = (o, d, maxD) =>
            {
                float bd = -1f;
                foreach (RaycastHit h in Physics.RaycastAll(root.TransformPoint(o), root.TransformDirection(d), maxD, 1 << 14, QueryTriggerInteraction.Ignore))
                    if (h.collider.transform.IsChildOf(frame) && (bd < 0f || h.distance < bd)) bd = h.distance;
                return bd;
            };

            // the hull's two tips along the heading
            Vector3 c0 = new Vector3(x, bandY, z);
            float tipB = float.MinValue, tipS = float.MaxValue;
            float db = Cast(c0 + fw * 40f, -fw, 80f), ds = Cast(c0 - fw * 40f, fw, 80f);
            if (db >= 0f) tipB = 40f - db;
            if (ds >= 0f) tipS = ds - 40f;
            if (tipB == float.MinValue || tipS == float.MaxValue) return "stripe: hull tips not found at the band height, no stripe";

            const int M = 41;
            var right = new List<Vector3>();
            var left = new List<Vector3>();
            for (int i = 1; i < M - 1; i++)
            {
                float a = Mathf.Lerp(tipS, tipB, i / (float)(M - 1));
                Vector3 c = c0 + fw * a;
                float dr = Cast(c + rt * 20f, -rt, 40f), dl = Cast(c - rt * 20f, rt, 40f);
                if (dr < 0f || dl < 0f) continue;       // the ray missed the hull here (bow or stern curve)
                right.Add(c + rt * (20f - dr + Outset));
                left.Add(c - rt * (20f - dl + Outset));
            }
            if (right.Count < 3) return "stripe: the outline was not found, no stripe";

            var verts = new List<Vector3>();
            var tris = new List<int>();
            AddRibbon(verts, tris, right, rt);
            AddRibbon(verts, tris, left, -rt);

            var mesh = new Mesh { name = "wreck white stripe" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var mat = new Material(Shader.Find("Standard")) { name = "wreck white stripe" };
            mat.color = new Color(0.92f, 0.92f, 0.9f, 1f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.25f);

            var go = new GameObject("wreck white stripe");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return "stripe: " + right.Count + " stations per side, band at " + bandY.ToString("F2");
        }

        // a vertical strip of quads along 'pts'; the front face looks towards 'outward'
        private static void AddRibbon(List<Vector3> verts, List<int> tris, List<Vector3> pts, Vector3 outward)
        {
            int b = verts.Count;
            Vector3 up = Vector3.up * HalfHeight;
            for (int i = 0; i < pts.Count; i++)
            {
                verts.Add(pts[i] - up);     // bottom
                verts.Add(pts[i] + up);     // top
            }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                int bl = b + 2 * i, tl = bl + 1, br = b + 2 * (i + 1), tr = br + 1;
                Vector3 n = Vector3.Cross(verts[tl] - verts[bl], verts[br] - verts[bl]);
                if (Vector3.Dot(n, outward) >= 0f) { tris.Add(bl); tris.Add(tl); tris.Add(br); tris.Add(tl); tris.Add(tr); tris.Add(br); }
                else { tris.Add(bl); tris.Add(br); tris.Add(tl); tris.Add(tl); tris.Add(br); tris.Add(tr); }
            }
        }
    }
}
