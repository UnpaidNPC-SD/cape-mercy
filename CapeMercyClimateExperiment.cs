using System;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    /// <summary>
    /// Experimental King William Island / Gjoa Haven climate model.
    /// It is reported by F7/F8. A separate F5 test toggle applies only its wind inside Cape Mercy; weather remains untouched.
    /// </summary>
    internal static class CapeMercyClimateExperiment
    {
        // Canadian 1991-2020 Gjoa Haven monthly normals.
        private static readonly float[] MeanC =
            { -32.8f, -33.4f, -29.1f, -20.2f, -9.0f, 1.7f, 8.3f, 6.5f, 0.4f, -8.4f, -20.7f, -28.1f };
        private static readonly float[] MaxC =
            { -29.5f, -30.1f, -25.3f, -15.9f, -5.6f, 4.6f, 12.3f, 9.7f, 2.5f, -5.7f, -17.2f, -24.7f };
        private static readonly float[] MinC =
            { -36.0f, -36.3f, -32.9f, -24.4f, -12.3f, -1.1f, 4.2f, 3.3f, -1.7f, -11.1f, -24.2f, -31.4f };
        // Gridded/hourly-average 10 m wind estimates (m/s), converted from monthly mph values.
        private static readonly float[] WindMs =
            { 5.6f, 5.5f, 5.5f, 5.4f, 5.0f, 4.5f, 4.3f, 4.7f, 5.5f, 5.7f, 5.5f, 5.4f };

        private const float NeFrequency = 0.15f;          // provisional, user requested NE as a secondary mode
        private const float FrontDays = 4.5f;
        private const float WindShelterSw = 0.68f;       // more sheltered cross-bay flow
        private const float WindShelterNw = 0.80f;       // more exposed, aligned with the north-facing bay mouth
        private const float WindShelterNe = 0.82f;       // secondary flow entering from the bay mouth
        private const float GameWindUnitsPerMetrePerSecond = 1.94384f; // experimental conversion to knots
        private const float WindFrontAmplitudeMs = 6.1f;
        private const float MinExposedWindMs = 3.5f;
        private const float MaxExposedWindMs = 12f;
        private const float FullyShelteredRadiusM = 400f;
        private const float ExposedWindRadiusM = 600f;

        private static ConfigEntry<KeyCode> CfgToggleKey;
        private static bool _windTestOn;
        private static Transform _player;
        private static FieldInfo _fMagnitude, _fBaseWind, _fRotation;
        private static float _lastShelter = 1f, _lastGameWind, _lastDistance;
        private static Vector3 _lastVector;
        private static bool _wasApplied;

        internal static bool WindTestOn { get { return _windTestOn; } }

        /// <summary>Experimental diamond-dust gate: model temperature and harbor wind, with real clear-sky and dawn gates.</summary>
        internal static bool DiamondDustCandidate(float localHour, bool clear, bool alreadyActive, out string report)
        {
            Sample s = Evaluate(CapeMercySeason.DayOfYear, CapeMercySeason.YearLength, localHour);
            float temperatureLimit = alreadyActive ? -15f : -18f;
            float windLimit = alreadyActive ? 3.5f : 3f;
            bool cold = s.TemperatureC <= temperatureLimit;
            bool calm = s.HarborWindMs <= windLimit;
            bool morning = localHour >= 4f && localHour < 11f;
            bool result = cold && calm && clear && morning;
            report = "experimental diamond dust " + (result ? "candidate YES" : "candidate NO")
                + " (" + (alreadyActive ? "OFF" : "ON") + " thresholds: model T " + F(s.TemperatureC) + " C "
                + (cold ? "<=" : ">") + " " + F(temperatureLimit) + "; harbor wind "
                + F(s.HarborWindMs) + " m/s " + (calm ? "<=" : ">") + " " + F(windLimit) + "; clear sky " + clear
                + "; hour " + F(localHour) + " " + (morning ? "in" : "outside") + " [4,11))";
            return result;
        }

        internal static string DiamondDustReport(float localHour, bool clear, bool active)
        {
            string report;
            bool candidate = DiamondDustCandidate(localHour, clear, active, out report);
            return report + "; weather flag " + (active ? "ACTIVE" : "inactive")
                + (candidate && !active ? " (waiting for particle strength to rise)" : "");
        }

        internal static void BindConfig()
        {
            CfgToggleKey = Dev.File.Bind("WeatherExperiment", "WindTestToggleKey", KeyCode.F5,
                "For testing only: toggle experimental Gjoa Haven wind inside Cape Mercy. Off by default each launch; game weather is unchanged.");
        }

        internal static void Tick()
        {
            if (CfgToggleKey == null || CfgToggleKey.Value == KeyCode.None || !GameState.playing
                || !Input.GetKeyDown(CfgToggleKey.Value)) return;
            _windTestOn = !_windTestOn;
            _wasApplied = false;
            string message = "Cape Mercy experimental wind " + (_windTestOn ? "ON" : "OFF")
                + " (weather unchanged; press " + CfgToggleKey.Value + " to toggle).";
            if (NotificationUi.instance != null) NotificationUi.instance.ShowNotification(message, 4f);
            Plugin.Note(message);
        }

        internal struct Sample
        {
            internal float TemperatureC;
            internal float ExposedWindMs;
            internal float HarborWindMs;
            internal float DirectionDeg;
            internal bool NortheastMode;
            internal float ShelterFactor;
            internal int ExposedBeaufort;
            internal int HarborBeaufort;
            internal string Potential;
        }

        internal static Sample Evaluate(float dayOfYear, int yearLength, float localHour)
        {
            int year = Mathf.Max(1, yearLength);
            float day = Mathf.Repeat(dayOfYear, year);
            float monthPos = day / year * 12f - 0.5f;
            float mean = Interpolate(MeanC, monthPos);
            float max = Interpolate(MaxC, monthPos);
            float min = Interpolate(MinC, monthPos);
            float windMean = Interpolate(WindMs, monthPos);

            // Monthly normal max/min bound the diurnal excursion. Polar-day/night damping avoids an Earth-like large daily swing.
            float halfRange = Mathf.Max(0f, (max - min) * 0.5f);
            float lightFactor = Mathf.Lerp(0.35f, 0.75f, Mathf.Clamp01(Mathf.Abs(Mathf.Cos((day / year - 0.5f) * 2f * Mathf.PI))));
            float daily = halfRange * lightFactor * 0.35f
                * Mathf.Cos((Mathf.Repeat(localHour, 24f) - 15f) / 24f * 2f * Mathf.PI);

            float front = InterpolateNoise(day / FrontDays, 1103) * Mathf.Lerp(0.55f, 0.9f, Mathf.InverseLerp(-35f, 10f, mean));
            float temperature = mean + daily + front;

            // The chosen wind regime is stable for several days. Angles are meteorological FROM directions.
            int modeBlock = Mathf.FloorToInt(day / 3.5f);
            float selector = Hash01(modeBlock * 17 + 231);
            bool ne = selector < NeFrequency;
            float withinMode = Hash01(modeBlock * 47 + 113);
            float direction = ne ? Mathf.Lerp(35f, 55f, withinMode) : Mathf.Lerp(225f, 315f, withinMode);

            // Smooth multi-day fronts plus short gust variation, centered on the seasonal mean.
            float windFront = InterpolateNoise(day / 2.2f, 2909) * WindFrontAmplitudeMs;
            float gust = 0.18f * Mathf.Sin((day * 24f + localHour) * 2f * Mathf.PI / 3.2f);
            float exposedWind = Mathf.Clamp(windMean + windFront + gust, MinExposedWindMs, MaxExposedWindMs);
            float shelter = ShelterForDirection(direction, ne);
            float harborWind = exposedWind * shelter;

            return new Sample
            {
                TemperatureC = temperature,
                ExposedWindMs = exposedWind,
                HarborWindMs = harborWind,
                DirectionDeg = direction,
                NortheastMode = ne,
                ShelterFactor = shelter,
                ExposedBeaufort = Beaufort(exposedWind),
                HarborBeaufort = Beaufort(harborWind),
                Potential = PotentialName(temperature, harborWind)
            };
        }

        internal static string Describe(float dayOfYear, int yearLength, float localHour)
        {
            Sample s = Evaluate(dayOfYear, yearLength, localHour);
            return "EXPERIMENT ONLY: Gjoa Haven T " + F(s.TemperatureC) + " C; exposed wind " + F(s.ExposedWindMs)
                + " m/s Bft" + s.ExposedBeaufort + "; harbor estimate " + F(s.HarborWindMs) + " m/s Bft" + s.HarborBeaufort
                + " (shelter x" + F(s.ShelterFactor) + "); from " + DirectionName(s.DirectionDeg) + " "
                + F(s.DirectionDeg) + " deg; " + s.Potential + "; day " + F(Mathf.Repeat(dayOfYear, Mathf.Max(1, yearLength)))
                + "/" + Mathf.Max(1, yearLength) + "; wind test " + (_windTestOn ? "ON" : "OFF")
                + (_wasApplied ? ", applied game wind " + F(_lastGameWind) + " units (shelter x" + F(_lastShelter)
                    + " at " + F(_lastDistance) + " m, vector " + F(_lastVector.x) + "," + F(_lastVector.z) + ")" : ", no wind override active")
                + (WindTestOn ? "; " + DiamondDustReport(localHour,
                    CapeMercyWeather.ClearSky,
                    CapeMercyWeather.Now.HasFlag(CapeMercyWeather.Situation.DiamondDust)) : "")
                + ". Game rain/fog/weather sets unchanged.";
        }

        private static void ApplyWind(Wind wind)
        {
            if (!_windTestOn || !GameState.playing) { _wasApplied = false; return; }
            try
            {
                Vector3 centre; float radius;
                if (!CapeMercyEnv.RegionCircle(out centre, out radius)) { _wasApplied = false; return; }
                if (_player == null)
                {
                    GameObject go = GameObject.FindWithTag("Player");
                    if (go != null) _player = go.transform;
                }
                if (_player == null) { _wasApplied = false; return; }
                Vector3 delta = _player.position - centre; delta.y = 0f;
                float distance = delta.magnitude;
                if (distance >= radius) { _wasApplied = false; return; }

                float hour = Sun.sun != null ? Sun.sun.localTime : 12f;
                Sample s = Evaluate(CapeMercySeason.DayOfYear, CapeMercySeason.YearLength, hour);
                float shelterBlend = Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(FullyShelteredRadiusM, Mathf.Min(ExposedWindRadiusM, radius), distance));
                float factor = Mathf.Lerp(s.ShelterFactor, 1f, shelterBlend);
                float speed = s.ExposedWindMs * factor * GameWindUnitsPerMetrePerSecond;
                float radians = s.DirectionDeg * Mathf.Deg2Rad;
                Vector3 vector = new Vector3(-Mathf.Sin(radians), 0f, -Mathf.Cos(radians)) * speed;

                Wind.currentWind = vector;
                if (_fMagnitude == null) _fMagnitude = typeof(Wind).GetField("outCurrentMagnitude", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fBaseWind == null) _fBaseWind = typeof(Wind).GetField("outCurrentBaseWind", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fRotation == null) _fRotation = typeof(Wind).GetField("windRotation", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fMagnitude != null) _fMagnitude.SetValue(wind, vector.magnitude);
                if (_fBaseWind != null) _fBaseWind.SetValue(wind, vector);
                if (_fRotation != null && vector.sqrMagnitude > 0.0001f)
                    _fRotation.SetValue(null, Quaternion.LookRotation(vector.normalized, Vector3.up));
                _lastGameWind = vector.magnitude; _lastVector = vector; _lastShelter = factor; _lastDistance = distance; _wasApplied = true;
            }
            catch (Exception e)
            {
                _wasApplied = false;
                Plugin.NoteOnce("ERROR in experimental local wind: " + e.Message);
            }
        }

        [HarmonyPatch(typeof(Wind), "Update")]
        private static class ExperimentalWindPatch
        {
            [HarmonyPostfix, HarmonyPriority(Priority.Last)]
            private static void Postfix(Wind __instance) { ApplyWind(__instance); }
        }

        private static string PotentialName(float t, float wind)
        {
            if (t <= -18f && wind <= 3f) return "diamond-dust wind/temperature window (sky not modeled)";
            if (t <= -12f && wind <= 5f) return "sea-smoke wind/temperature window (open water required)";
            if (t < -2f && wind >= 7.5f) return "blowing-snow wind/temperature window";
            return "no wind-temperature window";
        }

        private static float ShelterForDirection(float direction, bool ne)
        {
            if (ne) return WindShelterNe;
            float alongBay = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(225f, 315f, direction));
            return Mathf.Lerp(WindShelterSw, WindShelterNw, alongBay);
        }

        private static float Interpolate(float[] values, float monthPos)
        {
            int i = Mathf.FloorToInt(monthPos);
            float t = monthPos - i;
            float a = values[Mod(i, 12)], b = values[Mod(i + 1, 12)];
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(a, b, t);
        }

        private static float InterpolateNoise(float x, int salt)
        {
            int i = Mathf.FloorToInt(x);
            float t = x - i;
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(Hash01(i * 92821 + salt) * 2f - 1f, Hash01((i + 1) * 92821 + salt) * 2f - 1f, t);
        }

        private static int Beaufort(float ms)
        {
            if (ms < 0.3f) return 0;
            if (ms < 1.6f) return 1;
            if (ms < 3.4f) return 2;
            if (ms < 5.5f) return 3;
            if (ms < 8f) return 4;
            if (ms < 10.8f) return 5;
            if (ms < 13.9f) return 6;
            if (ms < 17.2f) return 7;
            if (ms < 20.8f) return 8;
            if (ms < 24.5f) return 9;
            if (ms < 28.5f) return 10;
            if (ms < 32.7f) return 11;
            return 12;
        }

        private static string DirectionName(float deg)
        {
            if (deg >= 22.5f && deg < 67.5f) return "NE";
            if (deg >= 225f && deg < 247.5f) return "SW";
            if (deg >= 247.5f && deg < 292.5f) return "W";
            return "NW";
        }

        private static int Mod(int value, int modulus) { int r = value % modulus; return r < 0 ? r + modulus : r; }
        private static string F(float value) { return value.ToString("0.0", CultureInfo.InvariantCulture); }
        private static float Hash01(int value)
        {
            unchecked
            {
                uint x = (uint)value;
                x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16;
                return (x & 0x00ffffff) / 16777215f;
            }
        }
    }
}
