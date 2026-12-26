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
        internal const int SlotC = 438, SlotF = 439;
        private const int TemplateIndex = 136;
        private const float Mass = 0.3f;
        // the pivot is the middle of the whole thing (hand, inventory and physics turn it there); the string's loop is this far above it
        internal const float LoopUp = (float)(-ThermometerModel.BoardBottomY * 0.5);
        private const int Value = 90;
        internal const float HoldDistance = 0.55f;   // m from the eye, liked by the user; the snow globes use it too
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
                { Plugin.Note("thermometer ERROR: item slot " + slot + " " + Plugin.SlotProblem(d, slot) + ", " + (f ? "Fahrenheit" : "Celsius") + " is NOT made."); continue; }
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
            si.holdDistance = HoldDistance;                // the chimes are held far away and tilted flat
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
        internal Collider SeatHook;                  // the hook SeatPoint and SeatAxis belong to (its own frame)
        internal Vector3 SeatPoint, SeatAxis;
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
            try { t = AirTemperature.WithRooms(transform); }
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

    // On the hook the game puts the pivot at a fixed point and holds only X and Z. Here the string's arc rests on the hook's rod
    // (found in the hook's mesh) and the board stands across the rod, so the string goes round it.
    [HarmonyPatch(typeof(HangableItem), "LateUpdate")]
    internal static class ThermometerHangPatch
    {
        private static void Postfix(HangableItem __instance, Collider ___currentHook)
        {
            try { Hang(__instance, ___currentHook); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the hanging thermometer: " + e); }
        }

        private static void Hang(HangableItem __instance, Collider ___currentHook)
        {
            if (___currentHook == null) return;
            ThermometerMercury th = __instance.GetComponent<ThermometerMercury>();
            if (th == null) return;
            Transform hook = ___currentHook.transform;
            if (th.SeatHook != ___currentHook) { th.SeatHook = ___currentHook; HookSeat.Find(hook, out th.SeatPoint, out th.SeatAxis); }
            __instance.transform.position = hook.TransformPoint(th.SeatPoint) + Vector3.up * ((float)ThermometerModel.StringR * 2f - Thermometer.LoopUp);
            Vector3 f = hook.forward;                        // into the wall; the item's back (+z) looks that way
            f.y = 0f;
            if (f.sqrMagnitude < 0.25f)                      // a hook on a ceiling: along the rod, on the side it was hung
            {
                if (th.SeatAxis == Vector3.zero) return;
                f = hook.TransformDirection(th.SeatAxis);
                f.y = 0f;
                if (f.sqrMagnitude < 0.05f) return;
                if (Vector3.Dot(f, __instance.transform.forward) < 0f) f = -f;
            }
            __instance.transform.rotation = Quaternion.LookRotation(f, Vector3.up);
        }
    }

    // Where a string rests on a lamp hook: the top of the rod under the game's hanging point, in the hook's own frame.
    internal static class HookSeat
    {
        private const float HangOut = 0.128f;                // the game's hanging point (HangableItem.LateUpdate)
        private const float Above = 0.012f, Below = 0.05f, Step = 0.003f;
        private const int Steps = 10;

        internal static void Find(Transform hook, out Vector3 point, out Vector3 axis)
        {
            // up in the hook's frame, straightened to an axis (a rolling boat must not change the result)
            Vector3 u = hook.InverseTransformDirection(Vector3.up);
            float ax = Mathf.Abs(u.x), ay = Mathf.Abs(u.y), az = Mathf.Abs(u.z);
            u = ax > ay && ax > az ? new Vector3(Mathf.Sign(u.x), 0f, 0f) : ay > az ? new Vector3(0f, Mathf.Sign(u.y), 0f) : new Vector3(0f, 0f, Mathf.Sign(u.z));
            Vector3 mid = hook.InverseTransformPoint(hook.position - hook.forward * HangOut);
            point = mid - u * 0.008f;                        // seen in the game: about here on a ceiling hook
            axis = Vector3.zero;
            string how = "hook mesh not readable, a fixed place is used";
            try
            {
                var tris = new List<Vector3>();
                foreach (MeshFilter mf in hook.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh m = mf.sharedMesh;
                    if (m == null || !m.isReadable) continue;
                    Matrix4x4 mm = hook.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    Vector3[] v = m.vertices;
                    foreach (int i in m.triangles) tris.Add(mm.MultiplyPoint3x4(v[i]));
                }
                if (tris.Count > 0)
                {
                    how = "no rod under the hanging point, a fixed place is used";
                    Vector3 a = Mathf.Abs(u.z) > 0.5f ? Vector3.right : Vector3.forward, b = Vector3.Cross(u, a);
                    int best = 0; float low = float.MaxValue;
                    foreach (Vector3 dir in new[] { a, b })
                    {
                        int hits = 0; float dirLow = float.MaxValue; Vector3 dirPoint = point;
                        for (int i = -Steps; i <= Steps; i++)
                        {
                            float d;
                            Vector3 from = mid + dir * (i * Step) + u * Above;
                            if (!Down(tris, from, -u, out d)) continue;
                            hits++;
                            // the string slides to the lowest place near the middle
                            if (Mathf.Abs(i) <= Steps / 2 && -d < dirLow - 0.0005f) { dirLow = -d; dirPoint = from - u * d; }
                        }
                        if (hits > best) { best = hits; axis = dir; if (dirLow < float.MaxValue) { point = dirPoint; low = dirLow; } }
                    }
                    if (low < float.MaxValue) how = "rod found, " + ((low + Above) * 1000f).ToString("F0") + " mm from the hanging point, along " + axis.ToString("F0") + " (" + best + " hits)";
                }
            }
            catch (Exception e) { how = "ERROR " + e.Message; }
            Plugin.Note("thermometer: hung on '" + hook.name + "': " + how + "; up " + u.ToString("F0") + ", seat " + point.ToString("F3") + ".");
        }

        // the first surface facing up on the way down
        private static bool Down(List<Vector3> t, Vector3 from, Vector3 dir, out float dist)
        {
            dist = float.MaxValue;
            for (int i = 0; i + 2 < t.Count; i += 3)
            {
                Vector3 e1 = t[i + 1] - t[i], e2 = t[i + 2] - t[i], n = Vector3.Cross(e1, e2);   // Unity: clockwise front, outward normal
                float nd = Vector3.Dot(n, dir);
                if (nd > -1e-12f) continue;
                float d = Vector3.Dot(t[i] - from, n) / nd;
                if (d < 0f || d > Above + Below || d >= dist) continue;
                Vector3 p = from + dir * d;
                if (Vector3.Dot(Vector3.Cross(e1, p - t[i]), n) < 0f || Vector3.Dot(Vector3.Cross(t[i + 2] - t[i + 1], p - t[i + 1]), n) < 0f
                    || Vector3.Dot(Vector3.Cross(-e2, p - t[i + 2]), n) < 0f) continue;
                dist = d;
            }
            return dist < float.MaxValue;
        }
    }

    // Every loose item gets the game's floater, and that turns the item's +y up as soon as it is lower than about 2 m above the sea,
    // on land too: the thermometer stood up on its bottom while still falling. Here the turning is taken from the physics.
    [HarmonyPatch(typeof(ItemRigidbody), "Start")]
    internal static class ThermometerBodyPatch
    {
        private static void Postfix(ItemRigidbody __instance, Rigidbody ___rigidbody)
        {
            try { Setup(__instance, ___rigidbody); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the thermometer's body: " + e); }
        }

        private static void Setup(ItemRigidbody __instance, Rigidbody ___rigidbody)
        {
            ShipItem item = __instance.GetShipItem();
            if (item == null || ___rigidbody == null || item.GetComponent<ThermometerMercury>() == null) return;
            ___rigidbody.constraints = RigidbodyConstraints.FreezeRotation;   // ThermometerLie turns it
            ThermometerLie lie = __instance.gameObject.AddComponent<ThermometerLie>();
            lie.Body = ___rigidbody;
            lie.Item = __instance;
        }
    }

    // On the item's body: physics never turns the board (forces and torques alone left it on its edge or side); while it is loose it is
    // turned here, scale up, flat on whatever is under it.
    internal sealed class ThermometerLie : MonoBehaviour
    {
        internal Rigidbody Body;
        internal ItemRigidbody Item;

        private void FixedUpdate()
        {
            if (Body == null || Item == null) return;
            ShipItem it = Item.GetShipItem();
            if (it == null || !it.sold || it.held != null || it.nailed || Item.attached || Item.GetCurrentInventorySlot() != null || Item.GetCurrentBox() != null) return;
            Vector3 up = Vector3.up;
            RaycastHit hit;
            // the item's body itself is on layer 2, which this ray skips
            if (Physics.Raycast(Body.position + Vector3.up * 0.05f, Vector3.down, out hit, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.7f) up = hit.normal;
            Vector3 top = Vector3.ProjectOnPlane(Body.rotation * Vector3.up, up);          // where the string's end points now
            if (top.sqrMagnitude < 0.05f) top = Vector3.ProjectOnPlane(Body.rotation * Vector3.forward, up);
            if (top.sqrMagnitude < 0.0001f) return;
            Quaternion want = Quaternion.LookRotation(-up, top);
            if (Quaternion.Angle(Body.rotation, want) < 0.5f) return;                       // lies: let it sleep
            Body.MoveRotation(Quaternion.RotateTowards(Body.rotation, want, 540f * Time.fixedDeltaTime));
        }
    }

    // Put down: laid on its back, scale up. Let go upright (as it is held) the thin board stays standing on its edge.
    [HarmonyPatch(typeof(ShipItem), "OnDrop")]
    internal static class ThermometerDropPatch
    {
        private static readonly AccessTools.FieldRef<HangableItem, Collider> Hook = AccessTools.FieldRefAccess<HangableItem, Collider>("currentHook");

        private static void Postfix(ShipItem __instance)
        {
            try { LayDown(__instance); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in putting down the thermometer: " + e); }
        }

        private static void LayDown(ShipItem __instance)
        {
            if (!__instance.sold || __instance.GetComponent<ThermometerMercury>() == null) return;
            HangableItem hang = __instance.GetComponent<HangableItem>();
            if (hang != null && Hook(hang) != null) return;               // it was just hung up
            ItemRigidbody body = __instance.GetItemRigidbody();
            if (body == null || body.GetCurrentInventorySlot() != null) return;
            Transform t = __instance.transform;
            Vector3 up = Vector3.up;   // not the boat's own axes: its model may be turned
            Vector3 top = Vector3.ProjectOnPlane(t.forward, up);           // its top away from the player
            if (top.sqrMagnitude < 0.01f) top = Vector3.ProjectOnPlane(t.up, up);
            t.rotation = Quaternion.LookRotation(-up, top);
            if (__instance.currentActualBoat != null) body.ForceRigidbodyToWalkCol();   // the body lives in the boat's still copy
            else body.transform.rotation = t.rotation;
        }
    }
}
