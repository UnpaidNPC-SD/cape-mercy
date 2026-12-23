using System;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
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
        internal enum Situation { None = 0, SeaSmoke = 1, ThawFog = 2, Whiteout = 4, BlowingSnow = 8, DiamondDust = 16, FreezeMist = 32, SummerFog = 64 }

        private static ConfigEntry<bool> CfgOn;
        private static ConfigEntry<float> CfgWinter, CfgSummer, CfgSwing, CfgFrontAmp, CfgFrontDays, CfgSnowBelow, CfgRainAbove, CfgForceT;

        /// <summary>Air temperature at the island, deg C.</summary>
        internal static float TempC { get; private set; } = -10f;
        /// <summary>1 = pure snow, 0 = pure rain (from the temperature; valid even when nothing falls).</summary>
        internal static float SnowFraction { get; private set; } = 1f;
        internal static Precip Falling { get; private set; } = Precip.None;
        internal static Situation Now { get; private set; } = Situation.None;
        internal static bool ClearSky { get { return _state != null && _state.Contains("clear"); } }
        internal static bool Enabled { get { return CfgOn != null && CfgOn.Value; } }
        internal static bool TempForced { get { return _test > 0 || (CfgForceT != null && CfgForceT.Value > -100f); } }

        private static float _seasonal, _daily, _front, _wind, _hour, _rain, _clouds;
        private static string _state = "?";
        private static bool _clearNow;   // the clear sky the situations were decided with (F7)
        private static float _next;
        private static Precip _lastP = Precip.None;
        private static Situation _lastS = Situation.None;
        private static FieldInfo _fParticles;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Weather", "Enabled", true, "Local weather model of Cape Mercy (step 1: report only).");
            CfgWinter = cfg.Bind("Weather", "WinterMeanC", -20f, "Mean air temperature in mid-winter (deg C).");
            CfgSummer = cfg.Bind("Weather", "SummerMeanC", 1f, "Mean air temperature in mid-summer (deg C).");
            CfgSwing = cfg.Bind("Weather", "DailySwingC", 2f, "Day / night swing (+- deg C) on a clear day; x0.25 under rain or storm.");
            CfgFrontAmp = cfg.Bind("Weather", "FrontAmpC", 3f, "Cold snaps / mild spells: +- deg C from passing fronts.");
            CfgFrontDays = cfg.Bind("Weather", "FrontDays", 2.5f, "Typical length of one front in game days (0.5..20).");
            CfgSnowBelow = cfg.Bind("Weather", "SnowBelowC", -1f, "Below this it snows (pure snow).");
            CfgRainAbove = cfg.Bind("Weather", "RainAboveC", 2f, "Above this it rains; between the two: wet snow / sleet.");
            CfgSmoke = cfg.Bind("Weather", "SeaSmokeVisibilityM", 400f, "Visibility in sea smoke (very cold, calm), metres.");
            CfgThaw = cfg.Bind("Weather", "ThawFogVisibilityM", 200f, "Visibility in thaw fog (spring, around 0 C, light wind), metres.");
            CfgMist = cfg.Bind("Weather", "FreezeMistVisibilityM", 500f, "Visibility in the morning mist of the freeze-up (autumn, around 0 C), metres.");
            CfgSummerFog = cfg.Bind("Weather", "SummerFogVisibilityM", 400f, "Visibility in the sea fog of some summer mornings, metres.");
            CfgSnowVis = cfg.Bind("Weather", "HeavySnowVisibilityM", 300f, "Visibility in the heaviest ordinary snowfall, metres (light snow: about twice as far).");
            CfgWhite = cfg.Bind("Weather", "WhiteoutVisibilityM", 20f, "Visibility in a whiteout (snow storm with strong wind), metres.");
            CfgForceT = cfg.Bind("Weather", "ForceTempC", -999f, "For testing: fixed air temperature in deg C (-999 = off, by the model).");
            CfgTestKey = Dev.User.Bind("Weather", "TestKey", KeyCode.F6, SettingsMenu.InDevPanel("Key that steps through fixed weather scenes (sea smoke, thaw fog, freeze-up mist, summer fog, wet snow, sleet, whiteout, blowing snow, diamond dust, aurora peak, off). Shift+key = forced aurora event."));
        }

        // ------------------------------------------------------------ in-game test key (F6): one step = one fixed weather scene
        private struct Scene
        {
            internal string Name; internal float T; internal int Snow; internal Situation S; internal int Aurora;
            internal Scene(string name, float t, int snow, Situation s, int aurora = 0) { Name = name; T = t; Snow = snow; S = s; Aurora = aurora; }
        }
        private static readonly Scene[] Scenes =
        {
            new Scene("off (real weather)", 0f, 0, Situation.None),
            new Scene("sea smoke, -14 C", -14f, 0, Situation.SeaSmoke),
            new Scene("thaw fog, 0 C", 0f, 0, Situation.ThawFog),
            new Scene("freeze-up mist, -1 C", -1f, 0, Situation.FreezeMist),
            new Scene("summer sea fog, +6 C", 6f, 0, Situation.SummerFog),
            new Scene("wet snow, 0 C", 0f, 2, Situation.None),
            new Scene("sleet, +1.5 C", 1.5f, 2, Situation.None),
            new Scene("whiteout, -10 C", -10f, 3, Situation.Whiteout),
            new Scene("blowing snow, -10 C", -10f, 0, Situation.BlowingSnow),
            new Scene("diamond dust, -20 C", -20f, 0, Situation.DiamondDust),
            new Scene("aurora peak, clear sky, -18 C", -18f, 0, Situation.None, 1),
        };
        internal static ConfigEntry<KeyCode> CfgTestKey;
        private static int _test;

        /// <summary>Snowfall level (0..3) asked for by the F6 test scene; 0 = none.</summary>
        internal static int TestSnow { get { return Scenes[_test].Snow; } }

        /// <summary>Aurora asked for by the F6 test scene: 0 = none, 1 = peak.</summary>
        internal static int TestAurora { get { return Scenes[_test].Aurora; } }

        /// <summary>True while an F6 test scene is on.</summary>
        internal static bool Testing { get { return _test > 0; } }

        private static void TestKeyTick()
        {
            if (CfgTestKey.Value == KeyCode.None || !Dev.KeyDown(CfgTestKey.Value)) return;
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) return; // Ctrl+F6 belongs to another mod
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))              // Shift+F6: forced aurora event
            {
                CapeMercyAurora.Trigger("test key");
                if (NotificationUi.instance != null) NotificationUi.instance.ShowNotification("Aurora event triggered (waits for full dark)", 5f);
                return;
            }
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
            if (!Dev.Tools) _test = 0;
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

        /// <summary>What falls at this temperature: the one snow / sleet / rain rule (SnowBelowC, RainAboveC) shared with the climate model.</summary>
        internal static Precip PhaseFor(float tempC)
        {
            float lo = CfgSnowBelow.Value, hi = Mathf.Max(lo + 0.1f, CfgRainAbove.Value);
            float snowFraction = 1f - Mathf.Clamp01((tempC - lo) / (hi - lo));
            return snowFraction >= 0.999f ? Precip.Snow : snowFraction <= 0.001f ? Precip.Rain : Precip.Mixed;
        }

        internal static void Update()
        {
            if (CfgOn == null || !CfgOn.Value) return;
            ReadGame();
            int year = Mathf.Max(8, CapeMercySeason.YearLength);
            float doy = CapeMercySeason.DayOfYear;

            // Seasonal cosine: coldest in the middle of Winter (1/8 of the year), warmest in mid-Summer (5/8).
            // The -20 / +1 seasonal baseline crosses 0 C around midsummer; daily swings and fronts also cause shoulder-season thaws.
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

            // ONE source of truth: with the climate model on (and no F6 scene), temperature, precipitation and sky come from its
            // shared sample; otherwise from this model and the game's weather. Everything below reads only these values.
            CapeMercyClimateExperiment.Sample fs = default(CapeMercyClimateExperiment.Sample);
            bool f5 = _test == 0 && CapeMercyClimateExperiment.TryGetLocal(out fs);

            float t = f5 ? fs.TemperatureC : _seasonal + _daily + _front;
            if (CfgForceT.Value > -100f) t = CfgForceT.Value;
            if (_test > 0) t = Scenes[_test].T;
            TempC = t;

            float lo = CfgSnowBelow.Value, hi = Mathf.Max(lo + 0.1f, CfgRainAbove.Value);
            SnowFraction = 1f - Mathf.Clamp01((t - lo) / (hi - lo));
            bool wet = _rain > 0.05f;
            if (f5)
            {
                Precip fp; float fi;
                wet = CapeMercyClimateExperiment.TryGetPrecipitation(out fp, out fi) && fp != Precip.None && fi > 0.05f;
            }
            if (CapeMercyAurora.ClearSky > 0.5f || TestAurora > 0) wet = false;   // the aurora event clears the local sky
            Falling = !wet ? Precip.None : PhaseFor(t);

            bool clear = f5 ? !fs.CloudyDay : _state.Contains("clear");
            bool storm = f5 ? fs.OvercastDay : _state.Contains("storm");
            if (CapeMercyAurora.ClearSky > 0.5f || TestAurora > 0) { clear = true; storm = false; }
            _clearNow = clear;
            // Each situation has an ON and a (looser) OFF condition, so it does not flicker around a threshold.
            Situation old = Now, s = Situation.None;
            bool seaSmokeWindow = IsSeaSmokeWindow(_hour);
            if (seaSmokeWindow
                && (old.HasFlag(Situation.SeaSmoke) ? (t <= -9f && _wind < 13f) : (t <= -12f && _wind < 10f)))
                s |= Situation.SeaSmoke;
            // Fogs around 0 C: in spring the thaw fog (cloudy days, or night / morning), in autumn the freeze-up mist (mornings).
            bool morning = _hour >= 3f && _hour < 10.5f;
            CapeMercySeason.Phase ph = CapeMercySeason.Current;
            bool autumn = CapeMercySeason.DayOfYear >= year * 0.65f;   // late August: the air goes through 0 C in September, before the last quarter
            bool o = old.HasFlag(Situation.ThawFog);
            if (!autumn && Mathf.Abs(t) < (o ? 3f : 2f) && _wind < (o ? 13f : 10f) && (!clear || morning || _hour >= 21f || _hour < 3f)) s |= Situation.ThawFog;
            o = old.HasFlag(Situation.FreezeMist);
            if (autumn && Mathf.Abs(t) < (o ? 4f : 3f) && _wind < (o ? 13f : 10f) && morning) s |= Situation.FreezeMist;
            o = old.HasFlag(Situation.SummerFog);
            if (ph == CapeMercySeason.Phase.Summer && t > 2f && _wind < (o ? 13f : 10f) && morning
                && Noise(Mathf.FloorToInt(CapeMercySeason.AbsDay) * 7 + 13) > 0f) s |= Situation.SummerFog;   // about every 2nd morning
            if (Falling == Precip.Snow && storm && _wind >= (old.HasFlag(Situation.Whiteout) ? 12f : 15f)) s |= Situation.Whiteout;
            if (CapeMercySeason.Snow > 0.5f && t < (old.HasFlag(Situation.BlowingSnow) ? -1f : -2f) && _wind >= (old.HasFlag(Situation.BlowingSnow) ? 12f : 15f)) s |= Situation.BlowingSnow;
            bool diamondDust;
            if (CapeMercyClimateExperiment.WindTestOn && _test == 0)
                diamondDust = CapeMercyClimateExperiment.DiamondDustCandidate(
                    _hour, clear, old.HasFlag(Situation.DiamondDust), out _);
            else
                diamondDust = t <= (old.HasFlag(Situation.DiamondDust) ? -15f : -18f) && clear && _wind < 4f && _hour >= 4f && _hour < 11f;
            if (diamondDust) s |= Situation.DiamondDust;
            Now = _test > 0 ? Scenes[_test].S : s;
        }

        // ------------------------------------------------------------ distance fog (every frame, smooth)
        // The game has two fogs: VolufogSet = light scattering (sun glow), and RenderSettings.fogDensity (Exp2) = the one that
        // hides distant things. Situations ask for a VISIBILITY in metres (5 % contrast left): density = 1.73 / visibility.
        private static ConfigEntry<float> CfgSmoke, CfgThaw, CfgWhite, CfgMist, CfgSummerFog, CfgSnowVis;
        private static float _fogD;                                 // our eased distance-fog density (0 = none)
        private static float _scatter = 1f;
        private static float _gameD;                                // what the game wanted this frame (for the report)

        private static float Dens(float metres) { return 1.73f / Mathf.Clamp(metres, 20f, 20000f); }

        private static float TargetDensity()
        {
            if (!Enabled || !GameState.playing || !CapeMercyEnv.PlayerInside()) return 0f;
            float d = 0f;
            float b = CapeMercySnowfall.Strength;
            if (b > 0.02f) d = Mathf.Max(d, Mathf.Lerp(Dens(CfgSnowVis.Value * 3f), Dens(CfgSnowVis.Value), b) * Mathf.Clamp01(b / 0.15f));
            // banks: the visibility wanders slowly (minutes); thicker at night / dawn than at noon
            float bank = Mathf.Lerp(0.75f, 1.3f, Mathf.PerlinNoise(Time.time / 150f, 9.1f));
            float noon = _test > 0 ? 1f : Mathf.Lerp(1f, 1.5f, Mathf.InverseLerp(8f, 12f, _hour) * Mathf.InverseLerp(20f, 16f, _hour));
            float lift = _test > 0 ? 1f : 1f + 3f * Mathf.InverseLerp(7.5f, 10.5f, _hour);   // morning fogs dissolve
            if (Now.HasFlag(Situation.SeaSmoke)) d = Mathf.Max(d, Dens(CfgSmoke.Value * bank) * SeaSmokeK);
            if (Now.HasFlag(Situation.ThawFog)) d = Mathf.Max(d, Dens(CfgThaw.Value * bank * noon));
            if (Now.HasFlag(Situation.FreezeMist)) d = Mathf.Max(d, Dens(CfgMist.Value * bank * lift));
            if (Now.HasFlag(Situation.SummerFog)) d = Mathf.Max(d, Dens(CfgSummerFog.Value * bank * lift));
            if (Now.HasFlag(Situation.Whiteout)) d = Mathf.Max(d, Dens(CfgWhite.Value * Mathf.Lerp(0.9f, 1.15f, Mathf.PerlinNoise(Time.time / 8f, 2.3f))));
            return d;
        }

        private static void FogTick()
        {
            float target = TargetDensity();
            // a fog comes in ~15 s but thins out slower (~45 s); quick again when the player leaves the region
            float tau = target < _fogD && GameState.playing && CapeMercyEnv.PlayerInside() ? 15f : 5f;
            _fogD = Mathf.Lerp(_fogD, target, 1f - Mathf.Exp(-Mathf.Min(Time.unscaledDeltaTime, 0.1f) / tau)); // ~95 % after 3 x tau
            if (target <= 0f && _fogD < 0.00005f) _fogD = 0f;
            // the light scattering only a little stronger (the sun glows in the fog)
            _scatter = 1f + 0.5f * Mathf.InverseLerp(0.002f, 0.02f, _fogD);
            _scatter = Mathf.Lerp(_scatter, 0.1f, WhiteK);          // no sun in a whiteout (the glow is drawn over everything, veil too)
            CapeMercyEnv.SetWeatherFog(_scatter);
            VeilTick(Enabled && GameState.playing && CapeMercyEnv.PlayerInside() && Now.HasFlag(Situation.Whiteout) ? 1f : 0f);
        }

        // ------------------------------------------------------------ whiteout sky veil
        // Distance fog does not touch the sky, so in a whiteout the horizon and the lighthouse stayed visible against a bright sky.
        // An inward facing sphere round the camera in the fog colour covers it. It sits BEFORE all transparent things (queue < 3000),
        // so look-at texts, lamps and flakes stay visible; whatever of the sky is drawn after it is faded out instead:
        // the two cloud particle systems (property block on their renderers, the game's material is untouched) and far glows (GlowLeft).
        // The light scattering is added over the finished picture, so it is turned down too (FogTick).
        internal static float WhiteK;                              // 0..1, eased (~6 s): shrinks the flake volume and raises the veil
        private static GameObject _veil;
        private static Material _veilMat;
        private static bool _veilFailed, _cloudsFaded, _skyLogged;
        private static ParticleSystemRenderer[] _cloudRends;
        private static MaterialPropertyBlock _mpb;

        /// <summary>How much of a lamp glow at this distance is left in a whiteout (1 = all, no whiteout).</summary>
        internal static float GlowLeft(float dist) { float x = dist / 25f; return Mathf.Lerp(1f, Mathf.Exp(-x * x), WhiteK); }

        private static void VeilTick(float target)
        {
            WhiteK = Mathf.MoveTowards(WhiteK, target, Mathf.Min(Time.unscaledDeltaTime, 0.1f) / 6f);
            if (_veilFailed) return;
            Camera cam = Plugin.MainCam;
            bool show = WhiteK > 0.01f && cam != null && !SwimEffects.isUnderwater;
            try
            {
                FadeClouds(show ? Mathf.SmoothStep(0f, 1f, WhiteK) : 0f);
                if (!show) { if (_veil != null && _veil.activeSelf) _veil.SetActive(false); return; }
                if (_veil == null && !BuildVeil()) return;
                if (!_veil.activeSelf) { _veil.SetActive(true); _watchUntil = Time.unscaledTime + 5f; _lastY = float.NaN; }
                WatchPlayer(cam);
                _veil.transform.position = cam.transform.position;
                _veil.transform.localScale = Vector3.one * (Mathf.Min(cam.farClipPlane * 0.7f, 1500f) * 2f);
                if (WhiteK >= 1f && !_skyLogged) { _skyLogged = true; CheckSky(); }
            }
            catch (Exception e)
            {
                _veilFailed = true; Plugin.NoteOnce("ERROR in the whiteout veil: " + e);
                if (_veil != null) _veil.SetActive(false);
                try { FadeClouds(0f); } catch (Exception) { }
            }
        }

        private static bool BuildVeil()
        {
            Shader sh = Shader.Find("Sprites/Default");             // unlit, no fog, two-sided, alpha exactly as given
            if (sh == null) { _veilFailed = true; Plugin.NoteOnce("ERROR whiteout veil: shader Sprites/Default not found"); return false; }
            _veilMat = new Material(sh) { name = "cape mercy whiteout veil", renderQueue = 2950, color = Color.clear };
            // NEVER CreatePrimitive here: it brings a solid SphereCollider, and Destroy() removes it only at the end of the frame. With
            // the player in the middle of a 1500 m sphere the physics threw them ~1700 m up, and they fell through the island.
            _veil = new GameObject("cape mercy whiteout veil");
            UnityEngine.Object.DontDestroyOnLoad(_veil);
            _veil.AddComponent<MeshFilter>().sharedMesh = InwardSphere();
            var mr = _veil.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _veilMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            _veil.SetActive(false);                                 // VeilTick switches it on
            Plugin.Note("Whiteout veil: built (shader " + sh.name + "), collider: " + (_veil.GetComponent<Collider>() != null ? "ERROR yes" : "none"));
            return true;
        }

        // Unit-diameter sphere seen from the inside (like Unity's own, scale = diameter), white vertices, no collider.
        private static Mesh InwardSphere()
        {
            const int Seg = 24, Rings = 16;
            var v = new Vector3[(Seg + 1) * (Rings + 1)];
            var col = new Color[v.Length];
            var tri = new int[Seg * Rings * 6];
            for (int r = 0, n = 0; r <= Rings; r++)
                for (int i = 0; i <= Seg; i++, n++)
                {
                    float a = Mathf.PI * r / Rings, b = 2f * Mathf.PI * i / Seg;
                    v[n] = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)) * 0.5f;
                    col[n] = Color.white;
                }
            for (int r = 0, n = 0; r < Rings; r++)
                for (int i = 0; i < Seg; i++)
                {
                    int p = r * (Seg + 1) + i, q = p + Seg + 1;
                    tri[n++] = p; tri[n++] = q; tri[n++] = p + 1;   // the shader is two-sided, the winding does not matter
                    tri[n++] = p + 1; tri[n++] = q; tri[n++] = q + 1;
                }
            var m = new Mesh { name = "cape mercy whiteout veil" };
            m.vertices = v; m.colors = col; m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }

        // Safety check: for 5 s after a whiteout starts, a sudden change of the player's height goes to the log (once per whiteout).
        private static float _watchUntil, _lastY = float.NaN;
        private static void WatchPlayer(Camera cam)
        {
            float y = cam.transform.position.y;                     // the floating origin shifts only x and z
            if (Time.unscaledTime < _watchUntil && !float.IsNaN(_lastY) && Mathf.Abs(y - _lastY) > 15f)
            {
                _watchUntil = 0f;
                Plugin.Note("ERROR whiteout: the player's height jumped from " + _lastY.ToString("0.0", CultureInfo.InvariantCulture) + " to " + y.ToString("0.0", CultureInfo.InvariantCulture) + " m in one frame");
            }
            _lastY = y;
        }

        /// <summary>Right after the final fog colour of this frame is known: sky = exactly the colour of the fogged land.</summary>
        internal static void VeilColour()
        {
            if (_veil == null || !_veil.activeSelf) return;
            Color c = RenderSettings.fogColor;
            c.a = Mathf.SmoothStep(0f, 1f, WhiteK);
            _veilMat.color = c;
        }

        private static void FadeClouds(float k)
        {
            if (k <= 0f && !_cloudsFaded) return;
            if (_cloudRends == null || _cloudRends.Length == 0 || _cloudRends[0] == null)
            {
                var list = new System.Collections.Generic.List<ParticleSystemRenderer>();
                foreach (string n in new[] { "upperClouds", "lowerClouds" })
                {
                    FieldInfo f = typeof(Weather).GetField(n, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    ParticleSystem ps = f != null && Weather.instance != null ? f.GetValue(Weather.instance) as ParticleSystem : null;
                    if (ps != null) list.AddRange(ps.GetComponentsInChildren<ParticleSystemRenderer>(true));
                }
                _cloudRends = list.ToArray();
            }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            foreach (ParticleSystemRenderer r in _cloudRends)
            {
                if (r == null || r.sharedMaterial == null) continue;
                string p = r.sharedMaterial.HasProperty("_TintColor") ? "_TintColor" : r.sharedMaterial.HasProperty("_Color") ? "_Color" : null;
                if (k <= 0f || p == null) r.SetPropertyBlock(null);
                else
                {
                    Color c = r.sharedMaterial.GetColor(p); c.a *= 1f - k;
                    _mpb.Clear(); _mpb.SetColor(p, c); r.SetPropertyBlock(_mpb);
                }
                r.enabled = k < 0.99f;                              // fully covered: not drawn at all
            }
            _cloudsFaded = k > 0f;
        }

        // Once, at the first full whiteout: which huge things are drawn when. A sky mesh drawn later than the veil moves the veil up.
        private static void CheckSky()
        {
            string s = ""; int q = 2950, n = 0;
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || r.gameObject == _veil || r.sharedMaterial == null || r is ParticleSystemRenderer) continue;
                int rq = r.sharedMaterial.renderQueue;
                if (rq < 2501 || r.bounds.extents.magnitude < 500f) continue;
                if (rq >= q && rq < 2999) q = rq + 1;
                if (n++ < 20) s += "; " + r.name + " q" + rq + " " + r.sharedMaterial.shader.name + " size " + r.bounds.extents.magnitude.ToString("0");
            }
            foreach (ParticleSystemRenderer r in _cloudRends)
                if (r != null && r.sharedMaterial != null) s += "; clouds " + r.name + " q" + r.sharedMaterial.renderQueue + " " + r.sharedMaterial.shader.name + " drawn " + r.enabled;
            _veilMat.renderQueue = q;
            Plugin.Note("Whiteout veil: queue " + q + ", radius " + (_veil.transform.localScale.x * 0.5f).ToString("0") + ", colour " + _veilMat.color + ", fog colour " + RenderSettings.fogColor + s);
        }

        /// <summary>After the game's own Weather.Update (which writes its fog every frame, so nothing of ours can stay behind):
        /// never less fog than the game wants, only more, and greyer.</summary>
        internal static void ApplyFog()
        {
            _gameD = RenderSettings.fogDensity;
            if (_fogD <= _gameD || SwimEffects.isUnderwater) return;
            RenderSettings.fogDensity = _fogD;
            Color c = RenderSettings.fogColor;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;     // same brightness (dark at night), less blue
            float k = 0.65f * Mathf.InverseLerp(_gameD, 0.015f, _fogD);
            RenderSettings.fogColor = new Color(Mathf.Lerp(c.r, lum * 0.98f, k), Mathf.Lerp(c.g, lum, k), Mathf.Lerp(c.b, lum * 1.03f, k), c.a);
        }

        private static string FogText()
        {
            float now = RenderSettings.fogDensity;
            return "REAL fog density " + now.ToString("0.00000", CultureInfo.InvariantCulture) + " = visibility " + (1.73f / Mathf.Max(now, 0.00001f)).ToString("0")
                + " m (game alone " + (1.73f / Mathf.Max(_gameD, 0.00001f)).ToString("0") + " m, our target " + (TargetDensity() > 0f ? (1.73f / TargetDensity()).ToString("0") + " m" : "none")
                + "), whiteout veil " + WhiteK.ToString("0.00", CultureInfo.InvariantCulture) + ", fog on " + RenderSettings.fog + ", scattering x" + C(_scatter) + ", phase " + CapeMercySeason.Current;
        }

        private static void ReadGame()
        {
            _hour = Sun.sun != null ? Mathf.Clamp(Sun.sun.localTime, 0f, 24f) : 12f;
            float steady = CapeMercyClimateExperiment.SteadyWind;      // without the gusts, so nothing flickers around a threshold
            _wind = steady >= 0f ? steady : Wind.currentWind.magnitude;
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

        // Sea smoke thins out through the late morning instead of ending at one moment.
        private const float SmokeThinH = 8.5f, SmokeEndH = 11f;

        /// <summary>Strength of the sea smoke at this hour, 1 until 08:30, then easing to 0 at 11:00 (always 1 in an F6 scene).</summary>
        internal static float SeaSmokeK
        {
            get { return _test > 0 ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SmokeThinH, SmokeEndH, _hour)); }
        }

        private static bool IsSeaSmokeWindow(float hour)
        {
            int year = Mathf.Max(1, CapeMercySeason.YearLength);
            float day = Mathf.Repeat(CapeMercySeason.DayOfYear, year);
            int month = Mathf.FloorToInt(day / year * 12f); // 0 = January ... 11 = December.
            bool winter = month == 11 || month == 0 || month == 1;
            bool morning = hour >= 4f && hour < SmokeEndH;
            return winter && morning;
        }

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
                + "; sea-smoke seasonal/time window " + (IsSeaSmokeWindow(_hour) ? "OPEN" : "closed") + " (Dec-Feb, 04:00-11:00, thinning from 08:30)"
                + ", falling " + Falling + ", situations " + Now
                + (CapeMercyClimateExperiment.WindTestOn && _test == 0
                    ? "; " + CapeMercyClimateExperiment.DiamondDustReport(_hour, _clearNow, Now.HasFlag(Situation.DiamondDust))
                    : "")
                + ", player inside " + CapeMercyEnv.PlayerInside() + "; " + FogText();
        }
    }

    // Last of all postfixes: after the game (and any other mod patching the same method) has written its fog for this frame.
    [HarmonyPatch(typeof(Weather), "Update")]
    internal static class WeatherFogPatch
    {
        [HarmonyPostfix, HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            try { CapeMercyWeather.ApplyFog(); CapeMercyWeather.VeilColour(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the distance fog: " + e); }
        }
    }

    // No lightning or thunder in snow, sleet or hard frost near Cape Mercy; elsewhere, and in rain, the game is untouched.
    // The strike's countdown is held, so nobody calls LightningStrike. Skipping LightningStrike itself is NOT enough: BetterStorm
    // makes its flash and thunder in its own prefix on that method, and HarmonyX runs every prefix even when one returns false.
    [HarmonyPatch(typeof(WanderingStormLightning), "Update")]
    internal static class NoThunderInSnowPatch
    {
        [HarmonyPrefix]
        private static void Prefix(ref float ___lightningCooldown)
        {
            try
            {
                if (___lightningCooldown > 2f) return;
                if (LoadHush.Active) { ___lightningCooldown = UnityEngine.Random.Range(2f, 10f); return; }
                if (!CapeMercyWeather.Enabled || !GameState.playing || !CapeMercyEnv.PlayerInside()) return;
                if (CapeMercyWeather.Falling == CapeMercyWeather.Precip.Snow
                    || CapeMercyWeather.Falling == CapeMercyWeather.Precip.Mixed
                    || CapeMercyWeather.TempC < -1f) ___lightningCooldown = UnityEngine.Random.Range(2f, 10f);
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the thunder filter: " + e); }
        }
    }
}
