using System;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Snowfall, STEP 0 (docs/weather-plan.md, "SNOWFALL SYSTEM"): only reads the game's weather and decides what the
    // precipitation WOULD be (none / sleet / snow); no visuals, no audio yet. Logs every change and on the F7 key.
    internal static class CapeMercySnowfall
    {
        internal enum Kind { None, Sleet, Snow }

        private static ConfigEntry<bool> CfgOn;
        private static ConfigEntry<float> CfgSnowMin;
        private static ConfigEntry<float> CfgRainMin;
        private static Kind _last = Kind.None;
        private static float _next;
        private static FieldInfo _fParticles;

        /// <summary>What falls at the island right now (None when the player is far away or it does not rain).</summary>
        internal static Kind Current { get; private set; } = Kind.None;
        /// <summary>The game's blended rain density (0 = dry).</summary>
        internal static float Density { get; private set; }

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Snowfall", "Enabled", true, "Snowfall system (step 0: only logs what would fall).");
            CfgSnowMin = cfg.Bind("Snowfall", "SnowMin", 0.3f,
                "Snow cover (0..1) from which the precipitation is snow; below it is sleet.");
            CfgRainMin = cfg.Bind("Snowfall", "RainDensityMin", 0.05f,
                "The game's rain density above which we treat it as precipitation.");
        }

        internal static void Tick()
        {
            if (CfgOn == null || !CfgOn.Value || !GameState.playing) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            Weather w = Weather.instance;
            if (_fParticles == null)
                _fParticles = typeof(Weather).GetField("finalParticles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            WeatherParticlesSettings fp = (w != null && _fParticles != null) ? _fParticles.GetValue(w) as WeatherParticlesSettings : null;
            Density = fp != null ? fp.rainDensity : 0f;
            Kind k = Kind.None;
            if (CapeMercyEnv.PlayerInside() && Density > CfgRainMin.Value)
                k = CapeMercySeason.Snow >= CfgSnowMin.Value ? Kind.Snow : Kind.Sleet;
            Current = k;
            if (k != _last) { _last = k; Plugin.Note("Snowfall: " + Describe()); }
        }

        internal static string Describe()
        {
            WeatherStorms ws = WeatherStorms.instance;
            return "would fall: " + Current + ", rain density " + Density.ToString("0.00")
                   + ", snow cover " + CapeMercySeason.Snow.ToString("0.00")
                   + ", region weather " + (ws != null ? ws.outCurrentWeather + " (lerp " + ws.outCurrentLerp.ToString("0.00") + ")" : "?")
                   + ", player inside " + CapeMercyEnv.PlayerInside();
        }
    }
}
