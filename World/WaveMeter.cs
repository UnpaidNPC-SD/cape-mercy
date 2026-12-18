using System;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Wave meter (measuring only, changes nothing): while the player is near Cape Mercy it samples the game's water
    // (Crest) at a few fixed places round the island and at the player, and every WaveMeterSeconds writes to the
    // report how high the water went and how low (wave height), how high the crests rose over the sea level, the
    // sea level itself (tide) and how far the floating ice was moved after it (IceTide), plus the game's wave weights
    // (OceanUpdaterCrest: wind waves and swell). Crest only answers where it has wave data (near the camera):
    // a place too far away says "no data".
    internal static class WaveMeter
    {
        internal static ConfigEntry<bool> CfgOn;
        private static ConfigEntry<float> _cfgPeriod;

        private sealed class Pt
        {
            public string name; public Vector3 local; public bool player;
            public object helper; public float min = float.MaxValue, max = float.MinValue; public int n;
        }

        private static Pt[] _pts;
        private static Type _helperT;
        private static MethodInfo _init, _sample;
        private static bool _failed;
        private static int _initArgs;
        private static float _nextReport, _seaMin = float.MaxValue, _seaMax = float.MinValue;
        private static Transform _player;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Environment", "WaveMeter", true,
                "Measures the waves round the island and writes them to the report (changes nothing).");
            _cfgPeriod = cfg.Bind("Environment", "WaveMeterSeconds", 60f,
                "The wave meter writes one line to the report this often (seconds).");
        }

        private static bool Setup()
        {
            _helperT = Type.GetType("Crest.SampleHeightHelper, Crest");
            if (_helperT != null)
            {
                foreach (MethodInfo m in _helperT.GetMethods(BindingFlags.Instance | BindingFlags.Public))
                {
                    ParameterInfo[] ps = m.GetParameters();
                    if (m.Name == "Init" && ps.Length >= 2 && ps[0].ParameterType == typeof(Vector3)) _init = m;
                    if (m.Name == "Sample" && ps.Length == 1 && ps[0].ParameterType == typeof(float).MakeByRefType()) _sample = m;
                }
            }
            if (_helperT == null || _init == null || _sample == null)
            {
                Plugin.Note("wave meter: Crest.SampleHeightHelper not found, no wave measuring");
                return false;
            }
            _pts = new[]
            {
                new Pt { name = "bay (open water at the dock)", local = new Vector3(-120f, 0f, 175f) },
                new Pt { name = "ice sheet W (800 m)", local = new Vector3(-800f, 0f, 0f) },
                new Pt { name = "ice sheet N (900 m)", local = new Vector3(250f, 0f, 900f) },
                new Pt { name = "floe field N (2.5 km)", local = new Vector3(0f, 0f, 2500f) },
                new Pt { name = "at the player", player = true },
            };
            foreach (Pt p in _pts) p.helper = Activator.CreateInstance(_helperT);
            _initArgs = _init.GetParameters().Length;
            Plugin.Note("wave meter: on (" + _pts.Length + " places, a line every " + _cfgPeriod.Value.ToString("F0") + " s while near the island)");
            return true;
        }

        internal static void Tick(Transform root)
        {
            if (root == null || CfgOn == null || !CfgOn.Value || _failed) return;
            if (!GameState.playing || GameState.currentlyLoading) return;
            if (_player == null)
            {
                GameObject g = GameObject.FindWithTag("Player");
                if (g == null) return;
                _player = g.transform;
            }
            Vector3 d = _player.position - root.position; d.y = 0f;
            if (d.magnitude > 7000f) return;
            if (_pts == null && !Setup()) { _failed = true; return; }

            float sea = IceTide.SeaLevel();
            float still = root.position.y;
            if (!float.IsNaN(sea))
            {
                _seaMin = Mathf.Min(_seaMin, sea - still);
                _seaMax = Mathf.Max(_seaMax, sea - still);
            }
            foreach (Pt p in _pts)
            {
                Vector3 w = p.player ? _player.position : root.TransformPoint(p.local);
                w.y = float.IsNaN(sea) ? still : sea;
                // Init(position, min. wave length, allowMultipleCallsPerFrame, context): one call per helper per frame
                var ia = new object[_initArgs];
                ia[0] = w; ia[1] = 0f;
                if (_initArgs > 2) ia[2] = false;
                _init.Invoke(p.helper, ia);
                var args = new object[] { 0f };
                if (!(bool)_sample.Invoke(p.helper, args)) continue;
                float h = (float)args[0];
                p.min = Mathf.Min(p.min, h); p.max = Mathf.Max(p.max, h); p.n++;
            }

            if (_nextReport == 0f) _nextReport = Time.unscaledTime + Mathf.Max(10f, _cfgPeriod.Value);
            if (Time.unscaledTime < _nextReport) return;
            _nextReport = Time.unscaledTime + Mathf.Max(10f, _cfgPeriod.Value);
            Report(sea, still);
        }

        private static void Report(float sea, float still)
        {
            var sb = new StringBuilder("wave meter (" + _cfgPeriod.Value.ToString("F0") + " s): ");
            if (float.IsNaN(sea)) sb.Append("sea level unknown");
            else sb.Append("sea level " + (sea - still).ToString("+0.00;-0.00") + " m (seen " + _seaMin.ToString("+0.00;-0.00") + ".." + _seaMax.ToString("+0.00;-0.00")
                           + "), floating ice moved " + IceTide.Offset.ToString("+0.00;-0.00") + " m");
            foreach (Pt p in _pts)
            {
                sb.Append("; ").Append(p.name).Append(": ");
                if (p.n == 0) sb.Append("no data");
                else
                {
                    sb.Append((p.max - p.min).ToString("F2")).Append(" m high");
                    if (!float.IsNaN(sea)) sb.Append(" (crest ").Append((p.max - sea).ToString("+0.00;-0.00")).Append(" over the sea level)");
                }
                p.min = float.MaxValue; p.max = float.MinValue; p.n = 0;
            }
            sb.Append("; ").Append(WaveWeights()).Append(" (calm factors: swell ").Append(WaveCalm.SwellFactor.ToString("F2")).Append(", wind ").Append(WaveCalm.WindFactor.ToString("F2")).Append(")");
            _seaMin = float.MaxValue; _seaMax = float.MinValue;
            Plugin.Note(sb.ToString());
        }

        // the game's wave strengths: OceanUpdaterCrest.windWaves._weight and inertiaWaves[]._weight (the swell)
        private static string WaveWeights()
        {
            try
            {
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                Type t = typeof(OceanUpdaterCrest);
                object inst = t.GetField("instance", F)?.GetValue(null);
                if (inst == null) inst = UnityEngine.Object.FindObjectOfType(t);
                if (inst == null) return "wave weights: OceanUpdaterCrest not found";
                Func<object, string> W = o =>
                {
                    if (o == null) return "-";
                    FieldInfo f = o.GetType().GetField("_weight", F);
                    return f == null ? "?" : ((float)f.GetValue(o)).ToString("F2");
                };
                var sb = new StringBuilder("wave weights: wind " + W(t.GetField("windWaves", F)?.GetValue(inst)) + ", swell");
                var arr = t.GetField("inertiaWaves", F)?.GetValue(inst) as Array;
                if (arr == null) sb.Append(" -");
                else foreach (object o in arr) sb.Append(' ').Append(W(o));
                return sb.ToString();
            }
            catch (Exception e) { return "wave weights: " + e.GetType().Name; }
        }
    }
}
