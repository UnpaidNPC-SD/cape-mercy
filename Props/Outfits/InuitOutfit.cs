using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // Puts the Inuit winter clothes (InuitOutfitGeom) on a copied game character: hides its own clothes and hair, keeps the head,
    // eyebrows and beard, and adds one skinned mesh that follows the figure's bones. The game's own meshes are not readable, so
    // nothing of them is changed or copied. Works from any pose: every bone is compared with the reference pose of the geometry.
    internal static class InuitOutfit
    {
        private sealed class Bone { internal string name, child; internal O3 at, to; }

        private static List<OTri> _tris;
        private static Material _mat;

        private static List<Bone> Bones()
        {
            var l = new List<Bone>
            {
                new Bone { name = "Hips", child = "Spine_01", at = InuitOutfitGeom.Hips, to = InuitOutfitGeom.Spine1 },
                new Bone { name = "Spine_01", child = "Spine_02", at = InuitOutfitGeom.Spine1, to = InuitOutfitGeom.Spine2 },
                new Bone { name = "Spine_02", child = "Spine_03", at = InuitOutfitGeom.Spine2, to = InuitOutfitGeom.Spine3 },
                new Bone { name = "Spine_03", child = "Neck", at = InuitOutfitGeom.Spine3, to = InuitOutfitGeom.Neck },
                new Bone { name = "Head", child = "Head_Attachment", at = InuitOutfitGeom.Head, to = InuitOutfitGeom.HeadTop }
            };
            foreach (string s in new[] { "_R", "_L" })
            {
                float m = s == "_R" ? 1f : -1f;
                Action<string, string, O3, O3> add = (n, c, a, b) => l.Add(new Bone { name = n + s, child = c, at = new O3(a.x * m, a.y, a.z), to = new O3(b.x * m, b.y, b.z) });
                add("Shoulder", "Elbow" + s, InuitOutfitGeom.Shoulder, InuitOutfitGeom.Elbow);
                add("Elbow", "Hand" + s, InuitOutfitGeom.Elbow, InuitOutfitGeom.Hand);
                add("Hand", null, InuitOutfitGeom.Hand, InuitOutfitGeom.Index);
                add("UpperLeg", "LowerLeg" + s, InuitOutfitGeom.UpperLeg, InuitOutfitGeom.LowerLeg);
                add("LowerLeg", "Ankle" + s, InuitOutfitGeom.LowerLeg, InuitOutfitGeom.Ankle);
                add("Ankle", "Ball" + s, InuitOutfitGeom.Ankle, InuitOutfitGeom.Ball);
                add("Ball", "Toes" + s, InuitOutfitGeom.Ball, InuitOutfitGeom.Toes);
            }
            return l;
        }

        // One skinned mesh of the wanted pieces on the bones of body (a modular character: feet at its origin, looking to its +z), in any
        // pose. cell = the place of a triangle's colour in the picture of the material. Null if bones are missing.
        internal static SkinnedMeshRenderer Hang(Transform body, string name, Func<OTri, bool> want, Func<OTri, Vector2> cell, Material mat, out string missing)
        {
            var found = new Dictionary<string, Transform>();
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true)) if (!found.ContainsKey(t.name)) found[t.name] = t;

            List<Bone> list = Bones();
            var bones = new Transform[list.Count];
            var binds = new Matrix4x4[list.Count];
            var index = new Dictionary<string, int>();
            missing = "";
            for (int i = 0; i < list.Count; i++)
            {
                Bone b = list[i];
                Transform t;
                if (!found.TryGetValue(b.name, out t)) { missing += " " + b.name; continue; }
                Vector3 at = body.InverseTransformPoint(t.position), refDir = V(b.to) - V(b.at);
                Quaternion turn = Quaternion.identity;
                Transform child = null;
                if (b.child != null) found.TryGetValue(b.child, out child);
                if (child != null) turn = Quaternion.FromToRotation(refDir, body.InverseTransformPoint(child.position) - at);
                else if (b.child == null)
                {
                    // the hand: finger and thumb together give its full direction (both hands use the same finger names)
                    Transform idx = Under(t, "IndexFinger_01"), th = Under(t, "Thumb_01");
                    if (idx != null && th != null)
                    {
                        O3 r = InuitOutfitGeom.Thumb;
                        Vector3 refThumb = new Vector3(b.at.x < 0f ? -r.x : r.x, r.y, r.z) - V(b.at);
                        turn = Quaternion.LookRotation(body.InverseTransformPoint(idx.position) - at, body.InverseTransformPoint(th.position) - at)
                            * Quaternion.Inverse(Quaternion.LookRotation(refDir, refThumb));
                    }
                }
                Matrix4x4 toNow = Matrix4x4.TRS(at, turn, Vector3.one) * Matrix4x4.Translate(-V(b.at));
                bones[i] = t;
                binds[i] = t.worldToLocalMatrix * body.localToWorldMatrix * toNow;
                index[b.name] = i;
            }
            if (missing.Length > 0) return null;

            if (_tris == null) { _tris = InuitOutfitGeom.Build(); _tris.AddRange(InuitOutfitGeom.BuildHoodDown()); }
            var tris = new List<OTri>();
            foreach (OTri t in _tris) if (want(t)) tris.Add(t);
            int n = tris.Count * 3;
            var v = new Vector3[n]; var nrm = new Vector3[n]; var uv = new Vector2[n]; var w = new BoneWeight[n]; var tri = new int[n];
            for (int i = 0, k = 0; i < tris.Count; i++)
            {
                OTri t = tris[i];
                Vector2 at = cell(t);
                for (int c = 0; c < 3; c++, k++)
                {
                    OWeight ow = c == 0 ? t.wa : c == 1 ? t.wb : t.wc;
                    v[k] = V(c == 0 ? t.a : c == 1 ? t.b : t.c);
                    nrm[k] = V(t.n);
                    uv[k] = at;
                    w[k] = new BoneWeight
                    {
                        boneIndex0 = index[ow.a], weight0 = 1f - ow.t - ow.u, boneIndex1 = index[ow.b], weight1 = ow.t, boneIndex2 = index[ow.c], weight2 = ow.u
                    };
                    tri[k] = k;
                }
            }
            var mesh = new Mesh { name = "cape mercy " + name, vertices = v, normals = nrm, uv = uv, boneWeights = w, bindposes = binds, triangles = tri };
            mesh.RecalculateBounds();

            var go = new GameObject(name) { layer = body.gameObject.layer };
            go.transform.SetParent(body, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.bones = bones;
            smr.rootBone = bones[index["Hips"]];
            smr.sharedMesh = mesh;
            smr.sharedMaterial = mat;
            smr.quality = SkinQuality.Bone4;
            smr.updateWhenOffscreen = true;
            return smr;
        }

        // body = the copied character of a shop. Returns what was done, for the log.
        internal static string Dress(Transform body)
        {
            string missing;
            SkinnedMeshRenderer on = Hang(body, "inuit clothes", t => t.part != OPart.HoodDown,
                t => new Vector2((t.color + 0.5f) / InuitOutfitGeom.Colors, (t.shade + 0.5f) / InuitOutfitGeom.Shades), Cloth(), out missing);
            if (on == null) return "Inuit clothes NOT put on, missing bones:" + missing;

            int hidden = 0, kept = 0;
            foreach (SkinnedMeshRenderer r in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!r.gameObject.activeSelf || !r.name.StartsWith("Chr_", StringComparison.Ordinal)) continue;
                if (r.name.StartsWith("Chr_Head_", StringComparison.Ordinal) || r.name.StartsWith("Chr_Eyebrow", StringComparison.Ordinal)
                    || r.name.StartsWith("Chr_FacialHair", StringComparison.Ordinal)) { kept++; continue; }
                r.gameObject.SetActive(false);
                hidden++;
            }

            return "Inuit clothes on: " + _tris.Count + " triangles, " + hidden + " own parts hidden, " + kept + " kept";
        }

        // the same shapes and colours as one still model (the clothes on the market stall)
        internal static GameObject Still(Transform parent, string name, List<OTri> tris, bool shiny = false)
        {
            int n = tris.Count * 3;
            var v = new Vector3[n]; var nrm = new Vector3[n]; var uv = new Vector2[n]; var tri = new int[n];
            for (int i = 0, k = 0; i < tris.Count; i++)
            {
                OTri t = tris[i];
                var at = new Vector2((t.color + 0.5f) / InuitOutfitGeom.Colors, (t.shade + 0.5f) / InuitOutfitGeom.Shades);
                for (int c = 0; c < 3; c++, k++) { v[k] = V(c == 0 ? t.a : c == 1 ? t.b : t.c); nrm[k] = V(t.n); uv[k] = at; tri[k] = k; }
            }
            var mesh = new Mesh { name = "cape mercy " + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, normals = nrm, uv = uv, triangles = tri };
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = shiny ? Shiny() : Cloth();
            return go;
        }

        private static Vector3 V(O3 p) { return new Vector3(p.x, p.y, p.z); }

        private static Transform Under(Transform root, string start)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith(start, StringComparison.Ordinal)) return t;
            return null;
        }

        private static Material _shiny;

        // the same colours, wet (the ice on the fish stall)
        private static Material Shiny()
        {
            if (_shiny == null) { _shiny = Lighthouse.Plain("wet ice", Color.white, 0f, 0.6f); _shiny.mainTexture = Cloth().mainTexture; }
            return _shiny;
        }

        // one small picture holds all colours, one cell each
        internal static Material Cloth()
        {
            if (_mat != null) return _mat;
            var tex = new Texture2D(InuitOutfitGeom.Colors, InuitOutfitGeom.Shades, TextureFormat.RGBA32, false)
            { name = "cape mercy inuit colours", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int c = 0; c < InuitOutfitGeom.Colors; c++)
                for (int s = 0; s < InuitOutfitGeom.Shades; s++)
                {
                    float k = InuitOutfitGeom.ShadeK[s];
                    tex.SetPixel(c, s, new Color(InuitOutfitGeom.Palette[c, 0] * k, InuitOutfitGeom.Palette[c, 1] * k, InuitOutfitGeom.Palette[c, 2] * k));
                }
            tex.Apply(false);
            _mat = Lighthouse.Plain("inuit clothes", Color.white, 0f, 0.05f);
            _mat.mainTexture = tex;
            return _mat;
        }
    }
}
