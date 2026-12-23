using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace LampOilIsland
{
    // Reader of the captured boat model (Wreck thread, step 3). Static meshes are looked up in memory by name + vertex count (+ nearest
    // bounds when several share the name), baked meshes are rebuilt from the file, materials are found by name (copied, colour from the
    // file) or made from the saved shader. File: CapeMercy_wreck_model.bin in the BepInEx folder (fresh capture) or else
    // plugins\...\CapeMercy\wreck\model.bin (the copy shipped with the mod).
    // File (gzip): int magic, int version, string boat name, int materials[name, shader, rgba, main texture name],
    //       int baked meshes[verts, normals, uvs, submesh triangles], int parts[path, kind, mesh ref, matrix, material indices].
    // The capture tool that wrote it (class WreckCapture) was removed on 2026-12-23; it is in the git history.
    internal sealed class WreckModel
    {
        private const int Magic = 0x4D574D43, Version = 1;

        internal sealed class MPart
        {
            public string path, type, meshName; public bool baked; public int meshVerts;
            public Bounds meshBounds; public Matrix4x4 m; public Mesh mesh; public Material[] mats;
        }

        internal string boat = "";
        internal readonly List<MPart> parts = new List<MPart>();
        internal int unresolved, resolved;
        internal string note = "";

        // The captured model wins only if it holds the configured boat ('BOAT <boat> (..)'): a capture of another boat
        // (e.g. the cog 'medi small') must not replace the brig. Otherwise the repo copy next to the DLL is used.
        internal static string FindFile(string boat = null)
        {
            string a = Path.Combine(BepInEx.Paths.BepInExRootPath, "CapeMercy_wreck_model.bin");
            if (File.Exists(a))
            {
                string got = BoatOf(a);
                if (string.IsNullOrEmpty(boat) || (got != null && got.StartsWith("BOAT " + boat + " ", StringComparison.OrdinalIgnoreCase))) return a;
                Plugin.Note("wreck: the captured file holds '" + got + "', not 'BOAT " + boat + "': ignored, using the repo model");
            }
            string b = Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(WreckModel).Assembly.Location), "CapeMercy"), "wreck"), "model.bin");
            return File.Exists(b) ? b : null;
        }

        private static Vector3[] RdV(BinaryReader r) { int n = r.ReadInt32(); var a = new Vector3[n]; for (int i = 0; i < n; i++) a[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return a; }

        private static string BoatOf(string file)
        {
            try
            {
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                using (var r = new BinaryReader(gz))
                {
                    if (r.ReadInt32() != Magic || r.ReadInt32() != Version) return null;
                    return r.ReadString();
                }
            }
            catch (Exception) { return null; }
        }

        internal static WreckModel Load(string file)
        {
            var res = new WreckModel();
            res.note = file;
            using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var r = new BinaryReader(gz))
            {
                if (r.ReadInt32() != Magic || r.ReadInt32() != Version) throw new InvalidDataException("not a wreck model file");
                res.boat = r.ReadString();

                // materials
                var matIn = new List<string[]>(); var matCol = new List<Color>();
                int nm = r.ReadInt32();
                for (int i = 0; i < nm; i++)
                {
                    string name = r.ReadString(), sh = r.ReadString();
                    var c = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    string tex = r.ReadString();
                    matIn.Add(new[] { name, sh, tex }); matCol.Add(c);
                }
                // baked meshes
                int nb = r.ReadInt32();
                var baked = new List<Mesh>();
                for (int i = 0; i < nb; i++)
                {
                    var me = new Mesh { name = "wreck baked " + i };
                    Vector3[] v = RdV(r), nr = RdV(r);
                    int nu = r.ReadInt32(); var uv = new Vector2[nu];
                    for (int k = 0; k < nu; k++) uv[k] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    me.vertices = v;
                    if (nr.Length == v.Length) me.normals = nr;
                    if (uv.Length == v.Length) me.uv = uv;
                    int sm = r.ReadInt32(); me.subMeshCount = sm;
                    for (int s = 0; s < sm; s++) { int nt = r.ReadInt32(); var t = new int[nt]; for (int k = 0; k < nt; k++) t[k] = r.ReadInt32(); me.SetTriangles(t, s); }
                    me.RecalculateBounds();
                    baked.Add(me);
                }
                // parts
                int np = r.ReadInt32();
                var raw = new List<int[]>();
                for (int i = 0; i < np; i++)
                {
                    var p = new MPart { path = r.ReadString(), type = r.ReadString(), baked = r.ReadBoolean() };
                    int bi = r.ReadInt32(); p.meshName = r.ReadString(); p.meshVerts = r.ReadInt32();
                    Vector3 bc = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), bs = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    p.meshBounds = new Bounds(bc, bs);
                    var m = new Matrix4x4(); for (int k = 0; k < 16; k++) m[k] = r.ReadSingle();
                    p.m = m;
                    int nmi = r.ReadInt32(); var mi = new int[nmi]; for (int k = 0; k < nmi; k++) mi[k] = r.ReadInt32();
                    raw.Add(mi);
                    if (p.baked && bi >= 0 && bi < baked.Count) p.mesh = baked[bi];
                    res.parts.Add(p);
                }

                // static meshes by name
                var byName = new Dictionary<string, List<Mesh>>();
                foreach (Mesh me in Resources.FindObjectsOfTypeAll<Mesh>())
                {
                    if (me == null) continue;
                    List<Mesh> l; if (!byName.TryGetValue(me.name, out l)) { l = new List<Mesh>(); byName[me.name] = l; }
                    l.Add(me);
                }
                foreach (MPart p in res.parts)
                {
                    if (p.baked) { if (p.mesh != null) res.resolved++; else res.unresolved++; continue; }
                    List<Mesh> l; Mesh best = null; float bestE = float.MaxValue;
                    if (byName.TryGetValue(p.meshName, out l))
                        foreach (Mesh me in l)
                        {
                            if (me.vertexCount != p.meshVerts) continue;
                            float e = (me.bounds.size - p.meshBounds.size).magnitude + (me.bounds.center - p.meshBounds.center).magnitude;
                            if (e < bestE) { bestE = e; best = me; }
                        }
                    p.mesh = best;
                    if (best != null) res.resolved++; else res.unresolved++;
                }

                // materials by name (copies), made from the saved shader when the game has no such material
                var matByName = new Dictionary<string, List<Material>>();
                foreach (Material mt in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (mt == null) continue;
                    string n = mt.name.Replace(" (Instance)", "");
                    List<Material> l; if (!matByName.TryGetValue(n, out l)) { l = new List<Material>(); matByName[n] = l; }
                    l.Add(mt);
                }
                var texByName = new Dictionary<string, Texture>();
                foreach (Texture tx in Resources.FindObjectsOfTypeAll<Texture>()) if (tx != null && !texByName.ContainsKey(tx.name)) texByName[tx.name] = tx;
                var mats = new Material[nm];
                for (int i = 0; i < nm; i++)
                {
                    string name = matIn[i][0].Replace(" (Instance)", ""), sh = matIn[i][1], tex = matIn[i][2];
                    Material src = null; List<Material> l;
                    if (matByName.TryGetValue(name, out l))
                        foreach (Material mt in l) if (mt.shader != null && mt.shader.name == sh) { src = mt; break; }
                    Material mm;
                    if (src != null) mm = new Material(src);
                    else
                    {
                        Shader s = Shader.Find(sh) ?? Shader.Find("Standard");
                        mm = new Material(s);
                        Texture t; if (tex.Length > 0 && texByName.TryGetValue(tex, out t) && mm.HasProperty("_MainTex")) mm.SetTexture("_MainTex", t);
                    }
                    mm.name = name;
                    if (mm.HasProperty("_Color")) mm.color = matCol[i];
                    mats[i] = mm;
                }
                for (int i = 0; i < res.parts.Count; i++)
                {
                    int[] mi = raw[i];
                    res.parts[i].mats = new Material[mi.Length];
                    for (int k = 0; k < mi.Length; k++) res.parts[i].mats[k] = mi[k] >= 0 && mi[k] < nm ? mats[mi[k]] : null;
                }
            }
            return res;
        }
    }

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
            Func<float, float, float> mainKeep = (u, v) =>
            {
                float cut = tear * (0.15f + 0.75f * Mathf.PerlinNoise(u * 6.5f + 1.7f, 3.3f));
                if (u > 0.8f) cut += 0.25f * (u - 0.8f) / 0.2f;
                float f = v - cut;
                f = Mathf.Min(f, (0.93f - 0.14f * Mathf.PerlinNoise(v * 5f + 3f, 8.8f)) - u);                  // ragged leech
                f = Mathf.Min(f, 0.34f - Mathf.PerlinNoise(u * 4.5f + 9f, v * 4.5f + 2f) * 0.42f);              // small holes
                float dx = (u - 0.45f) / 0.12f, dy = (v - 0.62f) / 0.14f;
                f = Mathf.Min(f, 0.12f * (Mathf.Sqrt(dx * dx + dy * dy) - 1f));                                  // the big hole
                if (v < 0.75f) f = Mathf.Min(f, Mathf.PerlinNoise(u * 14f + 5f, 0.5f) - 0.22f);                 // slits -> ribbons
                return f;
            };
            AddCloth(root.transform, "main sail (torn)", Cloth(mainS, mainKeep, 60, 40), sailMat, layer);

            // spars: boom (aft end drooped, hanging on its lift), gaff
            AddSpar(root.transform, "main boom", Tube(Pt(mainC, 0.35f, boomY, 0f), Pt(mainC, -6.5f, boomY - 2.8f, 0f), 0.13f, 0.09f, 8), sparMats, layer);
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
            Vector3 Hj = Pt(foreC, 0f, foreHi, 0f);                                   // head: the forestay's top at the fore mast
            Vector3 Tj = tip;                                                         // tack: the forestay's end at the bowsprit tip
            Vector3 Cj = Pt(foreC, -5.5f, Mathf.Min(0.3f * foreHi, tip.y), 0f);        // clew: aft and low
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
            Func<float, float, float> jibKeep = (u, v) =>
            {
                float cut = 0.12f + 0.45f * tear + 0.3f * v + 0.3f * (Mathf.PerlinNoise(v * 3f + 4.1f, 1.3f) - 0.5f);
                float f = u - cut;
                f = Mathf.Min(f, 0.36f - Mathf.PerlinNoise(u * 5f + 2f, v * 5f + 7f) * 0.42f);
                if (v > 0.6f) f = Mathf.Min(f, Mathf.PerlinNoise(u * 12f, 6.2f) - 0.3f);                         // ribbons on the leech
                return f;
            };
            AddCloth(root.transform, "jib (torn)", Cloth(jibS, jibKeep, 44, 30), sailMat, layer);
            return "torn sails: main (gaff " + gaffY.ToString("F1") + ", boom " + boomY.ToString("F1") + ") + jib (luff " + luff.ToString("F1") + " m), tear " + tear.ToString("F2");
        }

        // a double-sided cloth over (u, v) in 0..1: F(u, v) > 0 = cloth. The grid triangles are clipped along the F = 0 line
        // (linear), so the torn edge is smooth, not stair-stepped. Normals from the surface itself.
        private static Mesh Cloth(Func<float, float, Vector3> S, Func<float, float, float> F, int nu, int nv)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uvs = new List<Vector2>(); var tri = new List<int>();
            var fv = new float[(nu + 1) * (nv + 1)];
            for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) fv[j * (nu + 1) + i] = F(i / (float)nu, j / (float)nv);
            Func<float, float, Vector3> N = (u, v) =>
            {
                const float e = 0.01f;
                Vector3 du = S(Mathf.Min(1f, u + e), v) - S(Mathf.Max(0f, u - e), v), dv = S(u, Mathf.Min(1f, v + e)) - S(u, Mathf.Max(0f, v - e));
                Vector3 n = Vector3.Cross(du, dv);
                return n.sqrMagnitude < 1e-10f ? Vector3.up : n.normalized;
            };
            var poly = new List<Vector3>();      // (u, v, f)
            Action<Vector3, Vector3, Vector3> Tri = (a, b, c) =>
            {
                poly.Clear();
                Vector3[] q = { a, b, c };
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p0 = q[k], p1 = q[(k + 1) % 3];
                    bool in0 = p0.z > 0f, in1 = p1.z > 0f;
                    if (in0) poly.Add(p0);
                    if (in0 != in1) { float t = p0.z / (p0.z - p1.z); poly.Add(Vector3.Lerp(p0, p1, t)); }
                }
                for (int k = 1; k + 1 < poly.Count; k++)
                {
                    Vector3[] t3 = { poly[0], poly[k], poly[k + 1] };
                    var pp = new Vector3[3]; var nn = new Vector3[3];
                    for (int m = 0; m < 3; m++) { pp[m] = S(t3[m].x, t3[m].y); nn[m] = N(t3[m].x, t3[m].y); }
                    bool flip = Vector3.Dot(Vector3.Cross(pp[1] - pp[0], pp[2] - pp[0]), nn[0] + nn[1] + nn[2]) < 0f;
                    int b0 = vs.Count;
                    for (int m = 0; m < 3; m++) { vs.Add(pp[m]); ns.Add(nn[m]); uvs.Add(new Vector2(t3[m].x, t3[m].y)); }
                    if (flip) { tri.Add(b0); tri.Add(b0 + 2); tri.Add(b0 + 1); } else { tri.Add(b0); tri.Add(b0 + 1); tri.Add(b0 + 2); }
                    int b1 = vs.Count;                                                     // the back side
                    for (int m = 0; m < 3; m++) { vs.Add(pp[m]); ns.Add(-nn[m]); uvs.Add(new Vector2(t3[m].x, t3[m].y)); }
                    if (flip) { tri.Add(b1); tri.Add(b1 + 1); tri.Add(b1 + 2); } else { tri.Add(b1); tri.Add(b1 + 2); tri.Add(b1 + 1); }
                }
            };
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    float u0 = i / (float)nu, u1 = (i + 1) / (float)nu, v0 = j / (float)nv, v1 = (j + 1) / (float)nv;
                    Vector3 A = new Vector3(u0, v0, fv[j * (nu + 1) + i]), B = new Vector3(u1, v0, fv[j * (nu + 1) + i + 1]);
                    Vector3 Cc = new Vector3(u0, v1, fv[(j + 1) * (nu + 1) + i]), D = new Vector3(u1, v1, fv[(j + 1) * (nu + 1) + i + 1]);
                    Tri(A, Cc, B); Tri(B, Cc, D);
                }
            var m2 = new Mesh { name = "torn cloth" };
            if (vs.Count > 65000) m2.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m2.SetVertices(vs); m2.SetNormals(ns); m2.SetUVs(0, uvs); m2.SetTriangles(tri, 0);
            m2.RecalculateBounds();
            return m2;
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
