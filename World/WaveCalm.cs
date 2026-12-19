using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // Calmer sea round Cape Mercy: the game's wave strengths (OceanUpdaterCrest windWaves / inertiaWaves _weight, which the
    // game lerps every frame from their current value) are multiplied by a factor below 1 while the player is near the island.
    // The wave weights are global, so the factor depends on the player's distance from the island centre:
    // full calm inside CalmInnerM, no change beyond CalmOuterM, smooth in between.
    // No compounding: a Harmony prefix puts back the game's own value before OceanUpdaterCrest.Update, a postfix scales it.
    internal static class WaveCalm
    {
        private static ConfigEntry<bool> _cfgOn;
        private static ConfigEntry<float> _cfgSwell, _cfgWind, _cfgInner, _cfgOuter;
        private static Transform _player;
        internal static float SwellFactor = 1f, WindFactor = 1f;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("Environment", "CalmWaves", true, "Lowers the waves near the island (the sea stays calmer round the ice).");
            _cfgSwell = cfg.Bind("Environment", "CalmSwellMult", 0.15f, "Swell strength multiplier at full calm (1 = no change).");
            _cfgWind = cfg.Bind("Environment", "CalmWindWavesMult", 0.4f, "Wind-wave strength multiplier at full calm (1 = no change).");
            _cfgInner = cfg.Bind("Environment", "CalmInnerM", 1400f, "Fallback only (used if the ice settings are missing): full calm within this distance of the island centre (m).");
            _cfgOuter = cfg.Bind("Environment", "CalmOuterM", 5000f, "Fallback only: the waves are normal again beyond this distance (m). Normally taken from the ice floe field radius.");
        }

        internal static void Tick(Transform root)
        {
            if (_cfgOn == null || !_cfgOn.Value || root == null) { SwellFactor = WindFactor = 1f; return; }
            if (!GameState.playing || GameState.currentlyLoading) { SwellFactor = WindFactor = 1f; return; }
            if (_player == null)
            {
                GameObject g = GameObject.FindWithTag("Player");
                if (g == null) return;
                _player = g.transform;
            }
            Vector3 d = _player.position - root.position; d.y = 0f;
            // Full calm out to the edge of the inner ice sheet (its edge wobbles +-10 %), then fading out to the edge of the floe field.
            float inner = _cfgInner.Value, outer = _cfgOuter.Value;
            if (IslandIce.CfgRadius != null) inner = IslandIce.CfgRadius.Value * 1.1f;
            if (IceFloes.CfgOn != null && IceFloes.CfgOn.Value) outer = IceFloes.CurrentReach;
            outer = Mathf.Max(outer, inner + 1f);
            float t = Mathf.Clamp01((d.magnitude - inner) / (outer - inner));
            t = t * t * (3f - 2f * t); // 0 = full calm, 1 = normal
            SwellFactor = Mathf.Lerp(_cfgSwell.Value, 1f, t);
            WindFactor = Mathf.Lerp(_cfgWind.Value, 1f, t);
        }

        private static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static FieldInfo _fWind = AccessTools.Field(typeof(OceanUpdaterCrest), "windWaves");
        private static FieldInfo _fInertia = AccessTools.Field(typeof(OceanUpdaterCrest), "inertiaWaves");
        private static FieldInfo _fWeight;
        private static float _winOrig; private static float[] _inOrig; private static bool _scaled;

        private static FieldInfo Weight(object o)
        {
            if (_fWeight == null && o != null) _fWeight = o.GetType().GetField("_weight", F);
            return _fWeight;
        }

        internal static void Undo(OceanUpdaterCrest inst)
        {
            if (!_scaled) return;
            _scaled = false;
            object w = _fWind.GetValue(inst);
            if (w != null && Weight(w) != null) Weight(w).SetValue(w, _winOrig);
            Array a = _fInertia.GetValue(inst) as Array;
            if (a == null || _inOrig == null) return;
            for (int i = 0; i < a.Length && i < _inOrig.Length; i++)
            {
                object o = a.GetValue(i);
                if (o != null && Weight(o) != null) Weight(o).SetValue(o, _inOrig[i]);
            }
        }

        internal static void Apply(OceanUpdaterCrest inst)
        {
            if (SwellFactor >= 0.999f && WindFactor >= 0.999f) return;
            object w = _fWind.GetValue(inst);
            if (w != null && Weight(w) != null)
            {
                _winOrig = (float)Weight(w).GetValue(w);
                Weight(w).SetValue(w, _winOrig * WindFactor);
                _scaled = true;
            }
            Array a = _fInertia.GetValue(inst) as Array;
            if (a == null) return;
            if (_inOrig == null || _inOrig.Length != a.Length) _inOrig = new float[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                object o = a.GetValue(i);
                if (o == null || Weight(o) == null) continue;
                _inOrig[i] = (float)Weight(o).GetValue(o);
                Weight(o).SetValue(o, _inOrig[i] * SwellFactor);
                _scaled = true;
            }
        }
    }

    [HarmonyPatch(typeof(OceanUpdaterCrest), "Update")]
    internal static class WaveCalmPatch
    {
        [HarmonyPrefix] private static void Pre(OceanUpdaterCrest __instance) { try { WaveCalm.Undo(__instance); } catch (Exception e) { Plugin.NoteOnce("ERROR in the wave calm: " + e); } }
        [HarmonyPostfix] private static void Post(OceanUpdaterCrest __instance) { try { WaveCalm.Apply(__instance); } catch (Exception e) { Plugin.NoteOnce("ERROR in the wave calm: " + e); } }
    }
}
