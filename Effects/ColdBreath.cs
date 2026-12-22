using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Visible breath in cold air (docs/effects.md "Cold breath"): the player's and that of our NPCs, only in Cape Mercy's own region.
    // How dense it is comes from the temperature at the mouth: AirTemperature, in our buildings the room's own. Other roofs (a ship's
    // cabin, houses of other islands) have no known temperature and count as warm.
    // All puffs share one particle system that only DRAWS: they are moved here, in the shifting world's space (an origin shift
    // moves them along). A puff starts with the speed of the mouth (a walking player, a sailing ship) and is slowed to the
    // wind's, and it fades close to the eye, so walking or sailing into one's own breath never flashes over the screen.
    // Seen from outside (BoatCamera.on) the player's breath comes from the game's pipe smoke point (PipeExhaleEffect): the
    // Sailwind Player Model mod puts it at the figure's mouth. Not put there = no figure to be seen = no breath.
    internal static class ColdBreath
    {
        private const float WarmC = 7f, FreezeC = 0f, DeepC = -15f;   // none above WarmC, FreezeShare at FreezeC, full at DeepC
        private const float FreezeShare = 0.25f;
        private const float RestCycle = 4f, RunCycle = 2f;            // seconds per breath
        private const float ExhaleFrom = 0.55f, ExhaleTo = 0.85f;     // share of a cycle (NpcLife's chest falls after 0.5)
        private const float PuffEvery = 0.12f;                        // seconds between the puffs of one exhale
        private const float PuffAlpha = 0.2f;
        private const float NpcRange = 12f;
        private const int Max = 128;

        private struct Puff { public Vector3 Pos, Vel, Air; public float Age, Life, Size, Grow, Alpha, Rot, Spin; }

        private static ConfigEntry<bool> _cfgOn;
        private static ConfigEntry<float> _cfgStrength;
        private static readonly Puff[] _puffs = new Puff[Max];
        private static readonly ParticleSystem.Particle[] _draw = new ParticleSystem.Particle[Max];
        private static int _count;
        private static ParticleSystem _ps;
        private static Transform _space;
        private static bool _failed;

        private static float _nextTemp, _outC, _cold;                 // the air outside; _cold: its density, 0 none .. 1 full
        private static float _phase, _nextPuff, _effort, _warmRoof;
        private static float _nextRoom, _roomC, _mouthC;              // the temperature at the player's mouth: wanted, now
        private static bool _inRoom;
        private static Vector3 _lastCam, _camVel;
        private static bool _hasLast;

        // the figure's mouth, seen from outside (in the space of the puffs)
        private static bool _hooked, _mouthSeen, _outside;
        private static Vector3 _mouthPos, _mouthDir;
        private static float _nextRoof, _roof, _roofTarget;

        internal static void BindConfig()
        {
            _cfgOn = Dev.User.Bind("Breath", "Enabled", true, "Visible breath in cold air in Cape Mercy's region (the player and the people there).");
            _cfgStrength = Dev.User.Bind("Breath", "Strength", 1f, new ConfigDescription(
                "How dense the visible breath is (1 = normal).", new AcceptableValueRange<float>(0.2f, 2f)));
        }

        internal static void Tick()
        {
            if (_cfgOn == null || _failed) return;
            Camera cam = Plugin.MainCam;
            if (!_cfgOn.Value || !GameState.playing || GameState.currentlyLoading || cam == null || Refs.shiftingWorld == null)
            {
                Clear();
                _cold = 0f; _nextTemp = 0f; _hasLast = false;
                return;
            }
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;
            if (!_hooked) { _hooked = true; Application.onBeforeRender += ReadMouth; }
            Transform eye = cam.transform;
            if (Time.time >= _nextTemp)
            {
                _nextTemp = Time.time + 1f;
                _outC = AirTemperature.At(eye);
                _cold = CapeMercyEnv.PlayerInside() ? Density(_outC) : 0f;   // other regions: none. No room is colder than the air outside
            }
            if (_cold > 0f && (_ps != null || Build())) Player(eye, dt);
            else _hasLast = false;
            if (_ps != null) Move(eye, dt);
        }

        private static float Density(float c)
        {
            if (c >= WarmC) return 0f;
            return c >= FreezeC ? FreezeShare * Mathf.InverseLerp(WarmC, FreezeC, c)
                                : Mathf.Lerp(FreezeShare, 1f, Mathf.InverseLerp(FreezeC, DeepC, c));
        }

        // ------------------------------------------------------------ who breathes

        // The mod sets the mouth point in LateUpdate, but the point hangs on the camera and moves off with it in the next Update:
        // read it in between, and before the mod's own last camera step (order 0).
        [BeforeRenderOrder(-1000)]
        private static void ReadMouth()
        {
            _mouthSeen = false;
            if (!BoatCamera.on || _space == null || Refs.observerMirror == null || PipeExhaleEffect.instance == null) return;
            Camera cam = Plugin.MainCam;
            if (cam == null) return;
            Transform t = PipeExhaleEffect.instance.transform;
            if ((t.position - Refs.observerMirror.transform.position).sqrMagnitude > 1.5f * 1.5f) return;   // not at the player
            if ((t.position - cam.transform.position).sqrMagnitude < 0.6f * 0.6f) return;                   // still at the camera
            _mouthPos = _space.InverseTransformPoint(t.position);
            _mouthDir = _space.InverseTransformDirection(t.forward);
            _mouthSeen = true;
        }

        private static void Player(Transform eye, float dt)
        {
            bool outside = BoatCamera.on;
            if (outside != _outside) { _outside = outside; _hasLast = false; _mouthSeen = false; _nextRoof = _nextRoom = 0f; }   // the view changed: no jump in speed
            if (outside && !_mouthSeen) { _hasLast = false; return; }
            Vector3 mouth, dir;
            if (outside)
            {
                mouth = _space.TransformPoint(_mouthPos);
                dir = (_space.TransformDirection(_mouthDir) + Vector3.down * 0.25f).normalized;
            }
            else
            {
                mouth = eye.position + eye.forward * 0.14f - eye.up * 0.11f;
                dir = (eye.forward - eye.up * 0.25f).normalized;
            }
            Vector3 p = outside ? _mouthPos : _space.InverseTransformPoint(eye.position);
            Vector3 v = _hasLast ? (p - _lastCam) / dt : Vector3.zero;
            if (v.sqrMagnitude > 900f) v = Vector3.zero;              // put somewhere else, not moved
            _camVel = _hasLast ? Vector3.Lerp(_camVel, v, 1f - Mathf.Exp(-10f * dt)) : Vector3.zero;
            _lastCam = p; _hasLast = true;

            // out of breath after about 6 s of running, calm again after about 15 s
            bool running = GameInput.GetKey(InputName.Run) && Refs.charController != null && Refs.charController.velocity.sqrMagnitude > 1f;
            _effort = Mathf.MoveTowards(_effort, running ? 1f : 0f, dt / (running ? 6f : 15f));

            if (Time.time >= _nextRoom)
            {
                _nextRoom = Time.time + 0.25f;
                _roomC = AirTemperature.InRoom(_outC, mouth, out _inRoom);
            }
            _mouthC = Mathf.Lerp(_mouthC, _roomC, 1f - Mathf.Exp(-2f * dt));   // a doorway is no sharp edge
            float cold = Density(_mouthC);
            float shelter = Shelter(eye, mouth, dir, dt);
            _warmRoof = Mathf.MoveTowards(_warmRoof, _inRoom ? 0f : shelter, dt);

            float before = _phase;
            _phase += dt / Mathf.Lerp(RestCycle, RunCycle, _effort);
            if (_phase >= 1f) _phase = Random.Range(0f, 0.12f);       // never quite even
            if (before < ExhaleFrom && _phase >= ExhaleFrom) _nextPuff = 0f;
            bool under = outside ? PlayerSwimming.swimming && !PlayerSwimming.swimmingOnSurface : SwimEffects.isUnderwater;
            if (under || GameState.sleeping || cold <= 0f || _warmRoof > 0.95f) return;
            if (_phase < ExhaleFrom || _phase > ExhaleTo || Time.time < _nextPuff) return;
            _nextPuff = Time.time + PuffEvery;

            Exhale(mouth, dir, _camVel, 1f - shelter, cold, (1f - _warmRoof) * Mathf.Lerp(1f, 1.2f, _effort), Mathf.Lerp(0.9f, 1.4f, _effort));
        }

        // in the player's own view the snowfall's shelter (measured at the camera), from outside our own at the figure's head
        private static float Shelter(Transform eye, Vector3 mouth, Vector3 dir, float dt)
        {
            if (!_outside)
            {
                CapeMercySnowfall.Sheltered(eye);
                return _roof = CapeMercySnowfall.ShelterAmt;
            }
            if (Time.time >= _nextRoof)
            {
                _nextRoof = Time.time + 0.2f;
                _roofTarget = CapeMercySnowfall.ShelterAt(mouth + Vector3.up * 0.3f, dir);   // from over the head
            }
            return _roof = Mathf.MoveTowards(_roof, _roofTarget, dt * 2f);
        }

        /// <summary>One frame of an NPC's breathing in still air, by the temperature of its room. phase = 0..1 of its breath (breathes out from 0.5 on);
        /// nextPuff is the caller's own timer.</summary>
        internal static void Npc(Vector3 mouth, Vector3 dir, float phase, ref float nextPuff)
        {
            if (_ps == null || _cold <= 0f || phase < ExhaleFrom || phase > ExhaleTo || Time.time < nextPuff) return;
            Camera cam = Plugin.MainCam;
            if (cam == null || (cam.transform.position - mouth).sqrMagnitude > NpcRange * NpcRange) return;
            nextPuff = Time.time + PuffEvery;
            bool room;
            float cold = Density(AirTemperature.InRoom(_outC, mouth, out room));
            if (cold > 0f) Exhale(mouth, dir, Vector3.zero, 0f, cold, 1f, 0.8f);
        }

        // mouth, dir: world; carried: the mouth's own speed in the shifting world's space; open: 0 = still air, 1 = the full wind;
        // cold: Density at the mouth
        private static void Exhale(Vector3 mouth, Vector3 dir, Vector3 carried, float open, float cold, float amount, float speed)
        {
            if (_count >= Max) return;
            Vector3 wind = Wind.currentWind; wind.y = 0f;
            wind = Vector3.ClampMagnitude(wind * 0.5f, 7f) * open;    // weaker at head height than aloft
            float w = wind.magnitude;
            dir = (dir + Random.insideUnitSphere * 0.12f).normalized;
            _puffs[_count++] = new Puff
            {
                Pos = _space.InverseTransformPoint(mouth),
                Vel = carried + _space.InverseTransformDirection(dir) * speed * Random.Range(0.8f, 1.15f),
                Air = _space.InverseTransformDirection(wind + Vector3.up * 0.1f),
                Life = Mathf.Lerp(1.2f, 2.5f, cold) * Random.Range(0.8f, 1.1f) / (1f + 0.15f * w),
                Size = Random.Range(0.05f, 0.08f),
                Grow = Random.Range(0.3f, 0.5f),
                Alpha = PuffAlpha * cold * amount * Random.Range(0.75f, 1.1f),
                Rot = Random.Range(0f, 360f),
                Spin = Random.Range(-25f, 25f)
            };
        }

        // ------------------------------------------------------------ the puffs

        private static void Move(Transform eye, float dt)
        {
            if (_count == 0)
            {
                if (_ps.particleCount > 0) _ps.Clear();
                return;
            }
            Vector3 cam = _space.InverseTransformPoint(eye.position);
            float shade = CapeMercySnowfall.Shade();                  // must not glow at night
            float strength = SwimEffects.isUnderwater ? 0f : _cfgStrength.Value * Mathf.Lerp(0.6f, 1f, shade);
            float slow = 1f - Mathf.Exp(-2.5f * dt);
            for (int i = 0; i < _count; i++)
            {
                Puff q = _puffs[i];
                q.Age += dt;
                if (q.Age >= q.Life) { _puffs[i--] = _puffs[--_count]; continue; }
                q.Vel = Vector3.Lerp(q.Vel, q.Air, slow);
                q.Pos += q.Vel * dt;
                q.Rot += q.Spin * dt;
                _puffs[i] = q;

                float k = q.Age / q.Life;
                float a = q.Alpha * strength * Mathf.Clamp01(q.Age / 0.12f) * (1f - k) * (1f - k)
                        * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.5f, (q.Pos - cam).magnitude));
                var d = new ParticleSystem.Particle();
                d.position = q.Pos;
                d.startSize = q.Size + q.Grow * Mathf.Sqrt(k);
                d.rotation = q.Rot;
                d.startColor = new Color(0.95f * shade, 0.98f * shade, shade, Mathf.Clamp01(a));
                d.startLifetime = 10f; d.remainingLifetime = 5f;      // the system itself never ends one
                _draw[i] = d;
            }
            _ps.SetParticles(_draw, _count);
        }

        private static void Clear()
        {
            _count = 0;
            if (_ps != null && _ps.particleCount > 0) _ps.Clear();
        }

        private static bool Build()
        {
            Material mat = CapeMercySnowfall.ParticleMaterial("cape mercy breath", PuffTexture());
            if (mat == null) { _failed = true; Plugin.NoteOnce("Cold breath: no particle shader found, no breath"); return false; }
            var go = new GameObject("cape mercy cold breath");
            go.transform.SetParent(Refs.shiftingWorld, false);
            _space = go.transform;
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.loop = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSpeed = 0f; main.gravityModifier = 0f; main.maxParticles = Max;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var em = _ps.emission; em.enabled = false;
            var sh = _ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.minParticleSize = 0f; r.maxParticleSize = 2f;
            _ps.Play();
            _count = 0;
            Plugin.Note("Cold breath: ready, air " + _outC.ToString("F1") + " C, density " + _cold.ToString("F2") + ".");
            return true;
        }

        // a soft, uneven little cloud (a plain round gradient looked like a ball)
        private static Texture2D PuffTexture()
        {
            const int N = 64;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                    float dx = u * 2f - 1f, dy = v * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = 0.65f * Mathf.PerlinNoise(u * 4f + 3.1f, v * 4f + 7.7f) + 0.35f * Mathf.PerlinNoise(u * 9f + 11.3f, v * 9f + 1.9f);
                    float a = Mathf.Exp(-d * d * 2.4f) * Mathf.Lerp(0.35f, 1.25f, n) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1f, d)));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy breath", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }
    }
}
