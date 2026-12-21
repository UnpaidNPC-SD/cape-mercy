using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The mercury thermometer as a game item, Celsius and Fahrenheit (docs/thermometer.md; model: ThermometerModel).
    //  - Item: a copy of the game's bamboo wind chimes (136, a ShipItemHangable): hanging on a lamp hook, taking it off and
    //    hanging again after a load are the game's own code. Its looks, chimes and sounds are replaced.
    //  - Front: the player sees the -z side of an item in the hand, so the model (front +z) is turned round here.
    //  - Item slots are fixed (saves keep the index).
    internal static class Thermometer
    {
        internal const string KeyC = "thermometer (celsius)", KeyF = "thermometer (fahrenheit)";   // names in the market's code
        private const int TemplateIndex = 136, SlotC = 438, SlotF = 439;
        private const float Mass = 0.3f;
        // the pivot is the middle of the whole thing (hand, inventory and physics turn it there); the string's loop is this far above it
        internal const float LoopUp = (float)(-ThermometerModel.BoardBottomY * 0.5);
        private const int Value = 90;
        private static readonly Dictionary<int, GameObject> _items = new Dictionary<int, GameObject>();
        private static readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        private static GameObject _holder;

        // PrefabsDirectory.Start prefix (before the item list is cached)
        internal static void Register(PrefabsDirectory dir)
        {
            GameObject[] d = dir.directory;
            if (d == null) { Plugin.Note("thermometer ERROR: no item list."); return; }
            if (_items.Count > 0)
            {
                foreach (var kv in _items) if (kv.Key < d.Length) d[kv.Key] = kv.Value;
                return;
            }
            GameObject src = d.Length > TemplateIndex ? d[TemplateIndex] : null;
            if (src == null || src.GetComponent<ShipItemHangable>() == null || src.GetComponent<HangableItem>() == null || src.GetComponent<MeshRenderer>() == null)
            { Plugin.Note("thermometer ERROR: template item " + TemplateIndex + " missing, or not a hangable item with a mesh on its root."); return; }
            if (_holder == null)
            {
                _holder = new GameObject("LampOilIsland thermometer holder");
                _holder.SetActive(false);   // while inactive, the copies start nothing
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }
            foreach (bool f in new[] { false, true })
            {
                int slot = f ? SlotF : SlotC;
                if (slot >= d.Length || d[slot] != null)
                { Plugin.Note("thermometer ERROR: item slot " + slot + " is not free, " + (f ? "Fahrenheit" : "Celsius") + " is NOT made."); continue; }
                GameObject go = Make(src, slot, f);
                _items[slot] = go;
                d[slot] = go;
                Plugin.Note("thermometer: item " + go.name + " made from '" + src.name + "' (inventory scale " + src.GetComponent<ShipItem>().inventoryScale + ").");
            }
        }

        private static GameObject Make(GameObject src, int slot, bool fahrenheit)
        {
            string title = fahrenheit ? "Thermometer (Fahrenheit)" : "Thermometer (Celsius)";
            GameObject go = UnityEngine.Object.Instantiate(src, _holder.transform);
            go.name = slot + " " + title;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            foreach (Windchimes w in go.GetComponentsInChildren<Windchimes>(true)) UnityEngine.Object.DestroyImmediate(w);
            foreach (AudioSource a in go.GetComponents<AudioSource>()) UnityEngine.Object.DestroyImmediate(a);
            for (int i = go.transform.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(go.transform.GetChild(i).gameObject);
            BoxCollider box = null;
            foreach (Collider c in go.GetComponents<Collider>())
            {
                if (box == null && c is BoxCollider) { box = (BoxCollider)c; continue; }
                UnityEngine.Object.DestroyImmediate(c);
            }
            if (box == null) box = go.AddComponent<BoxCollider>();
            // the box reaches over the loop: after a load the item hangs itself up again when its box touches the hook's
            const float over = 0.015f;
            float h = over - (float)ThermometerModel.BoardBottom;
            box.center = new Vector3(0f, LoopUp + over - h * 0.5f, -0.004f);
            box.size = new Vector3((float)ThermometerModel.BoardW, h, 0.022f);

            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            Material[] mats;
            mf.sharedMesh = SnowGlobe.BuildMesh(ThermometerModel.Build(fahrenheit, 0), "thermometer " + slot, -LoopUp, true, Mat, out mats);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.enabled = true;
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = ShadowCastingMode.On;

            ShipItem si = go.GetComponent<ShipItem>();
            Plugin.SetField(si, "name", title);
            Plugin.SetField(si, "value", Value);
            si.description = title;
            si.big = false;
            si.mass = Mass;
            si.inventoryScale *= 0.9f / 0.29f;      // the chimes are 0.9 m long: the same size in the slot
            si.inventoryRotation = 180f;            // the slots show the other side than the hand
            string was = si.holdDistance + " m, height " + si.holdHeight + ", tilt " + si.heldRotationOffset;
            si.holdDistance = 0.55f;                // the chimes are held far away and tilted flat
            si.holdHeight = -0.12f;                 // the loop near the middle of the view: the hook stays visible while hanging it up
            si.heldRotationOffset = 0f;
            Plugin.Note("thermometer: held at " + si.holdDistance + " m, upright (the template: " + was + ").");
            si.inventoryRotationX = 0f;
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null) rb.mass = Mass;
            HangableItem hang = go.GetComponent<HangableItem>();   // hangs upright (the chimes' mesh lies along z)
            Plugin.SetField(hang, "lockX", true); Plugin.SetField(hang, "rotX", 0f);
            Plugin.SetField(hang, "lockZ", true); Plugin.SetField(hang, "rotZ", 0f);
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.prefabIndex = slot;
            go.AddComponent<ThermometerMercury>();
            return go;
        }

        private static Material Mat(string m)
        {
            string hex; float metal, gloss; Color col;
            if (!ThermometerModel.Look(m, out hex, out metal, out gloss)) return SnowGlobe.Mat(m);   // timber, brass, glass
            Material r;
            if (_mats.TryGetValue(m, out r) && r != null) return r;
            ColorUtility.TryParseHtmlString(hex, out col);
            r = Lighthouse.Plain("thermometer " + m, col, metal, gloss);
            r.hideFlags = HideFlags.DontUnloadUnusedAsset;   // the save unloads "unused" assets
            _mats[m] = r;
            return r;
        }
    }

    // The living column: every thermometer has its own mesh and moves the top corners of the mercury.
    internal sealed class ThermometerMercury : MonoBehaviour
    {
        private const float Lag = 40f;               // seconds to follow about two thirds of a change
        private Mesh _mesh;
        private Vector3[] _v;
        private readonly List<int> _top = new List<int>();
        private float _shown = float.NaN, _drawn = float.NaN, _last, _next;

        private void Start()
        {
            MeshFilter mf = GetComponent<MeshFilter>();
            MeshRenderer mr = GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) { enabled = false; return; }
            _mesh = Instantiate(mf.sharedMesh);
            _mesh.MarkDynamic();
            mf.sharedMesh = _mesh;
            _v = _mesh.vertices;
            Material[] mats = mr.sharedMaterials;
            for (int s = 0; s < mats.Length && s < _mesh.subMeshCount; s++)
            {
                if (mats[s] == null || !mats[s].name.EndsWith("thermometer mercury")) continue;
                foreach (int i in new HashSet<int>(_mesh.GetTriangles(s))) if (_v[i].y > (float)ThermometerModel.ColumnFoot + Thermometer.LoopUp) _top.Add(i);
            }
            if (_top.Count == 0) Plugin.NoteOnce("thermometer ERROR: the mercury column was not found in the mesh.");
        }

        private void Update()
        {
            if (Time.time < _next || !GameState.playing || _top.Count == 0) return;
            _next = Time.time + 1f;
            float t;
            try { t = AirTemperature.At(transform); }
            catch (Exception e) { Plugin.NoteOnce("thermometer ERROR: no temperature: " + e); return; }
            _shown = float.IsNaN(_shown) ? t : Mathf.Lerp(_shown, t, 1f - Mathf.Exp(-(Time.time - _last) / Lag));
            _last = Time.time;
            if (Mathf.Abs(_shown - _drawn) < 0.05f) return;   // false for the first, NaN
            _drawn = _shown;
            float y = (float)ThermometerModel.ColumnTop(_shown) + Thermometer.LoopUp;
            foreach (int i in _top) _v[i].y = y;
            _mesh.vertices = _v;
        }

        private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }
    }

    // On the hook only X and Z are held by the game; the scale is turned away from the hook's wall, towards the room.
    [HarmonyPatch(typeof(HangableItem), "LateUpdate")]
    internal static class ThermometerHangPatch
    {
        private static void Postfix(HangableItem __instance, Collider ___currentHook)
        {
            if (___currentHook == null || __instance.GetComponent<ThermometerMercury>() == null) return;
            __instance.transform.position += Vector3.down * Thermometer.LoopUp;   // the game has just put the pivot on the hook: the loop goes there
            Vector3 f = ___currentHook.transform.forward;    // into the wall; the item's back (+z) looks that way
            f.y = 0f;
            if (f.sqrMagnitude < 0.05f) return;              // a hook on a ceiling or floor: as it was hung
            __instance.transform.rotation = Quaternion.LookRotation(f, Vector3.up);
        }
    }
}
