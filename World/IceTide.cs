using System;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The floating ice follows the sea level. Simple Tides (or any other mod) moves the game's sea level (Crest's
    // OceanRenderer.SeaLevel); the floating ice sheet, the floe field and the wreck frozen into the sheet rise and fall
    // with it, so the ice keeps its height over the water. The bay's dock strip (IslandIce "shore-fast" part) is frozen to
    // the shore and stays: the dock, the houses and the showroom stand on it; a tidal crack (ice walls) separates the two.
    // The ice has static colliders: it is moved only in small steps (TideStepM), not every frame.
    internal static class IceTide
    {
        internal static ConfigEntry<bool> CfgOn;
        private static ConfigEntry<float> _cfgStep;

        // the island root's children that float (found by name, the wreck may come later or never)
        private static readonly string[] Names = { "Cape Mercy ice (uszo)", "Cape Mercy ice floes", "Cape Mercy wreck (Horror)" };
        private static readonly Transform[] _t = new Transform[3];
        private static readonly float[] _base = new float[3];
        private static float _applied, _nextCheck;
        private static PropertyInfo _pInst, _pSea;
        private static bool _noCrest, _logged;

        // how far the floating ice is moved now (m, + = up)
        internal static float Offset { get { return _applied; } }

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Ice", "FollowTide", true,
                "The floating ice, the floes and the wreck rise and fall with the sea level (tide); the bay's dock strip stays.");
            _cfgStep = cfg.Bind("Ice", "TideStepM", 0.03f,
                "The ice is moved when the sea level has changed this much (metres; small steps, not every frame).");
        }

        // the sea level in world space (NaN if Crest is not there)
        internal static float SeaLevel()
        {
            if (_noCrest) return float.NaN;
            if (_pInst == null)
            {
                Type t = Type.GetType("Crest.OceanRenderer, Crest");
                const BindingFlags S = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                const BindingFlags I = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                _pInst = t != null ? t.GetProperty("Instance", S) : null;
                _pSea = t != null ? t.GetProperty("SeaLevel", I) : null;
                if (_pInst == null)
                {
                    _noCrest = true;
                    Plugin.Note("ice tide: Crest.OceanRenderer.Instance not found, the ice stays at the still sea level");
                    return float.NaN;
                }
            }
            object o = _pInst.GetValue(null, null);
            var c = o as Component;
            if (c == null) return float.NaN;
            if (_pSea != null) return (float)_pSea.GetValue(o, null);
            return c.transform.position.y;
        }

        internal static void Tick(Transform root)
        {
            if (root == null || CfgOn == null || !CfgOn.Value) return;
            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.5f;
            for (int i = 0; i < Names.Length; i++)
                if (_t[i] == null)
                {
                    Transform f = root.Find(Names[i]);
                    // built while the ice was already moved: its height already contains the move
                    if (f != null) { _t[i] = f; _base[i] = f.localPosition.y - _applied; }
                }
            float sea = SeaLevel();
            if (float.IsNaN(sea)) return;
            float off = sea - root.position.y;   // the island was built for the still sea at the root's height
            if (Mathf.Abs(off) > 6f)
            {
                Plugin.NoteOnce("ice tide: the sea level is " + off.ToString("F1") + " m from the still sea - too much, the ice is not moved");
                return;
            }
            if (!_logged)
            {
                _logged = true;
                Plugin.Note("ice tide: sea level " + off.ToString("+0.00;-0.00") + " m from the still sea; the floating ice, the floes and the wreck follow it, the dock strip stays");
            }
            if (Mathf.Abs(off - _applied) < Mathf.Max(0.005f, _cfgStep.Value)) return;
            _applied = off;
            for (int i = 0; i < _t.Length; i++)
            {
                if (_t[i] == null) continue;
                Vector3 p = _t[i].localPosition;
                p.y = _base[i] + off;
                _t[i].localPosition = p;
            }
        }
    }
}
