using System;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // LOCAL WEATHER LAYER, step 1 (docs/weather-plan.md, "LOCAL WEATHER LAYER"): a temperature model for Cape Mercy and the
    // precipitation kind / weather situations it implies (snowfall kind, extra fog). F6 = test scenes. The game still decides
    // WHEN it rains (its wandering storms); this only decides what that would look like at the island.
    // Deterministic from the day number (same weather after a reload), nothing is saved, nothing global is touched.
    internal static class CapeMercyWeather
    {
        internal enum Precip { None, Snow, Mixed, Rain }

        [Flags]
        internal enum Situation { None = 0, SeaSmoke = 1, ThawFog = 2, Whiteout = 4, BlowingSnow = 8, DiamondDust = 16 }

        private static ConfigEntry<bool> CfgOn;
        private static ConfigEntry<float> CfgWinter, CfgSummer, CfgSwing, CfgFrontAmp, CfgFrontDays, CfgSnowBelow, CfgRainAbove, CfgForceT;

        /// <summary>Air temperature at the island, deg C.</summary>
        internal static float TempC { get; private set; } = -10f;
        /// <summary>1 = pure snow, 0 = pure rain (from the temperature; valid even when nothing falls).</summary>
        internal static float SnowFraction { get; private set; } = 1f;
        internal static Precip Falling { get; private set; } = Precip.None;
        internal static Situation Now { get; private set; } = Situation.None;
        internal static bool Enabled { get { return CfgOn != null && CfgOn.Value; } }
        internal static bool TempForced { get { return _test > 0 || (CfgForceT != null && CfgForceT.Value > -100f); } }

        private static float _seasonal, _daily, _front, _wind, _hour, _rain, _clouds;
        private static string _state = "?";
        private static float _next;
        private static Precip _lastP = Precip.None;
        private static Situation _lastS = Situation.None;
        private static FieldInfo _fParticles;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Weather", "Enabled", true, "Local weather model of Cape Mercy (step 1: report only).");
            CfgWinter = cfg.Bind("Weather", "WinterMeanC", -14f, "Mean air temperature in mid-winter (deg C).");
            CfgSummer = cfg.Bind("Weather", "SummerMeanC", 6f, "Mean air temperature in mid-summer (deg C).");
            CfgSwing = cfg.Bind("Weather", "DailySwingC", 4f, "Day / night swing (+- deg C) on a clear day; x0.25 under rain or storm.");
            CfgFrontAmp = cfg.Bind("Weather", "FrontAmpC", 6f, "Cold snaps / mild spells: +- deg C from passing fronts.");
            CfgFrontDays = cfg.Bind("Weather", "FrontDays", 2.5f, "Typical length of one front in game days (0.5..20).");
            CfgSnowBelow = cfg.Bind("Weather", "SnowBelowC", -1f, "Below this it snows (pure snow).");
            CfgRainAbove = cfg.Bind("Weather", "RainAboveC", 2f, "Above this it rains; between the two: wet snow / sleet.");
            CfgSmoke = cfg.Bind("Weather", "SeaSmokeFog", 1.4f, "Extra fog multiplier in sea smoke (very cold, calm). 1 = none.");
            CfgThaw = cfg.Bind("Weather", "ThawFogFog", 2.4f, "Extra fog multiplier in thaw fog (around 0 C, light wind, not clear). 1 = none.");
            CfgWhite = cfg.Bind("Weather", "WhiteoutFog", 1.6f, "Extra fog multiplier on top of the snow haze in a snow storm with strong wind. 1 = none.");
            CfgForceT = cfg.Bind("Weather", "ForceTempC", -999f, "For testing: fixed air temperature in deg C (-999 = off, by the model).");
            CfgTestKey = cfg.Bind("Weather", "TestKey", KeyCode.F6, "For testing: steps through fixed weather scenes (sea smoke, thaw fog, wet snow, sleet, whiteout, blowing snow, diamond dust, off).");
        }

        // ------------------------------------------------------------ in-game test key (F6): one step = one fixed weather scene
        private struct Scene
        {
            internal string Name; internal float T; internal int Snow; internal Situation S;
            internal Scene(string name, float t, int snow, Situation s) { Name = name; T = t; Snow = snow; S = s; }
        }
        private static readonly Scene[] Scenes =
        {
            new Scene("off (real weather)", 0f, 0, Situation.None),
            new Scene("sea smoke, -14 C", -14f, 0, Situation.SeaSmoke),
            new Scene("thaw fog, 0 C", 0f, 0, Situation.ThawFog),
            new Scene("wet snow, 0 C", 0f, 2, Situation.None),
            new Scene("sleet, +1.5 C", 1.5f, 2, Situation.None),
            new Scene("whiteout, -10 C", -10f, 3, Situation.Whiteout),
            new Scene("blowing snow, -10 C", -10f, 0, Situation.BlowingSnow),
            new Scene("diamond dust, -20 C", -20f, 0, Situation.DiamondDust),
        };
        private static ConfigEntry<KeyCode> CfgTestKey;
        private static int _test;

        /// <summary>Snowfall level (0..3) asked for by the F6 test scene; 0 = none.</summary>
        internal static int TestSnow { get { return Scenes[_test].Snow; } }

        /// <summary>True while an F6 test scene is on.</summary>
        internal static bool Testing { get { return _test > 0; } }

        private static void TestKeyTick()
        {
            if (CfgTestKey.Value == KeyCode.None || !Input.GetKeyDown(CfgTestKey.Value)) return;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return; // Ctrl+F6 belongs to another mod
            _test = (_test + 1) % Scenes.Length;
            Update();
            string msg = "Weather test " + _test + "/" + (Scenes.Length - 1) + ": " + Scenes[_test].Name;
            if (_test > 0 && !CapeMercyEnv.PlayerInside()) msg += "\n(too far: go to Cape Mercy)";
            if (NotificationUi.instance != null) NotificationUi.instance.ShowNotification(msg, 5f);
            Plugin.Note("Weather test (key): scene " + _test + " " + Scenes[_test].Name + "; " + Describe());
        }

        internal static void Tick()
        {
            if (CfgOn == null || !CfgOn.Value) return;
            if (GameState.playing) TestKeyTick(); else _test = 0;
            try { FogTick(); } catch (Exception e) { Plugin.NoteOnce("ERROR in the weather fog: " + e); }
            if (!GameState.playing) return;
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            Update();
            if (Falling != _lastP || Now != _lastS)
            {
                _lastP = Falling; _lastS = Now;
                Plugin.Note("Weather: " + Describe());
            }
        }

        internal static void Update()
        {
            if (CfgOn == null || !CfgOn.Value) return;
            ReadGame();
            int year = Mathf.Max(8, CapeMercySeason.YearLength);
            float doy = CapeMercySeason.DayOfYear;

            // Seasonal cosine: coldest in the middle of Winter (1/8 of the year), warmest in mid-Summer (5/8).
            // With -14 / +6 it crosses 0 C in the 2nd half of Spring and the 1st half of Autumn = the thaw / freeze-up.
            float phase = (doy - year / 8f) / year * 2f * Mathf.PI;
            _seasonal = Mathf.Lerp(CfgWinter.Value, CfgSummer.Value, 0.5f - 0.5f * Mathf.Cos(phase));

            // Daily swing: max at 15 h, min at 03 h (cosine); clear sky swings most.
            float cloudDamp = _state.Contains("storm") || _state.Contains("rain") ? 0.25f : _state.Contains("cloud") ? 0.6f : 1f;
            _daily = CfgSwing.Value * cloudDamp * Mathf.Cos((_hour - 15f) / 24f * 2f * Mathf.PI);

            // Fronts: smooth value noise over the continuous day count.
            float len = Mathf.Clamp(CfgFrontDays.Value, 0.5f, 20f);
            float x = CapeMercySeason.AbsDay / len;
            int n = Mathf.FloorToInt(x);
            float f = x - n; f = f * f * (3f - 2f * f);
            _front = CfgFrontAmp.Value * Mathf.Lerp(Noise(n), Noise(n + 1), f);

            float t = _seasonal + _daily + _front;
            if (CfgForceT.Value > -100f) t = CfgForceT.Value;
            if (_test > 0) t = Scenes[_test].T;
            TempC = t;

            float lo = CfgSnowBelow.Value, hi = Mathf.Max(lo + 0.1f, CfgRainAbove.Value);
            SnowFraction = 1f - Mathf.Clamp01((t - lo) / (hi - lo));
            bool wet = _rain > 0.05f;
            Falling = !wet ? Precip.None : SnowFraction >= 0.999f ? Precip.Snow : SnowFraction <= 0.001f ? Precip.Rain : Precip.Mixed;

            bool clear = _state.Contains("clear");
            bool storm = _state.Contains("storm");
            // Each situation has an ON and a (looser) OFF condition, so it does not flicker around a threshold.
            Situation old = Now, s = Situation.None;
            if (old.HasFlag(Situation.SeaSmoke) ? (t <= -9f && _wind < 13f) : (t <= -12f && _wind < 10f)) s |= Situation.SeaSmoke;
            if (old.HasFlag(Situation.ThawFog) ? (Mathf.Abs(t) < 3f && _wind < 8f && !clear) : (Mathf.Abs(t) < 2f && _wind < 6f && !clear)) s |= Situation.ThawFog;
            if (Falling == Precip.Snow && storm && _wind >= (old.HasFlag(Situation.Whiteout) ? 12f : 15f)) s |= Situation.Whiteout;
            if (CapeMercySeason.Snow > 0.5f && t < (old.HasFlag(Situation.BlowingSnow) ? -1f : -2f) && _wind >= (old.HasFlag(Situation.BlowingSnow) ? 12f : 15f)) s |= Situation.BlowingSnow;
            if (t <= (old.HasFlag(Situation.DiamondDust) ? -15f : -18f) && clear && _wind < 4f && _hour >= 4f && _hour < 11f) s |= Situation.DiamondDust;
            Now = _test > 0 ? Scenes[_test].S : s;
        }

        // ------------------------------------------------------------ fog of the situations (every frame, smooth)
        private static ConfigEntry<float> CfgSmoke, CfgThaw, CfgWhite;
        private static float _fogCur = 1f;

        private static float SituationFog()
        {
            float m = 1f;
            if (Now.HasFlag(Situation.SeaSmoke)) m = Mathf.Max(m, CfgSmoke.Value);
            if (Now.HasFlag(Situation.ThawFog)) m = Mathf.Max(m, CfgThaw.Value);
            if (Now.HasFlag(Situation.Whiteout)) m = Mathf.Max(m, CfgWhite.Value);
            return m;
        }

        // Final extra fog on OUR volufog copies = snowfall haze x situation fog, eased in / out (~15 s for x2).
        private static void FogTick()
        {
            float target = 1f;
            if (Enabled && GameState.playing && CapeMercyEnv.PlayerInside())
                target = Mathf.Max(1f, CapeMercySnowfall.HazeMult) * SituationFog();
            _fogCur = Mathf.MoveTowards(_fogCur, target, Time.unscaledDeltaTime * 0.15f * Mathf.Max(1f, target - 1f + 1f));
            CapeMercyEnv.SetWeatherFog(_fogCur);
        }

        private static void ReadGame()
        {
            _hour = Sun.sun != null ? Mathf.Clamp(Sun.sun.localTime, 0f, 24f) : 12f;
            _wind = Wind.currentWind.magnitude;
            WeatherStorms ws = WeatherStorms.instance;
            _state = ws != null && ws.outCurrentWeather != null ? ws.outCurrentWeather.ToLowerInvariant() : "?";
            Weather w = Weather.instance;
            if (_fParticles == null)
                _fParticles = typeof(Weather).GetField("finalParticles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            WeatherParticlesSettings fp = (w != null && _fParticles != null) ? _fParticles.GetValue(w) as WeatherParticlesSettings : null;
            _rain = fp != null ? fp.rainDensity : 0f;
            _clouds = fp != null ? fp.cloudDensity : 0f;
        }

        // Deterministic -1..1 per front node (integer hash, same every run).
        private static float Noise(int n)
        {
            unchecked
            {
                uint h = (uint)n * 2654435761u ^ 0x9E3779B9u;
                h ^= h >> 15; h *= 0x85EBCA6Bu; h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;
                return (h & 0xFFFF) / 32767.5f - 1f;
            }
        }

        private static string C(float v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }

        internal static string Short()
        {
            return "T " + C(TempC) + " C (season " + C(_seasonal) + ", front " + C(_front) + "), snow fraction " + SnowFraction.ToString("0.00", CultureInfo.InvariantCulture);
        }

        internal static string Describe()
        {
            return Short() + ", daily " + C(_daily) + " at " + C(_hour) + " h"
                + (_test > 0 ? " (TEST scene " + Scenes[_test].Name + ")" : CfgForceT.Value > -100f ? " (FORCED by [Weather] ForceTempC)" : "")
                + ", game weather " + _state + ", rain density " + _rain.ToString("0.00", CultureInfo.InvariantCulture)
                + ", clouds " + _clouds.ToString("0.00", CultureInfo.InvariantCulture) + ", wind " + C(_wind)
                + ", falling " + Falling + ", situations " + Now
                + ", player inside " + CapeMercyEnv.PlayerInside();
        }
    }
}
