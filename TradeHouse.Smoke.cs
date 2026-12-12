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
            _cfgSmokeAlpha = cfg.Bind("Smoke", "Opacity", 0.45f, "How thick the smoke looks (0..1).");
            _cfgSmokeWind = cfg.Bind("Smoke", "WindDrift", 0.12f, "How strongly the wind bends the plume (0 = straight up).");
        }

        // a smoke plume at localPos under parent; null if switched off or no particle shader
        internal static GameObject ChimneySmoke(Transform parent, Vector3 localPos, float size)
        {
            if (_cfgSmokeOn == null || !_cfgSmokeOn.Value) return null;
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
