using System;
using System.IO;
using UnityEngine;

namespace LampOilIsland
{
    // The Cape Mercy chart: a map item that can only be FOUND (never sold), lying on the wreck's chart table.
    //  - Item: a copy of one of the game's local map items (ShipItemFoldable) with our picture (CapeMercy\cm_chart.png,
    //    made by tools\ChartGen\make_chart.py) on its sheet; item slot 216 (saves keep the index: never change it).
    //  - Placed ONCE per save: the save's notes (GameState.modData "CapeMercy.Chart") remember that it was put out;
    //    afterwards the game's own save keeps the item wherever the player took it.
    internal static class WreckChart
    {
        internal const int ItemIndex = 216;
        private const string SaveKey = "CapeMercy.Chart";
        private static GameObject _holder, _item;
        private static bool _placed;
        private static float _readyAt = -1f;

        // PrefabsDirectory.Start prefix (before the item list is cached)
        internal static void Register(PrefabsDirectory dir)
        {
            GameObject[] d = dir.directory;
            if (d == null || d.Length <= ItemIndex) { Plugin.Note("chart ERROR: the item list is too short."); return; }
            if (_item != null) { d[ItemIndex] = _item; return; }
            if (d[ItemIndex] != null) { Plugin.Note("chart ERROR: item slot " + ItemIndex + " is taken (" + d[ItemIndex].name + "), the chart was NOT made."); return; }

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
            go.name = ItemIndex + " cape mercy chart";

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
            if (sp != null) sp.prefabIndex = ItemIndex;
            _item = go;
            d[ItemIndex] = go;
            Plugin.Note("chart: item " + ItemIndex + " made from '" + src.name + "' (material " + srcMat.name + ", " + swapped
                + " sheet(s) repainted, picture " + tex.width + "x" + tex.height + ").");
        }

        // Wreck.Tick: once the save is loaded, lay the chart on the table if this save never had it
        internal static void Tick()
        {
            if (_placed || WreckTable.Spot == null || _item == null) return;
            if (!GameState.playing || GameState.currentlyLoading || GameState.modData == null) { _readyAt = -1f; return; }
            if (_readyAt < 0f) { _readyAt = Time.unscaledTime + 5f; return; }   // let the save's own items settle first
            if (Time.unscaledTime < _readyAt) return;
            _placed = true;
            string v;
            if (GameState.modData.TryGetValue(SaveKey, out v) && v == "1") { Plugin.Note("chart: already found in this save, not placed again."); return; }

            Transform s = WreckTable.Spot;
            GameObject go = UnityEngine.Object.Instantiate(_item, s.position + s.up * 0.03f, s.rotation * _item.transform.localRotation);
            go.name = _item.name;
            go.SetActive(true);
            ShipItem item = go.GetComponent<ShipItem>();
            if (item != null) item.sold = true;
            SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
            if (sp != null) sp.RegisterToSave();
            GameState.modData[SaveKey] = "1";
            Plugin.Note("chart: placed on the wreck's chart table (registered for saving=" + (sp != null) + ").");
        }
    }
}
