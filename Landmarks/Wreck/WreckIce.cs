using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The ice pressure ridge round the wreck (Wreck thread): a closed ring of snowy rubble mound piled against the hull,
    // highest at the bow and on the low (listing) side, low at the stern. One mesh with a collider on the island layer, snow texture
    // like the floes' mounds. The ice sheet is NOT cut: the ridge's inner edge reaches 0.4 m into the hull (hidden by its planks).
    // Geometry rules (they keep the mesh free of folds): the outline is the CONVEX hull of the measured contact points (no notches
    // the offset rows could cross), resampled evenly along its length (no point clusters at the tips), the outward normal of each
    // point is checked against the outline's middle, and the winding is set from the real face direction.
    internal static class WreckIce
    {
        // alongPos: stations stern (0) .. bow (M-1); wRight / wLeft: the hull's half width at the ice contact (0 = not hit).
        internal static string Build(Transform parent, Transform ignore, Material snow, Vector2 centre, float headingDeg,
                                     float[] alongPos, float[] wRight, float[] wLeft, float lowSide, float maxH, float width, int seed)
        {
            float cx = centre.x, cz = centre.y;
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(hr), Mathf.Cos(hr)), right = new Vector2(Mathf.Cos(hr), -Mathf.Sin(hr));
            int M = alongPos.Length;

            // 1) the measured contact points (along, across) + the two tips, 2) their convex hull
            var pts = new List<Vector2> { new Vector2(alongPos[0], 0f), new Vector2(alongPos[M - 1], 0f) };
            for (int i = 0; i < M; i++)
            {
                if (wRight[i] > 0f) pts.Add(new Vector2(alongPos[i], wRight[i]));
                if (wLeft[i] > 0f) pts.Add(new Vector2(alongPos[i], -wLeft[i]));
            }
            List<Vector2> hull = ConvexHull(pts);
            if (hull.Count < 3) return "pressure ridge: hull outline not measured (" + pts.Count + " points)";

            // 3) evenly resampled along the outline's length
            const int N = 160;
            float per = 0f;
            for (int i = 0; i < hull.Count; i++) per += Vector2.Distance(hull[i], hull[(i + 1) % hull.Count]);
            var outline = new Vector2[N];
            {
                int seg = 0; float segStart = 0f;
                for (int i = 0; i < N; i++)
                {
                    float at = per * i / N;
                    while (segStart + Vector2.Distance(hull[seg], hull[(seg + 1) % hull.Count]) < at && seg < hull.Count - 1)
                    { segStart += Vector2.Distance(hull[seg], hull[(seg + 1) % hull.Count]); seg++; }
                    Vector2 p0 = hull[seg], p1 = hull[(seg + 1) % hull.Count];
                    float sl = Mathf.Max(1e-4f, Vector2.Distance(p0, p1));
                    outline[i] = Vector2.Lerp(p0, p1, Mathf.Clamp01((at - segStart) / sl));
                }
            }
            Vector2 mid = Vector2.zero; foreach (Vector2 p in outline) mid += p; mid /= N;
            float a0 = alongPos[0], a1 = alongPos[M - 1], halfL = Mathf.Max(1f, 0.5f * (a1 - a0)), aMid = 0.5f * (a0 + a1);

            float[] profU = { 0f, 0.10f, 0.22f, 0.38f, 0.56f, 0.77f, 1f };
            float[] profH = { 0f, 1.00f, 0.95f, 0.72f, 0.42f, 0.16f, 0f };
            const float Inside = 0.4f;          // the inner edge, this far inside the hull at the contact
            int K = profU.Length;
            var verts = new List<Vector3>(N * K);
            var uvs = new List<Vector2>(N * K);
            float seedX = seed * 13.7f, seedZ = seed * 7.3f;
            for (int i = 0; i < N; i++)
            {
                // the outward normal: averaged over a few neighbours (smooth round the tips), pointing away from the middle
                Vector2 t = outline[(i + 3) % N] - outline[(i + N - 3) % N];
                if (t.sqrMagnitude < 1e-6f) t = new Vector2(1f, 0f);
                Vector2 nOut = new Vector2(t.y, -t.x).normalized;
                if (Vector2.Dot(nOut, outline[i] - mid) < 0f) nOut = -nOut;

                float s = Mathf.Clamp((outline[i].x - aMid) / halfL, -1f, 1f);   // -1 stern .. 1 bow
                float side = outline[i].y >= 0f ? 1f : -1f;
                bool low = side * lowSide > 0f;
                float ang = Mathf.Atan2(outline[i].y, outline[i].x - aMid);       // a smooth parameter round the ring for the noise
                // strength: bow 1, low side 0.7, other side 0.45, stern 0.3
                float strength = 0.3f + 0.7f * Mathf.Pow(Mathf.Max(0f, s), 2f);
                if (low) strength += 0.4f * (1f - Mathf.Abs(s));
                else strength += 0.15f * (1f - Mathf.Abs(s));
                float nz = 0.55f + 0.9f * Mathf.PerlinNoise(Mathf.Cos(ang) * 1.7f + seedX, Mathf.Sin(ang) * 1.7f + seedZ);
                float H = maxH * strength * Mathf.Clamp(nz, 0.4f, 1.4f);
                float W = Mathf.Max(3.8f, width * (0.7f + 0.6f * Mathf.PerlinNoise(Mathf.Cos(ang) * 2.3f + seedZ, Mathf.Sin(ang) * 2.3f + seedX)) * (0.6f + 0.6f * strength));

                for (int k = 0; k < K; k++)
                {
                    float d = -Inside + (W + Inside) * profU[k];
                    Vector2 p2 = outline[i] + nOut * d;              // (along, across)
                    Vector2 wp = new Vector2(cx, cz) + fwd * p2.x + right * p2.y;
                    float h = H * profH[k];
                    if (k > 0 && k < K - 1)
                        h *= 0.8f + 0.4f * Mathf.PerlinNoise(wp.x * 0.45f + seedX, wp.y * 0.45f + seedZ);
                    float ice = IceAt(parent, ignore, wp.x, wp.y);
                    float y = ice + h - ((k == 0 || k == K - 1) ? 0.08f : 0f);   // both edges just under the ice top
                    verts.Add(new Vector3(wp.x, y, wp.y));
                    uvs.Add(new Vector2(wp.x / 8f, wp.y / 8f));
                }
            }

            // winding from the real face direction (the first quad of the mound's outer slope must face up)
            Vector3 fa = verts[3], fb = verts[K + 3], fc = verts[4];
            bool flip = Vector3.Cross(fc - fa, fb - fa).y < 0f;
            var tris = new List<int>(N * (K - 1) * 6);
            for (int i = 0; i < N; i++)
            {
                int i2 = (i + 1) % N;
                for (int k = 0; k < K - 1; k++)
                {
                    int a = i * K + k, b = i2 * K + k, c = i * K + k + 1, d = i2 * K + k + 1;
                    if (!flip) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                    else { tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            }
            var mesh = new Mesh { name = "cape mercy wreck ridge" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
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
                + " m wide; outline = convex hull of " + pts.Count + " contact points (" + hull.Count + " corners, " + per.ToString("F1")
                + " m round), inner edge " + Inside.ToString("F1") + " m inside the hull, ice not cut";
        }

        // Andrew's monotone chain: the convex hull, counter-clockwise, no repeated end point
        private static List<Vector2> ConvexHull(List<Vector2> p)
        {
            p.Sort((u, v) => u.x != v.x ? u.x.CompareTo(v.x) : u.y.CompareTo(v.y));
            var h = new List<Vector2>();
            Func<Vector2, Vector2, Vector2, float> Cr = (o, a, b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            for (int i = 0; i < p.Count; i++)
            {
                while (h.Count >= 2 && Cr(h[h.Count - 2], h[h.Count - 1], p[i]) <= 0f) h.RemoveAt(h.Count - 1);
                h.Add(p[i]);
            }
            int lower = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--)
            {
                while (h.Count >= lower && Cr(h[h.Count - 2], h[h.Count - 1], p[i]) <= 0f) h.RemoveAt(h.Count - 1);
                h.Add(p[i]);
            }
            if (h.Count > 1) h.RemoveAt(h.Count - 1);
            return h;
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
