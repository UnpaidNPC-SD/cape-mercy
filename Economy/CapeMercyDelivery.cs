using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace LampOilIsland
{
    // The office hands its few warehouse goods out in order of pay per km, so far-away Cape Mercy came last and its
    // goods missions were pruned (only mail was left). Here the best Cape Mercy goods mission gets its goods first;
    // then the list goes back into the game's order. Any error leaves the game's own behaviour.
    [HarmonyPatch]
    internal static class CapeMercyDeliveryPatch
    {
        private const int MailGood = 51;
        private static bool _failed;

        static bool Prepare()
        {
            bool found = AccessTools.Method(typeof(IslandMissionOffice), "PruneNoSupplyMissions") != null;
            if (!found) Plugin.Note("Cape Mercy: PruneNoSupplyMissions not found: no reserved delivery.");
            return found;
        }

        static MethodBase TargetMethod() { return AccessTools.Method(typeof(IslandMissionOffice), "PruneNoSupplyMissions"); }

        static void Prefix(List<Mission> __0)
        {
            if (CapeMercyPort.CfgReserveDelivery == null || !CapeMercyPort.CfgReserveDelivery.Value || __0 == null) return;
            try
            {
                // the list is already sorted, best paying first
                int i = __0.FindIndex(m => m != null && m.destinationPort != null && CapeMercyRoutes.IsCapeMercy(m.destinationPort)
                    && PrefabsDirectory.ItemToGoodIndex(m.goodPrefab.GetComponent<SaveablePrefab>().prefabIndex) != MailGood);
                if (i <= 0) return;
                Mission ours = __0[i];
                __0.RemoveAt(i);
                __0.Insert(0, ours);
            }
            catch (Exception e) { Fail(e); }
        }

        static void Postfix(List<Mission> __result)
        {
            try { if (__result != null) __result.Sort((a, b) => b.pricePerKm.CompareTo(a.pricePerKm)); }
            catch (Exception e) { Fail(e); }
        }

        private static void Fail(Exception e)
        {
            if (_failed) return;
            _failed = true;
            Plugin.Note("ERROR in the reserved delivery to Cape Mercy: " + e);
        }
    }
}
