using UnityEngine;

namespace LampOilIsland
{
    // The guest room's "rest until morning" sign: a copy of the game's own Tavern object (scroll, price text, sleep button,
    // trigger zone), placed on the hall side of guest room door 1. Its button charges the price in the region's crown and
    // the game itself sleeps until morning (Tavern.ClickSleepButton -> Sleep.FallAsleep, GameState.sleepingInTavern).
    internal static partial class TradeHouse
    {
        // The vanilla taverns live in the island scenes, which the game loads only within about 1.8 km; the nearest one is 40+ km from
        // Cape Mercy. The main menu loads the starting islands (with taverns) and unloads them before our inn is built, so a hidden,
        // inactive copy is kept from there (scene-loaded event) and the inn's sign is copied from it.
        private static GameObject _tavernHolder;
        private static Tavern _tavernTemplate;

        internal static void WatchForTavern()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) =>
            {
                try { KeepTavern(); }
                catch (System.Exception e) { Plugin.Note("ERROR: the tavern sign was not saved: " + e); }
            };
        }

        private static void KeepTavern()
        {
            if (_tavernTemplate != null && _tavernTemplate.region == PortRegion.medi) return;
            Tavern src = VanillaTavern();
            if (src == null || (_tavernTemplate != null && src.region != PortRegion.medi)) return;
            Transform root = TavernRoot(src);
            if (root == null || root.GetComponentsInChildren<Transform>(true).Length > 60) return;   // InnTavernNow reports why

            if (_tavernHolder == null)
            {
                _tavernHolder = new GameObject("Cape Mercy tavern template");
                _tavernHolder.SetActive(false);   // nothing under it wakes up
                UnityEngine.Object.DontDestroyOnLoad(_tavernHolder);
            }
            GameObject c = UnityEngine.Object.Instantiate(root.gameObject, _tavernHolder.transform, false);
            c.name = root.name;
            c.transform.localScale = root.lossyScale;
            Tavern t = c.GetComponentInChildren<Tavern>(true);
            if (t == null || t.roomUI == null || t.text == null || !IsUnder(t.roomUI.transform, c.transform) || !IsUnder(t.text.transform, c.transform))
            {
                UnityEngine.Object.Destroy(c);
                Plugin.Note("inn sign: the template copy of " + PathOf(src.transform) + " is incomplete, not kept");
                return;
            }
            if (_tavernTemplate != null) UnityEngine.Object.Destroy(TavernRoot(_tavernTemplate).gameObject);
            _tavernTemplate = t;
            Plugin.Note("inn sign: template saved from " + PathOf(src.transform) + " (region " + src.region + ")");
        }

        // the tavern, its scroll (roomUI) and price text are not always under one object: their nearest common parent
        private static Transform TavernRoot(Tavern src)
        {
            Transform root = src.transform;
            while (root != null && !(IsUnder(src.roomUI.transform, root) && IsUnder(src.text.transform, root))) root = root.parent;
            return root;
        }

        // a vanilla tavern to copy: a loaded scene object, preferably in the Aestrin region (the one the sign is priced in)
        private static Tavern VanillaTavern()
        {
            Tavern any = null;
            foreach (Tavern t in Resources.FindObjectsOfTypeAll<Tavern>())
            {
                if (t == null || t.roomUI == null || t.text == null || !t.gameObject.scene.IsValid()) continue;
                if (t.transform.root.name.Contains("Cape Mercy") || PathOf(t.transform).Contains("Cape Mercy")) continue;   // our own copies
                if (t.region == PortRegion.medi) return t;
                if (any == null) any = t;
            }
            return any;
        }

        // the object at the same place under the copy (path from the source root), or the copy's root if it is the root
        private static Transform SamePlace(Transform srcRoot, Transform srcPart, Transform copyRoot)
        {
            if (srcPart == null || !IsUnder(srcPart, srcRoot)) return null;
            if (srcPart == srcRoot) return copyRoot;
            string path = srcPart.name;
            for (Transform p = srcPart.parent; p != null && p != srcRoot; p = p.parent) path = p.name + "/" + path;
            return copyRoot.Find(path);
        }

        private static string PathOf(Transform t)
        {
            string s = t.name;
            for (int i = 0; i < 4 && t.parent != null; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        private static bool IsUnder(Transform t, Transform root)
        {
            for (Transform p = t; p != null; p = p.parent) if (p == root) return true;
            return false;
        }

        // the vanilla taverns may not be loaded yet when the inn is built: then try again every 2 s (for 5 minutes)
        private static string InnTavern(Transform island, float x, float z, Quaternion rot, float floor)
        {
            string r = InnTavernNow(island, x, z, rot, floor);
            if (!r.Contains("no vanilla tavern") || Plugin.Instance == null) return r;
            Plugin.Instance.StartCoroutine(InnTavernLater(island, x, z, rot, floor));
            return r + ", will retry";
        }

        private static System.Collections.IEnumerator InnTavernLater(Transform island, float x, float z, Quaternion rot, float floor)
        {
            for (int i = 0; i < 150; i++)
            {
                yield return new WaitForSeconds(2f);
                if (island == null) yield break;
                string r = InnTavernNow(island, x, z, rot, floor);
                if (!r.Contains("no vanilla tavern")) { Plugin.Note(r + " (after " + (i + 1) * 2 + " s)"); yield break; }
            }
            Plugin.Note("inn sign: gave up, no vanilla tavern was loaded in 5 minutes");
        }

        // returns a note for the build log
        private static string InnTavernNow(Transform island, float x, float z, Quaternion rot, float floor)
        {
            Tavern src = _tavernTemplate != null ? _tavernTemplate : VanillaTavern();
            if (src == null) return "inn sign: no vanilla tavern loaded (not placed)";

            // the guest wall is at x = GuestX; door 2 (z 1..2, centre 1.5) is the right-hand door from the hall; the hall is on the +x side
            Vector3 p = new Vector3(x, 0f, z) + rot * new Vector3((float)InnPlan.GuestX + 0.12f, 0f, 1.5f);
            Transform root = TavernRoot(src);
            string where = "tavern " + PathOf(src.transform) + ", scroll " + PathOf(src.roomUI.transform) + ", text " + PathOf(src.text.transform);
            if (root == null) return "inn sign: no common parent (not placed); " + where;
            int n = root.GetComponentsInChildren<Transform>(true).Length;
            if (n > 60) return "inn sign: the common parent '" + root.name + "' has " + n + " objects, too big to copy (not placed); " + where;

            GameObject c = UnityEngine.Object.Instantiate(root.gameObject, island, false);
            c.name = root.name + " (Cape Mercy inn)";
            c.transform.localScale = root.lossyScale;

            Tavern mine = c.GetComponentInChildren<Tavern>(true);
            Transform ui = SamePlace(root, src.roomUI.transform, c.transform);
            Transform txt = SamePlace(root, src.text.transform, c.transform);
            if (mine == null || ui == null || txt == null) { UnityEngine.Object.Destroy(c); return "inn sign: the copy's parts were not found (not placed); " + where; }
            // the vanilla inn's trigger is also a shop (ShopArea): the copy reached over our bar and sold part of its goods.
            // Only the component goes, the collider stays (the Tavern needs it). At once, before the next physics step.
            foreach (ShopArea sa in c.GetComponentsInChildren<ShopArea>(true)) UnityEngine.Object.DestroyImmediate(sa);
            mine.region = PortRegion.medi;
            mine.rawPrice = src.rawPrice;
            mine.roomUI = ui.gameObject;
            mine.text = txt.GetComponent<TextMesh>();
            foreach (GPButtonTavernSleep b in c.GetComponentsInChildren<GPButtonTavernSleep>(true)) b.tavern = mine;

            // the scroll faces out of the wall, into the hall: its +z points to +x of the plan. Turn the copy by the SCROLL, not by its
            // root: the scroll's angle under the root differs per vanilla tavern (Siren Song 2, Eastwind -15, Gold Rock 88 degrees),
            // and a turned scroll is half sunk in the wall.
            Quaternion face = island.rotation * rot * Quaternion.Euler(0f, 90f, 0f);
            float turned = Quaternion.Angle(c.transform.rotation, ui.rotation);
            c.transform.rotation = face * Quaternion.Inverse(ui.rotation) * c.transform.rotation;

            // move the copy so that its scroll is at the door (the scroll hangs at eye height: 1.45 m over the floor)
            Vector3 want = island.TransformPoint(new Vector3(p.x, floor + 1.45f, p.z));
            c.transform.position += want - ui.position;

            return "inn sign: copy of '" + root.name + "' at the guest room door 2, scroll turned " + turned.ToString("F0") + " deg in the source, raw price " + mine.rawPrice.ToString("F0") + "; " + where;
        }
    }
}
