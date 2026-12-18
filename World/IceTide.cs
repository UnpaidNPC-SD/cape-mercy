using System;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The floe field follows the sea level. Simple Tides (or any other mod) moves the game's sea level (Crest's
    // OceanRenderer.SeaLevel); the floes rise and fall with it, so they keep their height over the water. The inner ice
    // sheet (with the wreck frozen into it and the beacon towers on it) and the bay's dock strip stay: the inner sheet's
    // top is 1.0-1.2 m above the still sea (TopHeightAtIsland / TopHeightAtEdge), more than the +0.35 m high tide, so the
    // tide never floods it. The floes have static colliders: they are moved only in small steps (TideStepM).
    internal static class IceTide
    {
        internal static ConfigEntry<bool> CfgOn;
        private static ConfigEntry<float> _cfgStep;

        // the island root's children that float (found by name)
        private static readonly string[] Names = { "Cape Mercy ice floes" };
        private static readonly Transform[] _t = new Transform[1];
        private static readonly float[] _base = new float[1];
        private static float _applied, _nextCheck;
        private static PropertyInfo _pInst, _pSea;
        private static bool _noCrest, _logged;

        // how far the floating ice is moved now (m, + = up)
        internal static float Offset { get { return _applied; } }

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Ice", "FollowTide", true,
                "The floe field rises and falls with the sea level (tide); the inner ice sheet, the wreck and the bay's dock strip stay.");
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
                Plugin.Note("ice tide: sea level " + off.ToString("+0.00;-0.00") + " m from the still sea; the floes follow it, the inner ice sheet, the wreck and the dock strip stay");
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
