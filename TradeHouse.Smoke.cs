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
            // Ribbon style (default): a thin, hand-drawn looking zigzag line like the smoke in The Long Dark
            _cfgSmokeStyle = Dev.File.Bind("Smoke", "Style", "Ribbon", "Smoke look: Ribbon (thin zigzag line) or Puff (soft grey clouds).");
            _cfgRibbonRate = Dev.File.Bind("Smoke", "RibbonCount", 1f, "How many ribbons are alive at once per chimney (1 = a single line).");
            _cfgRibbonLife = Dev.File.Bind("Smoke", "RibbonLifetime", 24f, "Seconds a ribbon lives (with RibbonRise this sets its length).");
            _cfgRibbonRise = Dev.File.Bind("Smoke", "RibbonRise", 1.2f, "Upward speed of the ribbon in m/s (length = speed x lifetime, about 29 m).");
            _cfgRibbonWidth = Dev.File.Bind("Smoke", "RibbonWidth", 0.4f, "Thickness of the ribbon line in metres.");
            _cfgRibbonZigzag = Dev.File.Bind("Smoke", "RibbonZigzag", 1.0f, "How wild the zigzag is (0 = nearly straight).");
            _cfgRibbonWind = Dev.File.Bind("Smoke", "RibbonWindDrift", 0.2f, "Sideways speed = wind x this (the ribbon leans with the wind).");
        }

        private static ConfigEntry<string> _cfgSmokeStyle;
        private static ConfigEntry<float> _cfgRibbonRate, _cfgRibbonLife, _cfgRibbonRise, _cfgRibbonWidth, _cfgRibbonZigzag, _cfgRibbonWind;
        private static Material _mRibbon;

        // a smoke plume at localPos under parent; null if switched off or no particle shader
        internal static GameObject ChimneySmoke(Transform parent, Vector3 localPos, float size)
        {
            if (_cfgSmokeOn == null || !_cfgSmokeOn.Value) return null;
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

        // thin zigzag ribbon: a few long-lived invisible particles that each leave a trail (the ribbon);
        // strong noise + a long minimum vertex distance make the trail an angular, pencil-drawn line
        private static GameObject RibbonSmoke(Transform parent, Vector3 localPos, float size)
        {
            Material mat = RibbonMaterial();
            if (mat == null) return null;
            var go = new GameObject("chimney smoke ribbon");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.rotation = Quaternion.identity;
            go.SetActive(false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float life = Mathf.Max(4f, _cfgRibbonLife.Value);
            float rise = Mathf.Max(0.2f, _cfgRibbonRise.Value);
            float zig = Mathf.Max(0f, _cfgRibbonZigzag.Value);

            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.97f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(rise * 0.85f, rise);
            main.startSize = Mathf.Max(0.01f, _cfgRibbonWidth.Value);     // the trail width follows the particle size
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.86f, 0.68f, 1f), new Color(1f, 0.80f, 0.62f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 6;
            main.gravityModifier = 0f;

            var em = ps.emission;
            em.rateOverTime = Mathf.Max(0.5f, _cfgRibbonRate.Value) / life;   // ~N ribbons alive at once

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 3f;
            sh.radius = Mathf.Max(0.2f, size) * 0.08f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            // fade in at the chimney, fade out before the end of life
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var lg = new Gradient();
            lg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.04f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(lg);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 1.4f * zig;
            noise.frequency = 0.55f;
            noise.scrollSpeed = 0.35f;
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            // the wind pushes at a steady speed (SmokeWind updates it); world space so it matches the game's wind
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);

            var tr = ps.trails;
            tr.enabled = true;
            tr.mode = ParticleSystemTrailMode.PerParticle;
            tr.ratio = 1f;
            tr.lifetime = new ParticleSystem.MinMaxCurve(1f);            // the trail spans the particle's whole life
            tr.minVertexDistance = 1.0f;                                  // ~1 m straight pieces = the angular look
            tr.worldSpace = false;
            tr.dieWithParticles = true;
            tr.textureMode = ParticleSystemTrailTextureMode.Stretch;
            tr.sizeAffectsWidth = true;
            tr.sizeAffectsLifetime = false;
            tr.inheritParticleColor = true;
            tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.9f)));
            var tg = new Gradient();
            float a = Mathf.Clamp01(_cfgSmokeAlpha.Value);
            tg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a * 0.85f, 0.12f), new GradientAlphaKey(a, 1f) });
            tr.colorOverTrail = new ParticleSystem.MinMaxGradient(tg);   // 0 = the head (thin, transparent), 1 = the chimney end

            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.None;               // only the trails are drawn
            pr.sharedMaterial = mat;
            pr.trailMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.sortingFudge = 10f;

            var sw = go.AddComponent<SmokeWind>();
            sw.ribbon = true;
            sw.drift = _cfgRibbonWind.Value;
            go.SetActive(true);
            ps.Play(true);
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

        // bends the plume with the game's wind (Wind.currentWind, read by reflection; no wind found = straight up)
        private sealed class SmokeWind : MonoBehaviour
        {
            public float drift = 0.12f;
            public bool ribbon;
            private static FieldInfo _f; private static PropertyInfo _p; private static bool _looked;
            private ParticleSystem _ps;
            private float _next;

            private void Awake() { _ps = GetComponent<ParticleSystem>(); }

            private void Update()
            {
                if (Time.time < _next || _ps == null) return;
                _next = Time.time + 0.5f;
                Vector3 w = ReadWind() * drift;
                if (ribbon)
                {
                    w = Vector3.ClampMagnitude(w, 3f);           // steady sideways speed (a force would run away over a 24 s life)
                    var v = _ps.velocityOverLifetime;
                    v.x = new ParticleSystem.MinMaxCurve(w.x);
                    v.z = new ParticleSystem.MinMaxCurve(w.z);
                    return;
                }
                var f = _ps.forceOverLifetime;
                f.x = new ParticleSystem.MinMaxCurve(w.x);
                f.z = new ParticleSystem.MinMaxCurve(w.z);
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
