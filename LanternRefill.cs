using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // Refilling lantern oil bottles from the lamp oil barrel (item 215).
    // The barrel is a plain ShipItem (olive oil template). Its USED oil is kept in ShipItem.health as a FRACTION
    // 0..1 (0 = full, the default), which the game saves with the item. The game's own oil bottle (ShipItemLanternFuel,
    // oilBottle = true) keeps its oil in health too (0..initialHealth). Holding a bottle and clicking the barrel
    // moves oil from the barrel into the bottle.
    internal static class LanternRefill
    {
        // How many full bottles one full barrel fills.
        internal const float BottlesPerBarrel = 40f;

        static readonly FieldInfo InitialHealth = AccessTools.Field(typeof(ShipItemLanternFuel), "initialHealth");

        internal static bool IsBarrel(Component c)
        {
            ShipItem si = c as ShipItem;
            if (si == null || si.GetType() != typeof(ShipItem)) return false;
            SaveablePrefab sp = si.GetComponent<SaveablePrefab>();
            return sp != null && sp.prefabIndex == Plugin.BarrelItemIndex;
        }

        // The game resets health to 0 on new barrels, so health stores the USED part: 0 = full (default), 1 = empty.
        internal static float OilLeft(ShipItem barrel)
        {
            return 1f - Mathf.Clamp01(barrel.health);
        }

        static float BottleSize(ShipItemLanternFuel bottle)
        {
            return InitialHealth == null ? 0f : (float)InitialHealth.GetValue(bottle);
        }

        // Called when the player holds `held` and clicks `barrel`. True = oil was moved.
        internal static bool TryFill(ShipItem barrel, PickupableItem held)
        {
            ShipItemLanternFuel bottle = held as ShipItemLanternFuel;
            if (bottle == null || !bottle.oilBottle || !bottle.sold) return false;
            float size = BottleSize(bottle);
            float need = size - bottle.health;
            if (size <= 0f || need <= 0.0001f || OilLeft(barrel) <= 0f) return false;

            float perFraction = size * BottlesPerBarrel;   // bottle units in a full barrel
            float give = Mathf.Min(need, OilLeft(barrel) * perFraction);
            bottle.health += give;
            barrel.health = Mathf.Clamp01(barrel.health + give / perFraction);

            if (UISoundPlayer.instance != null) UISoundPlayer.instance.PlayLiquidPourSound();
            bottle.UpdateLookText();
            barrel.UpdateLookText();
            return true;
        }
    }

    // The barrel receives the click while the player holds something.
    [HarmonyPatch(typeof(ShipItem), "OnItemClick")]
    internal static class BarrelOnItemClickPatch
    {
        static bool Prefix(ShipItem __instance, PickupableItem heldItem, ref bool __result)
        {
            if (!LanternRefill.IsBarrel(__instance)) return true;
            if (!LanternRefill.TryFill(__instance, heldItem)) return true; // game's default
            __result = false;
            return false;
        }
    }

    // The bottle decides whether it may click on the looked-at thing: allow our barrel.
    [HarmonyPatch(typeof(ShipItemLanternFuel), "AllowOnItemClick")]
    internal static class BottleAllowClickPatch
    {
        static void Postfix(ShipItemLanternFuel __instance, GoPointerButton lookedAtButton, ref bool __result)
        {
            if (__result || !__instance.oilBottle || !__instance.sold) return;
            if (LanternRefill.IsBarrel(lookedAtButton)) __result = true;
        }
    }

    // Show the remaining oil on the barrel.
    [HarmonyPatch(typeof(ShipItem), "UpdateLookText")]
    internal static class BarrelLookTextPatch
    {
        static void Postfix(ShipItem __instance)
        {
            if (!LanternRefill.IsBarrel(__instance) || !__instance.sold) return;
            __instance.description = Mathf.RoundToInt(LanternRefill.OilLeft(__instance) * 100f) + " % oil";
        }
    }
}
