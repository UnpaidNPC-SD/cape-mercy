using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // Finds the Cape Mercy chart among a save's items (no Unity calls, so it can be tried on real save files).
    // A save keeps only the item's index. Until 0.8.1 the chart took the first free slot of 341..337, so with another mod list
    // it may be stored under 340..337. It counts as ours only if ALL of these are true:
    //  - the save's notes say that it holds a chart (every version wrote one of ChartKeys), and it is not noted as lost;
    //  - the data can be a map's (Looks);
    //  - the slot is empty now, or its present owner is not a map (so it cannot have saved this data);
    //  - only one slot qualifies. "CapeMercy.ChartSlot" (from now on) names the slot, then only that one is looked at.
    internal static class WreckChartSaves
    {
        internal const int Slot = 341;
        internal const string SlotKey = "CapeMercy.ChartSlot";
        private static readonly int[] OldSlots = { 340, 339, 338, 337 };
        private static readonly string[] ChartKeys = { WreckChart.TakenKey, "CapeMercy.Chart2", "CapeMercy.Chart" };

        internal enum Holder { None, OtherItem, OtherMap }           // who has the slot now (None: empty, or our own item)

        /// <summary>The slot the save's chart is stored under, -1 if there is none (or it is not certain: then 'why' tells).</summary>
        internal static int Find(List<SavePrefabData> items, Dictionary<string, string> notes, bool chartIsMap, Func<int, Holder> holder, out string why)
        {
            why = null;
            if (items == null || notes == null || Is(notes, WreckChart.LostKey)) return -1;
            bool has = false;
            foreach (string k in ChartKeys) has |= Is(notes, k);
            if (!has) return -1;

            string v; int known;
            if (notes.TryGetValue(SlotKey, out v) && int.TryParse(v, out known) && (known == Slot || Array.IndexOf(OldSlots, known) >= 0))
                return Has(items, known, chartIsMap) && NotTheirs(known, holder, chartIsMap, ref why) ? known : -1;

            if (Has(items, Slot, chartIsMap) && NotTheirs(Slot, holder, chartIsMap, ref why)) return Slot;
            int found = -1;
            foreach (int s in OldSlots)
            {
                if (!Has(items, s, chartIsMap) || !NotTheirs(s, holder, chartIsMap, ref why)) continue;
                if (found >= 0) { why = "saved items in slots " + found + " and " + s + " could both be the chart, left alone."; return -1; }
                found = s;
            }
            return found;
        }

        // the slot's present owner cannot have saved this data
        private static bool NotTheirs(int slot, Func<int, Holder> holder, bool chartIsMap, ref string why)
        {
            Holder h = holder(slot);
            if (h == Holder.None || (h == Holder.OtherItem && chartIsMap)) return true;
            why = "the saved item in slot " + slot + " may be another mod's, left alone.";
            return false;
        }

        /// <summary>Stores the chart under the fixed slot; returns how many items were changed.</summary>
        internal static int Move(List<SavePrefabData> items, Dictionary<string, string> notes, bool chartIsMap, int from)
        {
            int n = 0;
            if (from != Slot)
                foreach (SavePrefabData i in items)
                    if (Looks(i, from, chartIsMap)) { i.prefabIndex = Slot; n++; }
            notes[SlotKey] = Slot.ToString();
            return n;
        }

        private static bool Has(List<SavePrefabData> items, int slot, bool chartIsMap)
        {
            foreach (SavePrefabData i in items) if (Looks(i, slot, chartIsMap)) return true;
            return false;
        }

        private static bool Looks(SavePrefabData i, int slot, bool chartIsMap)
        {
            return i != null && i.prefabIndex == slot && i.isSold && i.itemMissionIndex < 0 && (i.chartData != null) == chartIsMap
                && (i.itemAmount == 0f || i.itemAmount == 1f)                // unfolded / folded
                && i.extraValue0 == 0f && i.extraValue1 == 0f && i.extraValue2 == 0f && i.extraValue3 == 0f && i.extraValue4 == 0f;
        }

        private static bool Is(Dictionary<string, string> notes, string key)
        {
            string v;
            return notes.TryGetValue(key, out v) && v == "1";
        }
    }
}
