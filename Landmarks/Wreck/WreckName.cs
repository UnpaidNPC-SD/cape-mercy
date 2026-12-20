using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The wreck's name, hand-painted in white on the stern's upper panel (above the cabin windows). The letters are brush strokes
    // painted into a texture at runtime (bristle streaks, tapered ends, a wobbly hand), then weathered: peeled spots and grime.
    // Placed by rays from aft onto the wreck's own colliders: the highest flat aft-facing panel on the centreline.
    internal static class WreckName
    {
        // letter strokes in letter units (cap height 1, baseline 0): polylines + brush radius
        private struct Stroke { public Vector2[] p; public float r; public Stroke(float r, params float[] xy) { this.r = r; p = new Vector2[xy.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new Vector2(xy[2 * i], xy[2 * i + 1]); } }

        private static float Advance(char ch) { switch (ch) { case 'E': return 0.78f; case 'o': return 0.70f; default: return 0.52f; } }

        private static List<Stroke> Glyph(char ch)
        {
            var g = new List<Stroke>();
            switch (ch)
            {
                case 'E':
                    g.Add(new Stroke(0.09f, 0.10f, 0.02f, 0.09f, 0.98f));
                    g.Add(new Stroke(0.06f, 0.05f, 0.96f, 0.36f, 0.97f, 0.60f, 0.96f));
                    g.Add(new Stroke(0.045f, 0.60f, 0.96f, 0.62f, 0.83f));
                    g.Add(new Stroke(0.055f, 0.10f, 0.52f, 0.30f, 0.53f, 0.46f, 0.51f));
                    g.Add(new Stroke(0.065f, 0.05f, 0.04f, 0.38f, 0.03f, 0.64f, 0.04f));
                    g.Add(new Stroke(0.045f, 0.64f, 0.04f, 0.66f, 0.18f));
                    break;
                case 'r':
                    g.Add(new Stroke(0.085f, 0.09f, 0.02f, 0.09f, 0.62f));
                    g.Add(new Stroke(0.055f, 0.09f, 0.40f, 0.15f, 0.53f, 0.26f, 0.61f, 0.38f, 0.61f, 0.45f, 0.55f));
                    break;
                case 'o':
                {
                    var xy = new List<float>();
                    for (int i = 0; i <= 26; i++) { float a = i / 26f * 2f * Mathf.PI + 0.4f; xy.Add(0.33f + 0.26f * Mathf.Cos(a)); xy.Add(0.31f + 0.30f * Mathf.Sin(a)); }
                    g.Add(new Stroke(0.065f, xy.ToArray()));
                    break;
                }
            }
            return g;
        }

        // the painted name as an RGBA texture; returns it with its cap height as a share of the texture height
        private static Texture2D Paint(string name, int seed, out float capShare)
        {
            const int TH = 256; const float S = 170f;   // pixels per letter unit (cap height)
            float sum = 0f; foreach (char ch in name) sum += Advance(ch);
            int TW = Mathf.CeilToInt((sum + 0.3f) * S);
            capShare = S / TH;
            var a = new float[TW * TH];
            float sx = seed * 3.17f, sy = seed * 1.91f;
            float pen = 0.15f;
            int si = 0;
            foreach (char ch in name)
            {
                foreach (Stroke st in Glyph(ch))
                {
                    si++;
                    // the hand: a slight wobble of every point, a tilt per letter
                    var pts = new List<Vector2>();
                    foreach (Vector2 q in st.p)
                    {
                        float wx = (Mathf.PerlinNoise(q.x * 3f + pen * 5f + sx, q.y * 3f + sy) - 0.5f) * 0.05f;
                        float wy = (Mathf.PerlinNoise(q.x * 3f + sy, q.y * 3f + pen * 5f + sx) - 0.5f) * 0.05f;
                        pts.Add(new Vector2((pen + q.x + q.y * 0.04f + wx) * S, (0.2f + q.y + wy) * S));
                    }
                    float len = 0f; for (int i = 1; i < pts.Count; i++) len += Vector2.Distance(pts[i - 1], pts[i]);
                    float run = 0f;
                    for (int i = 1; i < pts.Count; i++)
                    {
                        Vector2 p0 = pts[i - 1], p1 = pts[i];
                        float sl = Vector2.Distance(p0, p1);
                        if (sl < 0.01f) continue;
                        Vector2 dir = (p1 - p0) / sl, perp = new Vector2(-dir.y, dir.x);
                        for (float u = 0f; u <= sl; u += 1.2f)
                        {
                            float t = (run + u) / Mathf.Max(1f, len);
                            float press = Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(t * 6f)) * Mathf.Lerp(1f, 0.6f, Mathf.Clamp01((t - 0.8f) * 5f));
                            Stamp(a, TW, TH, p0 + dir * u, perp, st.r * S * press, run + u, si * 7.3f + sx);
                        }
                        run += sl;
                    }
                }
                pen += Advance(ch);
            }

            // weathering: peeled spots (paint gone), a little grime in the white
            var px = new Color32[TW * TH];
            for (int y = 0; y < TH; y++)
                for (int x = 0; x < TW; x++)
                {
                    float al = a[y * TW + x];
                    float peel = Mathf.PerlinNoise(x * 0.035f + sx, y * 0.035f + sy) * 0.65f + Mathf.PerlinNoise(x * 0.13f + sy, y * 0.13f + sx) * 0.35f;
                    al *= Mathf.Clamp01((peel - 0.30f) * 6f);
                    float grime = Mathf.PerlinNoise(x * 0.02f + sy * 2f, y * 0.06f + sx);
                    float v = Mathf.Lerp(0.93f, 0.70f, grime * grime);
                    px[y * TW + x] = new Color(v, v * 0.98f, v * 0.93f, al);
                }
            var tex = new Texture2D(TW, TH, TextureFormat.RGBA32, true) { name = "cape mercy wreck name", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        // one brush dab: soft round edge, bristle streaks along the stroke
        private static void Stamp(float[] a, int TW, int TH, Vector2 c, Vector2 perp, float r, float along, float seed)
        {
            int x0 = Mathf.Max(0, (int)(c.x - r - 2)), x1 = Mathf.Min(TW - 1, (int)(c.x + r + 2));
            int y0 = Mathf.Max(0, (int)(c.y - r - 2)), y1 = Mathf.Min(TH - 1, (int)(c.y + r + 2));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 d = new Vector2(x - c.x, y - c.y);
                    float q = Vector2.Dot(d, perp) / Mathf.Max(1f, r);                 // -1..1 across the brush
                    float rr = r * (0.9f + 0.18f * Mathf.PerlinNoise(q * 2f + seed, along * 0.05f));
                    float dist = d.magnitude;
                    if (dist > rr) continue;
                    float edge = 1f - Mathf.SmoothStep(0f, 1f, (dist - rr * 0.7f) / (rr * 0.3f));
                    float bristle = 0.55f + 0.45f * Mathf.PerlinNoise(q * 9f + seed, along * 0.015f + seed * 0.3f);
                    float v = edge * bristle * 1.35f;
                    int i = y * TW + x;
                    if (v > a[i]) a[i] = Mathf.Min(1f, v);
                }
        }

        internal static string Build(Transform root, Transform frame, Transform parent, Vector3 mid, float headingDeg, string name)
        {
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector3 fw = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr)), rt = new Vector3(Mathf.Cos(hr), 0f, -Mathf.Sin(hr));
            Func<Vector3, Vector3, float, RaycastHit?> Cast = (o, d, maxD) =>
            {
                RaycastHit? best = null;
                foreach (RaycastHit h in Physics.RaycastAll(root.TransformPoint(o), root.TransformDirection(d), maxD, 1 << 14, QueryTriggerInteraction.Ignore))
                    if (h.collider.transform.IsChildOf(frame) && (best == null || h.distance < best.Value.distance)) best = h;
                return best;
            };

            // the stern's profile on the centreline, from the top down: aft-facing hits (along = how far aft the surface is)
            const float Step = 0.05f;
            var runs = new List<float[]>();   // {top y, bottom y, along}
            float rTop = 0f, rBot = 0f, rAl = 0f; bool inRun = false;
            for (float y = mid.y + 14f; y > mid.y + 0.5f; y -= Step)
            {
                RaycastHit? h = Cast(mid + Vector3.up * (y - mid.y) - fw * 60f, fw, 120f);
                bool ok = false; float al = 0f;
                if (h != null)
                {
                    Vector3 n = root.InverseTransformDirection(h.Value.normal);
                    al = h.Value.distance - 60f;
                    ok = Vector3.Dot(n, -fw) > 0.85f;
                }
                if (ok && inRun && Mathf.Abs(al - rAl) < 0.08f) { rBot = y; rAl = Mathf.Lerp(rAl, al, 0.2f); continue; }
                if (inRun && rTop - rBot >= 0.45f) runs.Add(new[] { rTop, rBot, rAl });
                inRun = ok; rTop = rBot = y; rAl = al;
            }
            if (inRun && rTop - rBot >= 0.45f) runs.Add(new[] { rTop, rBot, rAl });
            if (runs.Count == 0) return "stern name: no flat aft-facing panel found on the stern";
            float[] pnl = runs[0];                                  // the highest panel
            float cy = 0.5f * (pnl[0] + pnl[1]), panelH = pnl[0] - pnl[1];

            // the panel's width at that height (aft-facing, same aft position) and its mean normal
            float wl = 0f, wr = 0f; Vector3 nSum = Vector3.zero;
            for (int sgn = -1; sgn <= 1; sgn += 2)
                for (float s = 0f; s < 5f; s += Step)
                {
                    RaycastHit? h = Cast(mid + Vector3.up * (cy - mid.y) + rt * (sgn * s) - fw * 60f, fw, 120f);
                    if (h == null) break;
                    Vector3 n = root.InverseTransformDirection(h.Value.normal);
                    if (Vector3.Dot(n, -fw) < 0.8f || Mathf.Abs(h.Value.distance - 60f - pnl[2]) > 0.25f) break;
                    nSum += n;
                    if (sgn < 0) wl = s; else wr = s;
                }
            float half = Mathf.Min(wl, wr);
            if (half < 0.5f) return "stern name: the stern panel at y " + cy.ToString("F2") + " is too narrow (" + (2f * half).ToString("F2") + " m)";
            Vector3 nrm = nSum.sqrMagnitude > 0.01f ? nSum.normalized : -fw;

            float capShare;
            Texture2D tex = Paint(name, 7, out capShare);
            float aspect = tex.width / (float)tex.height;
            float qH = Mathf.Min(0.36f, panelH * 0.6f) / capShare;   // quad height so that the capitals fill ~60 % of the panel
            float qW = qH * aspect;
            if (qW > 1.7f * half) { qW = 1.7f * half; qH = qW / aspect; }

            // the quad: on the panel, 8 cm off it (rounding far from the floating origin can reach a few cm), upright in the panel's plane
            Vector3 c = new Vector3(mid.x, cy, mid.z) + fw * pnl[2] + nrm * 0.08f;
            Vector3 qx = Vector3.Cross(nrm, Vector3.up).normalized;   // the text's right, seen from aft (= the ship's starboard)
            Vector3 qy = Vector3.Cross(qx, nrm).normalized;
            Vector3 cc = c + qy * (qH * (0.5f - (0.2f + 0.5f) * capShare));   // the capitals' middle (baseline at 0.2 units) on the panel's middle
            var vs = new[] { cc - qx * qW * 0.5f - qy * qH * 0.5f, cc + qx * qW * 0.5f - qy * qH * 0.5f, cc - qx * qW * 0.5f + qy * qH * 0.5f, cc + qx * qW * 0.5f + qy * qH * 0.5f };
            var lv = new Vector3[4];
            for (int i = 0; i < 4; i++) lv[i] = vs[i] - parent.localPosition;   // parent: unrotated, unscaled child of root; no round trip through huge world coordinates
            var mesh = new Mesh { name = "cape mercy wreck name" };
            mesh.vertices = lv;
            mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            Vector3 lt = nrm;
            mesh.triangles = Vector3.Dot(Vector3.Cross(lv[2] - lv[0], lv[1] - lv[0]), lt) > 0f ? new[] { 0, 2, 1, 1, 2, 3 } : new[] { 0, 1, 2, 1, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var mat = new Material(Shader.Find("Standard")) { name = "cape mercy wreck name", mainTexture = tex };
            mat.SetFloat("_Mode", 1f);
            mat.SetFloat("_Cutoff", 0.45f);
            mat.SetFloat("_Glossiness", 0.08f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "TransparentCutout");
            mat.renderQueue = 2450;

            var go = new GameObject("wreck stern name");
            go.layer = 14;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return "stern name '" + name + "': panel " + runs.Count + " found, top one y " + pnl[1].ToString("F2") + ".." + pnl[0].ToString("F2")
                + " (" + (2f * half).ToString("F2") + " m wide) " + (-pnl[2]).ToString("F2") + " m aft; letters " + (qH * capShare).ToString("F2") + " m high, "
                + qW.ToString("F2") + " m long; built " + (Plugin.MainCam != null ? (Vector3.Distance(Plugin.MainCam.transform.position, root.position) / 1000f).ToString("F1") : "?") + " km from the camera";
        }
    }
}
