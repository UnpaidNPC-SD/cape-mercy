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
        private static ConfigEntry<float> CfgBlend, CfgHaze;
        private static ConfigEntry<string> CfgMat;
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
            CfgHaze = cfg.Bind("Snowfall", "SnowHaze", 1.8f,
                "Extra fog while it snows, on the island's own fog only: fog x (1 + this x strength); 0 = off.");
            CfgMat = cfg.Bind("Snowfall", "FlakeMaterial", "rain",
                "rain = copy of the game's rain drop material (default), legacy = Unity's legacy particle shader.");
            CfgRainMin = cfg.Bind("Snowfall", "RainDensityMin", 0.05f,
                "The game's rain density above which we treat it as precipitation.");
        }

        internal static void Tick()
        {
            if (CfgOn == null || !CfgOn.Value || !GameState.playing) { Visual(false); return; }
            if (CfgKey.Value != KeyCode.None && Dev.KeyDown(CfgKey.Value))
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
            CapeMercyWeather.Precip climatePhase;
            float climateIntensity;
            if (CapeMercyClimateExperiment.TryGetPrecipitation(out climatePhase, out climateIntensity))
            {
                Density = climateIntensity;
                if (climatePhase == CapeMercyWeather.Precip.Snow) k = Kind.Snow;
                else if (climatePhase == CapeMercyWeather.Precip.Mixed) k = Kind.Sleet;
            }
            else if (CapeMercyEnv.PlayerInside() && Density > CfgRainMin.Value)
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
        private const float LifeS = 16f, BoxSide = 90f, BoxHeight = 36f, BigFall = 2.0f;

        // Test level: the F10 key, or the snow of the F6 weather scene (CapeMercyWeather).
        private static int Force { get { return Mathf.Max(CfgForce.Value, CapeMercyWeather.TestSnow); } }

        private static float Target()
        {
            int f = Force;
            if (f > 0) return f == 1 ? 0.2f : f == 2 ? 0.5f : 1f;
            if (CfgNatural.Value && Current != Kind.None)
            {
                // Continuous strength from the game's rain density, plus gentle squalls (a heavier spell, then a lighter one, over ~5 minutes).
                float squall = Mathf.Lerp(0.85f, 1.12f, Mathf.PerlinNoise(Time.time / 300f, 0.37f));
                float s = Mathf.Lerp(0.12f, 1f, Mathf.Clamp01(Density)) * squall;
                return Mathf.Clamp01(s * Mathf.Lerp(1f, 0.45f, Wetness()));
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
            if (_rainR != null && Array.TrueForAll(_rainR, r => r == null)) _rainR = null; // destroyed (new scene): find again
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

        /// <summary>Strength of the snowfall now, 0..1 (eased): the distance fog follows it (CapeMercyWeather).</summary>
        internal static float Strength { get { return _blend; } }
        /// <summary>Fog multiplier of the falling snow itself (1 = none); CapeMercyWeather combines it with the fog situations.</summary>
        internal static float HazeMult { get; private set; } = 1f;

        // The game's rain sound (component Rain: rainLight / rainMedium / rainHeavy AudioSources) is muted inside the region
        // while it snows; the audio sources' mute flag is used, the game's own volume logic stays untouched.
        private static Behaviour _rainComp;
        private static AudioSource[] _rainAudio;
        private static bool _audioMuted;
        private static float _nextFindRain;

        private static void MuteRainAudio(bool mute)
        {
            if (mute == _audioMuted && (_rainAudio != null || !mute)) return;
            if (_rainAudio == null || _rainComp == null)
            {
                if (Time.unscaledTime < _nextFindRain) return;
                _nextFindRain = Time.unscaledTime + 3f;
                Rain r = UnityEngine.Object.FindObjectOfType<Rain>();
                if (r == null) return;
                _rainComp = r;
                BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                _rainAudio = new AudioSource[3];
                string[] names = { "rainLight", "rainMedium", "rainHeavy" };
                for (int i = 0; i < 3; i++)
                {
                    FieldInfo f = typeof(Rain).GetField(names[i], bf);
                    _rainAudio[i] = f != null ? f.GetValue(r) as AudioSource : null;
                }
                Plugin.Note("Snowfall: rain sound sources found " + Array.FindAll(_rainAudio, a => a != null).Length + " / 3");
            }
            foreach (AudioSource a in _rainAudio) if (a != null) a.mute = mute;
            _audioMuted = mute;
        }

        private static void Visual(bool allowed)
        {
            if (_failed) return;
            float target = 0f;
            Transform cam = null;
            if (allowed)
            {
                Camera c = Plugin.MainCam;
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
            try { MuteRain(_blend > 0.08f && (Current != Kind.None || Force > 0)); }
            catch (Exception e) { _rainMuted = true; Plugin.NoteOnce("ERROR muting the rain drops: " + e); }
            // Snow haze: falling snow hides the distance. Our region's own fog copies get denser with the snowfall (light x1.3,
            // blizzard x2.8; sleet half of it). This also hides the edge of the flake volume (no visible "swarm" of dots).
            // The local weather layer multiplies this with the fog situations (sea smoke, thaw fog, whiteout) and applies the result.
            HazeMult = 1f + _blend * Mathf.Clamp(CfgHaze.Value, 0f, 4f) * (1f - 0.5f * Wetness());
            if (!CapeMercyWeather.Enabled)
            {
                try { CapeMercyEnv.SetWeatherFog(HazeMult); }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the snow haze: " + e); }
            }
            try { MuteRainAudio(_blend > (_audioMuted ? 0.2f : 0.35f) && (Current != Kind.None || Force > 0)); }
            catch (Exception e) { _audioMuted = true; Plugin.NoteOnce("ERROR muting the rain sound: " + e); }
            if (_blend <= 0.002f && target <= 0f)
            {
                if (_ps != null && _ps.isEmitting) _ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (_big != null && _big.isEmitting) _big.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }
            if (_ps == null && !Build()) return;
            if (cam == null) return;
            Transform space = Refs.shiftingWorld;

            // Wetness 0 = dry powder snow, 0.5 = big wet flakes (around 0 C), 1 = sleet (fast, small, streaky drops).
            float wet = Wetness();
            bool sleet = wet >= 0.5f;
            float w2 = Mathf.Clamp01(wet * 2f);                               // 0..1 inside the snow half
            float fallMin = sleet ? 5f : Mathf.Lerp(1.4f, 2.2f, w2);
            float fallMax = sleet ? 7f : Mathf.Lerp(2.6f, 3.4f, w2);
            // In a whiteout the flake volume shrinks around the camera (about 14x denser with the same flake count).
            float wk = CapeMercyWeather.WhiteK;
            float side = Mathf.Lerp(BoxSide, 32f, wk), height = Mathf.Lerp(BoxHeight, 20f, wk);
            float life = height / ((fallMin + fallMax) * 0.5f);
            // Flakes never fall into the sea: the volume starts above the water and a collision plane at the sea level kills
            // the flakes that reach it. Near the water the box is cut at its bottom (rate follows the volume).
            float sea = IceTide.SeaLevel();
            float botCut = 0f;
            if (!float.IsNaN(sea)) botCut = Mathf.Clamp((sea + 0.3f) - (cam.position.y - 6f), 0f, height - 2f);
            float hEff = height - botCut;
            SeaPlane(sea);

            int max = Mathf.Clamp(CfgMax.Value, 200, 20000);
            var main = _ps.main; main.maxParticles = max; main.startLifetime = life;
            { var shp = _ps.shape; shp.scale = new Vector3(side, hEff, side); }
            if (sleet != _sleetLook || Mathf.Abs(w2 - _lastW2) > 0.05f)
            {
                _sleetLook = sleet; _lastW2 = w2;
                main.startSize = sleet ? new ParticleSystem.MinMaxCurve(0.025f, 0.05f)
                                       : new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.09f, 0.16f, w2), Mathf.Lerp(0.2f, 0.34f, w2));
                var r = _go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = sleet ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
                r.velocityScale = sleet ? 0.05f : 0f; r.lengthScale = 1f;
                var nz = _ps.noise; nz.strength = sleet ? 0.15f : Mathf.Lerp(0.8f, 0.5f, w2); // wet flakes tumble less
            }
            float open = 1f - _shelterAmt;                                    // fades the emission under a roof
            var em = _ps.emission; em.rateOverTime = _blend * open * max / life * (hEff / height);

            // Flakes are born everywhere in a volume around the camera (from 6 m below to BoxHeight-6 m above it), so the view is
            // full at once at every height (the old thin top plane looked like a sheet / swarm). During its life a flake drifts
            // downwind and the camera moves (a sailing boat), so the volume is shifted upwind by half the drift and ahead by
            // half the camera's travel: on average the flakes stay centred on the camera.
            Vector3 wind = Wind.currentWind;
            float drift = sleet ? 0.9f : Force >= 3 ? 0.7f : 0.5f;
            // A flake may drift at most ~1x the box side during its life, otherwise in a strong wind most flakes pass the
            // camera only briefly and the storm looks empty: the slant is already extreme (5+ m/s sideways vs 2 m/s falling).
            float maxDrift = side * 1.0f / life;
            float dx = Mathf.Clamp(wind.x * drift, -maxDrift, maxDrift), dz = Mathf.Clamp(wind.z * drift, -maxDrift, maxDrift);
            float fallT = life * 0.5f;
            Vector3 camLocal = space != null ? space.InverseTransformPoint(cam.position) : cam.position;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 v = (camLocal - _lastCam) / dt; v.y = 0f;
            if (v.magnitude < 40f) _camVel = Vector3.Lerp(_camVel, v, Mathf.Clamp01(dt * 1.5f)); // jumps (teleport, load) ignored
            _lastCam = camLocal;
            Vector3 shift = new Vector3(dx, 0f, dz) * fallT - _camVel * fallT;
            Vector3 posLocal = camLocal + Vector3.up * (botCut + hEff * 0.5f - 6f) - shift;
            _go.transform.position = space != null ? space.TransformPoint(posLocal) : posLocal;
            var vel = _ps.velocityOverLifetime;   // all three axes in the same curve mode (TwoConstants), Unity requires it
            vel.x = new ParticleSystem.MinMaxCurve(dx * 0.85f, dx * 1.15f);
            vel.y = new ParticleSystem.MinMaxCurve(-fallMax, -fallMin);
            vel.z = new ParticleSystem.MinMaxCurve(dz * 0.85f, dz * 1.15f);

            float shade = Shade();
            Color tint = sleet ? new Color(0.82f, 0.87f, 0.93f) : Color.white;
            var m2 = _ps.main; m2.startColor = new ParticleSystem.MinMaxGradient(
                new Color(tint.r * shade, tint.g * shade, tint.b * shade, sleet ? 0.3f : 0.45f),
                new Color(tint.r * shade, tint.g * shade, tint.b * shade, sleet ? 0.55f : 0.9f));
            if (!_ps.isEmitting) _ps.Play(true);
            if (_big != null)
            {
                bool bl = !sleet && (Force >= 3 || (Force == 0 && Target() >= 0.9f));
                float bigLife = height / BigFall;
                { var bsh = _big.shape; bsh.scale = new Vector3(side, hEff, side); }
                var bm = _big.main; bm.maxParticles = Mathf.Max(100, max / 12); bm.startLifetime = bigLife;
                bm.startColor = new ParticleSystem.MinMaxGradient(new Color(shade, shade, shade, 0.25f), new Color(shade, shade, shade, 0.5f));
                var be = _big.emission; be.rateOverTime = bl ? _blend * open * max / 12f / bigLife * (hEff / height) : 0f;
                var bv = _big.velocityOverLifetime;
                bv.x = new ParticleSystem.MinMaxCurve(dx * 0.85f, dx * 1.15f);
                bv.y = new ParticleSystem.MinMaxCurve(-BigFall * 1.2f, -BigFall * 0.8f);
                bv.z = new ParticleSystem.MinMaxCurve(dz * 0.85f, dz * 1.15f);
                if (!_big.isEmitting) _big.Play(true);
            }
            Shelter(cam);
        }

        private static Transform _seaPlane;
        // Collision plane (normal up) at the sea level for both flake systems; lifetime loss 1 = the flake vanishes on contact.
        private static void SeaPlane(float sea)
        {
            if (float.IsNaN(sea)) return;
            if (_seaPlane == null)
            {
                var g = new GameObject("cape mercy sea plane");
                UnityEngine.Object.DontDestroyOnLoad(g);
                _seaPlane = g.transform;
                foreach (ParticleSystem ps in new[] { _ps, _big })
                {
                    if (ps == null) continue;
                    var c = ps.collision;
                    c.enabled = true; c.type = ParticleSystemCollisionType.Planes; c.mode = ParticleSystemCollisionMode.Collision3D;
                    c.SetPlane(0, _seaPlane);
                    c.lifetimeLoss = 1f; c.dampen = 1f; c.bounce = 0f; c.quality = ParticleSystemCollisionQuality.High;
                    c.enableDynamicColliders = false;
                }
            }
            _seaPlane.position = new Vector3(0f, sea, 0f);
            _seaPlane.rotation = Quaternion.identity;
        }

        private static bool _sleetLook;
        private static float _lastW2 = -1f;
        private static Vector3 _lastCam, _camVel;

        // 0 = dry snow .. 1 = rain, from the local temperature. The F10 test shows dry snow unless [Weather] ForceTempC is set.
        private static float Wetness()
        {
            if (!CapeMercyWeather.Enabled) return Current == Kind.Sleet ? 0.75f : 0f;
            if (Force > 0 && !CapeMercyWeather.TempForced) return 0f;
            return Mathf.Clamp01(1f - CapeMercyWeather.SnowFraction);
        }

        // Flake brightness: 1 by day, 0.5 at night (flakes must not glow in the dark), a little darker under heavy cloud.
        internal static float Shade()
        {
            float day = 1f;
            if (Sun.sun != null)
            {
                float h = Sun.sun.localTime;
                day = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 7f, h)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(17f, 19f, h)));
            }
            return Mathf.Lerp(0.5f, 1f, day) * Mathf.Lerp(1f, 0.82f, Mathf.Clamp01(Density));
        }

        // Under a roof (house, ship cabin, tall hall) the flakes fade out: 5 rays up (straight and tilted fore / aft / left /
        // right) look for a ceiling within 8 m. The share of rays that hit gives a target (3 of 5 = open, 5 of 5 = covered),
        // and the shelter amount follows it smoothly (in 0.33 s, out 0.5 s), so a doorway does not flicker. A thin boom or
        // sail overhead hits one ray at most, so on deck the snow stays. ShelterAmt (0 open .. 1 covered) scales the emission;
        // the renderer is switched off only when fully covered (hysteresis 0.95 on / 0.8 off).
        private const float ShelterRayM = 8f;
        private static float _nextShelter, _shelterTime, _shelterTarget, _shelterAmt;
        private static int _shelterFrame = -1;
        private static bool _sheltered;
        private static readonly Vector3[] _shelterDirs = new Vector3[5];
        internal static float ShelterAmt { get { return _shelterAmt; } }
        internal static bool Sheltered(Transform cam)
        {
            if (Time.frameCount == _shelterFrame) return _sheltered;      // both effects ask in the same frame
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _shelterTime, 0f, 0.5f);
            _shelterTime = now; _shelterFrame = Time.frameCount;
            if (now >= _nextShelter)
            {
                _nextShelter = now + 0.1f;
                _shelterTarget = ShelterAt(cam.position, cam.forward);
            }
            _shelterAmt = Mathf.MoveTowards(_shelterAmt, _shelterTarget, dt * (_shelterTarget > _shelterAmt ? 3f : 2f));
            if (_sheltered) { if (_shelterAmt < 0.8f) _sheltered = false; }
            else if (_shelterAmt >= 0.95f) _sheltered = true;
            return _sheltered;
        }

        /// <summary>How covered a point is now (0 open .. 1 under a roof), f = any forward. Also used by ColdBreath.</summary>
        internal static float ShelterAt(Vector3 p, Vector3 f)
        {
            f.y = 0f;
            if (f.sqrMagnitude < 0.01f) f = Vector3.forward;
            f.Normalize();
            Vector3 s = new Vector3(f.z, 0f, -f.x);
            _shelterDirs[0] = Vector3.up;
            _shelterDirs[1] = (Vector3.up + f * 0.5f).normalized;
            _shelterDirs[2] = (Vector3.up - f * 0.5f).normalized;
            _shelterDirs[3] = (Vector3.up + s * 0.5f).normalized;
            _shelterDirs[4] = (Vector3.up - s * 0.5f).normalized;
            int hits = 0;
            bool upHit = false;
            for (int i = 0; i < _shelterDirs.Length; i++)
                if (Physics.Raycast(p, _shelterDirs[i], ShelterRayM, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { hits++; if (i == 0) upHit = true; }
            float rays = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, hits / (float)_shelterDirs.Length));
            // At a building only its ROOM shelters (inside the exterior walls, a roof straight above): a porch, steps or eaves
            // keep the snow. Elsewhere (a ship's cabin, the dock) the rays decide alone.
            Transform root = Island.RootTransform;
            int where = root != null ? CapeMercyInteriors.Where(root.InverseTransformPoint(p)) : 0;
            if (where == 2) return 0f;
            if (where == 1 && upHit) return 1f;
            return rays;
        }

        private static void Shelter(Transform cam)
        {
            Sheltered(cam);
            bool hide = _sheltered || SwimEffects.isUnderwater;       // no snow under the surface
            var r = _go.GetComponent<ParticleSystemRenderer>();
            if (r.enabled == hide) r.enabled = !hide;
            if (_big != null)
            {
                var rb = _big.GetComponent<ParticleSystemRenderer>();
                if (rb.enabled == hide) rb.enabled = !hide;
            }
        }

        // Flakes live in the shifting world's space: when the floating origin moves the world, the falling flakes move with
        // it (in plain world space the whole snowfall jumped sideways at every origin shift).
        private static void SimSpace(ParticleSystem.MainModule main)
        {
            if (Refs.shiftingWorld != null)
            {
                main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                main.customSimulationSpace = Refs.shiftingWorld;
            }
            else main.simulationSpace = ParticleSystemSimulationSpace.World;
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
            SimSpace(main);
            main.startLifetime = LifeS; main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.25f), new Color(1f, 1f, 1f, 0.5f));
            main.gravityModifier = 0f;
            var sp = _big.shape;
            sp.enabled = true; sp.shapeType = ParticleSystemShapeType.Box; sp.scale = new Vector3(BoxSide, BoxHeight, BoxSide);
            var vel = _big.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(-BigFall); vel.z = new ParticleSystem.MinMaxCurve(0f);
            var noise = _big.noise;
            noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.22f; noise.quality = ParticleSystemNoiseQuality.Low;
            GrowShrink(_big);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.minParticleSize = 0f;
        }

        // Soft-edged solid disc: the lighthouse glow texture is a gaussian, so a flake showed only a faint tiny core.
        internal static Texture2D FlakeTexture()
        {
            const int N = 64;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    // soft core fading out (no hard disc edge): reads as a flake, not as a dot
                    float a = Mathf.Exp(-d * d * 3.2f) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, d)));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy flake", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        /// <summary>Particle material with our texture (see Build); null when no shader is found. Also used by CapeMercyGroundDrift.</summary>
        internal static Material ParticleMaterial(string name, Texture2D tex)
        {
            Material mat = CfgMat.Value != "legacy" ? RainMaterialCopy() : null;
            if (mat == null)
            {
                Shader sh = null;
                foreach (string n in new[] { "Legacy Shaders/Particles/Alpha Blended", "Particles/Alpha Blended", "Mobile/Particles/Alpha Blended", "Sprites/Default" })
                { sh = Shader.Find(n); if (sh != null) break; }
                if (sh == null) return null;
                mat = new Material(sh);
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                mat.renderQueue = 3050;
            }
            mat.name = name;
            mat.mainTexture = tex;
            return mat;
        }

        private static bool Build()
        {
            try
            {
                Plugin.Note("Snowfall: Unity fog " + RenderSettings.fog + " " + RenderSettings.fogMode + " colour " + RenderSettings.fogColor
                            + " density " + RenderSettings.fogDensity + " linear " + RenderSettings.fogStartDistance + ".." + RenderSettings.fogEndDistance);
                // Material: by default a copy of the game's OWN rain material (its shader treats fog / light like the rest of the
                // game's weather), with our flake texture. Our first flakes used the legacy particle shader and took a warm,
                // brownish tint with distance. Fallback: the legacy shader.
                Material mat = ParticleMaterial("cape mercy snowflake", FlakeTexture());
                if (mat == null) { _failed = true; Plugin.NoteOnce("Snowfall: no particle shader found, no flakes"); return false; }
                _go = new GameObject("cape mercy snowfall");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                _ps = _go.AddComponent<ParticleSystem>();
                _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _ps.main;
                main.loop = true; main.playOnAwake = false;
                SimSpace(main);
                main.startLifetime = LifeS;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.45f), new Color(1f, 1f, 1f, 0.9f));
                main.gravityModifier = 0f;
                var sp = _ps.shape;
                sp.enabled = true; sp.shapeType = ParticleSystemShapeType.Box; sp.scale = new Vector3(BoxSide, BoxHeight, BoxSide);
                var vel = _ps.velocityOverLifetime;
                vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(-2f); vel.z = new ParticleSystem.MinMaxCurve(0f);
                var noise = _ps.noise;
                noise.enabled = true; noise.strength = 0.8f; noise.frequency = 0.22f; noise.quality = ParticleSystemNoiseQuality.Low;
                var col = _ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(1f, 0.9f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
                GrowShrink(_ps);
                var r = _go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.minParticleSize = 0f;
                BuildBig(mat);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                Plugin.Note("Snowfall: flake system built (max " + CfgMax.Value + ", shader " + mat.shader.name + ")");
                return true;
            }
            catch (Exception e) { _failed = true; Plugin.NoteOnce("ERROR building the flakes: " + e); return false; }
        }

        // Flakes born inside the volume must not pop in / out: they grow from 0 and shrink back (works with any shader,
        // also one that ignores the vertex alpha).
        private static void GrowShrink(ParticleSystem ps)
        {
            var so = ps.sizeOverLifetime;
            so.enabled = true;
            var c = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.88f, 1f), new Keyframe(1f, 0f));
            so.size = new ParticleSystem.MinMaxCurve(1f, c);
        }

        // A copy of the game's rain drop material (Weather.rain), or null. Its shader name and properties go to the log.
        private static Material RainMaterialCopy()
        {
            Weather w = Weather.instance;
            if (w == null) return null;
            FieldInfo f = typeof(Weather).GetField("rain", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            ParticleSystem ps = f != null ? f.GetValue(w) as ParticleSystem : null;
            ParticleSystemRenderer pr = ps != null ? ps.GetComponent<ParticleSystemRenderer>() : null;
            Material src = pr != null ? pr.sharedMaterial : null;
            if (src == null || src.shader == null) { Plugin.Note("Snowfall: no rain material, legacy shader used"); return null; }
            var m = new Material(src);
            string props = "";
            foreach (string p in new[] { "_MainTex", "_TintColor", "_Color", "_InvFade", "_EmissionColor" })
                if (m.HasProperty(p)) props += " " + p;
            Plugin.Note("Snowfall: rain material " + src.name + ", shader " + src.shader.name + ", queue " + src.renderQueue + ", props" + props);
            if (!m.HasProperty("_MainTex")) { UnityEngine.Object.Destroy(m); return null; }
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            return m;
        }

        internal static string Describe()
        {
            WeatherStorms ws = WeatherStorms.instance;
            return "would fall: " + Current + ", rain density " + Density.ToString("0.00")
                   + ", snow cover " + CapeMercySeason.Snow.ToString("0.00")
                   + ", region weather " + (ws != null ? ws.outCurrentWeather + " (lerp " + ws.outCurrentLerp.ToString("0.00") + ")" : "?")
                   + ", player inside " + CapeMercyEnv.PlayerInside()
                   + ", flakes: level " + Force + ", blend " + _blend.ToString("0.00") + ", alive " + (_ps != null ? _ps.particleCount : 0) + "+" + (_big != null ? _big.particleCount : 0)
                   + ", max " + CfgMax.Value + ", haze fog x" + CapeMercyEnv.WeatherFog.ToString("0.00") + ", wind " + Wind.currentWind.magnitude.ToString("0.0") + " (" + Wind.currentWind.x.ToString("0.0") + "," + Wind.currentWind.z.ToString("0.0") + ")";
        }
    }
}
