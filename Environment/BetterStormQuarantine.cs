using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // BetterStorm (DogEggz.BetterStorm) must not change anything inside Cape Mercy's region (user decision).
    // Its custom storms (squall, hurricane, sandstorm, gentle snow, mist ...) all go through two classes:
    //   ModStormController  .ShouldBeActive() / .AllowedHere()  - "may this storm be active now"
    //   StormInfluenceService.TryGetCurrent()                   - "which storm is around the player" (wind, fog, sea, light ...)
    // While the player is inside our radius we make them say "no storm"; a storm whose centre drifts into
    // the radius is pushed back to the border (ModStormController.CustomUpdate). Outside the radius BetterStorm
    // runs unchanged. The game's own weather and BetterStorm's save data are not touched.
    // BetterStorm is reached by name (no reference); a missing method is only logged.
    internal static class BetterStormQuarantine
    {
        private const string Guid = "DogEggz.BetterStorm";
        internal static ConfigEntry<bool> CfgBlock;
        private static bool _done;
        private static PropertyInfo _pStorm;   // ModStormController.Storm (WanderingStorm)

        internal static void BindConfig(ConfigFile file)
        {
            CfgBlock = file.Bind("Environment", "BlockBetterStorm", true,
                "BetterStorm's custom storms are switched off inside the island's region (RegionRadiusM) and pushed back at its border.");
        }

        /// <summary>Called every 2 s from CapeMercyEnv.Tick and at a load near the island (LoadHush); patches once, when BetterStorm is loaded.</summary>
        internal static void TryPatch()
        {
            if (_done) return;
            _done = true;
            if (CfgBlock == null || !CfgBlock.Value) return;
            try
            {
                if (!Chainloader.PluginInfos.ContainsKey(Guid)) return;
                Type ctrl = AccessTools.TypeByName("BetterStorm.ModStormController");
                Type svc = AccessTools.TypeByName("BetterStorm.StormInfluenceService");
                if (ctrl == null) ctrl = FindType("ModStormController");
                if (svc == null) svc = FindType("StormInfluenceService");
                var h = new Harmony("hu.lampoilisland.hordo.betterstorm");
                int n = 0;
                if (ctrl != null)
                {
                    _pStorm = AccessTools.Property(ctrl, "Storm");
                    foreach (MethodInfo m in AccessTools.GetDeclaredMethods(ctrl).Where(x => x.Name == "ShouldBeActive" || x.Name == "AllowedHere"))
                        n += Patch(h, m, nameof(BoolPostfix));
                    n += Patch(h, AccessTools.Method(ctrl, "CustomUpdate"), nameof(PushBack));
                }
                else Plugin.Note("BetterStorm quarantine: class ModStormController not found.");
                if (svc != null)
                    foreach (MethodInfo m in AccessTools.GetDeclaredMethods(svc).Where(x => x.Name == "TryGetCurrent"))
                        n += Patch(h, m, nameof(BoolPostfix));
                else Plugin.Note("BetterStorm quarantine: class StormInfluenceService not found.");
                Plugin.Note("BetterStorm quarantine: " + n + " patches (radius " + CapeMercyEnv.CfgRegionRadius.Value.ToString("F0") + " m).");
            }
            catch (Exception e) { Plugin.Note("ERROR: BetterStorm quarantine failed (BetterStorm runs unchanged): " + e.Message); }
        }

        private static Type FindType(string name)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name == "BetterStorm")
                    return a.GetTypes().FirstOrDefault(t => t.Name == name);
            return null;
        }

        private static int Patch(Harmony h, MethodBase target, string postfix)
        {
            if (target == null) { Plugin.Note("BetterStorm quarantine: a method was not found (" + postfix + ")."); return 0; }
            try
            {
                h.Patch(target, postfix: new HarmonyMethod(typeof(BetterStormQuarantine).GetMethod(postfix, BindingFlags.Static | BindingFlags.NonPublic)));
                return 1;
            }
            catch (Exception e) { Plugin.Note("BetterStorm quarantine: " + target.Name + " not patched: " + e.Message); return 0; }
        }

        // "no storm / not active" while the player is inside our region
        private static void BoolPostfix(ref bool __result)
        {
            if (__result && (LoadHush.Active || CapeMercyEnv.PlayerInside())) __result = false;
        }

        // a storm whose centre is inside the radius is put back on the border (same direction from the island)
        private static void PushBack(object __instance)
        {
            try
            {
                if (_pStorm == null) return;
                Component storm = _pStorm.GetValue(__instance, null) as Component;
                if (storm == null) return;
                Vector3 c; float r;
                if (!CapeMercyEnv.RegionCircle(out c, out r)) return;
                Vector3 p = storm.transform.position;
                Vector3 d = p - c; d.y = 0f;
                if (d.magnitude >= r) return;
                if (d.sqrMagnitude < 1f) d = Vector3.right;
                Vector3 q = c + d.normalized * (r + 50f);
                q.y = p.y;
                storm.transform.position = q;
            }
            catch { /* never break the game */ }
        }
    }
}
