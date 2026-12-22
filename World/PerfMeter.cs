using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Performance meter (measuring only): every PerfMeterSeconds it writes one line with the frame rate, the worst
    // frame, the managed memory and garbage collections, and how much of each frame the mod's own per-frame code
    // used (total and the biggest parts). If "mod" is small, the fps drop is not ours.
    internal static class PerfMeter
    {
        private static ConfigEntry<bool> _cfgOn;
        private static ConfigEntry<float> _cfgPeriod;
        private static readonly Stopwatch _sw = new Stopwatch();
        private static readonly Dictionary<string, double> _part = new Dictionary<string, double>();
        private static double _modMs, _worstModMs, _frameMod;
        private static int _frames, _lastCollect;
        private static float _next, _sumDt, _maxDt;
        private static long _lastMem;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("Environment", "PerfMeter", true, "Writes the frame rate, memory and the mod's own frame time to the report (changes nothing).");
            _cfgPeriod = cfg.Bind("Environment", "PerfMeterSeconds", 10f, "The performance meter writes one line this often (seconds).");
        }

        private static bool On { get { return Dev.Tools && _cfgOn != null && _cfgOn.Value; } }

        // the mod's per-frame code: Begin, then Mark("name") after each part, then End
        internal static void Begin() { if (On) { _frameMod = 0; _sw.Reset(); _sw.Start(); } }

        internal static void Mark(string name)
        {
            if (!On) return;
            double ms = _sw.Elapsed.TotalMilliseconds;
            double v; _part.TryGetValue(name, out v); _part[name] = v + ms;
            _frameMod += ms; _sw.Reset(); _sw.Start();
        }

        internal static void End()
        {
            if (!On) return;
            _sw.Stop();
            _modMs += _frameMod; if (_frameMod > _worstModMs) _worstModMs = _frameMod;
            _frames++; float dt = Time.unscaledDeltaTime; _sumDt += dt; if (dt > _maxDt) _maxDt = dt;
            if (Time.unscaledTime < _next) return;
            if (_next == 0f) { _next = Time.unscaledTime + Mathf.Max(5f, _cfgPeriod.Value); Clear(); return; }
            _next = Time.unscaledTime + Mathf.Max(5f, _cfgPeriod.Value);
            Report();
            Clear();
        }

        private static void Report()
        {
            if (_frames == 0) return;
            long mem = GC.GetTotalMemory(false);
            int col = GC.CollectionCount(0);
            var list = new List<KeyValuePair<string, double>>(_part);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new StringBuilder("perf: ");
            sb.Append((_frames / Mathf.Max(0.001f, _sumDt)).ToString("F0")).Append(" fps (worst frame ").Append((_maxDt * 1000f).ToString("F0")).Append(" ms); ");
            sb.Append("mod ").Append((_modMs / _frames).ToString("F2")).Append(" ms/frame (worst ").Append(_worstModMs.ToString("F1")).Append(")");
            for (int i = 0; i < list.Count && i < 3; i++) sb.Append(i == 0 ? " [" : ", ").Append(list[i].Key).Append(' ').Append((list[i].Value / _frames).ToString("F2"));
            if (list.Count > 0) sb.Append(" ms]");
            sb.Append("; memory ").Append((mem / 1048576f).ToString("F0")).Append(" MB (").Append(((mem - _lastMem) / 1048576f).ToString("+0;-0")).Append("), gen0 collections +").Append(col - _lastCollect);
            sb.Append("; objects ").Append(Time.frameCount > 0 ? Resources.FindObjectsOfTypeAll<Light>().Length : 0).Append(" lights");
            _lastMem = mem; _lastCollect = col;
            Plugin.Note(sb.ToString());
        }

        private static void Clear() { _part.Clear(); _modMs = 0; _worstModMs = 0; _frames = 0; _sumDt = 0; _maxDt = 0; }
    }
}
