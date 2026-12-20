using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // A shared 5th page ("Far Isles") in the game's trade ledger (EconomyUI) for ports added by mods, so they do not
    // crowd the four region pages. Only the LEDGER page is new: the ports keep their own region (money, reputation,
    // missions), because EconomyUI's bookmark is just a page number (currency comes from the port's region).
    //
    // Convention for other island mods (announced on Discord), so all of them share ONE extra tab:
    //  - The tab is a copy of a region tab in EconomyUI.regionButtons, its GameObject named ButtonName below.
    //  - To join: find the button of that name in regionButtons, take its .index, add your port index to
    //    bookmarkIslands[index] (lengthen bookmarkIslands first if it is shorter). Create the tab only if none exists.
    internal static class SharedLedgerPage
    {
        internal const string ButtonName = "SharedIslandsPage";
        internal const string Label = "Far Isles";

        private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo FPages = typeof(EconomyUI).GetField("bookmarkIslands", F);
        private static readonly FieldInfo FButtons = typeof(EconomyUI).GetField("regionButtons", F);
        private static readonly FieldInfo FCurrent = typeof(EconomyUI).GetField("currentBookmark", F);
        private static readonly FieldInfo FText = typeof(EconomyUIButton).GetField("text", F);
        private static readonly MethodInfo MRefreshTabs = typeof(EconomyUI).GetMethod("RefreshRegionButtons", F);

        private static bool _failSaid;

        /// <summary>The shared page's number (made if missing), or -1 if the ledger is not ready / cannot take it.</summary>
        internal static int Ensure(EconomyUI ui)
        {
            if (ui == null || FPages == null || FButtons == null) return -1;
            var buttons = FButtons.GetValue(ui) as EconomyUIButton[];
            var pages = FPages.GetValue(ui) as int[][];
            if (buttons == null || pages == null) return -1;

            foreach (EconomyUIButton b in buttons)
                if (b != null && b.name == ButtonName)
                {
                    if (pages.Length <= b.index) FPages.SetValue(ui, Longer(pages, b.index + 1));
                    return b.index;
                }

            // no shared tab yet: copy the last region tab, one step further along the row of tabs
            var tabs = new List<EconomyUIButton>();
            foreach (EconomyUIButton b in buttons) if (b != null) tabs.Add(b);
            if (tabs.Count < 2)
            {
                if (!_failSaid) { _failSaid = true; Plugin.Note("Far Isles ledger page: the ledger has " + tabs.Count + " region tabs, page not made."); }
                return -1;
            }
            tabs.Sort((a, c) => a.index.CompareTo(c.index));
            EconomyUIButton last = tabs[tabs.Count - 1];
            int page = Math.Max(pages.Length, last.index + 1);

            GameObject go = UnityEngine.Object.Instantiate(last.gameObject, last.transform.parent, false);
            go.name = ButtonName;
            Transform t = go.transform;
            // The game's tabs: Al'Ankh, Emerald, Aestrin in the lower row, Fire Fish Lagoon raised above, between the
            // first two (seen 2026-12-20: x -0.379 / -0.461 / -0.543, lagoon -0.447 at y +0.024). A step from the
            // last tab along that row would leave the book, so: the last tab's row, one lower-row step further
            // (x only) -> above Emerald / Aestrin, next to the lagoon tab.
            float stepX = tabs[1].transform.localPosition.x - tabs[0].transform.localPosition.x;
            t.localPosition = last.transform.localPosition + new Vector3(stepX, 0f, 0f);
            t.localRotation = last.transform.localRotation;
            t.localScale = last.transform.localScale;
            var mine = go.GetComponent<EconomyUIButton>();
            mine.SetButtonIndex(page);
            bool labelled = SetLabel(mine, go);

            var list = new List<EconomyUIButton>(buttons) { mine };
            FButtons.SetValue(ui, list.ToArray());
            FPages.SetValue(ui, Longer(pages, page + 1));

            var sb = new System.Text.StringBuilder();
            foreach (EconomyUIButton b in tabs) sb.Append(' ').Append(b.index).Append('@').Append(Vec(b.transform.localPosition));
            Plugin.Note("Far Isles ledger page made: page " + page + ", tab at " + Vec(t.localPosition) + " (region tabs:" + sb
                        + ")" + (labelled ? "" : " - WARNING: no label found on the copied tab"));
            return page;
        }

        /// <summary>Puts the port on the shared page (and off every other page). Returns false if not possible yet.</summary>
        internal static bool Add(EconomyUI ui, int portIdx)
        {
            int page = Ensure(ui);
            if (page < 0) return false;
            var pages = (int[][])FPages.GetValue(ui);
            bool changed = false;
            for (int p = 0; p < pages.Length; p++)
            {
                if (p == page || pages[p] == null || Array.IndexOf(pages[p], portIdx) < 0) continue;
                var l = new List<int>(pages[p]);
                l.RemoveAll(i => i == portIdx);
                pages[p] = l.ToArray();
                changed = true;
            }
            int[] mine = pages[page] ?? new int[0];
            if (Array.IndexOf(mine, portIdx) < 0)
            {
                var l = new List<int>(mine) { portIdx };
                pages[page] = l.ToArray();
                changed = true;
                Plugin.Note("Far Isles ledger page: port " + portIdx + " added (" + pages[page].Length + " ports on it).");
            }
            if (changed) try { ui.RefreshPage(); } catch (Exception) { }
            return true;
        }

        /// <summary>The page number that holds the port, or -1.</summary>
        internal static int PageOf(EconomyUI ui, int portIdx)
        {
            var pages = ui != null && FPages != null ? FPages.GetValue(ui) as int[][] : null;
            if (pages == null) return -1;
            for (int p = 0; p < pages.Length; p++)
                if (pages[p] != null && Array.IndexOf(pages[p], portIdx) >= 0) return p;
            return -1;
        }

        // the game opens the ledger on the page of the port's REGION; a port on the shared page opens there instead
        internal static void OpenOnOwnPage(EconomyUI ui, IslandMarket market)
        {
            if (ui == null || market == null || FCurrent == null) return;
            int page = PageOf(ui, market.GetPortIndex());
            var buttons = FButtons != null ? FButtons.GetValue(ui) as EconomyUIButton[] : null;
            bool shared = false;
            if (buttons != null) foreach (EconomyUIButton b in buttons) if (b != null && b.name == ButtonName && b.index == page) shared = true;
            if (!shared || (int)FCurrent.GetValue(ui) == page) return;
            FCurrent.SetValue(ui, page);
            ui.RefreshPage();
            if (MRefreshTabs != null) MRefreshTabs.Invoke(ui, null);
        }

        private static bool SetLabel(EconomyUIButton mine, GameObject go)
        {
            TextMesh tm = FText != null ? FText.GetValue(mine) as TextMesh : null;
            if (tm != null && !tm.transform.IsChildOf(go.transform)) tm = null; // never relabel the original tab
            if (tm == null) tm = go.GetComponentInChildren<TextMesh>(true);
            if (tm == null) return false;
            tm.text = Label;
            if (FText != null) FText.SetValue(mine, tm);
            return true;
        }

        private static int[][] Longer(int[][] pages, int n)
        {
            if (pages.Length >= n) return pages;
            var r = new int[n][];
            Array.Copy(pages, r, pages.Length);
            for (int i = pages.Length; i < n; i++) r[i] = new int[0];
            return r;
        }

        private static string Vec(Vector3 v)
        {
            return "(" + v.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", "
                 + v.y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ", "
                 + v.z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + ")";
        }
    }

    [HarmonyPatch(typeof(EconomyUI), "OpenUI")]
    internal static class SharedLedgerOpenPatch
    {
        static void Postfix(EconomyUI __instance, IslandMarket islandMarket)
        {
            try { SharedLedgerPage.OpenOnOwnPage(__instance, islandMarket); }
            catch (Exception e) { Plugin.Note("Far Isles ledger page: open error " + e.Message); }
        }
    }
}
