using UnityEngine;

namespace LampOilIsland
{
    // Snow whirling up inside a shaken snow globe (docs/snowglobes.md; called by SnowGlobe on right click while held).
    // One small burst of flakes (CapeMercySnowfall's flake texture and material) in the globe's own space: it moves with
    // the globe, drifts down with a little swirl, settles on the snow floor and fades. Made on the first shake of a globe,
    // reused after; nothing runs while the globe is not shaken. Drawn before the glass (render queue under 3000).
    internal static class GlobeSnow
    {
        private const string Name = "snow globe flakes";
        private const int Flakes = 160;
        private static Material _mat;

        // centreY = glass centre, floorY = snow floor top, radius = glass radius (all in the globe's local space)
        internal static void Shake(Transform globe, float centreY, float floorY, float radius)
        {
            Transform t = globe.Find(Name);
            ParticleSystem ps = t != null ? t.GetComponent<ParticleSystem>() : Make(globe, centreY, floorY, radius);
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(true);
        }

        private static ParticleSystem Make(Transform globe, float centreY, float floorY, float radius)
        {
            if (_mat == null)
            {
                _mat = CapeMercySnowfall.ParticleMaterial("snow globe flakes", CapeMercySnowfall.FlakeTexture());
                if (_mat == null) { Plugin.Note("snow globe flakes ERROR: no particle shader."); return null; }
                _mat.renderQueue = 2990;   // before the glass (3000)
                _mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                if (_mat.mainTexture != null) _mat.mainTexture.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            var go = new GameObject(Name);
            go.transform.SetParent(globe, false);
            go.transform.localPosition = new Vector3(0f, centreY + radius * 0.15f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var keep = go.AddComponent<GlobeSnowKeeper>();
            keep.Ps = ps; keep.Centre = new Vector3(0f, -radius * 0.15f, 0f); keep.Radius = radius * 0.86f;

            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = 0.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.0035f, 0.0075f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.8f), Color.white);
            main.gravityModifier = 0f;
            main.maxParticles = Flakes + 20;

            var em = ps.emission;
            em.enabled = true; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Flakes) });

            var sh = ps.shape;
            sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius * 0.45f; sh.radiusThickness = 1f;

            // the shake throws them out fast; the "water" slows them down, then they sink with a little swirl
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true; lim.limit = 0.02f; lim.dampen = 0.12f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(0f); vel.y = new ParticleSystem.MinMaxCurve(-0.016f); vel.z = new ParticleSystem.MinMaxCurve(0f);
            var noise = ps.noise;
            noise.enabled = true; noise.strength = 0.035f; noise.frequency = 3f; noise.scrollSpeed = 0.3f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            // they come to rest on the snow floor
            var floor = new GameObject("snow globe flake floor").transform;
            floor.SetParent(globe, false);
            floor.localPosition = new Vector3(0f, floorY + 0.002f, 0f);
            var col = ps.collision;
            col.enabled = true; col.type = ParticleSystemCollisionType.Planes; col.SetPlane(0, floor);
            col.dampen = 1f; col.bounce = 0f; col.lifetimeLoss = 0f; col.radiusScale = 0.5f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.minParticleSize = 0f;
            return ps;
        }
    }

    // Keeps the flakes inside the glass: any flake past the inner glass radius is put back on it and loses its outward speed.
    // Works only while flakes are alive (one count check per frame otherwise).
    internal sealed class GlobeSnowKeeper : MonoBehaviour
    {
        internal ParticleSystem Ps;
        internal Vector3 Centre;   // glass centre in the particle system's space
        internal float Radius;
        private ParticleSystem.Particle[] _buf;

        private void LateUpdate()
        {
            if (Ps == null || Ps.particleCount == 0) return;
            if (_buf == null || _buf.Length < Ps.main.maxParticles) _buf = new ParticleSystem.Particle[Ps.main.maxParticles];
            int n = Ps.GetParticles(_buf);
            float r2 = Radius * Radius;
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                Vector3 d = _buf[i].position - Centre;
                float m = d.sqrMagnitude;
                if (m <= r2) continue;
                Vector3 o = d / Mathf.Sqrt(m);
                _buf[i].position = Centre + o * Radius;
                Vector3 v = _buf[i].velocity;
                float out_ = Vector3.Dot(v, o);
                if (out_ > 0f) _buf[i].velocity = v - o * (out_ * 1.5f);
                changed = true;
            }
            if (changed) Ps.SetParticles(_buf, n);
        }
    }
}
