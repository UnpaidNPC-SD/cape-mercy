using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The Cape Mercy chart: a map item that can only be FOUND (never sold), lying on the wreck's chart table.
    //  - Item: a copy of one of the game's local map items (ShipItemFoldable) with our picture (CapeMercy\cm_chart.png,
    //    made by tools\ChartGen\make_chart.py) on its sheet. Item slot: the first free one of Slots (empty in the game;
    //    saves keep the index, so never reorder the list). Other mods add items too (216 is taken by one of them).
    //  - Until it is picked up it always lies there: put out when the player is near, NOT registered for saving, taken away when
    //    the player leaves (the game destroys loose items over 800 m away, and a saved one would load before the wreck stands).
    //  - The first pick up makes it the game's own saved item and is kept in the save's notes ("CapeMercy.ChartTaken").
    internal static class WreckChart
    {
        private static readonly int[] Slots = { 341, 340, 339, 338, 337 };
        private static int _slot = -1;
        // the sheet is on the item's local -Z side (+Y = top of the picture): turn that side up, the wide side along the table
        private static readonly Quaternion FlatOnTable = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
        private const string TakenKey = "CapeMercy.ChartTaken";   // the player has had it in hand: the silence round the wreck is over
        private const string LostKey = "CapeMercy.ChartLost";     // taken, then destroyed by the game far away: it lies on the table again
        private const float Near = 60f, Far = 90f, Slip = 1.5f;   // put out / taken away (player), put back on the table (chart)
        private static object _save;
        private static ShipItem _laid;                       // on the table, not yet picked up
        private static Vector3 _laidAt;                      // in the table spot's space
        private static GameObject _holder, _item;
        private static float _readyAt = -1f, _next;
        private static bool _otherNoted;

        // PrefabsDirectory.Start prefix (before the item list is cached)
        internal static void Register(PrefabsDirectory dir)
        {
            GameObject[] d = dir.directory;
            if (d == null) { Plugin.Note("chart ERROR: no item list."); return; }
            if (_item != null && d.Length > _slot) { d[_slot] = _item; return; }
            _slot = -1;
            foreach (int c in Slots) if (c < d.Length && d[c] == null) { _slot = c; break; }
            if (_slot < 0) { Plugin.Note("chart ERROR: no free item slot (list length " + d.Length + "), the chart was NOT made."); return; }

            // template: a local map (prefer the Emerald one, its material is "map item local E")
            GameObject src = null; Material srcMat = null;
            for (int i = 0; i < d.Length; i++)
            {
                if (d[i] == null || d[i].GetComponent<ShipItemFoldable>() == null) continue;
                foreach (Renderer r in d[i].GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials)
                        if (m != null && m.name.StartsWith("map item local") && (srcMat == null || m.name.StartsWith("map item local E")))
                        { src = d[i]; srcMat = m; }
            }
            if (src == null) { Plugin.Note("chart ERROR: no local map item found as a template."); return; }

            string file = Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(WreckChart).Assembly.Location), "CapeMercy"), "cm_chart.png");
            if (!File.Exists(file)) { Plugin.Note("chart ERROR: missing " + file); return; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            tex.LoadImage(File.ReadAllBytes(file));
            tex.name = "cape mercy chart";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 4;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;    // the save unloads "unused" assets (see the ice pitfall)

            if (_holder == null)
            {
                _holder = new GameObject("LampOilIsland chart holder");
                _holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_holder);
            }
            GameObject go = UnityEngine.Object.Instantiate(src, _holder.transform);
            go.name = _slot + " cape mercy chart";

            var mat = new Material(srcMat) { name = "map item cape mercy" };
            mat.mainTexture = tex;
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            int swapped = 0;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                bool any = false;
                for (int k = 0; k < ms.Length; k++)
                    if (ms[k] != null && ms[k].name.StartsWith("map item")) { ms[k] = mat; any = true; swapped++; }
                if (any) r.sharedMaterials = ms;
            }

            ShipItem si = go.GetComponent<ShipItem>();
            if (si != null) Plugin.SetField(si, "name", "Cape Mercy chart");
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.prefabIndex = _slot;
            _item = go;
            d[_slot] = go;
            Plugin.Note("chart: item " + _slot + " made from '" + src.name + "' (material " + srcMat.name + ", " + swapped
                + " sheet(s) repainted, picture " + tex.width + "x" + tex.height + ").");
        }

        /// <summary>True once the player has picked the chart up in this save (kept in the save).</summary>
        internal static bool Taken
        {
            get { string v; return GameState.modData != null && GameState.modData.TryGetValue(TakenKey, out v) && v == "1"; }
        }

        private static bool Lost
        {
            get { string v; return GameState.modData.TryGetValue(LostKey, out v) && v == "1"; }
        }

        // LostFinds: the game destroyed this item far from the player. True if it was the taken chart.
        internal static bool NoteLost(ShipItem item, int slot)
        {
            if (_slot < 0 || slot != _slot || item == _laid) return false;
            if (Taken) GameState.modData[LostKey] = "1";            // not taken: the table gets one anyway
            return true;
        }

        [HarmonyPatch(typeof(ShipItem), "OnPickup")]
        private static class PickupPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ShipItem __instance)
            {
                if (_slot < 0 || GameState.modData == null) return;
                bool laid = _laid != null && __instance == _laid;
                if (!laid && Taken) return;
                SaveablePrefab sp = __instance.GetComponent<SaveablePrefab>();
                if (sp == null || sp.prefabIndex != _slot) return;
                if (laid) { sp.RegisterToSave(); _laid = null; GameState.modData.Remove(LostKey); }     // from now on it is the game's own saved item
                GameState.modData[TakenKey] = "1";
                Plugin.Note("chart: picked up (the silence round the wreck is over).");
            }
        }

        // Wreck.Tick: the chart lies on the table while the player is near and has not taken it yet
        internal static void Tick()
        {
            if (!GameState.playing || GameState.currentlyLoading || GameState.modData == null) { _readyAt = -1f; return; }
            if (!ReferenceEquals(_save, GameState.modData)) { Drop(); _save = GameState.modData; _readyAt = -1f; _otherNoted = false; }   // another save
            if (WreckTable.Spot == null || _item == null) return;
            if (_readyAt < 0f) { _readyAt = Time.unscaledTime + 5f; return; }   // let the save's own items settle first
            if (Time.unscaledTime < _readyAt || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            Camera cam = Plugin.MainCam;
            if (cam == null || (Taken && !Lost)) return;

            Transform s = WreckTable.Spot;
            float d = (cam.transform.position - s.position).sqrMagnitude;
            if (_laid != null)
            {
                if (d > Far * Far || (_laid.transform.position - s.TransformPoint(_laidAt)).sqrMagnitude > Slip * Slip) Drop();
                return;
            }
            if (d > Near * Near) return;
            if (InSave())
            {
                if (!_otherNoted) Plugin.Note("chart: this save already has one, none put on the table.");
                _otherNoted = true;
                return;
            }
            Vector3 pos = s.position + s.up * 0.03f - s.forward * 0.13f;
            GameObject go = UnityEngine.Object.Instantiate(_item, pos, s.rotation * FlatOnTable);
            go.name = _item.name;
            go.SetActive(true);
            _laid = go.GetComponent<ShipItem>();
            _laid.sold = true;
            _laidAt = s.InverseTransformPoint(pos);
            Plugin.Note("chart: put on the wreck's chart table.");
        }

        // a saved chart from before "ChartTaken" (in hand, inventory, a crate, on a boat); one sunk under the ice does not count
        private static bool InSave()
        {
            SaveLoadManager m = SaveLoadManager.instance;
            float sea = Island.RootTransform != null ? Island.RootTransform.position.y : 0f;
            foreach (SaveablePrefab p in m.GetCurrentPrefabs())
            {
                if (p == null || p.prefabIndex != _slot) continue;
                ShipItem i = p.GetComponent<ShipItem>();
                bool loose = p.GetParentObject() <= 0 && p.currentCrateId <= 0 && (i == null || i.GetCurrentInventorySlot() < 0);
                if (!loose || p.transform.position.y > sea - 0.5f) return true;
            }
            foreach (SaveableObject o in m.GetCurrentObjects())
            {
                if (o == null || !o.localItems || !o.localItems.HasLocalItems()) continue;
                foreach (SavePrefabData c in o.localItems.GetCachedItems()) if (c.prefabIndex == _slot) return true;
            }
            return false;
        }

        private static void Drop()
        {
            if (_laid != null) UnityEngine.Object.Destroy(_laid.gameObject);
            _laid = null;
        }
    }
}
