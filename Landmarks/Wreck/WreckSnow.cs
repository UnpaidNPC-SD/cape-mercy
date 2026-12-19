using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // Snow lying on the wreck's decks (Wreck thread). Built from the hull's own visible surfaces (like the roof snow): every
    // upward-facing triangle of the solid hull parts (those with a MeshCollider, so no ropes) that is open to the sky is copied,
    // cut into small triangles, and lifted along the world's up by the snow depth. The depth comes from noise (ragged patches),
    // is deeper on the low (listing) side and next to the rails, and tapers to zero at the outline of each deck surface, so the
    // snow never floats over a hatch edge. The depth and the covered share follow the season (CapeMercySeason.Snow), like the
    // roof snow: bare in summer. One mesh, no collider.
    internal static class WreckSnow
    {
        private const float MinUp = 0.75f;       // world normal.y of a face that holds snow
        private const float Lift = 0.012f;       // over the planks, against flicker

        internal static string Build(Transform wreck, Transform hullFrame, Material snow, float step,
                                     float depth, float cover, Func<Vector3, float> lowness, int seed)
        {
            var go = new GameObject("wreck deck snow");
            go.layer = 14;
            go.transform.SetParent(wreck, false);
            Transform S = go.transform;
            Vector3 upL = S.InverseTransformDirection(Vector3.up).normalized;

            // 1. the upward faces of the solid hull parts, in the snow object's space
            var faces = new List<Vector3[]>();
            int nMesh = 0;
            foreach (MeshCollider mc in hullFrame.GetComponentsInChildren<MeshCollider>(true))
            {
                Mesh m = mc.sharedMesh;
                if (m == null || !m.isReadable) continue;
                nMesh++;
                Vector3[] v = m.vertices;
                int[] t = m.triangles;
                Transform tr = mc.transform;
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    Vector3 a = tr.TransformPoint(v[t[k]]), b = tr.TransformPoint(v[t[k + 1]]), c = tr.TransformPoint(v[t[k + 2]]);
                    Vector3 n = Vector3.Cross(b - a, c - a);             // Unity's front face
                    if (n.magnitude < 0.002f || n.normalized.y < MinUp) continue;
                    faces.Add(new[] { S.InverseTransformPoint(a), S.InverseTransformPoint(b), S.InverseTransformPoint(c) });
                }
            }
            if (faces.Count == 0) { UnityEngine.Object.Destroy(go); return "deck snow: no upward hull faces (" + nMesh + " solid meshes)"; }

            // 2. outline of the deck surfaces: edges used by one face only (positions rounded to the millimetre)
            var edgeUse = new Dictionary<string, int>();
            var edgeEnds = new Dictionary<string, Vector3[]>();
            foreach (Vector3[] f in faces)
                for (int e = 0; e < 3; e++)
                {
                    Vector3 p = f[e], q = f[(e + 1) % 3];
                    string kp = Key(p), kq = Key(q), key = string.CompareOrdinal(kp, kq) < 0 ? kp + kq : kq + kp;
                    int u; edgeUse.TryGetValue(key, out u); edgeUse[key] = u + 1;
                    edgeEnds[key] = new[] { p, q, (f[0] + f[1] + f[2]) / 3f };
                }
            // an outline edge against a wall (bulwark, deckhouse side) keeps its snow: only a drop (hatch, deck edge) thins it out
            Physics.SyncTransforms();
            var outline = new Dictionary<long, List<Vector3[]>>();
            int nWall = 0, nDrop = 0;
            foreach (var kv in edgeUse)
            {
                if (kv.Value != 1) continue;
                Vector3[] e = edgeEnds[kv.Key];
                Vector3 mid = 0.5f * (e[0] + e[1]);
                Vector3 outL = mid - e[2]; outL -= Vector3.Dot(outL, upL) * upL;
                Vector3 outW = S.TransformDirection(outL); outW.y = 0f;
                bool wall = false;
                if (outW.sqrMagnitude > 1e-8f)
                {
                    Vector3 from = S.TransformPoint(mid) + Vector3.up * 0.08f - outW.normalized * 0.05f;
                    foreach (RaycastHit h in Physics.RaycastAll(from, outW.normalized, 0.25f, 1 << 14, QueryTriggerInteraction.Ignore))
                        if (h.collider.transform.IsChildOf(hullFrame)) { wall = true; break; }
                }
                if (wall) { nWall++; continue; }
                nDrop++;
                int x0 = Cell(Mathf.Min(e[0].x, e[1].x) - 0.3f), x1 = Cell(Mathf.Max(e[0].x, e[1].x) + 0.3f);
                int z0 = Cell(Mathf.Min(e[0].z, e[1].z) - 0.3f), z1 = Cell(Mathf.Max(e[0].z, e[1].z) + 0.3f);
                for (int cx = x0; cx <= x1; cx++)
                    for (int cz = z0; cz <= z1; cz++)
                    {
                        long ck = CellKey(cx, cz);
                        List<Vector3[]> l;
                        if (!outline.TryGetValue(ck, out l)) outline[ck] = l = new List<Vector3[]>();
                        l.Add(e);
                    }
            }

            // 3. cut into small triangles; drop the ones under a roof (a hull part above them)
            bool backfaces = Physics.queriesHitBackfaces;
            Physics.queriesHitBackfaces = true;
            var pos = new List<Vector3>();
            var vIndex = new Dictionary<string, int>();
            var tris = new List<int>();
            int nCovered = 0;
            try
            {
                var stack = new Stack<Vector3[]>();
                foreach (Vector3[] f in faces)
                {
                    stack.Push(f);
                    while (stack.Count > 0)
                    {
                        Vector3[] g = stack.Pop();
                        float l0 = (g[1] - g[0]).sqrMagnitude, l1 = (g[2] - g[1]).sqrMagnitude, l2 = (g[0] - g[2]).sqrMagnitude;
                        float lm = Mathf.Max(l0, Mathf.Max(l1, l2));
                        if (lm > step * step)
                        {
                            // split the longest edge: the same edge is split the same way from both sides
                            int e = lm == l0 ? 0 : lm == l1 ? 1 : 2;
                            Vector3 a = g[e], b = g[(e + 1) % 3], c = g[(e + 2) % 3], mid = 0.5f * (a + b);
                            stack.Push(new[] { a, mid, c });
                            stack.Push(new[] { mid, b, c });
                            continue;
                        }
                        Vector3 cw = S.TransformPoint((g[0] + g[1] + g[2]) / 3f) + Vector3.up * 0.25f;
                        bool roofed = false;
                        foreach (RaycastHit h in Physics.RaycastAll(cw, Vector3.up, 40f, 1 << 14, QueryTriggerInteraction.Ignore))
                            if (h.collider.transform.IsChildOf(hullFrame)) { roofed = true; break; }
                        if (roofed) { nCovered++; continue; }
                        tris.Add(V(g[0])); tris.Add(V(g[1])); tris.Add(V(g[2]));
                    }
                }
            }
            finally { Physics.queriesHitBackfaces = backfaces; }
            if (tris.Count == 0) { UnityEngine.Object.Destroy(go); return "deck snow: every deck face is under a roof"; }

            int V(Vector3 p)
            {
                string k = Key(p);
                int i;
                if (vIndex.TryGetValue(k, out i)) return i;
                pos.Add(p);
                vIndex[k] = pos.Count - 1;
                return pos.Count - 1;
            }

            // 4. per vertex: how snowy (noise + low side + rails), how deep, and the taper to the outline
            int nv = pos.Count;
            var snowy = new float[nv];
            var deep = new float[nv];
            float sx = seed * 11.3f, sz = seed * 5.9f;
            for (int i = 0; i < nv; i++)
            {
                Vector3 p = pos[i];
                float low = lowness != null ? lowness(S.TransformPoint(p)) : 0f;
                float c = 0.6f * Mathf.PerlinNoise(p.x * 0.22f + sx, p.z * 0.22f + sz) + 0.4f * Mathf.PerlinNoise(p.x * 0.85f + sz, p.z * 0.85f + sx);
                c += 0.3f * low + 0.25f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, Mathf.Abs(low)));   // low side, along the rails
                snowy[i] = c;
                List<Vector3[]> near;
                float taper = outline.TryGetValue(CellKey(Cell(p.x), Cell(p.z)), out near) ? Mathf.Clamp01(DistToOutline(p, near) / 0.3f) : 1f;
                deep[i] = taper * (0.55f + 0.9f * Mathf.PerlinNoise(p.x * 0.5f + sz, p.z * 0.5f + sx)) * (1f + 0.5f * Mathf.Max(0f, low));
            }

            var mesh = new Mesh { name = "cape mercy wreck deck snow" };
            if (nv > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var uvs = new List<Vector2>(nv);
            foreach (Vector3 p in pos) uvs.Add(new Vector2(p.x / 6f, p.z / 6f));
            mesh.SetVertices(pos);
            mesh.SetUVs(0, uvs);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = snow;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;

            var season = go.AddComponent<WreckSnowSeason>();
            season.Init(mesh, pos.ToArray(), tris.ToArray(), snowy, deep, upL, depth, cover);
            return "deck snow: " + faces.Count + " upward faces in " + nMesh + " solid parts, " + nv + " vertices, " + tris.Count / 3
                + " triangles (" + nCovered + " under a roof left out), outline " + nWall + " wall / " + nDrop + " drop edges, winter depth " + depth.ToString("F2") + " m, now " + season.Now;
        }

        private static int Cell(float v) { return Mathf.FloorToInt(v / 0.5f); }
        private static long CellKey(int x, int z) { return ((long)x << 32) ^ (uint)z; }

        private static string Key(Vector3 p)
        {
            return Mathf.RoundToInt(p.x * 1000f) + "," + Mathf.RoundToInt(p.y * 1000f) + "," + Mathf.RoundToInt(p.z * 1000f);
        }

        private static float DistToOutline(Vector3 p, List<Vector3[]> outline)
        {
            float best = float.MaxValue;
            foreach (Vector3[] e in outline)
            {
                Vector3 ab = e[1] - e[0];
                float t = Mathf.Clamp01(Vector3.Dot(p - e[0], ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
                float d = (e[0] + t * ab - p).sqrMagnitude;
                if (d < best) best = d;
            }
            return Mathf.Sqrt(best);
        }
    }

    // Follows the season: depth and covered share grow from bare (summer) to full (winter), checked about once a second.
    internal sealed class WreckSnowSeason : MonoBehaviour
    {
        private Mesh _mesh;
        private Vector3[] _base, _work;
        private int[] _tris;
        private float[] _snowy, _deep;
        private Vector3 _up;
        private float _depth, _cover, _last = -1f, _next;
        private MeshRenderer _mr;

        internal string Now { get; private set; }

        internal void Init(Mesh mesh, Vector3[] basePos, int[] tris, float[] snowy, float[] deep, Vector3 up, float depth, float cover)
        {
            _mesh = mesh; _base = basePos; _work = new Vector3[basePos.Length]; _tris = tris;
            _snowy = snowy; _deep = deep; _up = up; _depth = depth; _cover = cover;
            _mr = GetComponent<MeshRenderer>();
            Apply(CapeMercySeason.Snow);
        }

        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + 1f;
            float s = CapeMercySeason.Snow;
            // small steps are skipped, but never the last one to bare
            if (s == _last || (s > 0f && Mathf.Abs(s - _last) < 0.01f)) return;
            Apply(s);
        }

        private void Apply(float s)
        {
            _last = s;
            float f = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.9f, s));
            float depth = _depth * f;
            float cover = _cover * (0.4f + 0.6f * f);              // the patches shrink as it melts; the low side and the rails go last
            var h = new float[_base.Length];
            for (int i = 0; i < _base.Length; i++)
            {
                float t = Mathf.Clamp01((_snowy[i] - (1f - cover) * 0.75f) / 0.4f);
                t = t * t * (3f - 2f * t);
                h[i] = t * depth * _deep[i];
                _work[i] = _base[i] + _up * (Lift + h[i]);
            }
            var tris = new List<int>(_tris.Length);
            for (int k = 0; k + 2 < _tris.Length; k += 3)
            {
                int a = _tris[k], b = _tris[k + 1], c = _tris[k + 2];
                if (Mathf.Max(h[a], Mathf.Max(h[b], h[c])) < 0.01f) continue;     // bare here: no white film on the planks
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
            if (_mr != null) _mr.enabled = tris.Count > 0;
            _mesh.SetTriangles(new int[0], 0);
            _mesh.vertices = _work;
            _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateNormals();
            if (tris.Count > 0) _mesh.RecalculateTangents();
            _mesh.RecalculateBounds();
            Now = "snow " + s.ToString("F2") + ": " + tris.Count / 3 + " triangles shown, depth " + depth.ToString("F2") + " m";
        }

        private const float Lift = 0.012f;
    }
}
