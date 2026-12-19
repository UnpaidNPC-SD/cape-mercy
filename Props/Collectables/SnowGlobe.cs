using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The EMPTY snow globe as a game item (collectable shell; dioramas come later). docs/snowglobes.md.
    //  - Item: a copy of the game's small model ship (138, a plain decorative ShipItem) with its looks replaced by
    //    SnowGlobeModel (one mesh, a submesh per material, on the item's own renderer: the pointer button needs it).
    //  - Item slot: the first free one of Slots (empty in the game; saves keep the index, so never reorder the list).
    //    440-449 are kept for the snow globes; the chart uses 337-341.
    //  - Glass: Lighthouse.GlassMaterial (Standard fade), thinner; the inside of the far wall drawn first.
    //  - Test: [Test] SpawnSnowGlobeKey (J) puts one in front of the player.
    internal static class SnowGlobe
    {
        private static readonly int[] Slots = { 449, 448, 447, 446 };
        private const int TemplateIndex = 138;   // "model ship junk (small)"
        private const float Mass = 1.2f, Value = 900f;
        private const float InventoryShrink = (float)(0.130 / SnowGlobeModel.GlassD);
        private static int _slot = -1;
        private static GameObject _holder, _item;

        // PrefabsDirectory.Start prefix (before the item list is cached)
        internal static void Register(PrefabsDirectory dir)
        {
            GameObject[] d = dir.directory;
            if (d == null) { Plugin.Note("snow globe ERROR: no item list."); return; }
            if (_item != null && d.Length > _slot) { d[_slot] = _item; return; }
            _slot = -1;
            foreach (int c in Slots) if (c < d.Length && d[c] == null) { _slot = c; break; }
            if (_slot < 0) { Plugin.Note("snow globe ERROR: no free item slot (list length " + d.Length + "), NOT made."); return; }
            GameObject src = d.Length > TemplateIndex ? d[TemplateIndex] : null;
            if (src == null || src.GetComponent<ShipItem>() == null || src.GetComponent<MeshFilter>() == null || src.GetComponent<MeshRenderer>() == null)
            { Plugin.Note("snow globe ERROR: template item " + TemplateIndex + " missing or has no ShipItem/mesh on its root."); return; }

            if (_holder == null)
            {
                _holder = new GameObject("LampOilIsland snow globe holder");
                _holder.SetActive(false);   // while inactive, the copy starts nothing
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }
            GameObject go = UnityEngine.Object.Instantiate(src, _holder.transform);
            go.name = _slot + " snow globe";
            go.transform.localScale = Vector3.one;

            Plugin.Note("snow globe: template " + Describe(src));
            // drop the template's looks and shape: child parts and every collider
            int kids = go.transform.childCount;
            for (int i = kids - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
            // keep the template's own BoxCollider (like the lamp oil barrel does), only resize it; drop any other collider
            BoxCollider box = null;
            foreach (Collider c in go.GetComponents<Collider>())
            {
                if (box == null && c is BoxCollider) { box = (BoxCollider)c; continue; }
                UnityEngine.Object.DestroyImmediate(c);
            }
            if (box == null) box = go.AddComponent<BoxCollider>();

            Material[] mats;
            go.GetComponent<MeshFilter>().sharedMesh = BuildMesh(SnowGlobeModel.Build(), out mats);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;

            // one box round the base and the dome (the item is picked up and lies on tables by this)
            box.center = Vector3.zero;   // the pivot is the middle of the globe (see BuildMesh)
            float wide = (float)(SnowGlobeModel.BaseR * 2);
            box.size = new Vector3(wide, (float)SnowGlobeModel.Height, wide);

            ShipItem si = go.GetComponent<ShipItem>();
            Plugin.SetField(si, "name", "snow globe");
            Plugin.SetField(si, "value", (int)Value);
            si.mass = Mass;
            si.inventoryScale *= InventoryShrink;   // keeps it the size of the first (16 cm) globe in the inventory
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null) rb.mass = Mass;
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.prefabIndex = _slot;
            _item = go;
            d[_slot] = go;
            Plugin.Note("snow globe: item " + _slot + " made from '" + src.name + "' (" + kids + " template part(s) removed, "
                + mats.Length + " materials, glass " + _glassHow + ").");
        }

        internal static bool IsGlobe(ShipItem item)
        {
            SaveablePrefab sp = item != null ? item.GetComponent<SaveablePrefab>() : null;
            return sp != null && _slot >= 0 && sp.prefabIndex == _slot;
        }

        // [Test] key: one empty globe in front of the player, the same way the barrel is spawned
        internal static void SpawnInFront()
        {
            if (_item == null || PrefabsDirectory.instance == null) { Plugin.Note("snow globe: not available yet."); return; }
            Camera cam = Camera.main;
            if (cam == null) { Plugin.Note("snow globe: no player camera."); return; }
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 pos = cam.transform.position + cam.transform.forward * 1.0f + Vector3.up * 0.1f;
            GameObject go = UnityEngine.Object.Instantiate(_item, pos, Quaternion.LookRotation(-fwd, Vector3.up));   // name plate faces the player
            go.name = _item.name;
            go.SetActive(true);
            ShipItem item = go.GetComponent<ShipItem>();
            if (item != null) item.sold = true;
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.RegisterToSave();
            Plugin.Note("snow globe: spawned (registered for saving=" + (sp != null) + ").");
        }

        // ------------------------------------------------------------ looks

        private static string _glassHow = "?";

        private static Material Mat(string m)
        {
            Material r;
            switch (m)
            {
                case "brass": r = Lighthouse.Plain("snow globe brass", new Color(0.66f, 0.49f, 0.21f), 0.85f, 0.6f); break;
                case "snow": r = Lighthouse.Plain("snow globe snow", new Color(0.93f, 0.95f, 0.97f), 0f, 0.15f); break;
                case "glass":
                    r = Lighthouse.GlassMaterial(out _glassHow);
                    r.name = "snow globe glass";
                    r.color = new Color(0.80f, 0.88f, 0.92f, 0.13f);
                    break;
                default: r = Lighthouse.Plain("snow globe base wood", new Color(0.34f, 0.22f, 0.13f), 0f, 0.45f); break;   // varnished
            }
            r.hideFlags = HideFlags.DontUnloadUnusedAsset;   // the save unloads "unused" assets
            return r;
        }

        // what the template item is made of (components, colliders, children), for the log
        private static string Describe(GameObject g)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("'" + g.name + "' layer " + g.layer + " scale " + g.transform.localScale + ":");
            foreach (Component c in g.GetComponents<Component>()) sb.Append(" " + (c != null ? c.GetType().Name : "null"));
            foreach (Collider c in g.GetComponentsInChildren<Collider>(true))
                sb.Append(" | collider " + c.GetType().Name + " on '" + c.name + "' bounds " + c.bounds.size.ToString("F3")
                    + (c is BoxCollider ? " box c" + ((BoxCollider)c).center.ToString("F3") + " s" + ((BoxCollider)c).size.ToString("F3") : ""));
            foreach (Transform t in g.transform)
                sb.Append(" | child '" + t.name + "' tag " + t.tag + " layer " + t.gameObject.layer + " pos " + t.localPosition.ToString("F3"));
            PickupableItem pi = g.GetComponent<PickupableItem>();
            if (pi != null) sb.Append(" | hold " + pi.holdDistance + "/" + pi.holdHeight + " rot " + pi.heldRotationOffset);
            ShipItem si = g.GetComponent<ShipItem>();
            if (si != null) sb.Append(" | inventory scale " + si.inventoryScale + " rot " + si.inventoryRotation + "/" + si.inventoryRotationX);
            Rigidbody rb = g.GetComponent<Rigidbody>();
            if (rb != null) sb.Append(" | rigidbody kinematic " + rb.isKinematic + " gravity " + rb.useGravity + " mass " + rb.mass);
            return sb.ToString();
        }

        // one mesh, a submesh per material; normals smoothed across edges under 40 deg (round base, round dome).
        // Shifted down by half the height: the pivot is the middle of the globe, like the game's own items (a pivot at
        // the bottom puts the body's centre of mass 8 cm off the point the hand holds -> it spun when put down)
        private static Mesh BuildMesh(List<BoatTri> tris, out Material[] mats)
        {
            var order = new List<string>();
            var byMat = new Dictionary<string, List<BoatTri>>();
            foreach (BoatTri t in tris)
            {
                List<BoatTri> l;
                if (!byMat.TryGetValue(t.Mat, out l)) { byMat[t.Mat] = l = new List<BoatTri>(); order.Add(t.Mat); }
                l.Add(t);
            }
            // glass last (drawn after the solid parts)
            if (order.Remove("glass")) order.Add("glass");

            // smoothing: all face normals that touch a corner, per material
            var corner = new Dictionary<string, List<V3>>();
            foreach (BoatTri t in tris)
                foreach (V3 p in new[] { t.A, t.B, t.C })
                {
                    string k = Key(t.Mat, p);
                    List<V3> l;
                    if (!corner.TryGetValue(k, out l)) corner[k] = l = new List<V3>();
                    l.Add(t.N);
                }

            var v = new List<Vector3>(); var n = new List<Vector3>();
            var subs = new List<List<int>>();
            mats = new Material[order.Count];
            for (int s = 0; s < order.Count; s++)
            {
                string m = order[s];
                mats[s] = Mat(m);
                var idx = new List<int>();
                // glass: first the inside of the far wall (reversed faces), then the outside
                for (int pass = m == "glass" ? 0 : 1; pass < 2; pass++)
                    foreach (BoatTri t in byMat[m])
                    {
                        int i0 = v.Count;
                        foreach (V3 p in new[] { t.A, t.B, t.C })
                        {
                            V3 sum = new V3(0, 0, 0);
                            foreach (V3 fn in corner[Key(m, p)]) if (V3.Dot(fn, t.N) > 0.766) sum = sum + fn;
                            V3 nn = sum.Len > 1e-9 ? sum.Norm : t.N;
                            if (pass == 0) nn = -nn;
                            v.Add(new Vector3((float)p.x, (float)(p.y - SnowGlobeModel.Height / 2), (float)p.z));
                            n.Add(new Vector3((float)nn.x, (float)nn.y, (float)nn.z));
                        }
                        // (A, B, C) shows towards Cross(B - A, C - A) (see TradeHouse.TriModel); reversed for the inside
                        if (pass == 0) { idx.Add(i0); idx.Add(i0 + 2); idx.Add(i0 + 1); }
                        else { idx.Add(i0); idx.Add(i0 + 1); idx.Add(i0 + 2); }
                    }
                subs.Add(idx);
            }
            var mesh = new Mesh { name = "snow globe" };
            mesh.SetVertices(v); mesh.SetNormals(n);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            mesh.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return mesh;
        }

        private static string Key(string mat, V3 p)
        {
            return mat + ":" + Math.Round(p.x * 1e5) + "," + Math.Round(p.y * 1e5) + "," + Math.Round(p.z * 1e5);
        }
    }

    // The hammer nails down only big items and wall attachments; a snow globe is neither, so it is added here (making it
    // "big" would change how it is carried). The game saves the nailed state itself.
    [HarmonyPatch(typeof(ShipItemHammer), "CanNail")]
    internal static class SnowGlobeNailPatch
    {
        private static void Postfix(ShipItem __0, ref bool __result)
        {
            if (!__result && SnowGlobe.IsGlobe(__0) && __0.sold) __result = true;
        }
    }
}
