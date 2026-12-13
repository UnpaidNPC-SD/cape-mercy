using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // Torn sails of the wreck (Wreck thread): two code-made cloths, hung on the brig's masts.
    // The game's own sails are skinned cloth with no usable shape, so they are NOT copied: the sail MATERIAL is taken from the
    // source boat, the shape is made here. 1) the gaff main on the main mast: boom (aft end drooped) + gaff spar, cloth hanging
    // from the gaff, its lower edge ripped into ribbons, a few holes. 2) the jib on the forestay: the upper triangle only,
    // ripped away below, the clew end dangling. All vertices are in the SOURCE boat's frame (children of the wreck's hull frame).
    internal static class WreckSails
    {
        // fwd/right: ship axes in the source frame (horizontal); mainC/foreC: mast axes (y ignored); tip: bowsprit tip.
        internal static string Build(Transform frame, Vector3 fwd, Vector3 right, Vector3 mainC, float mainHi, Vector3 foreC, float foreHi,
            Vector3 tip, float boomY, float tear, float lowSgn, Material sailMat, Material[] sparMats, int layer)
        {
            var root = new GameObject("torn sails");
            root.layer = layer;
            root.transform.SetParent(frame, false);
            Vector3 g = frame.InverseTransformDirection(Vector3.down).normalized;
            Vector3 swing = g + Vector3.up;                       // how far a hanging thing leans towards the REAL down (the ship lists)
            Vector3 lowDir = right * lowSgn;
            tear = Mathf.Clamp01(tear);
            Func<Vector3, float, float, float, Vector3> Pt = (c, a, y, r) => { Vector3 p = c + fwd * a + right * r; p.y = y; return p; };

            // ---- gaff main sail
            float gaffY = mainHi - 6.5f;
            Vector3 T = Pt(mainC, 0.35f, boomY + 0.2f, 0f), H = Pt(mainC, 0.35f, gaffY, 0f);
            Vector3 P = Pt(mainC, -6.2f, gaffY + 3.8f, 0f), C = Pt(mainC, -8.6f, boomY - 1.2f, 0f);
            float sailH = gaffY - boomY;
            Func<float, float, Vector3> mainS = (u, v) =>
            {
                Vector3 p = Vector3.Lerp(Vector3.Lerp(T, C, u), Vector3.Lerp(H, P, u), v);
                p += lowDir * (0.9f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v) + 0.12f * Mathf.Sin(u * 19f + v * 5f) * u);
                p += swing * ((1f - v) * sailH * u * u * 0.9f);
                return p;
            };
            Func<float, float, bool> mainKeep = (u, v) =>
            {
                float cut = tear * (0.15f + 0.75f * Mathf.PerlinNoise(u * 6.5f + 1.7f, 3.3f));
                if (u > 0.8f) cut += 0.25f * (u - 0.8f) / 0.2f;
                if (v < cut) return false;
                if (Mathf.PerlinNoise(u * 4.5f + 9f, v * 4.5f + 2f) > 0.80f) return false;                 // small holes
                float dx = (u - 0.45f) / 0.12f, dy = (v - 0.62f) / 0.14f;
                if (dx * dx + dy * dy < 1f) return false;                                                   // the big hole
                if (v < 0.75f && Mathf.PerlinNoise(u * 14f + 5f, 0.5f) < 0.22f) return false;               // vertical slits -> ribbons
                return true;
            };
            AddCloth(root.transform, "main sail (torn)", Cloth(mainS, mainKeep, 44, 30), sailMat, layer);

            // spars: boom (aft end drooped, hanging on its lift), gaff
            AddSpar(root.transform, "main boom", Tube(Pt(mainC, 0.35f, boomY, 0f), C + Vector3.up * 0.15f, 0.13f, 0.09f, 8), sparMats, layer);
            AddSpar(root.transform, "main gaff", Tube(H, P, 0.11f, 0.07f, 8), sparMats, layer);
            // a few loose lines hanging from the gaff end
            float[] ll = { 3.6f, 5.2f, 2.3f };
            for (int i = 0; i < ll.Length; i++)
            {
                Vector3 a0 = Vector3.Lerp(H, P, 0.8f + 0.08f * i);
                Vector3 a1 = a0 + g * ll[i] + fwd * (0.4f * (i - 1)) + swing * ll[i] * 0.6f;
                AddSpar(root.transform, "loose line " + i, Tube(a0, a1, 0.03f, 0.025f, 5), sparMats, layer);
            }

            // ---- jib on the forestay: the upper part remains
            Vector3 Hj = Pt(foreC, 0.45f, foreHi - 3.5f, 0f);
            Vector3 Tj = tip - fwd * 1.0f; Tj.y = tip.y + 0.3f;
            Vector3 Cj = Tj - fwd * 6.5f + Vector3.up * 2.5f;
            float luff = Vector3.Distance(Tj, Hj);
            Func<float, float, Vector3> jibS = (u, v) =>
            {
                Vector3 luffP = Vector3.Lerp(Tj, Hj, u), leech = Vector3.Lerp(Cj, Hj, u);
                Vector3 p = Vector3.Lerp(luffP, leech, v);
                p += lowDir * (0.7f * Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v));
                p += swing * ((1f - u) * luff * 0.5f * v);
                p += g * (0.6f * v * (1f - u));                     // the loose leech end sags
                return p;
            };
            Func<float, float, bool> jibKeep = (u, v) =>
            {
                float cut = 0.25f + 0.55f * tear + 0.35f * v + 0.3f * (Mathf.PerlinNoise(v * 3f + 4.1f, 1.3f) - 0.5f);
                if (u < cut) return false;
                if (Mathf.PerlinNoise(u * 5f + 2f, v * 5f + 7f) > 0.82f) return false;
                if (v > 0.7f && Mathf.PerlinNoise(u * 12f, 6.2f) < 0.3f) return false;                       // ribbons on the leech
                return true;
            };
            AddCloth(root.transform, "jib (torn)", Cloth(jibS, jibKeep, 34, 22), sailMat, layer);
            return "torn sails: main (gaff " + gaffY.ToString("F1") + ", boom " + boomY.ToString("F1") + ") + jib (luff " + luff.ToString("F1") + " m), tear " + tear.ToString("F2");
        }

        // a double-sided cloth: grid (nu x nv) over (u, v) in 0..1, cells whose middle fails 'keep' are left out
        private static Mesh Cloth(Func<float, float, Vector3> S, Func<float, float, bool> keep, int nu, int nv)
        {
            int nvert = (nu + 1) * (nv + 1);
            var vs = new Vector3[nvert * 2];
            var uv = new Vector2[nvert * 2];
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float u = i / (float)nu, v = j / (float)nv;
                    int k = j * (nu + 1) + i;
                    vs[k] = vs[k + nvert] = S(u, v);
                    uv[k] = uv[k + nvert] = new Vector2(u, v);
                }
            var tri = new List<int>();
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    if (!keep((i + 0.5f) / nu, (j + 0.5f) / nv)) continue;
                    int a = j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
                    tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d);
                    a += nvert; b += nvert; c += nvert; d += nvert;                    // the back side: reversed winding
                    tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c);
                }
            var m = new Mesh { name = "torn cloth", vertices = vs, uv = uv, triangles = tri.ToArray() };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh Tube(Vector3 p0, Vector3 p1, float r0, float r1, int seg)
        {
            Vector3 d = (p1 - p0).normalized;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, w = Vector3.Cross(d, u);
            var vs = new Vector3[(seg + 1) * 2];
            var uv = new Vector2[vs.Length];
            var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                Vector3 o = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                vs[i] = p0 + o * r0; vs[i + seg + 1] = p1 + o * r1;
                uv[i] = new Vector2(i / (float)seg, 0f); uv[i + seg + 1] = new Vector2(i / (float)seg, 1f);
                if (i < seg)
                {
                    int a0 = i, b0 = i + 1, a1 = i + seg + 1, b1 = i + seg + 2;
                    tri.Add(a0); tri.Add(a1); tri.Add(b0); tri.Add(b0); tri.Add(a1); tri.Add(b1);
                }
            }
            var m = new Mesh { name = "tube", vertices = vs, uv = uv, triangles = tri.ToArray() };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static void AddCloth(Transform parent, string name, Mesh mesh, Material mat, int layer)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void AddSpar(Transform parent, string name, Mesh mesh, Material[] mats, int layer)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { mats != null && mats.Length > 0 ? mats[0] : null };
        }
    }
}
