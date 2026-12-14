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
        private static ConfigEntry<KeyCode> CfgKey;
        private static ConfigEntry<int> CfgForce;
        private static ConfigEntry<bool> CfgNatural;
        private static ConfigEntry<int> CfgMax;
        private static ConfigEntry<float> CfgBlend;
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
            CfgKey = cfg.Bind("Snowfall", "TestKey", KeyCode.F10,
                "For testing: this key cycles the snowfall test level off / light / heavy / blizzard (None = off).");
            CfgForce = cfg.Bind("Snowfall", "ForceSnowfall", 0,
                "For testing: 0 = off, 1 = light, 2 = heavy, 3 = blizzard snowfall around the player (inside the island's region).");
            CfgNatural = cfg.Bind("Snowfall", "NaturalSnowfall", true,
                "Snow / wet snow instead of rain when the game's weather rains and the local temperature (CapeMercyWeather) is below +2 C.");
            CfgMax = cfg.Bind("Snowfall", "MaxFlakes", 12000, "Most flakes alive at once (200..20000).");
            CfgBlend = cfg.Bind("Snowfall", "BlendSeconds", 6f, "Fade in / out time of the snowfall in seconds (1..60).");
            CfgRainMin = cfg.Bind("Snowfall", "RainDensityMin", 0.05f,
                "The game's rain density above which we treat it as precipitation.");
        }

        internal static void Tick()
        {
            if (CfgOn == null || !CfgOn.Value || !GameState.playing) { Visual(false); return; }
            if (CfgKey.Value != KeyCode.None && Input.GetKeyDown(CfgKey.Value))
            {
                CfgForce.Value = CfgForce.Value >= 3 ? 0 : Mathf.Max(0, CfgForce.Value) + 1;
                Plugin.Note("Snowfall (key): test level " + CfgForce.Value + " (0 off, 1 light, 2 heavy, 3 blizzard)");
            }
            Visual(true);
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            Weather w = Weather.instance;
            if (_fParticles == null)
                _fParticles = typeof(Weather).GetField("finalParticles", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            WeatherParticlesSettings fp = (w != null && _fParticles != null) ? _fParticles.GetValue(w) as WeatherParticlesSettings : null;
            Density = fp != null ? fp.rainDensity : 0f;
            Kind k = Kind.None;
            if (CapeMercyEnv.PlayerInside() && Density > CfgRainMin.Value)
            {
                // The kind comes from the local weather model's air temperature (CapeMercyWeather): snow below -1 C,
                // wet snow / sleet up to +2 C, above that it stays the game's own rain (we show nothing).
                if (CapeMercyWeather.Enabled)
                {
                    CapeMercyWeather.Update();
                    CapeMercyWeather.Precip p = CapeMercyWeather.Falling;
                    k = p == CapeMercyWeather.Precip.Snow ? Kind.Snow : p == CapeMercyWeather.Precip.Mixed ? Kind.Sleet : Kind.None;
                }
                else k = CapeMercySeason.Snow >= CfgSnowMin.Value ? Kind.Snow : Kind.Sleet;
            }
            Current = k;
            if (k != _last) { _last = k; Plugin.Note("Snowfall: " + Describe()); }
        }

        // ------------------------------------------------------------ the flakes (one pooled particle system that follows the camera)
        private static GameObject _go;
        private static ParticleSystem _ps, _big;
        private static float _blend;
        private static bool _failed;
        private const float LifeS = 16f, BoxSide = 120f, BoxHeight = 32f, FallSpeed = 2.2f, BigFall = 2.0f;

        private static float Target()
        {
            int f = CfgForce.Value;
            if (f > 0) return f == 1 ? 0.2f : f == 2 ? 0.5f : 1f;
            if (CfgNatural.Value && Current != Kind.None)
            {
                // Continuous strength from the game's rain density, plus slow squalls (gusts of heavier snow, then a lull).
                float squall = Mathf.Lerp(0.65f, 1.2f, Mathf.PerlinNoise(Time.time / 30f, 0.37f));
                float s = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(Density)) * squall;
                return Mathf.Clamp01(s * (Current == Kind.Sleet ? 0.45f : 1f));
            }
            return 0f;
        }

        // The game's own rain drops / splashes are hidden (renderers only, gameplay rain untouched) while snow falls here.
        private static ParticleSystemRenderer[] _rainR;
        private static bool _rainMuted;
        private static FieldInfo[] _fRain;

        private static void MuteRain(bool mute)
        {
            if (mute == _rainMuted) return;
            Weather w = Weather.instance;
            if (w == null) return;
            if (_fRain == null)
            {
                BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                _fRain = new FieldInfo[] { typeof(Weather).GetField("rain", bf), typeof(Weather).GetField("outerRain", bf), typeof(Weather).GetField("rainSplash", bf) };
            }
            if (_rainR == null)
            {
                _rainR = new ParticleSystemRenderer[_fRain.Length];
                for (int i = 0; i < _fRain.Length; i++)
                {
                    ParticleSystem ps = _fRain[i] != null ? _fRain[i].GetValue(w) as ParticleSystem : null;
                    _rainR[i] = ps != null ? ps.GetComponent<ParticleSystemRenderer>() : null;
                }
                Plugin.Note("Snowfall: rain renderers found " + Array.FindAll(_rainR, r => r != null).Length + " / " + _rainR.Length);
            }
            foreach (ParticleSystemRenderer r in _rainR) if (r != null) r.enabled = !mute;
            _rainMuted = mute;
        }

        private static void Visual(bool allowed)
        {
            if (_failed) return;
            float target = 0f;
            Transform cam = null;
            if (allowed)
            {
                Camera c = Camera.main;
                if (c != null) cam = c.transform;
                Vector3 centre; float radius;
                if (cam != null && CapeMercyEnv.RegionCircle(out centre, out radius))
                {
                    Vector3 d = cam.position - centre; d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < radius)
                        target = Target() * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(radius - 1000f, radius, dist)));
                }
            }
            float step = Time.unscaledDeltaTime / Mathf.Clamp(CfgBlend.Value, 1f, 60f);
            _blend = Mathf.MoveTowards(_blend, target, step);
            try { MuteRain(_blend > 0.08f && (Current != Kind.None || CfgForce.Value > 0)); }
            catch (Exception e) { _rainMuted = true; Plugin.NoteOnce("ERROR muting the rain drops: " + e); }
            if (_blend <= 0.002f && target <= 0f)
            {
                if (_ps != null && _ps.isEmitting) _ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_big != null && _big.isEmitting) _big.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            if (_ps == null && !Build()) return;
            if (cam == null) return;
            int max = Mathf.Clamp(CfgMax.Value, 200, 20000);
            var main = _ps.main; main.maxParticles = max;
            var em = _ps.emission; em.rateOverTime = _blend * max / LifeS;
            Vector3 wind = Wind.currentWind;
            float drift = CfgForce.Value >= 3 ? 0.7f : 0.5f; // wind units -> m/s sideways (was 0.12 / 0.3: flakes crawled)
            // Flakes are born in a thin plane BoxHeight above the camera and drift downwind while they fall. Shift the plane
            // upwind by exactly that drift, so the snow reaching the camera's height is centred on the camera (without it the
            // upwind half of the sky was empty and the snow looked like it blew over from one side).
            float fallT = BoxHeight / FallSpeed;
            Vector3 shift = new Vector3(Mathf.Clamp(wind.x * drift, -25f, 25f), 0f, Mathf.Clamp(wind.z * drift, -25f, 25f)) * fallT;
            _go.transform.position = cam.position + Vector3.up * BoxHeight - shift;
            var vel = _ps.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(Mathf.Clamp(wind.x * drift, -25f, 25f));
            vel.y = new ParticleSystem.MinMaxCurve(-FallSpeed);
            vel.z = new ParticleSystem.MinMaxCurve(Mathf.Clamp(wind.z * drift, -25f, 25f));
            float night = NightShade();
            var m2 = _ps.main; m2.startColor = new ParticleSystem.MinMaxGradient(
                new Color(night, night, night, 0.45f), new Color(night, night, night, 0.9f));
            if (!_ps.isEmitting) _ps.Play(true);
            if (_big != null)
            {
                bool bl = CfgForce.Value >= 3 || (CfgForce.Value == 0 && Target() >= 0.9f);
                var bm = _big.main; bm.maxParticles = Mathf.Max(100, max / 12);
                var be = _big.emission; be.rateOverTime = bl ? _blend * max / 12f / LifeS : 0f;
                var bv = _big.velocityOverLifetime;
                bv.x = new ParticleSystem.MinMaxCurve(Mathf.Clamp(wind.x * drift, -25f, 25f));
                bv.z = new ParticleSystem.MinMaxCurve(Mathf.Clamp(wind.z * drift, -25f, 25f));
                if (!_big.isEmitting) _big.Play(true);
            }
        }

        // 1 by day, 0.5 at night (flakes must not glow in the dark); smooth at dawn and dusk.
        private static float NightShade()
        {
            if (Sun.sun == null) return 1f;
            float h = Sun.sun.localTime;
            float day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 7f, h)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17f, 19f, h)));
            return Mathf.Lerp(0.5f, 1f, day);
        }

        // Blizzard only: a thin layer of big, slow flakes (child of the main system object).
        private static void BuildBig(Material mat)
        {
            var go = new GameObject("cape mercy snowfall big");
            go.transform.SetParent(_go.transform, false);
            _big = go.AddComponent<ParticleSystem>();
            _big.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _big.main;
            main.loop = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = LifeS; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.25f), new Color(1f, 1f, 1f, 0.5f));
            main.gravityModifier = 0f;
            var sp = _big.shape;
            sp.enabled = true; sp.shapeType = ParticleSystemShapeType.Box; sp.scale = new Vector3(BoxSide, 1f, BoxSide);
            var vel = _big.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(-BigFall); vel.z = new ParticleSystem.MinMaxCurve(0f);
            var noise = _big.noise;
            noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.22f; noise.quality = ParticleSystemNoiseQuality.Low;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.minParticleSize = 0.003f;
        }

        // Soft-edged solid disc: the lighthouse glow texture is a gaussian, so a flake showed only a faint tiny core.
        private static Texture2D FlakeTexture()
        {
            const int N = 64;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - d) / 0.4f));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy flake", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        private static bool Build()
        {
            try
            {
                Shader sh = null;
                foreach (string n in new[] { "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended", "Mobile/Particles/Alpha Blended", "Sprites/Default" })
                { sh = Shader.Find(n); if (sh != null) break; }
                if (sh == null) { _failed = true; Plugin.NoteOnce("Snowfall: no particle shader found, no flakes"); return false; }
                var mat = new Material(sh) { name = "cape mercy snowflake", mainTexture = FlakeTexture() };
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                mat.renderQueue = 3050;
                _go = new GameObject("cape mercy snowfall");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                _ps = _go.AddComponent<ParticleSystem>();
                _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _ps.main;
                main.loop = true; main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = LifeS;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.45f), new Color(1f, 1f, 1f, 0.9f));
                main.gravityModifier = 0f;
                var sp = _ps.shape;
                sp.enabled = true; sp.shapeType = ParticleSystemShapeType.Box; sp.scale = new Vector3(BoxSide, 1f, BoxSide);
                var vel = _ps.velocityOverLifetime;
                vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(-FallSpeed); vel.z = new ParticleSystem.MinMaxCurve(0f);
                var noise = _ps.noise;
                noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.22f; noise.quality = ParticleSystemNoiseQuality.Low;
                var col = _ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.9f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
                var r = _go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.minParticleSize = 0.003f;
                BuildBig(mat);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Plugin.Note("Snowfall: flake system built (max " + CfgMax.Value + ", shader " + sh.name + ")");
                return true;
            }
            catch (Exception e) { _failed = true; Plugin.NoteOnce("ERROR building the flakes: " + e); return false; }
        }

        internal static string Describe()
        {
            WeatherStorms ws = WeatherStorms.instance;
            return "would fall: " + Current + ", rain density " + Density.ToString("0.00")
                   + ", snow cover " + CapeMercySeason.Snow.ToString("0.00")
                   + ", region weather " + (ws != null ? ws.outCurrentWeather + " (lerp " + ws.outCurrentLerp.ToString("0.00") + ")" : "?")
                   + ", player inside " + CapeMercyEnv.PlayerInside()
                   + ", flakes: level " + CfgForce.Value + ", blend " + _blend.ToString("0.00") + ", alive " + (_ps != null ? _ps.particleCount : 0) + "+" + (_big != null ? _big.particleCount : 0)
                   + ", max " + CfgMax.Value + ", wind " + Wind.currentWind.magnitude.ToString("0.0") + " (" + Wind.currentWind.x.ToString("0.0") + "," + Wind.currentWind.z.ToString("0.0") + ")";
        }
    }
}
