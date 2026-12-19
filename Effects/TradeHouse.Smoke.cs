using System;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Chimney smoke (the user: for the fish house first, later for every chimney). One reusable effect:
    // ChimneySmoke(parent, localPos, size) puts a soft grey particle plume on a chimney top. Every rule-based
    // house gets it through Model.Smokes (BuildingKit.Chimney adds one at the chimney's top), see BuildModel.
    // The plume drifts with the game's wind (read by reflection, every half second); the puff picture is drawn in code.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgSmokeOn;
        private static ConfigEntry<float> _cfgSmokeRate, _cfgSmokeLife, _cfgSmokeSize, _cfgSmokeRise, _cfgSmokeShade, _cfgSmokeAlpha, _cfgSmokeWind;
        private static Material _mSmoke;

        private static void BindSmokeConfig(ConfigFile cfg)
        {
            _cfgSmokeOn = cfg.Bind("Smoke", "Enabled", true, "Smoke from the chimneys (a soft particle plume drifting with the wind).");
            _cfgSmokeRate = cfg.Bind("Smoke", "PuffsPerSecond", 2.5f, "How many puffs leave a chimney every second.");
            _cfgSmokeLife = cfg.Bind("Smoke", "Lifetime", 9f, "Seconds a puff lives (longer = a longer plume).");
            _cfgSmokeSize = cfg.Bind("Smoke", "Size", 1.0f, "Size multiplier of the puffs (a puff starts at about the chimney's width and grows ~4x).");
            _cfgSmokeRise = cfg.Bind("Smoke", "RiseSpeed", 0.9f, "Upward speed of the smoke in m/s.");
            _cfgSmokeShade = cfg.Bind("Smoke", "Shade", 0.62f, "Grey level of the smoke (0 = black, 1 = white).");
            _cfgSmokeAlpha = cfg.Bind("Smoke", "Opacity", 0.9f, "How thick the smoke looks (0..1).");
            _cfgSmokeWind = cfg.Bind("Smoke", "WindDrift", 0.12f, "How strongly the wind bends the plume (0 = straight up).");
            BindZigzagConfig();
            // Ribbon style: a scribbled spiral
            _cfgSmokeStyle = Dev.File.Bind("Smoke", "Style", "Zigzag", "Smoke look: Zigzag (thin angular line, TradeHouse.SmokeZigzag.cs), Ribbon (scribbled spiral) or Puff (soft grey clouds).");
            _cfgRibbonWidth = Dev.File.Bind("Smoke", "RibbonWidth", 0.2f, "Thickness of the scribble line at the chimney in metres.");
            _cfgRibbonWidthEnd = Dev.File.Bind("Smoke", "RibbonWidthEnd", 1.0f, "Thickness of the scribble line at its free end in metres.");
            _cfgRibbonFunnelStart = Dev.File.Bind("Smoke", "RibbonFunnelStart", 0.3f, "Diameter of the scribble at the chimney in metres.");
            _cfgRibbonFunnelCalm = Dev.File.Bind("Smoke", "RibbonFunnelEndCalm", 8f, "Diameter of the scribble at its free end with no wind, in metres.");
            _cfgRibbonFunnelWind = Dev.File.Bind("Smoke", "RibbonFunnelEndWind", 4f, "Diameter at the free end in strong wind (the stretched line is narrower).");
            _cfgRibbonLenCalm = Dev.File.Bind("Smoke", "RibbonLengthCalm", 12f, "Length of the smoke line in metres when there is no wind.");
            _cfgRibbonLenWind = Dev.File.Bind("Smoke", "RibbonLengthWind", 30f, "Extra length in metres in strong wind (length grows with the wind).");
            _cfgRibbonTurns = Dev.File.Bind("Smoke", "RibbonSpiralTurns", 5f, "Turns of the spiral; wind stretches them apart.");
            _cfgRibbonMix = Dev.File.Bind("Smoke", "RibbonSpiralScribble", 0.5f, "How much scribble distorts the spiral (0 = regular spring, 1 = only scribble).");
            _cfgRibbonScribble = Dev.File.Bind("Smoke", "RibbonScribble", 0.5f, "How wild the scribble is (0 = nearly straight, 1 = loopy). Keep it low: tight loops cause graphics bugs.");
            _cfgRibbonBoil = Dev.File.Bind("Smoke", "RibbonBoil", 0.033f, "How fast the scribble changes shape (0 = frozen, 0.033 = calm).");
            _cfgRibbonMinAlpha = Dev.File.Bind("Smoke", "RibbonMinOpacity", 0.35f, "The line never fades below this opacity (0..1).");
            _cfgRibbonNightDim = Dev.File.Bind("Smoke", "RibbonNightBrightness", 0.3f, "Brightness of the scribble at night from 20:00 to 06:00 (1 = as bright as by day).");
            _cfgRibbonLean = Dev.File.Bind("Smoke", "RibbonWindLean", 1.0f, "How far the line leans downwind (0 = straight up).");
        }

        private static ConfigEntry<string> _cfgSmokeStyle;
        private static ConfigEntry<float> _cfgRibbonWidth, _cfgRibbonLenCalm, _cfgRibbonLenWind, _cfgRibbonScribble, _cfgRibbonBoil, _cfgRibbonLean, _cfgRibbonMinAlpha, _cfgRibbonNightDim;
        private static ConfigEntry<float> _cfgRibbonWidthEnd, _cfgRibbonFunnelStart, _cfgRibbonFunnelCalm, _cfgRibbonFunnelWind, _cfgRibbonTurns, _cfgRibbonMix;
        private static Material _mRibbon;

        // a smoke plume at localPos under parent; null if switched off or no particle shader
        internal static GameObject ChimneySmoke(Transform parent, Vector3 localPos, float size)
        {
            if (_cfgSmokeOn == null || !_cfgSmokeOn.Value) return null;
            GameObject go = SmokePlume(parent, localPos, size);
            if (go != null) go.AddComponent<SmokeRange>();
            return go;
        }

        // smoke is a near detail: full up to SmokeFadeFrom, gone at SmokeMaxDistance (metres from the camera)
        private const float SmokeFadeFrom = 750f, SmokeMaxDistance = 1000f;

        private static float SmokeFade(Vector3 at)
        {
            Camera cam = Plugin.MainCam;
            if (cam == null) return 1f;
            return Mathf.Clamp01((SmokeMaxDistance - Vector3.Distance(cam.transform.position, at)) / (SmokeMaxDistance - SmokeFadeFrom));
        }

        // switches the plume's renderer off out of range (any smoke style)
        private sealed class SmokeRange : MonoBehaviour
        {
            private Renderer _r;
            private float _next;

            private void Update()
            {
                if (Time.time < _next) return;
                _next = Time.time + 0.5f;
                if (_r == null) _r = GetComponent<Renderer>();
                if (_r != null) _r.enabled = SmokeFade(transform.position) > 0f;
            }
        }

        private static GameObject SmokePlume(Transform parent, Vector3 localPos, float size)
        {
            if (_cfgSmokeStyle != null && string.Equals(_cfgSmokeStyle.Value, "Zigzag", StringComparison.OrdinalIgnoreCase))
            {
                GameObject zz = ZigzagSmoke(parent, localPos, size);
                if (zz != null) return zz;
            }
            if (_cfgSmokeStyle != null && !string.Equals(_cfgSmokeStyle.Value, "Puff", StringComparison.OrdinalIgnoreCase))
            {
                GameObject rb = RibbonSmoke(parent, localPos, size);
                if (rb != null) return rb;   // no ribbon material: fall back to the puffs
            }
            Material mat = SmokeMaterial();
            if (mat == null) return null;
            var go = new GameObject("chimney smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.identity;
            go.SetActive(false);   // set everything up before it starts playing
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float s = Mathf.Max(0.2f, size) * Mathf.Max(0.1f, _cfgSmokeSize.Value);
            float life = Mathf.Max(1f, _cfgSmokeLife.Value);

            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;                                          // already smoking when you arrive
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.75f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(_cfgSmokeRise.Value * 0.7f, _cfgSmokeRise.Value);
            main.startSize = new ParticleSystem.MinMaxCurve(s * 0.9f, s * 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            float g = Mathf.Clamp01(_cfgSmokeShade.Value);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(g, g, g * 1.02f, 1f), new Color(g * 0.85f, g * 0.85f, g * 0.87f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;  // local: the plume moves with the island when the game shifts the world
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 200;
            main.gravityModifier = -0.01f;

            var em = ps.emission;
            em.rateOverTime = Mathf.Max(0.1f, _cfgSmokeRate.Value);

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 8f;
            sh.radius = s * 0.25f;
            sh.rotation = new Vector3(-90f, 0f, 0f);                     // the cone points up

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.35f, 2.2f), new Keyframe(1f, 4.2f)));

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            float a = Mathf.Clamp01(_cfgSmokeAlpha.Value);
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 1f, 1.03f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a, 0.08f), new GradientAlphaKey(a * 0.7f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = new ParticleSystem.MinMaxCurve(0f);
            force.y = new ParticleSystem.MinMaxCurve(0f);
            force.z = new ParticleSystem.MinMaxCurve(0f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.sortingFudge = 10f;

            go.AddComponent<SmokeWind>().drift = _cfgSmokeWind.Value;
            go.SetActive(true);
            ps.Play(true);
            return go;
        }

        private const int ScribblePoints = 96;

        // one fixed-length scribbled line per chimney (like the smoke in The Long Dark): a LineRenderer whose points are
        // re-drawn a few times a second. It always runs from the chimney to a free end and wanders back and forth in
        // between, so it crosses itself. The wind sets the lean and the length.
        private static GameObject RibbonSmoke(Transform parent, Vector3 localPos, float size)
        {
            Material mat = RibbonMaterial();
            if (mat == null) return null;
            var go = new GameObject("chimney smoke scribble");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.identity;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = ScribblePoints;
            lr.sharedMaterial = mat;
            lr.widthMultiplier = 1f;   // the curve is in metres
            lr.widthCurve = AnimationCurve.Linear(0f, Mathf.Max(0.02f, _cfgRibbonWidth.Value), 1f, Mathf.Max(0.02f, _cfgRibbonWidthEnd.Value));
            lr.numCornerVertices = 2;
            lr.numCapVertices = 0;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            float a = Mathf.Max(Mathf.Clamp01(_cfgRibbonMinAlpha.Value), Mathf.Clamp01(_cfgSmokeAlpha.Value));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.86f, 0.68f), 0f), new GradientColorKey(new Color(1f, 0.82f, 0.64f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a, 0.06f), new GradientAlphaKey(a, 0.5f), new GradientAlphaKey(0f, 1f) });
            lr.colorGradient = g;

            var sc = go.AddComponent<SmokeScribble>();
            sc.line = lr;
            sc.seed = localPos.x * 7.13f + localPos.z * 3.31f + UnityEngine.Random.value * 100f;
            sc.lenCalm = Mathf.Max(2f, _cfgRibbonLenCalm.Value);
            sc.lenWind = Mathf.Max(0f, _cfgRibbonLenWind.Value);
            sc.scribble = Mathf.Max(0f, _cfgRibbonScribble.Value);
            sc.funnelStart = Mathf.Max(0f, _cfgRibbonFunnelStart.Value);
            sc.funnelCalm = Mathf.Max(0f, _cfgRibbonFunnelCalm.Value);
            sc.funnelWind = Mathf.Max(0f, _cfgRibbonFunnelWind.Value);
            sc.turns = Mathf.Max(0f, _cfgRibbonTurns.Value);
            sc.mix = Mathf.Clamp01(_cfgRibbonMix.Value);
            sc.boil = Mathf.Max(0f, _cfgRibbonBoil.Value);
            sc.lean = Mathf.Max(0f, _cfgRibbonLean.Value);
            return go;
        }

        private static Material RibbonMaterial()
        {
            if (_mRibbon != null) return _mRibbon;
            Shader sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Alpha Blended")
                        ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply");
            if (sh == null) { Plugin.NoteOnce("Cape Mercy smoke: no particle shader found, no smoke"); return null; }
            _mRibbon = new Material(sh) { name = "cape mercy chimney smoke ribbon", mainTexture = RibbonTexture(), renderQueue = 3050 };
            if (_mRibbon.HasProperty("_TintColor")) _mRibbon.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            return _mRibbon;
        }

        // across the ribbon (v): a firm core with a slightly soft edge; along it (u) the same everywhere (white)
        private static Texture2D RibbonTexture()
        {
            const int W = 4, H = 32;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = Mathf.Abs((y + 0.5f) / H * 2f - 1f);
                float e = Mathf.Clamp01((1f - v) / 0.45f);
                float al = e * e * (3f - 2f * e);
                for (int x = 0; x < W; x++) px[y * W + x] = new Color32(255, 255, 255, (byte)(al * 255f));
            }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "cape mercy smoke ribbon", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        private static Material SmokeMaterial()
        {
            if (_mSmoke != null) return _mSmoke;
            Shader sh = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Alpha Blended")
                        ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply");
            if (sh == null) { Plugin.NoteOnce("Cape Mercy smoke: no particle shader found, no smoke"); return null; }
            _mSmoke = new Material(sh) { name = "cape mercy chimney smoke", mainTexture = PuffTexture(), renderQueue = 3050 };
            if (_mSmoke.HasProperty("_TintColor")) _mSmoke.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            return _mSmoke;
        }

        // a soft round puff with a cloudy inside (white; the particle colour gives the grey)
        private static Texture2D PuffTexture()
        {
            const int N = 128;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.15f + 30f, y * 0.15f + 11f) * 0.4f;
                    float edge = Mathf.Clamp01(1f - r * (0.85f + 0.35f * n));
                    float a = edge * edge * (3f - 2f * edge) * (0.55f + 0.45f * n);
                    byte c = (byte)(230 + 25 * n);
                    px[y * N + x] = new Color32(c, c, c, (byte)(Mathf.Clamp01(a) * 255f));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy smoke puff", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        // 1 by day, RibbonNightBrightness at night (20:00-06:00, 1 h ramps); the game clock is Sun.sun.localTime (hours)
        private static float Brightness()
        {
            if (Sun.sun == null) return 1f;
            float h = Sun.sun.localTime;
            float night = Mathf.Max(Mathf.Clamp01(h - 19f), Mathf.Clamp01(7f - h));
            return Mathf.Lerp(1f, Mathf.Clamp01(_cfgRibbonNightDim.Value), night);
        }

        // redraws the scribble ~8 times a second: a free end that depends on the wind, and a wandering path to it
        private sealed class SmokeScribble : MonoBehaviour
        {
            public LineRenderer line;
            public float seed, lenCalm, lenWind, scribble, boil, lean, funnelStart, funnelCalm, funnelWind, turns, mix;
            private float _spin;                                    // turns travelled up the spiral
            private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
            private static readonly Color BaseTint = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            private float _tint = -1f;

            private Vector3 _w, _dir = Vector3.right;
            private bool _init;
            private float _next, _last, _t;
            private readonly Vector3[] _pts = new Vector3[ScribblePoints];
            private readonly Vector3[] _cur = new Vector3[ScribblePoints];

            private void Update()
            {
                if (line == null || Time.time < _next) return;
                float dt = _init ? Mathf.Min(1f, Time.time - _last) : 1f;
                _last = Time.time; _next = Time.time + 0.05f;
                Vector3 target = SmokeWind.Current();
                _w = _init ? Vector3.Lerp(_w, target, 1f - Mathf.Exp(-dt * 0.4f)) : target;
                _init = true;
                _t += dt * boil;
                _spin = Mathf.Repeat(_spin + dt / 12f, 1f);               // one turn every 12 s

                float mag = _w.magnitude;
                float k = Mathf.Clamp01(mag / 12f);                       // 0 = calm .. 1 = strong wind
                if (mag > 0.05f) _dir = Vector3.Lerp(_dir, _w / mag, 0.5f).normalized;   // keep the last direction in a calm
                float len = lenCalm + lenWind * k;
                Vector3 axis = (Vector3.up + _dir * (0.15f + 1.1f * k) * lean).normalized;
                Vector3 side = Vector3.Cross(axis, Vector3.up);
                if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                side.Normalize();
                Vector3 up2 = Vector3.Cross(side, axis).normalized;
                // funnel: the sideways swing (radius) grows evenly towards the free end; wind stretches the line and narrows it
                float r0 = 0.5f * funnelStart, r1 = 0.5f * Mathf.Lerp(funnelCalm, funnelWind, k);
                float wild = 2f * scribble;                               // RibbonScribble 0.5 = the set diameters

                for (int i = 0; i < ScribblePoints; i++)
                {
                    float s = i / (float)(ScribblePoints - 1);
                    // progress along the line is not steady: it surges forward and falls back, so the line crosses itself
                    float prog = s + 0.02f * Mathf.Sin(s * 25f + _t * 0.6f + seed) * Mathf.Min(1f, s * 6f);
                    prog = Mathf.Clamp(prog, 0f, 1.02f);
                    float amp = Mathf.Lerp(r0, r1, s) * wild;
                    // a spiral round the axis, distorted by the scribble: uneven loop sizes and spacing, wandering line
                    float x = s * 28f + seed;    // smooth neighbours: no tiny loops
                    float unsteady = (Mathf.PerlinNoise(s * 4f + seed, _t) - 0.5f) * 3f * mix;
                    float ang = 2f * Mathf.PI * (turns * s - _spin) + unsteady;
                    float rad = amp * (1f - 0.5f * mix) * (1f + 0.6f * mix * (Mathf.PerlinNoise(s * 7f + seed + 21f, _t) * 2f - 1f));
                    float o1 = Mathf.Cos(ang) * rad + (Mathf.PerlinNoise(x, _t) * 2f - 1f) * amp * mix;
                    float o2 = Mathf.Sin(ang) * rad + (Mathf.PerlinNoise(x + 53.1f, _t + 9.7f) * 2f - 1f) * amp * mix;
                    // the turns are tilted along the axis, so they read as loops from the side too (stretched flat by the wind)
                    Vector3 world = axis * (len * prog + Mathf.Sin(ang) * rad * 0.5f * Mathf.Min(1f, s * 6f)) + side * o1 + up2 * o2;
                    _pts[i] = transform.InverseTransformVector(world);
                }
                for (int i = 0; i < ScribblePoints; i++) _cur[i] = Vector3.Lerp(_cur[i], _pts[i], 0.2f);   // ease towards the new shape
                line.SetPositions(_cur);
                float b = TradeHouse.Brightness();
                if (Mathf.Abs(b - _tint) > 0.01f)
                {
                    _tint = b;
                    _mpb.SetColor("_TintColor", BaseTint * b);
                    line.SetPropertyBlock(_mpb);
                }
            }
        }

        // bends the plume with the game's wind (Wind.currentWind, read by reflection; no wind found = straight up)
        private sealed class SmokeWind : MonoBehaviour
        {
            public float drift = 0.12f;
            private static FieldInfo _f; private static PropertyInfo _p; private static bool _looked;
            private ParticleSystem _ps;
            private float _next;

            private void Awake() { _ps = GetComponent<ParticleSystem>(); }

            private void Update()
            {
                if (Time.time < _next || _ps == null) return;
                _next = Time.time + 0.5f;
                Vector3 w = ReadWind() * drift;
                var f = _ps.forceOverLifetime;
                f.x = new ParticleSystem.MinMaxCurve(w.x);
                f.z = new ParticleSystem.MinMaxCurve(w.z);
            }

            private static float _cacheT; private static Vector3 _cacheV;
            // the wind, read at most every half second (shared by all chimneys)
            public static Vector3 Current()
            {
                if (Time.time >= _cacheT) { _cacheT = Time.time + 0.5f; _cacheV = ReadWind(); }
                return _cacheV;
            }

            private static Vector3 ReadWind()
            {
                try
                {
                    if (!_looked)
                    {
                        _looked = true;
                        Type t = typeof(PrefabsDirectory).Assembly.GetType("Wind");
                        if (t != null)
                        {
                            _f = t.GetField("currentWind", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                            if (_f == null) _p = t.GetProperty("currentWind", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                        }
                    }
                    object v = _f != null ? _f.GetValue(null) : _p != null ? _p.GetValue(null, null) : null;
                    if (v is Vector3) { Vector3 w = (Vector3)v; w.y = 0f; return w; }
                }
                catch { }
                return Vector3.zero;
            }
        }
    }
}
