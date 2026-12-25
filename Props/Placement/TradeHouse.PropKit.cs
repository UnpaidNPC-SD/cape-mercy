using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Shared placement of the game's own props (items from PrefabsDirectory, looks only): every *Props file and the
    // harbour/village code place game props only through these helpers. No per-prop model code here.
    //  - Kind: one game item's look and bounds; ItemKind(key) finds it by its PROPS_list.md KEY (PropKey in the catalogue).
    //  - Looks / VisualBounds: the renderers and bounds of an item's first LOD.
    //  - Prop / CopyVisual (yaw only), PropAt (any rotation, label-free option), PutItem (placed + recorded for a check).
    //  - RotBounds, TableUpright, LayFlat, HangDown: poses; Placed + Overlap: the fittings' light overlap check.
    internal static partial class TradeHouse
    {
        private sealed class Kind
        {
            public GameObject src; public Bounds b; public string name;
            public bool plain;   // PropAt leaves the paper label ("box_label" material) off
        }

        // the renderers that make up an item's look (the first level of detail only)
        private static List<MeshRenderer> Looks(GameObject g)
        {
            var list = new List<MeshRenderer>();
            LODGroup lg = g.GetComponentInChildren<LODGroup>(true);
            HashSet<Renderer> lod0 = null;
            if (lg != null)
            {
                LOD[] lods = lg.GetLODs();
                if (lods != null && lods.Length > 0) lod0 = new HashSet<Renderer>(lods[0].renderers);
            }
            foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null || !r.enabled || !Shown(r.transform, g.transform)) continue;
                if (lod0 != null && lg != null && r.transform.IsChildOf(lg.transform) && !lod0.Contains(r)) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("shadow") || n.Contains("outline") || n.Contains("collider")) continue;
                list.Add(r);
            }
            return list;
        }

        // Switched on, and so is every parent below the item itself: a prefab may hold the parts of its other sizes under a switched-off
        // parent (each spyglass holds all three: the big one's parts made the tiny one 0.32 m thick, so it floated over the counter).
        private static bool Shown(Transform t, Transform item)
        {
            if (!t.gameObject.activeSelf) return false;
            for (; t != null && t != item; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        // the looks' bounds in the item's own frame
        private static bool VisualBounds(GameObject g, out Bounds b)
        {
            b = new Bounds();
            bool any = false;
            Matrix4x4 inv = g.transform.worldToLocalMatrix;
            foreach (MeshRenderer r in Looks(g))
            {
                Bounds mb = r.GetComponent<MeshFilter>().sharedMesh.bounds;
                Matrix4x4 m = inv * r.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    p = m.MultiplyPoint3x4(p);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any && b.size.y > 0.01f;
        }

        // a static copy of the item's look standing on y (building-local), solid if asked
        private static bool Prop(Kind k, Vector3 pos, float yaw, bool solid)
        {
            try
            {
                GameObject go = CopyVisual(k.src, _root, pos + new Vector3(0f, -k.b.min.y, 0f), yaw, solid);
                if (go == null) return false;
                if (solid)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = k.b.center; bc.size = k.b.size;
                    go.layer = 14;
                }
                return true;
            }
            catch (Exception e) { _notes += "; a prop failed: " + e.Message; return false; }
        }

        private static GameObject CopyVisual(GameObject src, Transform parent, Vector3 pos, float yaw, bool solid)
        {
            var go = new GameObject("prop " + src.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = MX(pos, _mirror);
            go.transform.localRotation = Quaternion.Euler(0f, _mirror ? -yaw : yaw, 0f);
            Matrix4x4 inv = src.transform.worldToLocalMatrix;
            foreach (MeshRenderer r in Looks(src))
            {
                Matrix4x4 m = inv * r.transform.localToWorldMatrix;
                var part = new GameObject(r.name);
                part.transform.SetParent(go.transform, false);
                part.transform.localPosition = m.MultiplyPoint3x4(Vector3.zero);
                part.transform.localRotation = m.rotation;
                part.transform.localScale = m.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterials = r.sharedMaterials;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
            return go;
        }

        // The materials without the crates' / kegs' paper label. A label at the end is cut off (a submesh without a material is
        // not drawn); one in the middle gets the part's other material, so the later submeshes keep theirs.
        private static Material[] WithoutLabel(Material[] mats)
        {
            var keep = new List<Material>(mats);
            Predicate<Material> isLabel = m => m != null && m.name.ToLowerInvariant().Contains("label");
            while (keep.Count > 0 && isLabel(keep[keep.Count - 1])) keep.RemoveAt(keep.Count - 1);
            Material paint = keep.Find(m => m != null && !isLabel(m));
            for (int i = 0; i < keep.Count; i++) if (isLabel(keep[i])) keep[i] = paint;
            return keep.ToArray();
        }

        // a copy of the item's look with any rotation; "top" = the target is where its top goes (hanging), else its bottom
        private static bool PropAt(Kind k, Quaternion rot, Vector3 target, bool top, bool solid)
        {
            try
            {
                Bounds rb = new Bounds();
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = k.b.center + Vector3.Scale(k.b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    p = rot * p;
                    if (i == 0) rb = new Bounds(p, Vector3.zero); else rb.Encapsulate(p);
                }
                Vector3 pos = target - new Vector3(rb.center.x, top ? rb.max.y : rb.min.y, rb.center.z);
                var go = new GameObject("prop " + k.src.name);
                go.transform.SetParent(_root, false);
                go.transform.localPosition = pos;
                go.transform.localRotation = rot;
                Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
                foreach (MeshRenderer r in Looks(k.src))
                {
                    Material[] mats = k.plain ? WithoutLabel(r.sharedMaterials) : r.sharedMaterials;
                    if (mats.Length == 0) continue;   // this part is only the label
                    Matrix4x4 m = inv * r.transform.localToWorldMatrix;
                    var part = new GameObject(r.name);
                    part.transform.SetParent(go.transform, false);
                    part.transform.localPosition = m.MultiplyPoint3x4(Vector3.zero);
                    part.transform.localRotation = m.rotation;
                    part.transform.localScale = m.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var mr = part.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = mats;
                }
                if (solid)
                {
                    go.layer = 14;
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = k.b.center; bc.size = k.b.size;
                }
                return true;
            }
            catch (Exception e) { _notes += "; a prop failed: " + e.Message; return false; }
        }

        // the rotation that lays a fish on its side (its thinnest side down, its length along x)
        private static Quaternion LayFlat(Bounds b)
        {
            Vector3 s = b.size;
            if (s.y <= s.x && s.y <= s.z) return s.z > s.x ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            if (s.x <= s.z) return Quaternion.Euler(0f, 90f, 90f);   // thinnest along x: roll it over, length (z) along x
            return Quaternion.Euler(90f, 0f, 0f);                    // thinnest along z
        }

        // the rotation that hangs a fish by one end (its length pointing down)
        private static Quaternion HangDown(Bounds b)
        {
            Vector3 s = b.size;
            if (s.y >= s.x && s.y >= s.z) return Quaternion.identity;
            return s.z >= s.x ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.Euler(0f, 0f, 90f);
        }

        // the game's item whose name (without the number) is key; null if none
        private static Kind ItemKind(string key)
        {
            GameObject[] dir = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
            if (dir == null) return null;
            key = key.ToLowerInvariant();
            foreach (GameObject g in dir)
            {
                if (g == null || PropKey(g.name) != key) continue;
                Bounds b;
                if (VisualBounds(g, out b)) return new Kind { src = g, b = b, name = g.name };
            }
            return null;
        }

        // the bounds of the item's looks after turning it by rot (building frame, not yet moved)
        private static Bounds RotBounds(Kind k, Quaternion rot)
        {
            var rb = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = k.b.center + Vector3.Scale(k.b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                p = rot * p;
                if (i == 0) rb = new Bounds(p, Vector3.zero); else rb.Encapsulate(p);
            }
            return rb;
        }

        // A table item lies on its side in the item list (its thinnest axis is the height). Turns that axis up; which end is
        // the top is guessed from the mesh: the top end has a big flat outward face, the other end only the leg feet.
        private static Quaternion TableUpright(Kind k, bool flip, out string how)
        {
            Vector3 s = k.b.size;
            int ax = s.x <= s.y && s.x <= s.z ? 0 : s.y <= s.z ? 1 : 2;
            Vector3 a = ax == 0 ? Vector3.right : ax == 1 ? Vector3.up : Vector3.forward;
            float top = 0f, bot = 0f;
            bool read = false;
            try
            {
                Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
                float hi = Vector3.Dot(k.b.max, a), lo = Vector3.Dot(k.b.min, a), band = (hi - lo) * 0.06f;
                foreach (MeshRenderer r in Looks(k.src))
                {
                    Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                    if (!m.isReadable) continue;
                    read = true;
                    Matrix4x4 mm = inv * r.transform.localToWorldMatrix;
                    Vector3[] v = m.vertices;
                    for (int sub = 0; sub < m.subMeshCount; sub++)
                    {
                        int[] t = m.GetTriangles(sub);
                        for (int i = 0; i + 2 < t.Length; i += 3)
                        {
                            Vector3 p0 = mm.MultiplyPoint3x4(v[t[i]]), p1 = mm.MultiplyPoint3x4(v[t[i + 1]]), p2 = mm.MultiplyPoint3x4(v[t[i + 2]]);
                            Vector3 c = Vector3.Cross(p1 - p0, p2 - p0);
                            float area = c.magnitude * 0.5f;
                            if (area <= 0f) continue;
                            float nd = Vector3.Dot(c / (area * 2f), a), cd = Vector3.Dot((p0 + p1 + p2) / 3f, a);
                            if (nd > 0.85f && cd > hi - band) top += area;
                            else if (nd < -0.85f && cd < lo + band) bot += area;
                        }
                    }
                }
            }
            catch { read = false; }
            bool up = !read || top >= bot;
            if (flip) up = !up;
            how = "axis " + "xyz"[ax] + (up ? "+" : "-") + (read ? " (top " + top.ToString("F2") + " m2, feet " + bot.ToString("F2") + " m2)" : " (mesh not readable: guessed)") + (flip ? ", flipped" : "");
            Quaternion q = Quaternion.FromToRotation(up ? a : -a, Vector3.up);
            // the long side along x
            Bounds rb = RotBounds(k, q);
            if (rb.size.z > rb.size.x) q = Quaternion.Euler(0f, 90f, 0f) * q;
            return q;
        }

        // for landmarks: the bare mesh and materials of a one-piece game item, in the mesh's own axes
        internal static bool ItemMesh(string key, out Mesh mesh, out Material[] mats)
        {
            mesh = null; mats = null;
            Kind k = ItemKind(key);
            if (k == null) return false;
            MeshRenderer r = Looks(k.src)[0];
            mesh = r.GetComponent<MeshFilter>().sharedMesh; mats = r.sharedMaterials;
            return true;
        }

        // for landmarks: a static copy of a game item (PROPS_list KEY) under any parent, its bottom at bottom (parent frame)
        internal static string PlaceGameItem(Transform parent, string key, Quaternion rot, Vector3 bottom, bool solid = false)
        {
            Kind k = ItemKind(key);
            if (k == null) return key + " missing";
            Transform old = _root;
            _root = parent;
            try { return PropAt(k, rot, bottom, false, solid) ? key : key + " failed"; }
            finally { _root = old; }
        }

        private sealed class Placed { public string name; public Bounds b; public bool inside; public string on; }

        // places the item so that its bottom is at pos.y and its middle at pos.x/z; records it for the check
        private static Bounds PutItem(List<Placed> done, Kind k, Quaternion rot, Vector3 pos, bool solid, bool inside, string on, ref int n, ref string missing, string key)
        {
            if (k == null) { if (!missing.Contains(key)) missing += (missing.Length > 0 ? ", " : "") + key; return new Bounds(pos, Vector3.zero); }
            Bounds rb = RotBounds(k, rot);
            if (PropAt(k, rot, pos, false, solid)) n++;
            var placed = new Bounds(new Vector3(pos.x, pos.y + rb.size.y * 0.5f, pos.z), rb.size);
            done.Add(new Placed { name = PropKey(k.name), b = placed, inside = inside, on = on });
            return placed;
        }

        private static bool Overlap(Bounds a, Bounds b, float tol)
        {
            return a.min.x < b.max.x - tol && b.min.x < a.max.x - tol && a.min.y < b.max.y - tol && b.min.y < a.max.y - tol
                   && a.min.z < b.max.z - tol && b.min.z < a.max.z - tol;
        }
    }
}
