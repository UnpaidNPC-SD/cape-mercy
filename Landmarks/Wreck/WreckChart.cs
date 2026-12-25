using System;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The Cape Mercy chart: a map item that can only be FOUND (never sold), lying on the wreck's chart table.
    //  - Item: a copy of one of the game's local map items (ShipItemFoldable) with our picture (CapeMercy\cm_chart.png,
    //    made by tools\ChartGen\make_chart.py) on its sheet. FIXED item slot 341 (saves keep only the index). Another mod's item there
    //    -> no chart in the wreck, everything else works. Older versions used the first free one of 341..337: WreckChartSaves
    //    moves such a saved chart to 341 while the save loads.
    //  - Until it is picked up it always lies there: put out when the player is near, NOT registered for saving, taken away when
    //    the player leaves (the game destroys loose items over 800 m away, and a saved one would load before the wreck stands).
    //  - The first pick up makes it the game's own saved item and is kept in the save's notes ("CapeMercy.ChartTaken").
    internal static class WreckChart
    {
        private const int Fixed = WreckChartSaves.Slot;
        private static int _slot = -1;                       // Fixed; an old slot if 341 is taken and the save has an old chart; -1 = no chart
        // the sheet is on the item's local -Z side (+Y = top of the picture): turn that side up, the wide side along the table
        private static readonly Quaternion FlatOnTable = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
        internal const string TakenKey = "CapeMercy.ChartTaken";  // the player has had it in hand: the silence round the wreck is over
        internal const string LostKey = "CapeMercy.ChartLost";    // taken, then destroyed by the game far away: it lies on the table again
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
            if (_item != null || Make(d)) Place(d);
        }

        // our item into slot 341, never over another mod's
        private static void Place(GameObject[] d)
        {
            _slot = -1;
            if (d.Length <= Fixed) { Plugin.Note("chart ERROR: the item list is too short (" + d.Length + "), no chart in the wreck."); return; }
            if (d[Fixed] != null && d[Fixed] != _item) { NoteTaken(d); return; }
            Use(d, Fixed);
            Plugin.Note("chart: item slot " + Fixed + ".");
        }

        private static void Use(GameObject[] d, int slot)
        {
            SaveablePrefab sp = _item.GetComponent<SaveablePrefab>();
            if (sp != null) sp.prefabIndex = slot;
            _item.name = slot + " cape mercy chart";
            d[slot] = _item;
            _slot = slot;
        }

        private static void NoteTaken(GameObject[] d)
        {
            Plugin.Note("chart ERROR: item slot " + Fixed + " is taken by another mod's item '" + (d[Fixed] != null ? d[Fixed].name : "(removed)")
                + "'. That item stays, no Cape Mercy chart is put in the wreck.");
        }

        // another mod may have written over slot 341 after us
        private static void CheckSlot()
        {
            GameObject[] d = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
            if (_slot != Fixed || d == null || (d.Length > Fixed && d[Fixed] == _item)) return;
            _slot = -1;
            if (d.Length > Fixed) NoteTaken(d);
        }

        // SaveLoadManager.LoadGame reads the whole file, calls LoadNeeds, and only later makes the saved items (loose, in crates, in the
        // inventory) or hands them to the boats' caches: here all of them are still in save.savedPrefabs.
        [HarmonyPatch(typeof(SaveLoadManager), "LoadNeeds")]
        private static class LoadPatch
        {
            [HarmonyPrefix]
            private static void Prefix(SaveContainer save)
            {
                try { if (save != null) BeforeItemsLoad(save); }
                catch (Exception e) { Plugin.Note("chart ERROR while checking the save's items: " + e); }
            }
        }

        private static void BeforeItemsLoad(SaveContainer save)
        {
            PrefabsDirectory dir = PrefabsDirectory.instance;
            if (_item == null || dir == null || dir.directory == null) return;
            GameObject[] d = dir.directory;
            if (_slot >= 0 && _slot != Fixed)                        // an old slot used for the save before this one
            {
                if (_slot < d.Length && d[_slot] == _item) d[_slot] = null;
                Place(d);
            }
            CheckSlot();

            string why;
            int from = WreckChartSaves.Find(save.savedPrefabs, save.modData, IsMap(_item), i => HolderOf(d, i), out why);
            if (why != null) Plugin.Note("chart: " + why);
            if (from < 0) return;
            if (_slot == Fixed)
            {
                int n = WreckChartSaves.Move(save.savedPrefabs, save.modData, IsMap(_item), from);
                if (from != Fixed) Plugin.Note("chart: the save's chart moved from the old item slot " + from + " to " + Fixed + " (" + n + ").");
            }
            else if (from != Fixed && from < d.Length && d[from] == null)
            {
                // 341 is another mod's: this save's own chart stays where it is; new ones are not made
                Use(d, from);
                if (dir.shipItems != null && from < dir.shipItems.Length) dir.shipItems[from] = _item.GetComponent<ShipItem>();
                save.modData[WreckChartSaves.SlotKey] = from.ToString();
                Plugin.Note("chart: the save's chart stays in the old item slot " + from + ", because " + Fixed + " is taken.");
            }
            else Plugin.Note("chart ERROR: this save has a chart in item slot " + from + ", but that slot is another mod's now: it cannot be loaded as the chart.");
        }

        private static WreckChartSaves.Holder HolderOf(GameObject[] d, int i)
        {
            if (i >= d.Length || d[i] == null || d[i] == _item) return WreckChartSaves.Holder.None;
            return IsMap(d[i]) ? WreckChartSaves.Holder.OtherMap : WreckChartSaves.Holder.OtherItem;
        }

        // the game saves drawn lines (SavePrefabData.chartData) only for such items
        private static bool IsMap(GameObject g)
        {
            ShipItemFoldable f = g.GetComponent<ShipItemFoldable>();
            return f != null && f.allowCharting && f.mapChart != null;
        }

        private static bool Make(GameObject[] d)
        {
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
            if (src == null) { Plugin.Note("chart ERROR: no local map item found as a template."); return false; }

            string file = Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(WreckChart).Assembly.Location), "CapeMercy"), "cm_chart.png");
            if (!File.Exists(file)) { Plugin.Note("chart ERROR: missing " + file); return false; }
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
            _item = go;
            Plugin.Note("chart: item made from '" + src.name + "' (material " + srcMat.name + ", " + swapped
                + " sheet(s) repainted, picture " + tex.width + "x" + tex.height + ").");
            return true;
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
                GameState.modData[WreckChartSaves.SlotKey] = _slot.ToString();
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

            CheckSlot();
            if (_slot != Fixed) return;                              // never a new chart in any other slot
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
