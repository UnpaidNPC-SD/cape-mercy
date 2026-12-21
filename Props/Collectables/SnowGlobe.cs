using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The snow globes as game items: the empty one and one per diorama (SnowGlobeDioramas.All). docs/snowglobes.md.
    //  - Item: a copy of the game's small model ship (138, a plain decorative ShipItem) with its looks replaced by
    //    the globe mesh (one mesh, a submesh per material, on the item's own renderer: the pointer button needs it).
    //  - Item slot: each kind has its own fixed slot (saves keep the index); 440-449 are kept for the globes.
    //  - Physics: the template's BoxCollider is kept and resized, the pivot is the middle of the globe (see BuildMesh).
    //  - Glass: Lighthouse.GlassMaterial (Standard fade), thinner; the inside of the far wall drawn first.
    //  - Test: [Test] SpawnSnowGlobeKey (J) puts the next kind in front of the player.
    internal static class SnowGlobe
    {
        private const int TemplateIndex = 138;   // "model ship junk (small)"
        private const float Mass = 1.2f, Value = 900f;
        private const float InventoryShrink = (float)(0.130 / SnowGlobeModel.GlassD);
        private static readonly Dictionary<int, GameObject> _items = new Dictionary<int, GameObject>();
        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        private static GameObject _holder;
        private static int _nextSpawn;

        // PrefabsDirectory.Start prefix (before the item list is cached)
        internal static void Register(PrefabsDirectory dir)
        {
            GameObject[] d = dir.directory;
            if (d == null) { Plugin.Note("snow globe ERROR: no item list."); return; }
            if (_items.Count > 0)
            {
                foreach (var kv in _items) if (kv.Key < d.Length) d[kv.Key] = kv.Value;
                return;
            }
            GameObject src = d.Length > TemplateIndex ? d[TemplateIndex] : null;
            if (src == null || src.GetComponent<ShipItem>() == null || src.GetComponent<MeshFilter>() == null || src.GetComponent<MeshRenderer>() == null)
            { Plugin.Note("snow globe ERROR: template item " + TemplateIndex + " missing or has no ShipItem/mesh on its root."); return; }

            if (_holder == null)
            {
                _holder = new GameObject("LampOilIsland snow globe holder");
                _holder.SetActive(false);   // while inactive, the copies start nothing
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }
            var made = new List<string>();
            foreach (GlobeKind k in SnowGlobeDioramas.All)
            {
                if (k.Slot >= d.Length || d[k.Slot] != null)
                { Plugin.Note("snow globe ERROR: item slot " + k.Slot + " (" + k.Id + ") is not free, that globe is NOT made."); continue; }
                double scale;
                GameObject go = Make(src, k, SnowGlobeDioramas.Build(k, out scale));
                _items[k.Slot] = go;
                d[k.Slot] = go;
                made.Add(k.Slot + " " + k.Id + (scale > 0 ? " 1:" + Math.Round(1 / scale) : ""));
            }
            Plugin.Note("snow globe: items made from '" + src.name + "': " + string.Join(", ", made.ToArray()) + " (glass " + _glassHow + ").");
        }

        private static GameObject Make(GameObject src, GlobeKind k, List<BoatTri> tris)
        {
            GameObject go = UnityEngine.Object.Instantiate(src, _holder.transform);
            go.name = k.Slot + " " + k.Title;
            go.transform.localScale = Vector3.one;
            // drop the template's looks: child parts; keep its own BoxCollider (like the lamp oil barrel), drop other colliders
            for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
            BoxCollider box = null;
            foreach (Collider c in go.GetComponents<Collider>())
            {
                if (box == null && c is BoxCollider) { box = (BoxCollider)c; continue; }
                UnityEngine.Object.DestroyImmediate(c);
            }
            if (box == null) box = go.AddComponent<BoxCollider>();

            Material[] mats;
            go.GetComponent<MeshFilter>().sharedMesh = BuildMesh(tris, "snow globe " + k.Id, SnowGlobeModel.Height / 2, false, Mat, out mats);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;

            // one box round the base and the dome (the item is picked up and lies on tables by this)
            box.center = Vector3.zero;   // the pivot is the middle of the globe (see BuildMesh)
            float wide = (float)(SnowGlobeModel.BaseR * 2);
            box.size = new Vector3(wide, (float)SnowGlobeModel.Height, wide);

            ShipItem si = go.GetComponent<ShipItem>();
            Plugin.SetField(si, "name", k.Title);
            Plugin.SetField(si, "value", (int)Value);
            si.description = k.Title;   // the label under the pointer, also in the hand (the game never writes it on a plain item)
            si.mass = Mass;
            si.holdDistance = Thermometer.HoldDistance;
            si.inventoryScale *= InventoryShrink;   // keeps it the size of the first (16 cm) globe in the inventory
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null) rb.mass = Mass;
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.prefabIndex = k.Slot;
            return go;
        }

        internal static bool IsGlobe(ShipItem item)
        {
            SaveablePrefab sp = item != null ? item.GetComponent<SaveablePrefab>() : null;
            return sp != null && _items.ContainsKey(sp.prefabIndex);
        }

        // [Test] key: the next kind of globe in front of the player, the same way the barrel is spawned
        // one globe of a kind at a place, bought (so it can be picked up) but not yet in the save (SnowGlobeSpots)
        internal static ShipItem Spawn(string id, Vector3 pos, Quaternion rot)
        {
            GlobeKind k = SnowGlobeDioramas.Find(id);
            GameObject proto;
            if (k == null || !_items.TryGetValue(k.Slot, out proto) || proto == null) return null;
            GameObject go = UnityEngine.Object.Instantiate(proto, pos, rot);
            go.name = proto.name;
            go.SetActive(true);
            ShipItem item = go.GetComponent<ShipItem>();
            if (item != null) item.sold = true;
            return item;
        }

        internal static void SpawnInFront()
        {
            if (_items.Count == 0 || PrefabsDirectory.instance == null) { Plugin.Note("snow globe: not available yet."); return; }
            Camera cam = Plugin.MainCam;
            if (cam == null) { Plugin.Note("snow globe: no player camera."); return; }
            var slots = new List<int>(_items.Keys);
            slots.Sort();
            slots.Reverse();   // highest slot first
            GameObject proto = _items[slots[_nextSpawn++ % slots.Count]];
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Vector3 pos = cam.transform.position + cam.transform.forward * 1.0f + Vector3.up * 0.1f;
            GameObject go = UnityEngine.Object.Instantiate(proto, pos, Quaternion.LookRotation(-fwd, Vector3.up));   // name plate faces the player
            go.name = proto.name;
            go.SetActive(true);
            ShipItem item = go.GetComponent<ShipItem>();
            if (item != null) item.sold = true;
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.RegisterToSave();
            Plugin.Note("snow globe: spawned '" + proto.name + "' (registered for saving=" + (sp != null) + ").");
        }

        // ------------------------------------------------------------ looks

        private static string _glassHow = "?";

        internal static Material Mat(string m)
        {
            Material r;
            if (_mats.TryGetValue(m, out r) && r != null) return r;
            string hex; float metal, gloss;
            Color col;
            switch (m)
            {
                case "brass": r = Lighthouse.Plain("snow globe brass", new Color(0.66f, 0.49f, 0.21f), 0.85f, 0.6f); break;
                case "snow": r = Lighthouse.Plain("snow globe snow", new Color(0.93f, 0.95f, 0.97f), 0f, 0.15f); break;
                case "glass":
                    r = Lighthouse.GlassMaterial(out _glassHow);
                    r.name = "snow globe glass";
                    r.color = new Color(0.80f, 0.88f, 0.92f, 0.13f);
                    break;
                default:
                    if (SnowGlobeDioramas.Look(m, out hex, out metal, out gloss) && ColorUtility.TryParseHtmlString(hex, out col))
                    { r = Lighthouse.Plain("snow globe " + m, col, metal, gloss); break; }
                    r = Lighthouse.Plain("snow globe base wood", new Color(0.34f, 0.22f, 0.13f), 0f, 0.45f); break;   // varnished
            }
            r.hideFlags = HideFlags.DontUnloadUnusedAsset;   // the save unloads "unused" assets
            _mats[m] = r;
            return r;
        }

        // one mesh, a submesh per material; normals smoothed across edges under 40 deg (round base, round dome). turn = half a turn
        // round y (the thermometer uses it too). The globe is shifted down by half the height: the pivot is the middle of the globe, like the game's own items (a pivot at
        // the bottom puts the body's centre of mass 8 cm off the point the hand holds -> it spun when put down)
        internal static Mesh BuildMesh(List<BoatTri> tris, string name, double down, bool turn, Func<string, Material> mat, out Material[] mats)
        {
            float f = turn ? -1f : 1f;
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
                mats[s] = mat(m);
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
                            v.Add(new Vector3(f * (float)p.x, (float)(p.y - down), f * (float)p.z));
                            n.Add(new Vector3(f * (float)nn.x, (float)nn.y, f * (float)nn.z));
                        }
                        // (A, B, C) shows towards Cross(B - A, C - A) (see TradeHouse.TriModel); reversed for the inside
                        if (pass == 0) { idx.Add(i0); idx.Add(i0 + 2); idx.Add(i0 + 1); }
                        else { idx.Add(i0); idx.Add(i0 + 1); idx.Add(i0 + 2); }
                    }
                subs.Add(idx);
            }
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;   // big dioramas (tree, crab)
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

    // Right click (alt) with a globe in the hand shakes it: snow whirls up inside (GlobeSnow, effects code). For a bought
    // item the game's alt action does nothing (it only sells unsold shop items), so the button is free.
    [HarmonyPatch(typeof(ShipItem), "OnAltActivate")]
    internal static class SnowGlobeShakePatch
    {
        private static readonly AccessTools.FieldRef<PickupableItem, GoPointer> Held = AccessTools.FieldRefAccess<PickupableItem, GoPointer>("held");

        private static void Postfix(ShipItem __instance)
        {
            try
            {
                if (!__instance.sold || !SnowGlobe.IsGlobe(__instance) || Held(__instance) == null) return;
                float half = (float)(SnowGlobeModel.Height / 2);
                GlobeSnow.Shake(__instance.transform, (float)SnowGlobeModel.CenterY - half, (float)SnowGlobeModel.MountY - half, (float)SnowGlobeModel.R);
            }
            catch (Exception e) { Plugin.Note("snow globe shake ERROR: " + e.Message); }
        }
    }
}
