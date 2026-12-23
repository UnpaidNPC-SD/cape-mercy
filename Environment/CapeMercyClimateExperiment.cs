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
    /// It is reported by F7/F8. F5 applies its wind, daily cloud states, and cloud-linked precipitation visuals inside Cape Mercy.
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
        // Gjoa Haven monthly climate normals / climatologies. Rain in mm, snowfall in cm, wet days are days/month.
        // Cloud values are the share of days classified mostly cloudy or overcast (WeatherSpark, airport climatology).
        private static readonly float[] RainMm = { 0f, 0f, 0f, 0f, 2.54f, 17.78f, 27.94f, 30.48f, 20.32f, 2.54f, 0f, 0f };
        private static readonly float[] SnowCm = { 1.27f, 1.27f, 5.08f, 5.08f, 10.16f, 2.54f, 0f, 0f, 2.54f, 11.43f, 5.08f, 2.54f };
        private static readonly float[] WetDays = { 0.7f, 0.5f, 1.1f, 1.5f, 2.4f, 4.2f, 5.4f, 5.8f, 4.8f, 3.2f, 1.3f, 1.1f };
        private static readonly float[] CloudyPct = { 99f, 99f, 98f, 88f, 70f, 62f, 65f, 66f, 69f, 81f, 94f, 97f };

        private const float NeFrequency = 0.15f;          // provisional, user requested NE as a secondary mode
        private const float FrontDays = 4.5f;
        private const float WindModeDays = 3.5f;         // one wind regime
        private const float WindTurnDays = 0.35f;        // the turn into the next one: ~8 game hours, ~17 real minutes
        // The game's rainDensity scale (its own rain weather: 5, storm: 10); our intensity is 0..1.
        private const float RainDensityFull = 6f, RainDensityStorm = 10f;
        private const float WindShelterSw = 0.68f;       // more sheltered cross-bay flow
        private const float WindShelterNw = 0.80f;       // more exposed, aligned with the north-facing bay mouth
        private const float WindShelterNe = 0.82f;       // secondary flow entering from the bay mouth
        private const float GameWindUnitsPerMetrePerSecond = 1.94384f; // experimental conversion to knots
        private const float WindFrontAmplitudeMs = 6.1f;
        private const float LightWindMs = 3.3f;          // the bottom of the calmest front
        private const float MinExposedWindMs = 2.7f;
        private const float WindSwellMs = 0.6f;          // freshening and easing within hours
        // Gusts and small shifts in real time (seconds); only the wind itself has them, the weather situations use the steady wind.
        private const float GustShortS = 9f, GustLongS = 70f, GustShort = 0.35f, GustLong = 0.2f, GustTurnDeg = 8f;
        private const float SpellShiftDays = 11.5f / 24f; // a day's weather begins up to 11.5 h before / after midnight (under 12, or two starts could cross)
        private const float SpellRampDays = 1f / 24f;    // and blends with its neighbour's over +- 1 h
        private const float MaxExposedWindMs = 12f;
        private const float FullyShelteredRadiusM = 400f;
        private const float ExposedWindRadiusM = 600f;
        private const float CloudStatePersistence = 0.35f;
        private const float PrecipitationPersistence = 0.12f;
        // Design choice (user: much more snow): in the cold months at least this share of the days has precipitation,
        // far above the real Gjoa Haven wet-day count. A falling-snow day is never weaker than the visual floor below.
        private const float ColdWetDayShare = 0.5f;
        private const float ColdMonthMeanC = -1f;
        private const float MinSnowIntensity = 0.4f;
        private const float MaxSnowIntensityFloor = 0.9f;
        // The source combines mostly-cloudy and overcast days. This provisional split gives the visual model a distinct
        // fully-overcast state (density 1.00); it is not an observed Gjoa Haven overcast frequency.
        private const float OvercastShareWithinCloudyDays = 0.40f;

        private static ConfigEntry<KeyCode> CfgToggleKey;
        private static ConfigEntry<bool> CfgModel;
        // A wandering storm of the game that reaches the player inside the region turns into a blizzard (rain when warm):
        // overcast, strong wind, heavy precipitation. 0 = none .. 1 = fully inside its rain / storm zone.
        private const float StormWindMs = 12f;          // open wind in a full storm (about 23 game units; behind the SW shelter still over the whiteout's 15)
        private const float StormRampSeconds = 60f;
        private static float _storm;
        private static bool _windTestOn;
        private static bool _cloudTestOn;
        private static float _modeledCloudDensity;
        private static float _lastAppliedCloudDensity = -1f;
        private static Transform _player;
        private static FieldInfo _fMagnitude, _fBaseWind, _fRotation, _fCloudParticles;
        private static float _lastShelter = 1f, _lastGameWind, _lastDistance, _lastVillageDistance;
        // middle of the sheltered zone: metres east / north of the island's centre (the mean of the village houses)
        private static ConfigEntry<float> CfgVillageX, CfgVillageZ;
        private static Vector3 _lastVector;
        private static bool _wasApplied;

        internal static bool WindTestOn { get { return _windTestOn; } }

        // ------------------------------------------------------------ this save's own weather
        // One random number per save, kept in the save's notes: every save and every year has its own weather, a reload the same one.
        private const string SeedKey = "CapeMercy.WeatherSeed";
        private static int _seed;
        private static object _seedOwner;

        private static void SeedTick()
        {
            if (GameState.currentlyLoading || GameState.modData == null || ReferenceEquals(_seedOwner, GameState.modData)) return;
            _seedOwner = GameState.modData;
            string v; int seed = 0;
            bool known = GameState.modData.TryGetValue(SeedKey, out v)
                && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed);
            if (!known)
            {
                seed = new System.Random().Next(1, int.MaxValue);
                GameState.modData[SeedKey] = seed.ToString(CultureInfo.InvariantCulture);
            }
            _seed = seed;
            _cDay = float.NaN;
            Plugin.Note("Climate model: weather seed " + seed + (known ? " (from the save)" : " (new, stored with the next save)"));
        }

        /// <summary>Experimental diamond-dust gate: model temperature and harbor wind, with real clear-sky and dawn gates.</summary>
        internal static bool DiamondDustCandidate(float localHour, bool clear, bool alreadyActive, out string report)
        {
            Sample s = Evaluate(CapeMercySeason.AbsDay, CapeMercySeason.YearLength, localHour);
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
            CfgVillageX = Dev.File.Bind("Weather", "VillageShelterX", -103f, "Middle of the wind shelter (the village): metres east of the island's centre.");
            CfgVillageZ = Dev.File.Bind("Weather", "VillageShelterZ", 121f, "Middle of the wind shelter (the village): metres north of the island's centre.");
            CfgModel = Dev.User.Bind("Weather", "ClimateModel", true,
                "Gjoa Haven climate model inside Cape Mercy: local wind, seasonal clouds, daily cloud states and cloud-linked precipitation. Takes effect at once.");
            CfgToggleKey = Dev.User.Bind("Weather", "ClimateModelKey", KeyCode.F5,
                "Key that switches the climate model on and off in the game (the switch is saved in ClimateModel). None = no key.");
        }

        internal static void Tick()
        {
            if (!GameState.playing)
            {
                if (_windTestOn || _cloudTestOn) SetWeatherTest(false, false);
                _modeledCloudDensity = 0f;
                _storm = 0f;
                _nextCover = 0f; _gateOpen = false; SkyGrey = 0f;
                return;
            }
            SeedTick();
            bool keyPressed = CfgToggleKey != null && CfgToggleKey.Value != KeyCode.None && Dev.KeyDown(CfgToggleKey.Value);
            if (keyPressed && CfgModel != null) CfgModel.Value = !CfgModel.Value;
            // The cfg value (default ON) is the single switch: the key and the Configuration Manager both change it.
            bool want = CfgModel == null || CfgModel.Value;
            if (want != _windTestOn || want != _cloudTestOn) SetWeatherTest(want, keyPressed);

            float stormTarget = _windTestOn && CapeMercyEnv.PlayerInside() ? GameStormStrength() : 0f;
            _storm = Mathf.MoveTowards(_storm, stormTarget, Mathf.Max(0f, Time.deltaTime) / StormRampSeconds);

            float targetCloudDensity = 0f;
            if (_cloudTestOn && CapeMercyEnv.PlayerInside())
            {
                targetCloudDensity = Live().CloudDensity;
            }
            _modeledCloudDensity = Mathf.Lerp(_modeledCloudDensity, targetCloudDensity,
                1f - Mathf.Exp(-Mathf.Max(0f, Time.deltaTime) / 30f));
            if (Mathf.Abs(_modeledCloudDensity - targetCloudDensity) < 0.002f) _modeledCloudDensity = targetCloudDensity;
            CloudGateTick();
        }

        // ------------------------------------------------------------ precipitation needs real clouds
        // cloudDensity is only a birth rate: after an aurora night, a loaded game or the way into the region the sky needs about
        // 2 minutes to fill. So the modelled snow / rain follows the cover MEASURED from the living clouds (CloudMeter): none under
        // CoverStart, full strength from CoverFull. The sky greys earlier than it snows (GreyStart), like a coming front.
        private const float CoverStart = 0.60f, CoverStop = 0.52f, CoverFull = 0.90f, GreyStart = 0.25f;
        private const float DryGreyStart = 0.45f, DryGreyOvercast = 0.55f, DryGreyCloudy = 0.30f;
        private const float MeasureEveryS = 1.5f, CoverEaseS = 8f, SnowingEaseS = 90f, GreyEaseS = 25f;
        private static float _cover, _coverRaw, _nextCover;
        private static float _gateCover;   // _cover, or the wandering storm's own cloud deck: CloudMeter sees only the game's two sky layers
        private static bool _gateOpen;

        /// <summary>0..1, eased: how grey the precipitation clouds make the sky and the light (SnowSky).</summary>
        internal static float SkyGrey { get; private set; }

        private static void CloudGateTick()
        {
            if (!_cloudTestOn || !CapeMercyEnv.PlayerInside()) { _cover = 0f; _coverRaw = 0f; _nextCover = 0f; _gateCover = 0f; _gateOpen = false; SkyGrey = 0f; return; }
            if (Time.unscaledTime >= _nextCover)
            {
                bool first = _nextCover <= 0f;
                _nextCover = Time.unscaledTime + MeasureEveryS;
                try { _coverRaw = CloudMeter.Sample(); }
                catch (Exception e) { _coverRaw = float.NaN; Plugin.NoteOnce("ERROR measuring the clouds: " + e); }
                if (float.IsNaN(_coverRaw)) _coverRaw = Mathf.Clamp01(_modeledCloudDensity);   // cannot measure: trust the model
                if (first) _cover = _coverRaw;
                try { CloudRevive.Check(); }
                catch (Exception e) { Plugin.NoteOnce("ERROR waking the clouds: " + e); }
            }
            float dt = Mathf.Max(0f, Time.deltaTime);
            _cover = Mathf.Lerp(_cover, _coverRaw, 1f - Mathf.Exp(-dt / (_gateOpen ? SnowingEaseS : CoverEaseS)));   // while it snows, follow slowly: no quick waves
            _gateCover = Mathf.Max(_cover, _storm * (1f - CapeMercyAurora.ClearSky));
            _gateOpen = _gateCover >= (_gateOpen ? CoverStop : CoverStart);
            CapeMercyWeather.Precip phase; float full;
            float grey;
            if (ModeledPrecipitation(out phase, out full) && phase != CapeMercyWeather.Precip.None)
                grey = Mathf.InverseLerp(GreyStart, CoverFull, _cover) * Mathf.Lerp(0.6f, 1f, full);
            else
            {
                // dry but cloudy: the game's palette stays "clear", so grey it too, weaker than under falling snow
                Sample s = Live();
                grey = s.CloudyDay ? Mathf.InverseLerp(DryGreyStart, CoverFull, _cover) * (s.OvercastDay ? DryGreyOvercast : DryGreyCloudy) : 0f;
            }
            grey *= 1f - CapeMercyAurora.ClearSky;
            SkyGrey = Mathf.MoveTowards(SkyGrey, grey, dt / GreyEaseS);
        }

        internal static string GateReport()
        {
            CapeMercyWeather.Precip phase; float full;
            ModeledPrecipitation(out phase, out full);
            return "model wants " + phase + " " + full.ToString("0.00", CultureInfo.InvariantCulture) + ", cover " + _cover.ToString("0.00", CultureInfo.InvariantCulture)
                + ", with the storm deck " + _gateCover.ToString("0.00", CultureInfo.InvariantCulture)
                + " -> gate " + (_gateOpen ? "open x" + GateFactor().ToString("0.00", CultureInfo.InvariantCulture) : "CLOSED") + ", sky grey " + SkyGrey.ToString("0.00", CultureInfo.InvariantCulture)
                + ", stars hidden " + StarVeil.Hidden.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static float GateFactor() { return _gateOpen ? Mathf.Lerp(0.15f, 1f, Mathf.InverseLerp(CoverStart, CoverFull, _gateCover)) : 0f; }

        /// <summary>The modelled precipitation as it may fall now: scaled by the real cloud cover, None while the sky is too clear.</summary>
        internal static bool TryGetPrecipitation(out CapeMercyWeather.Precip phase, out float intensity)
        {
            if (!ModeledPrecipitation(out phase, out intensity)) return false;
            intensity *= GateFactor();
            if (intensity <= 0f) { phase = CapeMercyWeather.Precip.None; intensity = 0f; }
            return true;
        }

        private static void SetWeatherTest(bool on, bool notify)
        {
            if (_windTestOn == on && _cloudTestOn == on) return;
            _windTestOn = on;
            _cloudTestOn = on;
            _wasApplied = false;
            string key = CfgToggleKey != null ? CfgToggleKey.Value.ToString() : "F5";
            string message = "Cape Mercy climate model " + (on ? "ON" : "OFF")
                + (on ? " (modeled wind + daily cloud states and cloud-linked precipitation)" : " (game weather values restored)")
                + "; press " + key + " to toggle.";
            if (notify && NotificationUi.instance != null) NotificationUi.instance.ShowNotification(message, 4f);
            Plugin.Note(message);
        }

        /// <summary>What the model wants to fall (before the cloud cover is asked); collector/gameplay integration is intentionally not included.</summary>
        private static bool ModeledPrecipitation(out CapeMercyWeather.Precip phase, out float intensity)
        {
            phase = CapeMercyWeather.Precip.None;
            intensity = 0f;
            if (!_cloudTestOn || !GameState.playing || !CapeMercyEnv.PlayerInside()) return false;
            Sample s = Live();
            if (!s.PrecipitationDay) return true;
            phase = CapeMercyWeather.PhaseFor(s.TemperatureC);   // the same snow / sleet / rain rule as the local weather model
            // Approximate liquid equivalent: 1 cm of fresh Arctic snow ~= 1 mm water. Normalize to a visual 0..1 intensity.
            intensity = Mathf.Clamp01((s.ExpectedRainMmToday + s.ExpectedSnowCmToday) / 8f);
            if (phase != CapeMercyWeather.Precip.Rain)   // each snow day has its own strength, light to heavy
                intensity = Mathf.Max(intensity, s.SnowStrength);
            intensity = Mathf.Max(intensity, s.Storm);
            return true;
        }

        [HarmonyPatch(typeof(Weather), "ApplyParticles")]
        private static class ClimateCloudEmissionPatch
        {
            [HarmonyPrefix, HarmonyPriority(Priority.Last)]
            private static void Prefix(Weather __instance)
            {
                try { Emission(__instance); }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the climate's clouds: " + e); }
            }

            private static void Emission(Weather __instance)
            {
                if (!_cloudTestOn || !GameState.playing || !CapeMercyEnv.PlayerInside() || __instance == null) return;
                if (_fCloudParticles == null)
                    _fCloudParticles = typeof(Weather).GetField("finalParticles", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fCloudParticles == null) return;
                WeatherParticlesSettings p = _fCloudParticles.GetValue(__instance) as WeatherParticlesSettings;
                if (p == null) return;
                p.cloudDensity = _modeledCloudDensity;
                _lastAppliedCloudDensity = p.cloudDensity;
                CapeMercyWeather.Precip phase;
                float intensity;
                if (TryGetPrecipitation(out phase, out intensity))
                    p.rainDensity = phase == CapeMercyWeather.Precip.Rain ? intensity * Mathf.Lerp(RainDensityFull, RainDensityStorm, _storm) : 0f;
                SnowSky.TintClouds(p);
                CapeMercyAurora.ApplyClearSky(p);   // an aurora event clears the local sky (same result in either prefix order)
                _fCloudParticles.SetValue(__instance, p);
            }
        }

        internal struct Sample
        {
            internal float TemperatureC;
            internal float Storm;
            internal float ExposedWindMs;
            internal float HarborWindMs;
            internal float CloudyDayPct;
            internal float CloudDensity;
            internal bool CloudyDay;
            internal bool OvercastDay;
            internal float RainMmPerMonth;
            internal float SnowCmPerMonth;
            internal float WetDaysPerMonth;
            internal bool PrecipitationDay;
            internal float SnowStrength;
            internal float ExpectedRainMmToday;
            internal float ExpectedSnowCmToday;
            internal float DirectionDeg;
            internal bool NortheastMode;
            internal float ShelterFactor;
            internal int ExposedBeaufort;
            internal int HarborBeaufort;
            internal string Potential;
        }

        // One shared sample: every consumer (wind each frame, cloud/precipitation each frame, the weather situations each second)
        // reads the same result, recomputed only when the day/hour moved noticeably.
        private static Sample _cached; private static float _cDay = float.NaN, _cHour; private static int _cYear;

        internal static Sample Evaluate(float absDay, int yearLength, float localHour)
        {
            if (_cYear == yearLength && Mathf.Abs(absDay - _cDay) < 0.01f && Mathf.Abs(localHour - _cHour) < 0.05f) return _cached;
            _cached = EvaluateRaw(absDay, yearLength, localHour);
            _cDay = absDay; _cHour = localHour; _cYear = yearLength;
            return _cached;
        }

        /// <summary>The modelled local conditions while F5 is on and the player is inside the region; false otherwise.</summary>
        internal static bool TryGetLocal(out Sample s)
        {
            s = default(Sample);
            if (!_windTestOn || !GameState.playing || !CapeMercyEnv.PlayerInside()) return false;
            s = Live();
            return true;
        }

        /// <summary>The modelled sample of this moment, with the game's wandering storm added on top.</summary>
        private static Sample Live()
        {
            Sample s = Evaluate(CapeMercySeason.AbsDay, CapeMercySeason.YearLength, Sun.sun != null ? Sun.sun.localTime : 12f);
            float k = _storm;
            if (k <= 0f) return s;
            s.Storm = k;
            s.CloudyDay = true;
            s.CloudDensity = Mathf.Lerp(s.CloudDensity, 1f, k);
            if (k >= 0.3f) s.PrecipitationDay = true;
            if (k >= 0.5f) s.OvercastDay = true;
            s.ExposedWindMs = Mathf.Lerp(s.ExposedWindMs, Mathf.Max(s.ExposedWindMs, StormWindMs), k);
            s.HarborWindMs = s.ExposedWindMs * s.ShelterFactor;
            return s;
        }

        /// <summary>0..1: the wandering storm over the player inside the region (eased with the F5 model on, raw without it).</summary>
        internal static float StormNow
        {
            get { return !CapeMercyEnv.PlayerInside() ? 0f : _windTestOn ? _storm : GameStormStrength(); }
        }

        // The game's own state from its nearest wandering storm: "clear" / "cloudy" / "rain" / "storm" + blend inside the zone.
        private static float GameStormStrength()
        {
            WeatherStorms ws = WeatherStorms.instance;
            if (ws == null) return 0f;
            if (ws.outCurrentWeather == "storm") return 1f;
            return ws.outCurrentWeather == "rain" ? Mathf.Clamp01(ws.outCurrentLerp) : 0f;
        }

        private static Sample EvaluateRaw(float absDay, int yearLength, float localHour)
        {
            int year = Mathf.Max(1, yearLength);
            float day = Mathf.Repeat(absDay, year);   // the season; everything random uses absDay, so no two years are alike
            float monthPos = day / year * 12f - 0.5f;
            float mean = Interpolate(MeanC, monthPos);
            float max = Interpolate(MaxC, monthPos);
            float min = Interpolate(MinC, monthPos);
            float windMean = Interpolate(WindMs, monthPos);
            float rainMonth = Interpolate(RainMm, monthPos);
            float snowMonth = Interpolate(SnowCm, monthPos);
            float wetDaysMonth = Interpolate(WetDays, monthPos);
            float cloudyDayShare = Mathf.Clamp(Interpolate(CloudyPct, monthPos), 0f, 100f);

            // Monthly normal max/min bound the diurnal excursion. Polar-day/night damping avoids an Earth-like large daily swing.
            float halfRange = Mathf.Max(0f, (max - min) * 0.5f);
            float lightFactor = Mathf.Lerp(0.35f, 0.75f, Mathf.Clamp01(Mathf.Abs(Mathf.Cos((day / year - 0.5f) * 2f * Mathf.PI))));
            float daily = halfRange * lightFactor * 0.35f
                * Mathf.Cos((Mathf.Repeat(localHour, 24f) - 15f) / 24f * 2f * Mathf.PI);

            float front = InterpolateNoise(absDay / FrontDays, 1103) * Mathf.Lerp(0.55f, 0.9f, Mathf.InverseLerp(-35f, 10f, mean));
            float temperature = mean + daily + front;

            // The chosen wind regime is stable for several days. Angles are meteorological FROM directions.
            int modeBlock = Mathf.FloorToInt(absDay / WindModeDays);
            bool ne;
            float direction = ModeDirection(modeBlock, out ne);
            float shelter = ShelterForDirection(direction, ne);
            // The wind turns to the new regime over WindTurnDays, never at once (the wandering storms drift with it too).
            float turn = Mathf.SmoothStep(0f, 1f, (absDay - modeBlock * WindModeDays) / WindTurnDays);
            if (turn < 1f)
            {
                bool neBefore;
                float from = ModeDirection(modeBlock - 1, out neBefore);
                shelter = Mathf.Lerp(ShelterForDirection(from, neBefore), shelter, turn);
                direction = Mathf.Repeat(from + Mathf.DeltaAngle(from, direction) * turn, 360f);
            }

            // Smooth multi-day fronts around the seasonal mean: up by WindFrontAmplitudeMs, down only to a light wind (a symmetric
            // front pressed a third of the days flat onto the lower limit). The gusts of seconds are added in ApplyWind.
            float windNoise = InterpolateNoise(absDay / 2.2f, 2909);
            float windFront = windNoise * (windNoise > 0f ? WindFrontAmplitudeMs : Mathf.Max(0f, windMean - LightWindMs));
            float swell = InterpolateNoise(absDay * 24f / 1.5f, 6211) * WindSwellMs;
            float exposedWind = Mathf.Clamp(windMean + windFront + swell, MinExposedWindMs, MaxExposedWindMs);
            float harborWind = exposedWind * shelter;
            // CloudyPct is the frequency of cloudy/overcast DAYS, not cloud cover. Build a deterministic,
            // mildly persistent daily sequence, then derive cloud cover and precipitation from that state.
            // The change from one day's weather to the next is not at midnight but up to 11.5 h earlier or later (SpellStart), sky and
            // precipitation together; within an hour of it the precipitation of the two days blends.
            int dayIndex = Mathf.FloorToInt(absDay);
            if (absDay < SpellStart(dayIndex)) dayIndex--;
            else if (absDay >= SpellStart(dayIndex + 1)) dayIndex++;
            bool cloudyDay, overcastDay, wetDay;
            DayState(dayIndex, year, out cloudyDay, out overcastDay, out wetDay);
            float cloudDensity = CloudDensityForDay(dayIndex, absDay, cloudyDay, overcastDay);
            float wet = wetDay ? 1f : 0f, snowStrength = SnowDayStrength(dayIndex, wetDay);
            float sinceStart = absDay - SpellStart(dayIndex), toEnd = SpellStart(dayIndex + 1) - absDay;
            float toEdge = Mathf.Min(sinceStart, toEnd);
            if (toEdge < SpellRampDays)
            {
                int other = sinceStart < toEnd ? dayIndex - 1 : dayIndex + 1;
                bool c, o, otherWet;
                DayState(other, year, out c, out o, out otherWet);
                float own = Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * toEdge / SpellRampDays);
                wet = Mathf.Lerp(otherWet ? 1f : 0f, wet, own);
                snowStrength = Mathf.Lerp(SnowDayStrength(other, otherWet), snowStrength, own);
            }
            bool precipDay = wet > 0.02f;

            // Cape Mercy compresses a 365-day climatological year into its configured game year. Monthly wet-day
            // counts stay real-day counts (the daily state above uses their share of a real month); daily rain/snow
            // totals divide the corresponding normals by them.
            // Keep the observed monthly rain and snowfall normals separate; both may occur in shoulder-season wet periods.
            float dailyRain = wet * rainMonth / Mathf.Max(0.1f, wetDaysMonth);
            float dailySnow = wet * snowMonth / Mathf.Max(0.1f, wetDaysMonth);

            return new Sample
            {
                TemperatureC = temperature,
                ExposedWindMs = exposedWind,
                HarborWindMs = harborWind,
                CloudyDayPct = cloudyDayShare,
                CloudDensity = cloudDensity,
                CloudyDay = cloudyDay,
                OvercastDay = overcastDay,
                RainMmPerMonth = rainMonth,
                SnowCmPerMonth = snowMonth,
                WetDaysPerMonth = wetDaysMonth,
                PrecipitationDay = precipDay,
                SnowStrength = snowStrength,
                ExpectedRainMmToday = dailyRain,
                ExpectedSnowCmToday = dailySnow,
                DirectionDeg = direction,
                NortheastMode = ne,
                ShelterFactor = shelter,
                ExposedBeaufort = Beaufort(exposedWind),
                HarborBeaufort = Beaufort(harborWind),
                Potential = PotentialName(temperature, harborWind)
            };
        }

        // The daily states of one game year. Two are kept (even / odd year), because a spell may reach over the year's end.
        private sealed class YearStates { internal int Year, Index, Seed; internal bool[] Cloudy, Overcast, Wet; }
        private static readonly YearStates[] _years = new YearStates[2];

        /// <summary>Everything random in the model hangs on the absolute day and on this save's own seed.</summary>
        private static float SeedHash(int value) { unchecked { return Hash01(value + _seed); } }

        private static void DayState(int absDay, int year, out bool cloudy, out bool overcast, out bool wet)
        {
            int index = Mathf.FloorToInt(absDay / (float)year);
            int day = Mod(absDay, year);
            int slot = Mod(index, 2);
            YearStates y = _years[slot];
            if (y == null || y.Year != year || y.Index != index || y.Seed != _seed)
                _years[slot] = y = BuildYear(year, index);
            cloudy = y.Cloudy[day]; overcast = y.Overcast[day]; wet = y.Wet[day];
        }

        /// <summary>When the weather of this absolute day begins, in days: up to SpellShiftDays before or after its midnight.</summary>
        private static float SpellStart(int absDay)
        {
            return absDay + (SeedHash(absDay * 6007 + 5531) * 2f - 1f) * SpellShiftDays;
        }

        /// <summary>Strength of a snow day, light to heavy; 0 on a dry day.</summary>
        private static float SnowDayStrength(int absDay, bool wet)
        {
            return wet ? Mathf.Lerp(MinSnowIntensity, MaxSnowIntensityFloor, SeedHash(absDay * 7919 + 977)) : 0f;
        }

        private static YearStates BuildYear(int year, int index)
        {
            var y = new YearStates { Year = year, Index = index, Seed = _seed, Cloudy = new bool[year], Overcast = new bool[year], Wet = new bool[year] };
            bool previousCloudy = false;
            bool previousWet = false;
            // The wet-day table counts REAL days per real month (about 30.4), so the share of wet days is that count over the real
            // month length. (Dividing by the much shorter game month made most days wet.)
            const float realMonthDays = 365f / 12f;

            for (int day = 0; day < year; day++)
            {
                float monthPos = day / (float)year * 12f - 0.5f;
                float cloudyShare = Mathf.Clamp01(Interpolate(CloudyPct, monthPos) / 100f);
                float wetShare = Mathf.Clamp01(Interpolate(WetDays, monthPos) / realMonthDays);
                if (Interpolate(MeanC, monthPos) < ColdMonthMeanC) wetShare = Mathf.Max(wetShare, ColdWetDayShare);

                // A first-order daily state retains cloudy and clear spells while keeping the climatological
                // cloudy-day share as its long-run probability.
                float cloudChance = day == 0 ? cloudyShare : previousCloudy
                    ? cloudyShare + CloudStatePersistence * (1f - cloudyShare)
                    : cloudyShare * (1f - CloudStatePersistence);
                bool cloudy = SeedHash((index * year + day) * 7919 + 7301) < cloudChance;
                bool overcast = cloudy && SeedHash((index * year + day) * 92821 + 7319) < OvercastShareWithinCloudyDays;

                // Preserve the monthly wet-day probability while strongly favouring cloudy days. In months
                // where wet days outnumber cloudy days, the excess wet probability falls on clear days too.
                float wetWhenCloudy;
                float wetWhenClear;
                if (cloudyShare <= 0.001f)
                {
                    wetWhenCloudy = 0f;
                    wetWhenClear = wetShare;
                }
                else if (cloudyShare >= 0.999f)
                {
                    wetWhenCloudy = wetShare;
                    wetWhenClear = 0f;
                }
                else if (wetShare <= cloudyShare)
                {
                    wetWhenCloudy = wetShare / cloudyShare;
                    wetWhenClear = 0f;
                }
                else
                {
                    wetWhenCloudy = 1f;
                    wetWhenClear = (wetShare - cloudyShare) / (1f - cloudyShare);
                }

                float wetChance = cloudy ? wetWhenCloudy : wetWhenClear;
                if (day > 0)
                    wetChance = previousWet
                        ? wetChance + PrecipitationPersistence * (1f - wetChance)
                        : wetChance * (1f - PrecipitationPersistence);
                bool wet = SeedHash((index * year + day) * 7919 + 4441) < wetChance;

                y.Cloudy[day] = cloudy;
                y.Overcast[day] = overcast;
                y.Wet[day] = wet;
                previousCloudy = cloudy;
                previousWet = wet;
            }
            return y;
        }

        private static float CloudDensityForDay(int dayIndex, float absDay, bool cloudy, bool overcast)
        {
            if (overcast) return 1f; // 100% actual cloud cover is 1.00 particle density.

            float variation = SeedHash(dayIndex * 263 + 1327);
            float density = cloudy
                ? Mathf.Lerp(0.68f, 0.88f, variation)
                : Mathf.Lerp(0.04f, 0.32f, variation);
            float withinDayDrift = InterpolateNoise(absDay * 4f, 7319) * 0.05f;
            return Mathf.Clamp01(density + withinDayDrift);
        }

        internal static string Describe(float absDay, int yearLength, float localHour)
        {
            Sample s = Evaluate(absDay, yearLength, localHour);
            return "EXPERIMENT ONLY: Gjoa Haven T " + F(s.TemperatureC) + " C; exposed wind " + F(s.ExposedWindMs)
                + " m/s Bft" + s.ExposedBeaufort + "; harbor estimate " + F(s.HarborWindMs) + " m/s Bft" + s.HarborBeaufort
                + " (shelter x" + F(s.ShelterFactor) + "); from " + DirectionName(s.DirectionDeg) + " "
                + F(s.DirectionDeg) + " deg; " + s.Potential + "; day " + F(Mathf.Repeat(absDay, Mathf.Max(1, yearLength)))
                + "/" + Mathf.Max(1, yearLength) + " (seed " + _seed + ")" + "; cloudy/overcast-day frequency " + F(s.CloudyDayPct) + "%"
                + "; sky " + (s.OvercastDay ? "overcast" : s.CloudyDay ? "cloudy" : "clear")
                + " (modeled cloud density " + F(s.CloudDensity) + ")"
                + "; precip normals " + F(s.RainMmPerMonth) + " mm rain + " + F(s.SnowCmPerMonth) + " cm snow/month"
                + "; " + F(s.WetDaysPerMonth) + " wet days/month; simulated day "
                + (s.PrecipitationDay ? "wet (" + F(s.ExpectedRainMmToday) + " mm rain, " + F(s.ExpectedSnowCmToday) + " cm snow)" : "dry")
                + "; combined test " + (_windTestOn && _cloudTestOn ? "ON (cloud density target "
                    + F(_modeledCloudDensity) + ", applied " + F(_lastAppliedCloudDensity) + ")" : "OFF")
                + (_wasApplied ? ", applied game wind " + F(_lastGameWind) + " units (shelter x" + F(_lastShelter)
                    + ", village " + F(_lastVillageDistance) + " m, centre " + F(_lastDistance) + " m, vector " + F(_lastVector.x) + "," + F(_lastVector.z) + ")" : ", no wind override active")
                + (WindTestOn ? "; " + DiamondDustReport(localHour,
                    CapeMercyWeather.ClearSky,
                    CapeMercyWeather.Now.HasFlag(CapeMercyWeather.Situation.DiamondDust)) : "")
                + ". Cloud and rain visuals are locally overridden only while F5 is on inside Cape Mercy; fog and other regions remain game-controlled.";
        }

        // The game eases Wind.currentWind from its own last value. Left with ours in it, the game's wind became ours too and the fade at
        // the border had nothing to fade into (the jump came at the very edge). So the game gets its own value back before each Update.
        private static Vector3 _gameOwnWind, _written;
        private static bool _haveWritten;

        /// <summary>The wind here without its gusts, in game units (for the weather situations); negative = our wind is not in use.</summary>
        internal static float SteadyWind { get { return _wasApplied ? _steadyWind : -1f; } }
        private static float _steadyWind;

        private static float Gust(float exposedMs)
        {
            float t = Time.time;
            float g = GustShort * (Mathf.PerlinNoise(t / GustShortS, 3.7f) * 2f - 1f) + GustLong * (Mathf.PerlinNoise(t / GustLongS, 11.3f) * 2f - 1f);
            return Mathf.Clamp(1f + g * Mathf.Lerp(0.7f, 1.1f, Mathf.InverseLerp(3f, 11f, exposedMs)), 0.6f, 1.45f);
        }

        private static void ApplyWind(Wind wind)
        {
            _gameOwnWind = Wind.currentWind;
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

                // the shelter is measured from the village, the outer border of our wind from the region's centre
                Vector3 village = centre + new Vector3(CfgVillageX.Value, 0f, CfgVillageZ.Value);
                Vector3 fromVillage = _player.position - village; fromVillage.y = 0f;
                float villageDistance = fromVillage.magnitude;

                Sample s = Live();
                float shelterBlend = Mathf.SmoothStep(0f, 1f,
                    Mathf.InverseLerp(FullyShelteredRadiusM, Mathf.Min(ExposedWindRadiusM, radius), villageDistance));
                float factor = Mathf.Lerp(s.ShelterFactor, 1f, shelterBlend);
                float speed = s.ExposedWindMs * factor * GameWindUnitsPerMetrePerSecond;
                float gust = Gust(s.ExposedWindMs);
                float radians = (s.DirectionDeg + GustTurnDeg * (Mathf.PerlinNoise(Time.time / 40f, 23.9f) * 2f - 1f)) * Mathf.Deg2Rad;
                Vector3 vector = new Vector3(-Mathf.Sin(radians), 0f, -Mathf.Cos(radians)) * speed;

                // Fade our wind out over the last 1 km of the region, so there is no jump at the border: the game's own
                // wind (Wind.currentWind has just been written by Wind.Update) takes over smoothly.
                float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius, Mathf.Max(0f, radius - 1000f), distance));
                _steadyWind = Vector3.Lerp(_gameOwnWind, vector, edge).magnitude;
                vector = Vector3.Lerp(_gameOwnWind, vector * gust, edge);

                Wind.currentWind = vector;
                _written = vector; _haveWritten = true;
                if (_fMagnitude == null) _fMagnitude = typeof(Wind).GetField("outCurrentMagnitude", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fBaseWind == null) _fBaseWind = typeof(Wind).GetField("outCurrentBaseWind", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fRotation == null) _fRotation = typeof(Wind).GetField("windRotation", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fMagnitude != null) _fMagnitude.SetValue(wind, vector.magnitude);
                if (_fBaseWind != null) _fBaseWind.SetValue(wind, vector);
                if (vector.sqrMagnitude > 0.0001f)
                {
                    Quaternion rotation = Quaternion.LookRotation(vector.normalized, Vector3.up);
                    wind.transform.rotation = rotation;     // the game copies windRotation from here
                    if (_fRotation != null) _fRotation.SetValue(null, rotation);
                }
                _lastGameWind = vector.magnitude; _lastVector = vector; _lastShelter = factor; _lastDistance = distance; _lastVillageDistance = villageDistance; _wasApplied = true;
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
            [HarmonyPrefix, HarmonyPriority(Priority.First)]
            private static void Prefix()
            {
                // only if nobody wrote another wind since (a loaded game, ForceNewWind, another mod)
                if (_haveWritten && Wind.currentWind == _written) Wind.currentWind = _gameOwnWind;
                _haveWritten = false;
            }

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

        /// <summary>The settled wind direction (meteorological FROM angle) of one regime block.</summary>
        private static float ModeDirection(int block, out bool ne)
        {
            ne = SeedHash(block * 17 + 231) < NeFrequency;
            float within = SeedHash(block * 47 + 113);
            return ne ? Mathf.Lerp(35f, 55f, within) : Mathf.Lerp(225f, 315f, within);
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
            return Mathf.Lerp(SeedHash(i * 92821 + salt) * 2f - 1f, SeedHash((i + 1) * 92821 + salt) * 2f - 1f, t);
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
