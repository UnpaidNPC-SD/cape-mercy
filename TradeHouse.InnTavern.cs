using UnityEngine;

namespace LampOilIsland
{
    // The guest room's "rest until morning" sign: a copy of the game's own Tavern object (scroll, price text, sleep button,
    // trigger zone), placed on the hall side of guest room door 1. Its button charges the price in the region's crown and
    // the game itself sleeps until morning (Tavern.ClickSleepButton -> Sleep.FallAsleep, GameState.sleepingInTavern).
    internal static partial class TradeHouse
    {
        // a vanilla tavern to copy: a loaded scene object, preferably in the Aestrin region (the one the sign is priced in)
        private static Tavern VanillaTavern()
        {
            Tavern any = null;
            foreach (Tavern t in Resources.FindObjectsOfTypeAll<Tavern>())
            {
                if (t == null || t.roomUI == null || t.text == null || !t.gameObject.scene.IsValid()) continue;
                if (t.name.Contains("Cape Mercy")) continue;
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

        // returns a note for the build log
        private static string InnTavern(Transform island, float x, float z, Quaternion rot, float floor)
        {
            Tavern src = VanillaTavern();
            if (src == null) return "inn sign: no vanilla tavern loaded (not placed)";

            // the guest wall is at x = GuestX; door 2 (z 1..2, centre 1.5) is the right-hand door from the hall; the hall is on the +x side
            Vector3 p = new Vector3(x, 0f, z) + rot * new Vector3((float)InnPlan.GuestX + 0.12f, 0f, 1.5f);
            // the tavern, its scroll (roomUI) and price text are not always under one object: copy their nearest common parent
            Transform root = src.transform;
            while (root != null && !(IsUnder(src.roomUI.transform, root) && IsUnder(src.text.transform, root))) root = root.parent;
            string where = "tavern " + PathOf(src.transform) + ", scroll " + PathOf(src.roomUI.transform) + ", text " + PathOf(src.text.transform);
            if (root == null) return "inn sign: no common parent (not placed); " + where;
            int n = root.GetComponentsInChildren<Transform>(true).Length;
            if (n > 60) return "inn sign: the common parent '" + root.name + "' has " + n + " objects, too big to copy (not placed); " + where;

            GameObject c = UnityEngine.Object.Instantiate(root.gameObject, island, false);
            c.name = root.name + " (Cape Mercy inn)";
            c.transform.localScale = root.lossyScale;
            // the sign faces out of the wall, into the hall: the copy's +z points to +x of the plan
            c.transform.localRotation = rot * Quaternion.Euler(0f, 90f, 0f);

            Tavern mine = c.GetComponentInChildren<Tavern>(true);
            Transform ui = SamePlace(root, src.roomUI.transform, c.transform);
            Transform txt = SamePlace(root, src.text.transform, c.transform);
            if (mine == null || ui == null || txt == null) { UnityEngine.Object.Destroy(c); return "inn sign: the copy's parts were not found (not placed); " + where; }
            mine.region = PortRegion.medi;
            mine.rawPrice = src.rawPrice;
            mine.roomUI = ui.gameObject;
            mine.text = txt.GetComponent<TextMesh>();
            foreach (GPButtonTavernSleep b in c.GetComponentsInChildren<GPButtonTavernSleep>(true)) b.tavern = mine;

            // move the copy so that its scroll is at the door (the scroll hangs at eye height: 1.45 m over the floor)
            Vector3 want = island.TransformPoint(new Vector3(p.x, floor + 1.45f, p.z));
            c.transform.position += want - ui.position;

            return "inn sign: copy of '" + root.name + "' at the guest room door 1; " + where;
        }
    }
}
