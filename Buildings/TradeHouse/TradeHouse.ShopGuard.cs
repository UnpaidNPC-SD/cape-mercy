using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // Our shops' prices must not depend on who else touched the goods. Shopkeeper.GetPrice reads an unsold item's price factor from
    // the ShopItemSpawner on its PARENT (crates and barrels do not), so an item moved under another parent throws at every look and
    // click, and cannot be bought. The same happens when another mod's GetPrice postfix fails (EconomicEvents, proven 2026-12-21). Such an item is put back under its slot; what went wrong is written to the log once per cause.
    internal static partial class TradeHouse
    {
        private static readonly HashSet<string> _guardSeen = new HashSet<string>();
        private static readonly AccessTools.FieldRef<ShopItemSpawner, ShipItem> SlotItem = AccessTools.FieldRefAccess<ShopItemSpawner, ShipItem>("item");

        internal static string ScenePath(Transform t)
        {
            string s = t != null ? t.name : "(none)";
            for (int i = 0; t != null && t.parent != null && i < 8; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }

        internal static void GuardNote(string key, string text)
        {
            if (_guardSeen.Count < 30 && _guardSeen.Add(key)) Plugin.Note(text);
        }

        // true when the item hangs under a slot again (or never left it)
        internal static bool BackToSlot(ShipItem it, List<ShopItemSpawner> slots, string label)
        {
            Transform p = it.transform.parent;
            if (p != null && p.GetComponent<ShopItemSpawner>() != null) return true;
            ShopItemSpawner home = null;
            foreach (ShopItemSpawner sp in slots) if (sp != null && SlotItem(sp) == it) { home = sp; break; }
            GuardNote("parent " + label + (p != null ? p.name : ""), label + ": '" + it.name + "' was moved under '" + ScenePath(p) + "'"
                + (home != null ? ", put back under its slot." : ", its slot was not found."));
            if (home == null) return false;
            it.transform.SetParent(home.transform, true);
            return true;
        }
    }

    [HarmonyPatch(typeof(Shopkeeper), "GetPrice")]
    internal static class ShopPriceGuardPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Shopkeeper __instance, ShipItem __0, ref int __result)
        {
            if (__0 == null || __0.sold || __0.IsBulk()) return true;
            var link = __instance.GetComponent<TradeHouse.InnShopLink>();
            if (link == null || TradeHouse.BackToSlot(__0, link.spawners, link.label)) return true;
            __result = __0.value;
            return false;
        }

        private static Exception Finalizer(Exception __exception, Shopkeeper __instance, ShipItem __0, ref int __result)
        {
            if (__exception == null || __0 == null) return __exception;
            var mark = __instance.GetComponent<TradeHouse.InnKeeperMarker>();
            if (mark == null || __0.sold) return __exception;
            TradeHouse.GuardNote("price " + __exception.GetType().Name, "ERROR: " + mark.label + ": no price for '" + __0.name + "' under '"
                + TradeHouse.ScenePath(__0.transform.parent) + "', the game's own price is used: " + __exception);
            if (__result <= 0) __result = __0.value;   // another mod's postfix failed: the game's own price is already there
            return null;
        }
    }

    // GoPointer.LateUpdate errors reach Player.log without their origin (another mod's patch rethrows them): note the first ones here
    [HarmonyPatch(typeof(LookUI), "ShowLookText")]
    internal static class LookTextErrorPatch
    {
        private static Exception Finalizer(Exception __exception, GoPointerButton __0)
        {
            if (__exception != null)
                TradeHouse.GuardNote("look " + (__0 != null ? __0.name : ""), "ERROR: look text of '" + (__0 != null ? TradeHouse.ScenePath(__0.transform) : "?") + "': " + __exception);
            return __exception;
        }
    }
}
