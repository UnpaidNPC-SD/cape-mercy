using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace LampOilIsland
{
    // Measures the clouds that are really in the sky: a full report for F7, and a cheap Sample() that decides when the modelled
    // snow may fall (CapeMercyClimateExperiment). Changes nothing itself. The game's cloudDensity is a birth RATE
    // (lower clouds = density / s, upper = 2x density / s), not a cover, so the cover is estimated from the living particles:
    // many directions over the sky, and for each one whether a cloud particle lies in the way.
    internal static class CloudMeter
    {
        private const int ReportRays = 800, SampleRays = 160;
        private const float MinElevationDeg = 10f, LowSkyDeg = 40f;   // the hills and the haze hide what is lower
        private const float SolidPart = 0.42f;                        // cloud textures are streaky and soft: tuned by eye to two screenshots (2026-12-21)
        private static readonly string[] Fields = { "lowerClouds", "upperClouds" };
        private static ParticleSystem.Particle[] _buf = new ParticleSystem.Particle[0];

        /// <summary>Estimated share of the sky (0..1) with a cloud in it at the last Describe(); NaN = not measured.</summary>
        internal static float Cover { get; private set; } = float.NaN;
        internal static int Alive { get; private set; }

        private static Vector3[] _dirs;                               // the cheap sample keeps its arrays
        private static bool[] _hit;
        private static float[] _clear;

        /// <summary>Share of the sky (0..1) with a cloud in it now; NaN = cannot be measured. About 60 000 simple sums: call it every second or two.</summary>
        internal static float Sample()
        {
            if (_dirs == null) { _dirs = Directions(SampleRays); _hit = new bool[SampleRays]; _clear = new float[SampleRays]; }
            for (int i = 0; i < SampleRays; i++) { _hit[i] = false; _clear[i] = 1f; }
            if (!MeasureAll(_dirs, _hit, _clear, null)) return float.NaN;
            int n = 0;
            foreach (bool h in _hit) if (h) n++;
            return n / (float)SampleRays;
        }

        private static Vector3[] Directions(int rays)
        {
            var dirs = new Vector3[rays];
            float yMin = Mathf.Sin(MinElevationDeg * Mathf.Deg2Rad);
            for (int i = 0; i < rays; i++)                            // even spread over the sky (golden angle spiral)
            {
                float y = Mathf.Lerp(yMin, 1f, (i + 0.5f) / rays), r = Mathf.Sqrt(1f - y * y), a = i * 2.39996323f;
                dirs[i] = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            }
            return dirs;
        }

        // Both cloud layers; the report text only when sb is given. False = no camera, weather or cloud system.
        private static bool MeasureAll(Vector3[] dirs, bool[] hit, float[] clear, StringBuilder sb)
        {
            Camera cam = Plugin.MainCam;
            if (cam == null || Systems() == null) return false;
            Vector3 eye = cam.transform.position;
            foreach (ParticleSystem ps in _systems) Measure(ps, eye, dirs, hit, clear, sb);
            return _systems.Length > 0;
        }

        /// <summary>The game's cloud particle systems (both sky layers); null = no weather yet.</summary>
        internal static ParticleSystem[] Systems()
        {
            Weather w = Weather.instance;
            if (w == null) return null;
            if (_systems == null || _owner != w || System.Array.Exists(_systems, p => p == null))
            {
                var list = new System.Collections.Generic.List<ParticleSystem>();
                foreach (string name in Fields)
                {
                    FieldInfo f = typeof(Weather).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    ParticleSystem root = f != null ? f.GetValue(w) as ParticleSystem : null;
                    if (root != null) list.AddRange(root.GetComponentsInChildren<ParticleSystem>(true));
                }
                _systems = list.ToArray(); _owner = w;
            }
            return _systems;
        }
        private static ParticleSystem[] _systems;
        private static Weather _owner;

        internal static string Describe()
        {
            const int Rays = ReportRays;
            Cover = float.NaN; Alive = 0;
            var hit = new bool[Rays];
            var clear = new float[Rays];                              // light left along each direction, 1 = open sky
            for (int i = 0; i < Rays; i++) clear[i] = 1f;
            Vector3[] dirs = Directions(Rays);
            var sb = new StringBuilder();
            if (!MeasureAll(dirs, hit, clear, sb)) return "not measured (no camera, weather or cloud system)";

            int all = 0, low = 0, lowHit = 0; float opaque = 0f;
            float yLow = Mathf.Sin(LowSkyDeg * Mathf.Deg2Rad);
            for (int i = 0; i < Rays; i++)
            {
                if (hit[i]) all++;
                opaque += 1f - clear[i];
                if (dirs[i].y < yLow) { low++; if (hit[i]) lowHit++; }
            }
            Cover = all / (float)Rays;
            return "estimated cover " + Pct(Cover) + " (low sky " + MinElevationDeg + "-" + LowSkyDeg + " deg: " + Pct(lowHit / (float)Mathf.Max(1, low))
                + "), weighted by opacity " + Pct(opaque / Rays) + ", living clouds " + Alive + sb;
        }

        private static void Measure(ParticleSystem ps, Vector3 eye, Vector3[] dirs, bool[] hit, float[] clear, StringBuilder sb)
        {
            var main = ps.main;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            bool drawn = rend != null && rend.enabled && ps.gameObject.activeInHierarchy;
            if (_buf.Length < ps.particleCount) _buf = new ParticleSystem.Particle[ps.particleCount + 64];
            int n = ps.GetParticles(_buf);
            if (sb != null) Alive += n;

            Transform space = main.simulationSpace == ParticleSystemSimulationSpace.Local ? ps.transform
                : main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace : null;
            Vector3 sc = main.scalingMode == ParticleSystemScalingMode.Hierarchy ? ps.transform.lossyScale
                : main.scalingMode == ParticleSystemScalingMode.Local ? ps.transform.localScale : Vector3.one;
            float scale = Mathf.Max(Mathf.Abs(sc.x), Mathf.Abs(sc.y), Mathf.Abs(sc.z));
            bool flat = rend != null && rend.renderMode == ParticleSystemRenderMode.HorizontalBillboard;
            Material mat = rend != null ? rend.sharedMaterial : null;
            float tint = mat == null ? 1f : mat.HasProperty("_TintColor") ? mat.GetColor("_TintColor").a : mat.HasProperty("_Color") ? mat.GetColor("_Color").a : 1f;

            float sizeSum = 0f, alphaSum = 0f, distSum = 0f, elevSum = 0f, lifeSum = 0f;
            for (int k = 0; k < n; k++)
            {
                ParticleSystem.Particle p = _buf[k];
                Vector3 to = (space != null ? space.TransformPoint(p.position) : p.position) - eye;
                float size = p.GetCurrentSize(ps) * scale, alpha = p.GetCurrentColor(ps).a / 255f, dist = to.magnitude;
                sizeSum += size; alphaSum += alpha; distSum += dist; lifeSum += p.startLifetime;
                elevSum += Mathf.Asin(Mathf.Clamp(to.y / Mathf.Max(dist, 0.01f), -1f, 1f)) * Mathf.Rad2Deg;
                float radius = size * 0.5f;
                if (!drawn || radius <= 0f || alpha < 0.02f) continue;
                for (int i = 0; i < dirs.Length; i++)
                {
                    float t = flat ? to.y / dirs[i].y : Vector3.Dot(dirs[i], to);
                    if (t <= 0f) continue;
                    float q = (dirs[i] * t - to).magnitude / radius;  // 0 = middle of the cloud, 1 = its rim
                    if (q >= 1f) continue;
                    clear[i] *= 1f - alpha * Mathf.Clamp01(tint) * (1f - q * q);
                    if (q < SolidPart && alpha > 0.1f) hit[i] = true;
                }
            }

            if (sb == null) return;
            float m = Mathf.Max(1, n);
            sb.Append("; " + ps.name + ": " + n + " alive of max " + main.maxParticles + (drawn ? "" : " (NOT DRAWN)") + ", " + CloudRevive.State(ps)
                + ", born " + F(ps.emission.rateOverTime.constantMax) + "/s, life " + F(lifeSum / m) + " s, speed x" + F(main.simulationSpeed)
                + ", size " + F(sizeSum / m) + " m, alpha " + F(alphaSum / m) + " x tint " + F(tint)
                + ", distance " + F(distSum / m) + " m, elevation " + F(elevSum / m) + " deg, start colour " + main.startColor.colorMax
                + ", " + main.simulationSpace + "/" + main.scalingMode + (rend != null ? "/" + rend.renderMode : "") + (mat != null ? ", " + mat.shader.name : ""));
        }

        private static string Pct(float v) { return (v * 100f).ToString("0", CultureInfo.InvariantCulture) + "%"; }
        private static string F(float v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }
    }
}
