using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The game destroys every loose item (not carried, not on a boat, not in a house of its own) over 800 m from the player
    // (ItemRigidbody.FixedUpdate). The chart and the snow globes exist only once per save, so one lost that way goes back to the
    // place where it was first found. A boat's items are destroyed the same way when the boat is far, but their data is kept in
    // the boat (BoatLocalItems.cachedItems) and they come back with it: those are NOT lost. Sold or used up beside the player = really gone (ShipItem.DestroyItem is called near then).
    [HarmonyPatch(typeof(ShipItem), "DestroyItem")]
    internal static class LostFinds
    {
        private const float FarAway = 750f;                      // the game's limit is 800 m, measured a few seconds earlier

        [HarmonyPrefix]
        private static void Prefix(ShipItem __instance)
        {
            if (!__instance.sold || !GameState.playing || GameState.modData == null) return;
            SaveablePrefab sp = __instance.GetComponent<SaveablePrefab>();
            if (sp == null) return;
            string globe = SnowGlobe.IdOf(sp.prefabIndex);
            Camera cam = Plugin.MainCam;
            if (cam == null || Vector3.Distance(cam.transform.position, __instance.transform.position) < FarAway) return;
            if (KeptElsewhere(sp)) return;
            if (globe != null) SnowGlobeSpots.NoteLost(globe);
            else if (!WreckChart.NoteLost(__instance, sp.prefabIndex)) return;
            Plugin.Note("lost find: '" + __instance.name + "' was destroyed by the game far away, it goes back to its first place.");
        }

        // the same item (by its save id) waits in a boat's or house's cache, or was already made again from it
        private static bool KeptElsewhere(SaveablePrefab sp)
        {
            foreach (SaveableObject o in SaveLoadManager.instance.GetCurrentObjects())
            {
                if (o == null || !o.localItems || !o.localItems.HasLocalItems()) continue;
                foreach (SavePrefabData c in o.localItems.GetCachedItems())
                    if (c.instanceId == sp.instanceId && c.prefabIndex == sp.prefabIndex) return true;
            }
            foreach (SaveablePrefab p in SaveLoadManager.instance.GetCurrentPrefabs())
                if (p != null && p != sp && p.instanceId == sp.instanceId && p.prefabIndex == sp.prefabIndex) return true;
            return false;
        }
    }
}
