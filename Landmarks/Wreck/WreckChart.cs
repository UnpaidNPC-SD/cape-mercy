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
    //  - Placed ONCE per save: the save's notes (GameState.modData "CapeMercy.Chart") remember that it was put out;
    //    afterwards the game's own save keeps the item wherever the player took it.
    internal static class WreckChart
    {
        private static readonly int[] Slots = { 341, 340, 339, 338, 337 };
        private static int _slot = -1;
        // the sheet is on the item's local -Z side (+Y = top of the picture): turn that side up, the wide side along the table
        private static readonly Quaternion FlatOnTable = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
        private const string SaveKey = "CapeMercy.Chart2";   // "2": the first key was set by chart copies that got lost
        private const string TakenKey = "CapeMercy.ChartTaken";   // the player has had it in hand: the silence round the wreck is over
        private const float PlaceDistance = 60f;
        private static object _save;
        private static Transform _laid;
        private static float _checkAt;
        private static GameObject _holder, _item;
        private static bool _placed;
        private static float _readyAt = -1f;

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

        [HarmonyPatch(typeof(ShipItem), "OnPickup")]
        private static class PickupPatch
        {
            [HarmonyPostfix]
            private static void Postfix(ShipItem __instance)
            {
                if (_slot < 0 || GameState.modData == null || Taken) return;
                SaveablePrefab sp = __instance.GetComponent<SaveablePrefab>();
                if (sp == null || sp.prefabIndex != _slot) return;
                GameState.modData[TakenKey] = "1";
                Plugin.Note("chart: picked up, the silence round the wreck is over.");
            }
        }

        // Wreck.Tick: once the save is loaded, lay the chart on the table if this save never had it
        internal static void Tick()
        {
            if (_laid != null && _checkAt > 0f && Time.unscaledTime > _checkAt && WreckTable.Spot != null)
            {   // where did it end up (physics)
                _checkAt = 0f;
                Plugin.Note("chart: 10 s later it is " + (_laid.position - WreckTable.Spot.position).ToString("F2") + " m from the table spot, active=" + _laid.gameObject.activeInHierarchy + ".");
            }
            if (GameState.playing && !GameState.currentlyLoading && !ReferenceEquals(_save, GameState.modData))
            {   // another save was loaded: it may not have had its chart yet
                _save = GameState.modData; _placed = false; _readyAt = -1f;
            }
            if (_placed || WreckTable.Spot == null || _item == null) return;
            if (!GameState.playing || GameState.currentlyLoading || GameState.modData == null) { _readyAt = -1f; return; }
            if (_readyAt < 0f) { _readyAt = Time.unscaledTime + 5f; return; }   // let the save's own items settle first
            if (Time.unscaledTime < _readyAt) return;
            // only when the player is at the wreck: far away the item gets lost (world shifts, no physics)
            Camera cam = Plugin.MainCam;
            if (cam == null || (cam.transform.position - WreckTable.Spot.position).sqrMagnitude > PlaceDistance * PlaceDistance) return;
            _placed = true;
            string v;
            if (GameState.modData.TryGetValue(SaveKey, out v) && v == "1") { Plugin.Note("chart: already found in this save, not placed again."); return; }

            Transform s = WreckTable.Spot;
            GameObject go = UnityEngine.Object.Instantiate(_item, s.position + s.up * 0.03f - s.forward * 0.13f, s.rotation * FlatOnTable);
            go.name = _item.name;
            go.SetActive(true);
            ShipItem item = go.GetComponent<ShipItem>();
            if (item != null) item.sold = true;
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.RegisterToSave();
            GameState.modData[SaveKey] = "1";
            _laid = go.transform; _checkAt = Time.unscaledTime + 10f;
            Plugin.Note("chart: placed on the wreck's chart table (registered for saving=" + (sp != null) + ").");
        }
    }
}
