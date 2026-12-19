using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The chart table in the wreck's stern cabin (Wreck thread); a map is to lie on it later. Built in code: a plank top with a
    // low rim, four legs, aprons and a stretcher, hand-painted wood texture made at run time. The place is the user's F9 mark
    // (island-local x / z). The height is not marked, so the floor is searched: the highest flat hull surface at that point that
    // has a ceiling over it (the open deck has none).
    internal static class WreckTable
    {
        internal const float MarkX = 870.2f, MarkZ = -577.8f;   // the user's F9 in the cabin (with the wreck at 865.2, -588.6, heading 215)

        internal static Transform Spot;   // 'map spot' on the top (WreckChart lays the chart here)

        private const float Len = 1.4f, Wid = 0.95f, Height = 0.82f;

        internal static string Build(Transform wreck, Transform hullFrame, float headingDeg)
        {
            Physics.SyncTransforms();
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector3 fw = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr)), rt = new Vector3(Mathf.Cos(hr), 0f, -Mathf.Sin(hr));

            var levels = new List<string>();
            float y = 40f, floorY = 0f;
            Vector3 up = Vector3.up;
            bool found = false;
            for (int i = 0; i < 24 && y > -1f; i++)
            {
                RaycastHit h;
                if (!Down(wreck, hullFrame, new Vector3(MarkX, y, MarkZ), 60f, out h)) break;
                Vector3 p = wreck.InverseTransformPoint(h.point);
                y = p.y - 0.03f;
                Vector3 n = wreck.InverseTransformDirection(h.normal).normalized;
                if (n.y < 0.85f) continue;
                float head = Ceiling(wreck, hullFrame, p);
                bool flat = true;                                  // the four leg places stand on the same floor
                for (int c = 0; c < 4 && flat; c++)
                {
                    Vector3 q = p + fw * ((c < 2 ? 0.5f : -0.5f) * Len) + rt * ((c % 2 == 0 ? 0.5f : -0.5f) * Wid) + Vector3.up * 0.5f;
                    RaycastHit hc;
                    flat = Down(wreck, hullFrame, q, 1f, out hc) && Mathf.Abs(wreck.InverseTransformPoint(hc.point).y - p.y) < 0.18f;
                }
                levels.Add(p.y.ToString("F2") + " (ceiling " + (head < 0f ? "none" : head.ToString("F2")) + (flat ? "" : ", uneven") + ")");
                if (!found && flat && head > 1.4f) { found = true; floorY = p.y; up = n; }
            }
            if (!found) return "chart table: no cabin floor at the mark; levels: " + string.Join(", ", levels.ToArray());

            var go = new GameObject("wreck chart table");
            go.layer = 14;
            go.transform.SetParent(wreck, false);
            go.transform.localPosition = new Vector3(MarkX, floorY, MarkZ);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, headingDeg, 0f);

            // local axes of the table: z along the ship, x across
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            float topT = 0.07f, topY = Height - topT / 2f;
            float plank = Wid / 4f;
            for (int i = 0; i < 4; i++)                            // four planks with thin gaps
                Box(verts, uvs, tris, new Vector3(-Wid / 2f + plank * (i + 0.5f), topY, 0f), new Vector3(plank - 0.008f, topT, Len), i * 0.23f);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(verts, uvs, tris, new Vector3(s * (Wid / 2f + 0.02f), Height + 0.005f, 0f), new Vector3(0.04f, 0.08f, Len + 0.08f), 0.4f);   // rim
                Box(verts, uvs, tris, new Vector3(0f, Height + 0.005f, s * (Len / 2f + 0.02f)), new Vector3(Wid, 0.08f, 0.04f), 0.6f);
                Box(verts, uvs, tris, new Vector3(s * (Wid / 2f - 0.11f), Height - topT - 0.06f, 0f), new Vector3(0.035f, 0.12f, Len - 0.24f), 0.15f);   // aprons
                Box(verts, uvs, tris, new Vector3(0f, Height - topT - 0.06f, s * (Len / 2f - 0.11f)), new Vector3(Wid - 0.22f, 0.12f, 0.035f), 0.75f);
                Box(verts, uvs, tris, new Vector3(0f, 0.18f, s * (Len / 2f - 0.11f)), new Vector3(Wid - 0.22f, 0.06f, 0.045f), 0.3f);        // foot rails
                foreach (float t in new[] { -1f, 1f })
                    Box(verts, uvs, tris, new Vector3(s * (Wid / 2f - 0.11f), (Height - topT - 0.05f) / 2f, t * (Len / 2f - 0.11f)),
                        new Vector3(0.095f, Height - topT + 0.05f, 0.095f), 0.5f + 0.1f * t);                // legs, 5 cm into the floor
            }
            Box(verts, uvs, tris, new Vector3(0f, 0.18f, 0f), new Vector3(0.06f, 0.045f, Len - 0.22f), 0.85f);

            var m = new Mesh { name = "cape mercy chart table" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mat = new Material(Shader.Find("Standard")) { name = "cape mercy chart table", mainTexture = Wood() };
            mat.SetFloat("_Glossiness", 0.12f);
            mat.SetFloat("_Metallic", 0f);
            mat.EnableKeyword("_EMISSION");                        // the cabin is very dark: a faint glow of its own picture
            mat.SetTexture("_EmissionMap", mat.mainTexture);
            mat.SetColor("_EmissionColor", new Color(0.08f, 0.08f, 0.08f));
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, Height / 2f, 0f);
            col.size = new Vector3(Wid + 0.08f, Height, Len + 0.08f);

            var spot = new GameObject("map spot");                 // where the map will lie (middle of the top)
            spot.transform.SetParent(go.transform, false);
            spot.transform.localPosition = new Vector3(0f, Height + 0.005f, 0f);
            Spot = spot.transform;

            return "chart table: at x " + MarkX + ", z " + MarkZ + ", floor y " + floorY.ToString("F2") + "; levels: " + string.Join(", ", levels.ToArray());
        }

        // the nearest surface of the hull below a point (wreck space)
        private static bool Down(Transform wreck, Transform hull, Vector3 from, float max, out RaycastHit best)
        {
            best = default(RaycastHit);
            bool got = false;
            foreach (RaycastHit h in Physics.RaycastAll(wreck.TransformPoint(from), Vector3.down, max, 1 << 14, QueryTriggerInteraction.Ignore))
                if (h.collider.transform.IsChildOf(hull) && (!got || h.distance < best.distance)) { best = h; got = true; }
            return got;
        }

        // free height over a floor point; -1 = open sky
        private static float Ceiling(Transform wreck, Transform hull, Vector3 floor)
        {
            bool back = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            float best = -1f;
            foreach (RaycastHit h in Physics.RaycastAll(wreck.TransformPoint(floor + Vector3.up * 0.1f), Vector3.up, 5f, 1 << 14, QueryTriggerInteraction.Ignore))
                if (h.collider.transform.IsChildOf(hull) && (best < 0f || h.distance + 0.1f < best)) best = h.distance + 0.1f;
            Physics.queriesHitBackfaces = back;
            return best;
        }

        // a box with its grain along its longest side
        private static void Box(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 c, Vector3 size, float shift)
        {
            Vector3 h = size / 2f;
            int longAxis = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            for (int axis = 0; axis < 3; axis++)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    int first = verts.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 p = Vector3.zero;
                        p[axis] = sign * h[axis];
                        p[u] = (k == 1 || k == 2 ? 1f : -1f) * h[u];
                        p[v] = (k >= 2 ? 1f : -1f) * h[v];
                        verts.Add(c + p);
                        int g = longAxis == axis ? u : longAxis;   // along the grain, then across
                        int a = g == u ? v : u;
                        uvs.Add(new Vector2(p[g] / 1.6f + shift, p[a] / 0.8f + shift));
                    }
                    if (sign > 0) { tris.Add(first); tris.Add(first + 1); tris.Add(first + 2); tris.Add(first); tris.Add(first + 2); tris.Add(first + 3); }
                    else { tris.Add(first); tris.Add(first + 2); tris.Add(first + 1); tris.Add(first); tris.Add(first + 3); tris.Add(first + 2); }
                }
        }

        // old dark oak: long soft strokes and a few dark grain lines
        private static Texture2D Wood()
        {
            const int W = 256, H = 128;
            var t = new Texture2D(W, H, TextureFormat.RGB24, true) { name = "cape mercy old oak", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[W * H];
            Color dark = new Color(0.17f, 0.11f, 0.07f), light = new Color(0.40f, 0.27f, 0.16f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float a = x / (float)W;
                    // blended with itself shifted by one width, so the picture repeats without a seam
                    float n = Mathf.Lerp(Stroke(x, y), Stroke(x - W, y), a);
                    float g = Mathf.Lerp(Mathf.PerlinNoise(x * 0.02f, y * 0.35f), Mathf.PerlinNoise((x - W) * 0.02f, y * 0.35f), a);
                    Color c = Color.Lerp(dark, light, Mathf.Clamp01((n - 0.25f) * 1.6f));
                    if (g > 0.62f) c *= 0.72f;
                    px[y * W + x] = c;
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        private static float Stroke(float x, float y)
        {
            return 0.7f * Mathf.PerlinNoise(x * 0.015f + 7f, y * 0.11f + 3f) + 0.3f * Mathf.PerlinNoise(x * 0.07f, y * 0.4f);
        }
    }
}
