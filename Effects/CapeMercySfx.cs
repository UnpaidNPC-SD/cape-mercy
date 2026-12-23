using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace LampOilIsland
{
    // CAPE MERCY - ice atmosphere sounds (Effects thread). Sounds play ONLY on the ice and on the sea round it,
    // NEVER on the land (and so not inside the houses).
    //
    //  Zones (from the listener's island-local position, 4 times a second, weights fade smoothly):
    //   - ICE SHEET (inside, away from the edge): wind loops (sfx\wind) + now and then a far ice crack (sfx\ice_cracks,
    //     a whole short clip, or a random piece of a long recording, placed 3D at a random spot round the listener).
    //   - EDGE OF THE ICE SHEET (both sides of the edge, also the bay's channel): ice + ocean loops (sfx\edge).
    //   - FLOE FIELD (open sea outside the ice sheet): ice loops (sfx\floes) + ice breaking one-shots (sfx\floes_hits).
    //   - UNDER THE WATER (camera below sea level): splash loops (sfx\underwater, Ice_Ocean_Underwater_splash) only at the
    //     edge of the ice sheet, air bubble loops (sfx\underwater, Ice_Air_Bubbles) on the ice sheet and its edge (not the floe field), and now and then
    //     one whale song (sfx\underwater_whale, 3D, 80-250 m away).
    //   - WHALE: under the water only (near the floes and below the ice sheet), never on the surface or on the ice.
    //  Files are read from BepInEx\plugins\LampOilIsland\CapeMercy\sfx (UnityWebRequest, ogg / mp3 / wav).
    internal static class CapeMercySfx
    {
        private static ConfigEntry<bool> _cfgOn, _cfgDebug;
        private static ConfigEntry<float> _cfgVolume, _cfgWind, _cfgFloes, _cfgEdge, _cfgCrack, _cfgHit, _cfgUnder;
        private static ConfigEntry<float> _cfgUnderSplash, _cfgUnderBubbles, _cfgWhale, _cfgWhaleMin, _cfgWhaleMax;
        private static ConfigEntry<float> _cfgEdgeWidth, _cfgFade, _cfgCrackMin, _cfgCrackMax, _cfgHitMin, _cfgHitMax;
        private static ConfigEntry<bool> _cfgStorm;
        private static ConfigEntry<float> _cfgStormVol, _cfgStormMuffle;

        // ---- snow storm sound (sfx\wind\SnowStorm): plays in a whiteout, everywhere (also on land, in the village), muffled indoors
        private class StormVoice { public AudioSource src; public AudioLowPassFilter lp; public float env, cur, seed; public int state; }   // state 0 = playing, 1 = fading out, 2 = fading in
        private static readonly List<AudioClip> _storm = new List<AudioClip>();
        private static readonly List<StormVoice> _stormV = new List<StormVoice>();
        private static float _stormK, _stormMuffle, _stormSwap = StormSwapS;
        private static int _stormNext;
        private const int StormVoices = 3;                       // clips playing at once
        private const float StormSwapS = 25f, StormXfadeS = 4f;  // one voice changes its clip every 25 s, 4 s cross-fade
        private const float StormIndoorGain = 0.35f, StormIndoorHz = 600f, StormOpenHz = 22000f;   // fully indoors: 35% volume, 600 Hz low-pass

        // ---- loaded sound
        private static readonly List<AudioClip> _wind = new List<AudioClip>(), _floes = new List<AudioClip>(),
            _edge = new List<AudioClip>(), _under = new List<AudioClip>(), _hits = new List<AudioClip>(), _cracks = new List<AudioClip>(),
            _underSplash = new List<AudioClip>(), _underBubbles = new List<AudioClip>(), _whaleClips = new List<AudioClip>();
        private static bool _started, _loaded;
        private static GameObject _go;

        private class Loop { public AudioSource src; public float cur, seed; }
        private static readonly List<Loop> _windL = new List<Loop>(), _floesL = new List<Loop>(), _edgeL = new List<Loop>(),
            _underSplashL = new List<Loop>(), _underBubblesL = new List<Loop>();

        private class Shot { public AudioSource src; public float t0, dur, peak, zoneW; public bool crack; }
        private static readonly List<Shot> _shots = new List<Shot>();

        // ---- zone weights (smoothed)
        private static float _uw;                                // 0 above the water .. 1 under it (fast)
        private static float _wWind, _wFloes, _wEdge;           // current
        private static float _tWind, _tFloes, _tEdge;           // target
        private static float _nextZone, _nextCrack, _nextHit, _nextDebug;

        // ---- whale: one long song now and then (floe field + under water only)
        private static AudioSource _whale;
        private static float _whaleEnv, _whaleWait;              // fade 0..1; seconds left to the next song (counts down in the zone)
        private static Vector3 _whaleOffset;                     // from the listener, so a sailing boat does not leave it behind
        private const float WhaleGain = 2.5f;                    // the recordings are quiet
        private static bool _whaleActive;
        private static int _lastWhale = -1;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = SettingsMenu.Bind("Sound", "Enabled", true, "Ice sounds (wind, ice cracks, floes). They play only on the ice and the sea, never on land.");
            _cfgVolume = SettingsMenu.Bind("Sound", "Volume", 1f, "Master volume of all Cape Mercy ice sounds (0..1).");
            _cfgWind = SettingsMenu.Bind("Sound", "WindVolume", 0.8f, "Wind on the ice sheet.", 0f, 2f);
            _cfgFloes = SettingsMenu.Bind("Sound", "FloeLoopVolume", 0.7f, "Ambient ice loops in the floe field.", 0f, 2f);
            _cfgEdge = SettingsMenu.Bind("Sound", "EdgeVolume", 0.7f, "Ice + ocean loops at the edge of the ice sheet.", 0f, 2f);
            _cfgCrack = SettingsMenu.Bind("Sound", "CrackVolume", 0.9f, "Far ice cracks on the ice sheet.", 0f, 2f);
            _cfgHit = SettingsMenu.Bind("Sound", "FloeBreakVolume", 0.8f, "Breaking ice in the floe field.", 0f, 2f);
            _cfgUnder = SettingsMenu.Bind("Sound", "UnderwaterVolume", 0.8f, "Master of the under-water ice sounds (splash and air bubbles), when the camera is under the water.", 0f, 2f);
            _cfgUnderSplash = SettingsMenu.Bind("Sound", "UnderwaterSplashVolume", 1f, "Splash loops under water at the edge of the ice sheet (sfx\\underwater, Ice_Ocean_Underwater_splash). Multiplies UnderwaterVolume.", 0f, 2f);
            _cfgUnderBubbles = SettingsMenu.Bind("Sound", "UnderwaterBubblesVolume", 1f, "Air bubble loops under water on the ice sheet and its edge, not in the floe field (sfx\\underwater, Ice_Air_Bubbles). Multiplies UnderwaterVolume.", 0f, 2f);
            _cfgWhale = SettingsMenu.Bind("Sound", "WhaleVolume", 0.8f, "Whale song (sfx\\underwater_whale): under water near the floes and below the ice sheet.", 0f, 2f);
            _cfgStorm = SettingsMenu.Bind("Sound", "StormEnabled", true, "Snow storm wind (sfx\\wind\\SnowStorm): heard in a whiteout, also on land and in the village. Needs [Sound] Enabled.");
            _cfgStormVol = SettingsMenu.Bind("Sound", "StormVolume", 0.8f, "Volume of the snow storm wind (0..1). Multiplies the master Volume.", 0f, 2f);
            _cfgStormMuffle = SettingsMenu.Bind("Sound", "StormIndoorMuffle", 1f, "How much the storm is muffled under a roof (house, ship cabin): 0 = not at all, 1 = fully (35% volume, dull 'through the wall' sound).");
            _cfgWhaleMin = Dev.File.Bind("Sound", "WhaleMinMinutes", 0.5f, "Shortest wait between whale songs (minutes spent where the whale can be heard).");
            _cfgWhaleMax = Dev.File.Bind("Sound", "WhaleMaxMinutes", 1f, "Longest wait between whale songs (minutes).");
            _cfgEdgeWidth = cfg.Bind("Sound", "EdgeWidth", 70f, "Metres from the ice edge (on both sides) over which the edge sound fades out.");
            _cfgFade = cfg.Bind("Sound", "FadeSeconds", 3f, "How slowly the zones fade into each other.");
            _cfgCrackMin = cfg.Bind("Sound", "CrackMinSeconds", 8f, "Shortest wait between ice cracks on the ice sheet.");
            _cfgCrackMax = cfg.Bind("Sound", "CrackMaxSeconds", 25f, "Longest wait between ice cracks on the ice sheet.");
            _cfgHitMin = cfg.Bind("Sound", "FloeBreakMinSeconds", 10f, "Shortest wait between breaking-ice sounds in the floe field.");
            _cfgHitMax = cfg.Bind("Sound", "FloeBreakMaxSeconds", 30f, "Longest wait between breaking-ice sounds in the floe field.");
            _cfgDebug = cfg.Bind("Sound", "Debug", false, "Write the zone weights to the log every 10 seconds.");
        }

        private static string SfxDir()
        {
            return Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(CapeMercySfx).Assembly.Location), "CapeMercy"), "sfx");
        }

        // Called by Island.Tick every frame (only when the island exists).
        internal static void Tick()
        {
            if (!_cfgOn.Value) { Silence(); return; }
            if (!_started)
            {
                if (Plugin.Instance == null) return;
                _started = true;
                _go = new GameObject("Cape Mercy sounds");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                Plugin.Instance.StartCoroutine(LoadAll());
                return;
            }
            if (!_loaded) return;

            float dt = Time.unscaledDeltaTime;
            if (Time.unscaledTime >= _nextZone)
            {
                _nextZone = Time.unscaledTime + 0.25f;
                ComputeZones();
            }
            float k = Mathf.Clamp01(dt / Mathf.Max(0.2f, _cfgFade.Value));
            _wWind += (_tWind - _wWind) * k;
            _wFloes += (_tFloes - _wFloes) * k;
            _wEdge += (_tEdge - _wEdge) * k;

            // under the water: the sea level (Crest) against the camera; the surface sounds are muffled then
            Camera cam0 = Plugin.MainCam;
            Transform rt = Island.RootTransform;     // the island root sits at sea level (y = 0 in the shifting world)
            bool below = cam0 != null && rt != null && cam0.transform.position.y < rt.position.y - 0.15f;
            _uw += ((below ? 1f : 0f) - _uw) * Mathf.Clamp01(dt * 4f);
            float master = Mathf.Clamp01(_cfgVolume.Value);
            float above = master * (1f - 0.9f * _uw);
            float storm = UpdateStorm(cam0);                      // 0..1 whiteout presence; also sets the indoor muffle
            DriveLoops(_windL, _wWind * _cfgWind.Value * above * (1f - 0.7f * storm), true);   // the ice wind steps back in a storm
            DriveLoops(_floesL, _wFloes * _cfgFloes.Value * above, false);
            DriveLoops(_edgeL, _wEdge * _cfgEdge.Value * above, false);
            DriveStorm(storm * _cfgStormVol.Value * above * Mathf.Lerp(1f, StormIndoorGain, _stormMuffle));
            // whale: under water only, near the floes and below the ice sheet
            float whaleZone = Mathf.Clamp01(_wFloes + _wWind + _wEdge) * _uw;   // under water only; nothing on the surface
            float underEdge = _wEdge * _uw;                       // 1 = at the edge of the ice sheet and under water (splash)
            float underIce = Mathf.Clamp01(_wWind + _wEdge) * _uw;   // 1 = on the ice sheet or its edge, under water (bubbles; not the floe field)
            DriveLoops(_underSplashL, underEdge * _cfgUnder.Value * _cfgUnderSplash.Value * master, false);
            DriveLoops(_underBubblesL, underIce * _cfgUnder.Value * _cfgUnderBubbles.Value * master, false);

            Camera cam = Plugin.MainCam;
            if (cam != null)
            {
                if (_wWind > 0.12f && _cracks.Count > 0 && Time.unscaledTime >= _nextCrack)
                {
                    _nextCrack = Time.unscaledTime + UnityEngine.Random.Range(_cfgCrackMin.Value, Mathf.Max(_cfgCrackMin.Value, _cfgCrackMax.Value));
                    SpawnCrack(cam.transform.position);
                }
                if (_wFloes > 0.12f && _hits.Count > 0 && Time.unscaledTime >= _nextHit)
                {
                    _nextHit = Time.unscaledTime + UnityEngine.Random.Range(_cfgHitMin.Value, Mathf.Max(_cfgHitMin.Value, _cfgHitMax.Value));
                    SpawnHit(cam.transform.position);
                }
            }
            TickShots(above);
            TickWhale(whaleZone, master, cam);

            if (_cfgDebug.Value && Time.unscaledTime >= _nextDebug)
            {
                _nextDebug = Time.unscaledTime + 10f;
                Plugin.Note(string.Format("sound zones: wind {0:0.00} edge {1:0.00} floes {2:0.00} (targets {3:0.00} {4:0.00} {5:0.00}), one-shots {6}, whale zone {7:0.00}, whale wait {8:0} s",
                    _wWind, _wEdge, _wFloes, _tWind, _tEdge, _tFloes, _shots.Count, whaleZone, _whaleWait));
            }
        }

        // ------------------------------------------------------------ zones

        private static void ComputeZones()
        {
            Transform root = Island.RootTransform;
            Camera cam = Plugin.MainCam;
            if (root == null || cam == null || IslandIce.OpenAt == null) { _tWind = _tFloes = _tEdge = 0f; return; }
            Vector3 l = root.InverseTransformPoint(cam.transform.position);
            float x = l.x, z = l.z;

            // land: silent (smooth over the shore); the bay's shore-fast ice counts as land too (below)
            float hl = IslandIce.LandAt != null ? IslandIce.LandAt(x, z) : -10f;
            float land = Smooth(-1.0f, 0.8f, hl);

            bool open = IslandIce.OpenAt(x, z) >= 0.5f;
            // the shore-fast ice in the bay (south of the tidal crack) counts as land in every way
            if (!open && IslandIce.IsFast(x, z)) land = 1f;
            // distance to where the state changes (ice <-> water): rings of 8 directions
            float width = Mathf.Max(10f, _cfgEdgeWidth.Value);
            float t = width;
            float[] radii = { 6f, 12f, 20f, 30f, 45f, 65f, 90f, 120f, 160f };
            bool found = false;
            for (int r = 0; r < radii.Length && !found; r++)
            {
                if (radii[r] > width) break;
                for (int a = 0; a < 8; a++)
                {
                    float an = a * Mathf.PI / 4f;
                    bool o2 = IslandIce.OpenAt(x + Mathf.Cos(an) * radii[r], z + Mathf.Sin(an) * radii[r]) >= 0.5f;
                    if (o2 != open) { t = radii[r]; found = true; break; }
                }
            }
            float edgeW = 1f - Smooth(0f, width, t);        // 1 right at the edge, 0 far from it
            float d = Mathf.Sqrt(x * x + z * z);
            bool outside = d > IslandIce.CfgRadius.Value * 0.9f;

            // only in Cape Mercy's own area: everything fades out over the last 600 m of the floe field (5 km radius)
            float fieldR = Mathf.Max(IslandIce.CfgRadius.Value + 200f, IceFloes.CurrentReach);
            float here = 1f - Smooth(fieldR - 600f, fieldR, d);
            float quiet = (1f - land) * here;
            _tEdge = edgeW * quiet;
            _tWind = open ? 0f : (1f - edgeW) * quiet;
            _tFloes = (open && outside) ? (1f - edgeW) * quiet : 0f;
        }

        private static float Smooth(float a, float b, float v)
        {
            float u = Mathf.Clamp01((v - a) / Mathf.Max(1e-4f, b - a));
            return u * u * (3f - 2f * u);
        }

        // ------------------------------------------------------------ loops

        private static void DriveLoops(List<Loop> loops, float level, bool gusts)
        {
            for (int i = 0; i < loops.Count; i++)
            {
                Loop lp = loops[i];
                float v = level / Mathf.Sqrt(Mathf.Max(1, loops.Count));
                if (gusts) v *= 0.55f + 0.45f * Mathf.PerlinNoise(Time.unscaledTime * 0.07f + lp.seed, lp.seed * 3.1f);
                lp.cur += (v - lp.cur) * Mathf.Clamp01(Time.unscaledDeltaTime * 4f);
                lp.src.volume = lp.cur;
                if (lp.cur > 0.002f) { if (!lp.src.isPlaying) lp.src.Play(); }
                else if (lp.src.isPlaying) lp.src.Pause();
            }
        }

        // ------------------------------------------------------------ snow storm

        // Storm presence 0..1 (smoothed ~1.5 s) from the whiteout (CapeMercyWeather.WhiteK, only inside the region), and the
        // indoor muffle 0..1 (smoothed ~0.5 s) from the shelter amount under a roof (CapeMercySnowfall.ShelterAmt).
        private static float UpdateStorm(Camera cam)
        {
            float dt = Time.unscaledDeltaTime;
            bool on = _cfgStorm.Value && _stormV.Count > 0 && cam != null && GameState.playing
                      && CapeMercyWeather.Enabled && CapeMercyEnv.PlayerInside();
            float target = on ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(CapeMercyWeather.WhiteK * 2f)) : 0f;   // full at WhiteK 0.5
            _stormK += (target - _stormK) * Mathf.Clamp01(dt / 1.5f);
            if (_stormK < 0.001f && target <= 0f) _stormK = 0f;
            float shelter = 0f;
            if (on)
            {
                CapeMercySnowfall.Sheltered(cam.transform);          // cheap: asks the rays at most 10 times a second
                shelter = CapeMercySnowfall.ShelterAmt * Mathf.Clamp01(_cfgStormMuffle.Value);
            }
            _stormMuffle += (shelter - _stormMuffle) * Mathf.Clamp01(dt * 2f);
            return _stormK;
        }

        // The storm voices: 3 of the clips play as loops, every 25 s one fades out (4 s) and restarts with another clip.
        private static void DriveStorm(float level)
        {
            int n = _stormV.Count;
            if (n == 0) return;
            float dt = Time.unscaledDeltaTime;
            if (_stormK > 0.02f && _storm.Count > n)
            {
                _stormSwap -= dt;
                if (_stormSwap <= 0f)
                {
                    _stormSwap = StormSwapS;
                    StormVoice sv = _stormV[_stormNext++ % n];
                    if (sv.state == 0) sv.state = 1;
                }
            }
            float cut = Mathf.Exp(Mathf.Lerp(Mathf.Log(StormOpenHz), Mathf.Log(StormIndoorHz), _stormMuffle));
            for (int i = 0; i < n; i++)
            {
                StormVoice v = _stormV[i];
                if (v.state == 1)
                {
                    v.env -= dt / StormXfadeS;
                    if (v.env <= 0f) { v.env = 0f; StormRestart(v); v.state = 2; }
                }
                else if (v.state == 2)
                {
                    v.env += dt / StormXfadeS;
                    if (v.env >= 1f) { v.env = 1f; v.state = 0; }
                }
                float gust = 0.8f + 0.2f * Mathf.PerlinNoise(Time.unscaledTime * 0.09f + v.seed, v.seed * 2.3f);
                float vol = level * v.env * gust / Mathf.Sqrt(n);
                v.cur += (vol - v.cur) * Mathf.Clamp01(dt * 4f);
                v.src.volume = v.cur;
                v.lp.cutoffFrequency = cut;
                if (v.cur > 0.002f) { if (!v.src.isPlaying) v.src.Play(); }
                else if (v.src.isPlaying) v.src.Pause();
            }
        }

        // a voice that has faded out gets a clip that no other voice plays, a new start point and pitch
        private static void StormRestart(StormVoice v)
        {
            AudioClip pick = null;
            for (int tries = 0; tries < 12 && pick == null; tries++)
            {
                AudioClip c = _storm[UnityEngine.Random.Range(0, _storm.Count)];
                bool used = false;
                for (int i = 0; i < _stormV.Count; i++) if (_stormV[i].src.clip == c) used = true;
                if (!used) pick = c;
            }
            if (pick == null) return;
            v.src.clip = pick;
            v.src.pitch = UnityEngine.Random.Range(0.93f, 1.06f);
            v.src.time = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, pick.length - 0.2f));
        }

        private static void MakeStorm()
        {
            int n = Mathf.Min(StormVoices, _storm.Count);
            var used = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int ci;
                do { ci = UnityEngine.Random.Range(0, _storm.Count); } while (used.Contains(ci));
                used.Add(ci);
                var g = new GameObject("loop storm " + i);
                g.transform.SetParent(_go.transform, false);
                AudioSource s = g.AddComponent<AudioSource>();
                s.clip = _storm[ci]; s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
                s.pitch = UnityEngine.Random.Range(0.93f, 1.06f);
                s.time = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, _storm[ci].length - 0.2f));
                AudioLowPassFilter lp = g.AddComponent<AudioLowPassFilter>();
                lp.cutoffFrequency = StormOpenHz;
                _stormV.Add(new StormVoice { src = s, lp = lp, env = 1f, seed = UnityEngine.Random.Range(0f, 100f) });
            }
        }

        private static void Silence()
        {
            _tWind = _tFloes = _tEdge = 0f;
            _stormK = _stormMuffle = 0f;
            if (!_loaded) return;
            foreach (StormVoice v in _stormV) { v.cur = 0f; v.src.volume = 0f; if (v.src.isPlaying) v.src.Pause(); }
            foreach (var list in new[] { _windL, _floesL, _edgeL, _underSplashL, _underBubblesL })
                foreach (Loop lp in list) { lp.cur = 0f; lp.src.volume = 0f; if (lp.src.isPlaying) lp.src.Pause(); }
            for (int i = _shots.Count - 1; i >= 0; i--) { UnityEngine.Object.Destroy(_shots[i].src.gameObject); _shots.RemoveAt(i); }
            if (_whale != null && _whale.isPlaying) _whale.Stop();
            _whaleActive = false;
        }

        // ------------------------------------------------------------ one-shots

        private static void SpawnCrack(Vector3 listener)
        {
            AudioClip c = _cracks[UnityEngine.Random.Range(0, _cracks.Count)];
            // long recording: a random 5-10 s piece; short clip (a few seconds): the whole clip
            float dur, start;
            if (c.length > 12f)
            {
                dur = UnityEngine.Random.Range(5f, 10f);
                start = UnityEngine.Random.Range(0f, c.length - dur - 0.2f);
            }
            else
            {
                dur = c.length;
                start = 0f;
            }
            if (dur < 0.5f) return;
            Shoot(c, listener, UnityEngine.Random.Range(25f, 90f), start, dur, UnityEngine.Random.Range(0.93f, 1.05f), _cfgCrack.Value, _wWind, true);
        }

        private static void SpawnHit(Vector3 listener)
        {
            AudioClip c = _hits[UnityEngine.Random.Range(0, _hits.Count)];
            Shoot(c, listener, UnityEngine.Random.Range(40f, 160f), 0f, c.length - 0.05f, UnityEngine.Random.Range(0.9f, 1.1f), _cfgHit.Value, _wFloes, false);
        }

        private static void Shoot(AudioClip c, Vector3 listener, float dist, float start, float dur, float pitch, float vol, float zoneW, bool crack)
        {
            float an = UnityEngine.Random.value * Mathf.PI * 2f;
            var g = new GameObject("ice sound");
            g.transform.SetParent(_go.transform, false);
            g.transform.position = listener + new Vector3(Mathf.Cos(an) * dist, 0f, Mathf.Sin(an) * dist);
            AudioSource s = g.AddComponent<AudioSource>();
            s.clip = c; s.loop = false; s.playOnAwake = false; s.pitch = pitch;
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 15f; s.maxDistance = 260f; s.dopplerLevel = 0f;
            s.volume = 0f; s.time = Mathf.Clamp(start, 0f, Mathf.Max(0f, c.length - 0.1f));
            s.Play();
            _shots.Add(new Shot { src = s, t0 = Time.unscaledTime, dur = dur / pitch, peak = vol, zoneW = zoneW, crack = crack });
        }

        private static void TickShots(float master)
        {
            for (int i = _shots.Count - 1; i >= 0; i--)
            {
                Shot s = _shots[i];
                float age = Time.unscaledTime - s.t0;
                if (s.src == null) { _shots.RemoveAt(i); continue; }   // its object is already gone
                if (age >= s.dur || !s.src.isPlaying) { UnityEngine.Object.Destroy(s.src.gameObject); _shots.RemoveAt(i); continue; }
                float fin = Mathf.Clamp01(age / 0.4f), fout = Mathf.Clamp01((s.dur - age) / 1.2f);
                float zone = s.crack ? _wWind : _wFloes;                 // follows the listener leaving the zone
                s.src.volume = s.peak * master * Mathf.Min(fin, fout) * Mathf.Clamp01(zone * 1.5f);
            }
        }

        // ------------------------------------------------------------ whale (one song, far away, now and then)

        private static void MakeWhale()
        {
            var g = new GameObject("whale song");
            g.transform.SetParent(_go.transform, false);
            _whale = g.AddComponent<AudioSource>();
            _whale.loop = false; _whale.playOnAwake = false; _whale.volume = 0f;
            _whale.spatialBlend = 1f; _whale.rolloffMode = AudioRolloffMode.Linear;
            _whale.minDistance = 40f; _whale.maxDistance = 600f; _whale.dopplerLevel = 0f;
        }

        // zone: 1 = where the whale can be heard. The song plays only there and fades out when the camera leaves.
        private static void TickWhale(float zone, float master, Camera cam)
        {
            if (_whale == null || cam == null || _whaleClips.Count == 0) return;
            float dt = Time.unscaledDeltaTime;
            bool inZone = zone > 0.5f;
            if (_whale.isPlaying)
            {
                _whaleEnv += ((inZone ? 1f : 0f) - _whaleEnv) * Mathf.Clamp01(dt / 2.5f);
                _whale.volume = Mathf.Clamp01(_cfgWhale.Value * master * WhaleGain) * _whaleEnv;
                if (cam != null) _whale.transform.position = cam.transform.position + _whaleOffset;
                if (_whaleEnv < 0.01f && !inZone) { _whale.Stop(); EndWhale(); }
                return;
            }
            if (_whaleActive) EndWhale();                      // the song finished on its own
            if (!inZone) return;
            _whaleWait -= dt;
            if (_whaleWait > 0f) return;
            StartWhale(cam.transform.position);
        }

        private static void StartWhale(Vector3 listener)
        {
            int i = UnityEngine.Random.Range(0, _whaleClips.Count);
            if (_whaleClips.Count > 1 && i == _lastWhale) i = (i + 1) % _whaleClips.Count;   // no repeat in a row
            _lastWhale = i;
            float an = UnityEngine.Random.value * Mathf.PI * 2f;
            float dist = UnityEngine.Random.Range(80f, 250f);
            _whaleOffset = new Vector3(Mathf.Cos(an) * dist, -6f, Mathf.Sin(an) * dist);
            _whale.transform.position = listener + _whaleOffset;
            _whale.clip = _whaleClips[i];
            _whale.time = 0f; _whale.volume = 0f;
            _whale.Play();
            _whaleEnv = 0f; _whaleActive = true;
        }

        private static void EndWhale()
        {
            _whaleActive = false;
            _whaleWait = UnityEngine.Random.Range(_cfgWhaleMin.Value, Mathf.Max(_cfgWhaleMin.Value, _cfgWhaleMax.Value)) * 60f;
        }

        // ------------------------------------------------------------ loading

        private static IEnumerator LoadAll()
        {
            string dir = SfxDir();
            yield return LoadFolder(Path.Combine(dir, "wind"), _wind);
            yield return LoadFolder(Path.Combine(dir, "floes"), _floes);
            yield return LoadFolder(Path.Combine(dir, "edge"), _edge);
            yield return LoadFolder(Path.Combine(dir, "underwater"), _under);
            yield return LoadFolder(Path.Combine(dir, "underwater_whale"), _whaleClips);
            yield return LoadFolder(Path.Combine(dir, "floes_hits"), _hits);
            yield return LoadFolder(Path.Combine(dir, "ice_cracks"), _cracks);
            yield return LoadFolder(Path.Combine(Path.Combine(dir, "wind"), "SnowStorm"), _storm);   // LoadFolder does not enter sub-folders

            // sfx\underwater holds two file families: Ice_Air_Bubbles_* (bubbles) and Ice_Ocean_* (splash, anything else)
            foreach (AudioClip c in _under)
                (c.name.StartsWith("Ice_Air_Bubbles", StringComparison.OrdinalIgnoreCase) ? _underBubbles : _underSplash).Add(c);

            MakeLoops(_wind, _windL, "wind");
            MakeLoops(_floes, _floesL, "floes");
            MakeLoops(_edge, _edgeL, "edge");
            MakeLoops(_underSplash, _underSplashL, "underwater splash");
            MakeLoops(_underBubbles, _underBubblesL, "underwater bubbles");
            _whaleWait = UnityEngine.Random.Range(5f, 15f);   // first song: 5-15 s in the zone
            MakeWhale();
            MakeStorm();
            _loaded = true;
            Plugin.Note(string.Format("ice sounds loaded: wind {0}, floe loops {1}, edge loops {2}, floe breaks {3}, ice cracks {4}, underwater splash {5}, underwater bubbles {6}, whale {7}, storm clips {9} (folder {8})",
                _wind.Count, _floes.Count, _edge.Count, _hits.Count, _cracks.Count, _underSplash.Count, _underBubbles.Count, _whaleClips.Count, dir, _storm.Count));
        }

        // keeps the clip Vorbis-compressed in memory (decoded while playing): about 54 MB instead of ~576 MB of PCM
        internal static UnityWebRequest ClipRequest(string uri, AudioType type)
        {
            UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(uri, type);
            var dh = req.downloadHandler as DownloadHandlerAudioClip;
            if (dh != null) dh.compressed = true;
            return req;
        }

        private static IEnumerator LoadFolder(string folder, List<AudioClip> into)
        {
            if (!Directory.Exists(folder)) { Plugin.Note("sound folder missing: " + folder); yield break; }
            string[] files = Directory.GetFiles(folder);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            foreach (string f in files)
            {
                AudioType type;
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".ogg") type = AudioType.OGGVORBIS;
                else if (ext == ".mp3") type = AudioType.MPEG;
                else if (ext == ".wav") type = AudioType.WAV;
                else continue;
                using (UnityWebRequest req = CapeMercySfx.ClipRequest(new Uri(f).AbsoluteUri, type))
                {
                    yield return req.SendWebRequest();
                    if (!string.IsNullOrEmpty(req.error)) { Plugin.Note("sound not loaded: " + f + " (" + req.error + ")"); continue; }
                    AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip == null || clip.length < 0.1f) { Plugin.Note("sound empty: " + f); continue; }
                    clip.name = Path.GetFileNameWithoutExtension(f);
                    into.Add(clip);
                }
            }
        }

        // every clip plays as its own endless loop (different pitch + start time, so the mix does not repeat)
        private static void MakeLoops(List<AudioClip> clips, List<Loop> into, string name)
        {
            float[] pitches = { 1f, 0.96f, 1.05f, 0.92f };
            for (int i = 0; i < clips.Count; i++)
            {
                var g = new GameObject("loop " + name + " " + i);
                g.transform.SetParent(_go.transform, false);
                AudioSource s = g.AddComponent<AudioSource>();
                s.clip = clips[i]; s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
                s.pitch = pitches[i % pitches.Length];
                s.time = UnityEngine.Random.Range(0f, Mathf.Max(0.1f, clips[i].length - 0.2f));
                into.Add(new Loop { src = s, seed = UnityEngine.Random.Range(0f, 100f) });
            }
        }

        // ------------------------------------------------------------ easter egg loops (landmarks call these)

        // a 3D looping source at a landmark; the clip (sfx\EasterEggs\file) is loaded in the background
        internal static AudioSource EasterEggLoop(Transform parent, Vector3 localPos, string file, float fullWithin, float silentBeyond)
        {
            var g = new GameObject(Path.GetFileNameWithoutExtension(file) + " loop");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            var s = g.AddComponent<AudioSource>();
            s.loop = true; s.playOnAwake = false; s.volume = 0f;
            s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = fullWithin; s.maxDistance = silentBeyond; s.dopplerLevel = 0f;
            if (Plugin.Instance != null) Plugin.Instance.StartCoroutine(LoadEasterEgg(s, file));
            return s;
        }

        // plays the loop only while the camera is within range + 10 m (saves CPU)
        internal static void PlayNear(AudioSource s, float range, float volume)
        {
            if (s == null || s.clip == null) return;
            Camera cam = Plugin.MainCam;
            if (cam == null) return;
            if (Vector3.Distance(cam.transform.position, s.transform.position) < range + 10f)
            {
                s.volume = volume;
                if (!s.isPlaying) s.Play();
            }
            else if (s.isPlaying) { s.Stop(); s.volume = 0f; }
        }

        private static IEnumerator LoadEasterEgg(AudioSource s, string file)
        {
            string path = Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(CapeMercySfx).Assembly.Location), "CapeMercy"), "sfx"), Path.Combine("EasterEggs", file));
            if (!File.Exists(path)) { Plugin.Note("easter egg sound: file missing: " + path); yield break; }
            using (UnityWebRequest req = CapeMercySfx.ClipRequest(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS))
            {
                yield return req.SendWebRequest();
                if (!string.IsNullOrEmpty(req.error)) { Plugin.Note("easter egg sound " + file + " not loaded: " + req.error); yield break; }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null || clip.length < 0.1f) { Plugin.Note("easter egg sound " + file + " empty"); yield break; }
                clip.name = file;
                if (s != null) s.clip = clip;
                Plugin.Note(string.Format("easter egg sound {0} loaded: {1:F1} s, looping, audible within {2:F0} m", file, clip.length, s != null ? s.maxDistance : 0f));
            }
        }
    }
}
