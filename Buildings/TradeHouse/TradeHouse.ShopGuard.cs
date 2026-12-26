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

        private static readonly AccessTools.FieldRef<ShopItemSpawner, bool> SlotFull = AccessTools.FieldRefAccess<ShopItemSpawner, bool>("itemAvailableAtShop");
        private static readonly List<ShopItemSpawner> _allSlots = new List<ShopItemSpawner>();    // every sale slot of every shop (SaleSlot)

        // The game unloads a far island with its goods; ours stays and sinks with the curvature (60 km deep at 250 km). A chip log's float
        // is a loose body outside the island, tied to the log: dragged that deep, its buoyancy (depth cubed) breaks the physics.
        // So the unsold goods go before the land sinks; the slots put out new ones when the player is within 500 m again.
        internal static void ClearFarShops()
        {
            int n = 0;
            foreach (ShopItemSpawner sp in _allSlots)
            {
                if (sp == null || !SlotFull(sp)) continue;
                ShipItem it = SlotItem(sp);
                if (it != null)
                {
                    if (it.sold || it.held) continue;            // bought just now: the slot sees to it
                    it.transform.SetParent(null, true);          // does not sink with the land until it is gone (end of the frame)
                    UnityEngine.Object.Destroy(it.gameObject);
                    n++;
                }
                SlotItem(sp) = null;
                SlotFull(sp) = false;
            }
            if (n > 0) Plugin.Note("shops: " + n + " unsold goods removed, the player is far.");
        }

        internal static bool IsOurSlot(ShopItemSpawner sp) { return _allSlots.Contains(sp); }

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

    // right after a game starts the spawner fills at ANY distance: not ours, the land may be sunk then (ClearFarShops)
    [HarmonyPatch(typeof(ShopItemSpawner), "SpawnItem")]
    internal static class FarShopSpawnPatch
    {
        private static bool Prefix(ShopItemSpawner __instance)
        {
            if (!TradeHouse.IsOurSlot(__instance)) return true;
            Camera cam = Plugin.MainCam;
            return cam != null && Vector3.Distance(cam.transform.position, __instance.transform.position) < IslandRange.DetailDistance;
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

        // the game's own price, before other mods' postfixes; + 1, so 0 = the game's GetPrice itself failed
        [HarmonyPriority(Priority.First)]
        private static void Postfix(int __result, ref int __state) { __state = __result + 1; }

        // Another mod's postfix failed (buying from us and selling to us alike): the game's own price stays. EconomicEvents
        // looks for a game island above the keeper; its events only ever hit the game's ports, so nothing is lost here.
        private static Exception Finalizer(Exception __exception, Shopkeeper __instance, ShipItem __0, ref int __result, int __state)
        {
            if (__exception == null || __0 == null) return __exception;
            var mark = __instance.GetComponent<TradeHouse.InnKeeperMarker>();
            if (mark == null) return __exception;
            if (__state > 0)
            {
                TradeHouse.GuardNote("price other mod", mark.label + ": another mod's price patch failed for '" + __0.name
                    + "', the game's price " + (__state - 1) + " is used: " + __exception);
                __result = __state - 1;
                return null;
            }
            if (__0.sold) return __exception;
            TradeHouse.GuardNote("price " + __exception.GetType().Name, "ERROR: " + mark.label + ": no price for '" + __0.name + "' under '"
                + TradeHouse.ScenePath(__0.transform.parent) + "', its plain value is used: " + __exception);
            __result = __0.value;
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
