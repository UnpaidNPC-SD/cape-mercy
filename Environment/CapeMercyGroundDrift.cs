using System;
using System.Reflection;
using UnityEngine;

namespace LampOilIsland
{
    // Small weather effects of Cape Mercy on top of the snowfall (docs/weather-plan.md, "PLAN: remaining snow effects"):
    //   blowing snow  low streaks + grains racing over snowy ground and ice in strong wind (BlowingSnow, Whiteout)
    //   sea smoke     soft puffs rising from OPEN water in very cold, calm air (SeaSmoke)
    //   diamond dust  a few glittering ice crystals near the eye on very cold, clear, calm mornings (DiamondDust)
    // Every particle is emitted by script at a point found with a ray from above, so snow never drifts through a house and smoke
    // never rises from the ice. The systems are children of the island root in LOCAL space: origin shifts need no care.
    internal static class CapeMercyGroundDrift
    {
        private static GameObject _go;
        private static ParticleSystem _streak, _grain, _smoke, _dust;
        private static Material _wispMat, _dotMat;
        private static bool _failed, _hidden;
        private static float _sDrift, _sSmoke, _sDust;             // eased strengths 0..1
        private static float _open = 1f;                           // 1 in the open .. 0 under a roof (emission fade)
        private static float _aDrift, _aSmoke, _aDust;             // emission accumulators
        private static Vector3 _sunDir = Vector3.up;
        private static FieldInfo _fLight;
        private static int _rays, _ok;                              // for the F7 report

        internal static void Tick()
        {
            if (_failed) return;
            bool on = CapeMercyWeather.Enabled && GameState.playing && CapeMercyEnv.PlayerInside();
            float wind = Wind.currentWind.magnitude;
            bool test = CapeMercyWeather.Testing;
            CapeMercyWeather.Situation now = CapeMercyWeather.Now;
            bool white = now.HasFlag(CapeMercyWeather.Situation.Whiteout);
            float tDrift = 0f, tSmoke = 0f, tDust = 0f;
            if (on)
            {
                if (white || now.HasFlag(CapeMercyWeather.Situation.BlowingSnow))
                    tDrift = Mathf.Max(test ? 0.7f : 0.15f, Mathf.InverseLerp(10f, 25f, wind));
                if (now.HasFlag(CapeMercyWeather.Situation.SeaSmoke)) tSmoke = CapeMercyWeather.SeaSmokeK;
                if (now.HasFlag(CapeMercyWeather.Situation.DiamondDust)) tDust = 1f;
            }
            float dt = Time.deltaTime;
            _sDrift = Mathf.MoveTowards(_sDrift, tDrift, dt / 5f);
            _sSmoke = Mathf.MoveTowards(_sSmoke, tSmoke, dt / 12f);
            _sDust = Mathf.MoveTowards(_sDust, tDust, dt / 8f);
            if (_sDrift <= 0f && _sSmoke <= 0f && _sDust <= 0f) { _aDrift = _aSmoke = _aDust = 0f; return; }

            Transform root = Island.RootTransform;
            Camera c = Plugin.MainCam;
            if (root == null || c == null || dt <= 0f) return;
            if (_go == null && !Build(root)) return;

            bool hide = CapeMercySnowfall.Sheltered(c.transform);
            _open = 1f - CapeMercySnowfall.ShelterAmt;                // fades the emission under a roof
            if (hide != _hidden)
            {
                _hidden = hide;
                foreach (ParticleSystem p in new[] { _streak, _grain, _smoke, _dust }) p.GetComponent<ParticleSystemRenderer>().enabled = !hide;
            }
            float step = Mathf.Min(dt, 0.1f);                       // no burst after a hitch
            float shade = CapeMercySnowfall.Shade();
            if (_sDrift > 0f) Drift(root, c.transform, step, shade, white, test);
            if (_sSmoke > 0f) Smoke(root, c.transform, step, shade);
            if (_sDust > 0f) Dust(root, c.transform, step, shade);
        }

        // ------------------------------------------------------------ blowing snow
        private static void Drift(Transform root, Transform cam, float dt, float shade, bool white, bool test)
        {
            float dim = shade * shade;                              // unlit streaks must not glow at night
            Vector3 w = Wind.currentWind; w.y = 0f;
            Vector3 dir = w.sqrMagnitude > 0.25f ? w.normalized : Vector3.forward;
            float speed = Mathf.Clamp(w.magnitude * 0.55f, 7f, 16f);
            // gusts: lulls and bursts of a few seconds
            float gust = Mathf.Lerp(0.25f, 1.25f, Mathf.SmoothStep(0f, 1f, Mathf.PerlinNoise(Time.time / 6f, 3.7f)));
            _aDrift += dt * 520f * _sDrift * gust * (white ? 1.8f : 1f) * _open;
            float sea = Sea(root);
            for (; _aDrift >= 1f; _aDrift -= 1f)
            {
                float life = UnityEngine.Random.Range(0.9f, 1.7f);
                Vector3 travel = dir * speed * life;
                Vector3 p = Around(cam.position, 3f, 65f) - travel * 0.5f;   // centred on the camera over its life
                Vector3 a, b;
                if (!Snowy(root, p, sea, test, out a)) continue;
                // The end point must be free too: same height follows the slope; a house or a rock in the way = no streak.
                if (!Snowy(root, p + travel, sea, true, out b))
                {
                    if (b.y > sea + 0.2f) continue;
                    b = new Vector3(p.x + travel.x, a.y, p.z + travel.z);    // blown off the edge of the ice
                }
                if (Mathf.Abs(b.y - a.y) > 2.5f) continue;
                Vector3 vel = root.InverseTransformVector((b - a) / life);
                float top = white ? 1.8f : 0.5f;
                float h = 0.58f + top * UnityEngine.Random.value * UnityEngine.Random.value; // most of it hugs the ground
                var e = new ParticleSystem.EmitParams();
                e.position = root.InverseTransformPoint(a + Vector3.up * h);
                e.velocity = vel;
                e.startLifetime = life;
                e.startSize = UnityEngine.Random.Range(0.5f, 1.1f) * (white ? 1.6f : 1f);
                e.startColor = new Color(dim, dim, dim, UnityEngine.Random.Range(0.18f, 0.4f) * shade);
                _streak.Emit(e, 1);
                for (int i = 0; i < 3; i++)
                {
                    Vector3 off = new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(0f, 0.35f), UnityEngine.Random.Range(-1f, 1f));
                    e.position = root.InverseTransformPoint(a + Vector3.up * h + off);
                    e.velocity = vel * UnityEngine.Random.Range(0.9f, 1.15f);
                    e.startSize = UnityEngine.Random.Range(0.015f, 0.04f);
                    e.startColor = new Color(dim, dim, dim, UnityEngine.Random.Range(0.4f, 0.8f) * shade);
                    _grain.Emit(e, 1);
                }
            }
        }

        // ------------------------------------------------------------ sea smoke
        private static void Smoke(Transform root, Transform cam, float dt, float shade)
        {
            Vector3 w = Wind.currentWind; w.y = 0f;
            Vector3 drift = Vector3.ClampMagnitude(w * 0.15f, 1.8f);
            _aSmoke += dt * 230f * _sSmoke * _open;
            float sea = Sea(root);
            float s = shade * shade;                                // big soft puffs must not glow at night
            for (; _aSmoke >= 1f; _aSmoke -= 1f)
            {
                Vector3 p = Around(cam.position, 8f, 90f);
                // patchy: banks of smoke with clear lanes between them
                Vector3 lp = root.InverseTransformPoint(p);
                float patch = Mathf.PerlinNoise(lp.x / 28f + 500f, lp.z / 28f + 500f + Time.time * 0.01f);
                if (patch < 0.3f || !OpenWater(p, sea)) continue;
                float life = UnityEngine.Random.Range(6f, 10f);
                float size = UnityEngine.Random.Range(4f, 10f);
                var e = new ParticleSystem.EmitParams();
                // The puff grows 0.45 -> 1.35 x its size (radius 0.225 -> 0.675 x size). Born with its underside 0.85 m above the water
                // (wave crests reach +0.3 m, and the drawn sprite was seen dipping about 0.5 m below the 0.35 m margin in game),
                // and rising at the growth rate so the underside stays above that margin.
                float rise = 0.45f * size / life + UnityEngine.Random.Range(0f, 0.1f);
                e.position = root.InverseTransformPoint(new Vector3(p.x, sea + size * 0.225f + 0.85f, p.z));
                e.velocity = root.InverseTransformVector(drift + Vector3.up * rise);
                e.startLifetime = life;
                e.startSize = size;
                e.rotation = UnityEngine.Random.Range(0f, 360f);
                e.angularVelocity = UnityEngine.Random.Range(-8f, 8f);
                e.startColor = new Color(0.93f * s, 0.96f * s, s, UnityEngine.Random.Range(0.26f, 0.5f) * Mathf.InverseLerp(0.25f, 0.6f, patch));
                _smoke.Emit(e, 1);
            }
        }

        // ------------------------------------------------------------ diamond dust
        private static void Dust(Transform root, Transform cam, float dt, float shade)
        {
            ReadSun();
            float sea = Sea(root);
            _aDust += dt * 260f * _sDust * _open;
            Vector3 w = Wind.currentWind; w.y = 0f;
            Vector3 drift = Vector3.ClampMagnitude(w * 0.05f, 0.3f);
            for (; _aDust >= 1f; _aDust -= 1f)
            {
                Vector3 d = UnityEngine.Random.onUnitSphere;
                Vector3 p = cam.position + d * UnityEngine.Random.Range(1.5f, 14f);
                // only over ice or land, never over open water and never below the surface
                Vector3 at;
                if (!Snowy(root, p, sea, true, out at) || p.y < at.y + 0.2f) continue;
                // crystals mirror the sun: brightest when looking towards it, hardly visible away from it
                float sun = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, _sunDir) * 0.5f + 0.5f), 2f);
                var e = new ParticleSystem.EmitParams();
                e.position = root.InverseTransformPoint(p);
                e.velocity = root.InverseTransformVector(drift + new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), -UnityEngine.Random.Range(0.1f, 0.3f), UnityEngine.Random.Range(-0.08f, 0.08f)));
                e.startLifetime = UnityEngine.Random.Range(2f, 4.5f);
                e.startSize = UnityEngine.Random.Range(0.02f, 0.05f);
                e.startColor = new Color(shade, shade, 0.95f * shade, Mathf.Lerp(0.2f, 1f, sun));
                _dust.Emit(e, 1);
            }
        }

        private static void ReadSun()
        {
            if (Sun.sun == null) return;
            if (_fLight == null) _fLight = typeof(Sun).GetField("light", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Light l = _fLight != null ? _fLight.GetValue(Sun.sun) as Light : null;
            if (l != null) _sunDir = -l.transform.forward;
        }

        // ------------------------------------------------------------ where
        private static Vector3 Around(Vector3 c, float rMin, float rMax)
        {
            float a = UnityEngine.Random.value * Mathf.PI * 2f;
            float r = Mathf.Lerp(rMin, rMax, Mathf.Pow(UnityEngine.Random.value, 0.75f)); // denser close to the eye
            return new Vector3(c.x + Mathf.Cos(a) * r, c.y, c.z + Mathf.Sin(a) * r);
        }

        private static float Sea(Transform root)
        {
            float s = IceTide.SeaLevel();
            return float.IsNaN(s) ? root.position.y : s;             // no Crest: the still sea
        }

        private static bool Ray(Vector3 p, float sea, out RaycastHit hit)
        {
            _rays++;
            float top = Mathf.Max(p.y, sea) + 30f;
            return Physics.Raycast(new Vector3(p.x, top, p.z), Vector3.down, out hit, top - sea + 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        // Snow-covered terrain or ice below (world) p. at = the surface point (y = -9999 when there is only water).
        private static bool Snowy(Transform root, Vector3 p, float sea, bool anyCover, out Vector3 at)
        {
            at = new Vector3(p.x, -9999f, p.z);
            RaycastHit hit;
            if (!Ray(p, sea, out hit) || hit.point.y < sea + 0.05f) return false;
            at = hit.point;
            if (hit.collider is TerrainCollider)
            {
                // the visible snow is a second terrain WITHOUT collider, up to Depth() above the ground (SnowSurface.cs)
                Vector3 l = root.InverseTransformPoint(hit.point);
                float cover = CapeMercySnow.CoverAt(l.x, l.z);
                at.y += CapeMercySnow.Depth() * cover;
                if (!anyCover && UnityEngine.Random.value > cover) return false;
                _ok++; return true;
            }
            string n = hit.collider.name;
            if (!n.StartsWith("ice ", StringComparison.Ordinal) && !n.StartsWith("floes ", StringComparison.Ordinal)) return false;
            _ok++;
            return true;
        }

        private static bool OpenWater(Vector3 p, float sea)
        {
            RaycastHit hit;
            if (Ray(p, sea, out hit) && hit.point.y > sea - 0.5f) return false;
            _ok++;
            return true;
        }

        // ------------------------------------------------------------ building
        private static bool Build(Transform root)
        {
            try
            {
                if (_wispMat == null) _wispMat = CapeMercySnowfall.ParticleMaterial("cape mercy wisp", WispTexture());
                if (_dotMat == null) _dotMat = CapeMercySnowfall.ParticleMaterial("cape mercy grain", CapeMercySnowfall.FlakeTexture());
                if (_wispMat == null || _dotMat == null) { _failed = true; Plugin.NoteOnce("Ground drift: no particle shader, off"); return false; }
                _go = new GameObject("cape mercy ground drift");
                _go.transform.SetParent(root, false);
                _hidden = false;
                _streak = Make("streaks", _wispMat, 2600, true, new Keyframe(0f, 0.3f), new Keyframe(0.3f, 1f), new Keyframe(1f, 1.2f));
                _grain = Make("grains", _dotMat, 2000, true, new Keyframe(0f, 1f), new Keyframe(1f, 1f));
                _smoke = Make("sea smoke", _wispMat, 2600, false, new Keyframe(0f, 0.45f), new Keyframe(1f, 1.35f));
                // several short flashes = the glitter of a tumbling crystal
                _dust = Make("diamond dust", _dotMat, 1800, false, new Keyframe(0f, 0f), new Keyframe(0.12f, 0.25f), new Keyframe(0.18f, 1f), new Keyframe(0.24f, 0.2f),
                             new Keyframe(0.45f, 0.3f), new Keyframe(0.5f, 1.2f), new Keyframe(0.56f, 0.2f), new Keyframe(0.76f, 0.25f), new Keyframe(0.81f, 1f), new Keyframe(0.87f, 0.2f), new Keyframe(1f, 0f));
                var n = _smoke.noise;
                n.enabled = true; n.strength = 0.25f; n.frequency = 0.12f; n.quality = ParticleSystemNoiseQuality.Low;
                Plugin.Note("Ground drift: built (shader " + _wispMat.shader.name + ")");
                return true;
            }
            catch (Exception e) { _failed = true; Plugin.NoteOnce("ERROR building the ground drift: " + e); return false; }
        }

        private static ParticleSystem Make(string name, Material mat, int max, bool stretch, params Keyframe[] size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_go.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = false; main.maxParticles = max; main.startSpeed = 0f; main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var em = ps.emission; em.enabled = false;               // only Emit() from the script
            var sh = ps.shape; sh.enabled = false;
            var so = ps.sizeOverLifetime; so.enabled = true; so.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(size));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch) { r.lengthScale = 1f; r.velocityScale = mat == _wispMat ? 0.25f : 0.008f; r.cameraVelocityScale = 0f; }
            r.minParticleSize = 0f; r.maxParticleSize = 3f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play(true);
            return ps;
        }

        // Uneven soft cloud: a gaussian broken up by three octaves of noise, so neighbouring puffs do not read as round blobs.
        private static Texture2D WispTexture()
        {
            const int N = 128;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N, dx = u * 2f - 1f, dy = v * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float f = 0.55f * Mathf.PerlinNoise(u * 4f + 11f, v * 4f + 5f) + 0.3f * Mathf.PerlinNoise(u * 9f + 3f, v * 9f + 17f)
                              + 0.15f * Mathf.PerlinNoise(u * 19f + 7f, v * 19f + 2f);
                    float a = Mathf.Exp(-d * d * 2.6f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.7f, f))
                              * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, d)));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy wisp", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        internal static string Describe()
        {
            string s = "blowing snow " + _sDrift.ToString("0.00") + ", sea smoke " + _sSmoke.ToString("0.00") + ", diamond dust " + _sDust.ToString("0.00")
                + ", rays " + _ok + " / " + _rays + " usable, sea level " + IceTide.SeaLevel().ToString("0.00");
            if (_go != null) s += ", alive " + _streak.particleCount + "+" + _grain.particleCount + " / " + _smoke.particleCount + " / " + _dust.particleCount;
            _rays = _ok = 0;
            return s;
        }
    }
}
