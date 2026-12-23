using System;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // Northern lights over Cape Mercy: the model (when, how strong, clear sky). The picture lives in Effects\CapeMercyAuroraFx.cs.
    //  - Natural: every night gets a fixed roll (from the night number, so a reload gives the same night). An active night shows
    //    an aurora only in the dark hours, only under a clear sky and with no precipitation; winter nights are more likely.
    //  - Forced event: Trigger(source) (later the monolith; Shift+F6 for testing). Full peak, and the local sky clears while it
    //    runs. By day, or too late in the night, it waits ("armed") for the next evening. One forced event per night.
    //  - Monolith: standing within TriggerRadiusM (25 m) of the monolith spot starts the forced event (once per entry).
    //  - F6 test scene "aurora peak": peak at once, clear sky, ignore the clock.
    // Region rule: only near Cape Mercy (fades out beyond the region radius); the sky clearing works only inside the region.
    internal static class CapeMercyAurora
    {
        internal enum EventPhase { None, Armed, Rising, Peak, Fading }

        private static ConfigEntry<bool> CfgOn, CfgGlow;
        private static ConfigEntry<float> CfgTrigR, CfgChance, CfgSummerFactor, CfgNightStart, CfgNightEnd;
        private static ConfigEntry<float> CfgRiseH, CfgPeakH, CfgFadeH;

        /// <summary>Visible brightness 0..1 (darkness, sky, region already applied).</summary>
        internal static float Intensity { get; private set; }
        /// <summary>Storm level 0..1: motion speed, number of curtains, red tops, purple fringe, corona above 0.8.</summary>
        internal static float Activity { get; private set; }
        /// <summary>0..1: how far the local sky is cleared for a forced event / test scene.</summary>
        internal static float ClearSky { get; private set; }

        private static EventPhase _phase;
        private static float _phaseH, _riseH, _peakH, _fadeH;   // game hours spent in the phase; this event's lengths
        private static string _source = "";
        private static int _lastEventNight = int.MinValue;
        private static float _lastHour = -1f;
        private static float _skyCloud;                         // the game's (or the climate model's) cloud density before our clearing
        private static float _baseCloud, _baseRain, _wroteCloud = -1f, _wroteRain = -1f;
        private static FieldInfo _fParticles;
        private static float _nextNote;

        internal static void BindConfig()
        {
            ConfigFile f = Dev.File;
            CfgOn = f.Bind("Aurora", "Enabled", true, "Northern lights over Cape Mercy (natural nights + forced events).");
            CfgChance = f.Bind("Aurora", "NaturalChance", 0.3f, "Chance of an aurora night in mid-winter (0..1); a clear sky is needed too.");
            CfgSummerFactor = f.Bind("Aurora", "SummerFactor", 0.2f, "The chance is multiplied by this without snow cover (light summer nights).");
            CfgNightStart = f.Bind("Aurora", "DarkFromHour", 21f, "Full darkness from this hour (1 h fade before it).");
            CfgNightEnd = f.Bind("Aurora", "DarkUntilHour", 5f, "Full darkness until this hour (1 h fade after it).");
            CfgRiseH = f.Bind("Aurora", "EventRiseHours", 0.75f, "Forced event: build-up, game hours.");
            CfgPeakH = f.Bind("Aurora", "EventPeakHours", 2.5f, "Forced event: full peak, game hours (shortened late in the night).");
            CfgFadeH = f.Bind("Aurora", "EventFadeHours", 1f, "Forced event: fading, game hours.");
            CfgGlow = SettingsMenu.Bind("Aurora", "Glow", true,
                "A faint green glow of the aurora on the snow, ice and water (only near Cape Mercy).");
            CfgTrigR = f.Bind("Aurora", "TriggerRadiusM", 25f, "The forced aurora event starts when the player is this close to the monolith (metres; its spot is [Monolith] X / Z).");
            CapeMercyAuroraFx.BindConfig(f);
        }

        // ------------------------------------------------------------ public entry points

        /// <summary>Starts a forced aurora at full peak (the monolith calls this). At most one per night; by day it waits for dark.</summary>
        internal static void Trigger(string source)
        {
            if (CfgOn == null || !CfgOn.Value || !GameState.playing) return;
            if (_phase != EventPhase.None) return;
            int night = NightId();
            if (night == _lastEventNight && Darkness(Hour()) > 0f) { Plugin.Note("Aurora: trigger from " + source + " ignored (already had one tonight)."); return; }
            _source = source; _phase = EventPhase.Armed; _phaseH = 0f;
            Plugin.Note("Aurora: event triggered by " + source + "; " + Describe());
            TryStartArmed();
        }

        /// <summary>Called from the Weather.ApplyParticles prefixes: lowers clouds and rain by ClearSky. Idempotent, order-free.</summary>
        internal static void ApplyClearSky(WeatherParticlesSettings p)
        {
            if (p == null) return;
            // a value we did not write = a fresh one from the game (or the climate model): remember it as the base
            if (Mathf.Abs(p.cloudDensity - _wroteCloud) > 1e-4f) _baseCloud = p.cloudDensity;
            if (Mathf.Abs(p.rainDensity - _wroteRain) > 1e-4f) _baseRain = p.rainDensity;
            _skyCloud = _baseCloud;
            float k = CapeMercyEnv.PlayerInside() ? 1f - ClearSky : 1f;
            p.cloudDensity = _baseCloud * k; p.rainDensity = _baseRain * k;
            _wroteCloud = p.cloudDensity; _wroteRain = p.rainDensity;
        }

        // ------------------------------------------------------------ every frame (from CapeMercySeason.Tick)

        internal static void Tick()
        {
            if (CfgOn == null) return;
            if (!CfgOn.Value || !GameState.playing || Sun.sun == null)
            {
                if (!GameState.playing) { _phase = EventPhase.None; _lastHour = -1f; }
                Intensity = 0f; Activity = 0f; ClearSky = 0f;
                CapeMercyAuroraFx.Render(0f, 0f, false);
                return;
            }
            ZoneTick();
            float hour = Hour();
            float dh = _lastHour < 0f ? 0f : hour - _lastHour;
            if (dh < -12f) dh += 24f;
            dh = Mathf.Clamp(dh, 0f, 1f);
            _lastHour = hour;

            int test = CapeMercyWeather.TestAurora;              // 0 = none, 1 = peak (F6 scene)
            float inten, act, clearTarget;
            if (test > 0) { inten = 1f; act = 1f; clearTarget = 1f; }
            else
            {
                EventTick(dh, hour);
                float ei, ea; EventLevel(out ei, out ea);
                float ni, na; Natural(hour, out ni, out na);
                ni *= 1f - Mathf.Clamp01(CapeMercyClimateExperiment.StormNow / 0.25f);   // a wandering storm keeps its clouds: the natural aurora fades out
                float dark = Darkness(hour);
                // forced event (from Rising) or a natural aurora night (while dark): the local sky clears
                clearTarget = (_phase >= EventPhase.Rising || (ni > 0.01f && dark > 0.01f)) ? 1f : 0f;
                // natural: needs a clear sky (after our clearing) and nothing falling; forced: the sky is cleared for it
                float sky = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.6f, _skyCloud * (CapeMercyEnv.PlayerInside() ? 1f - ClearSky : 1f))))
                            * (CapeMercyWeather.Falling == CapeMercyWeather.Precip.None ? 1f : 0f);
                float natural = ni * sky;
                inten = Mathf.Max(natural, ei) * dark;
                act = ei >= natural ? ea : na;
            }
            ClearSky = Mathf.MoveTowards(ClearSky, clearTarget, Time.deltaTime / 20f);
            float region = RegionFade();
            Intensity = Mathf.Clamp01(inten * region);
            Activity = Mathf.Clamp01(act);
            bool glow = CfgGlow.Value && CapeMercyEnv.PlayerInside();
            CapeMercyAuroraFx.Render(Intensity, Activity, glow);

            if (Time.unscaledTime > _nextNote && (_phase == EventPhase.Rising || _phase == EventPhase.Fading))
            { _nextNote = Time.unscaledTime + 60f; Plugin.Note("Aurora: " + Describe()); }
        }

        // ------------------------------------------------------------ monolith zone

        private static bool _inZone;

        /// <summary>Entering the 25 m circle round the monolith spot starts the forced event (island-local x / z, like the F9 report).</summary>
        private static void ZoneTick()
        {
            float mx, mz;
            if (!Monolith.TryGetSpot(out mx, out mz) || FloatingOriginManager.instance == null || Plugin.MainCam == null) { _inZone = false; return; }
            Vector3 me = FloatingOriginManager.instance.ShiftingPosToRealPos(Plugin.MainCam.transform.position) - Island.RealCenter();
            float dx = me.x - mx, dz = me.z - mz;
            bool inside = dx * dx + dz * dz <= CfgTrigR.Value * CfgTrigR.Value;
            if (inside && !_inZone) Trigger("monolith");
            _inZone = inside;
        }

        // ------------------------------------------------------------ forced event

        private static void TryStartArmed()
        {
            if (_phase != EventPhase.Armed) return;
            float hour = Hour();
            if (Darkness(hour) < 0.95f) return;                       // wait for full dark
            float left = HoursUntil(hour, CfgNightEnd.Value);          // full darkness left tonight
            _riseH = Mathf.Max(0.05f, CfgRiseH.Value); _fadeH = Mathf.Max(0.05f, CfgFadeH.Value);
            float peak = Mathf.Min(CfgPeakH.Value, left - _riseH - _fadeH);
            if (peak < 0.5f) return;                                  // too late tonight: wait for the next evening
            _peakH = peak;
            _lastEventNight = NightId();
            _phase = EventPhase.Rising; _phaseH = 0f;
            Plugin.Note("Aurora: event starts (" + _source + "), peak " + _peakH.ToString("F1") + " h.");
        }

        private static void EventTick(float dh, float hour)
        {
            if (_phase == EventPhase.None) return;
            if (_phase == EventPhase.Armed) { TryStartArmed(); return; }
            _phaseH += dh;
            if (_phase == EventPhase.Rising && _phaseH >= _riseH) { _phase = EventPhase.Peak; _phaseH = 0f; Plugin.Note("Aurora: peak."); }
            else if (_phase == EventPhase.Peak && _phaseH >= _peakH) { _phase = EventPhase.Fading; _phaseH = 0f; Plugin.Note("Aurora: fading."); }
            else if (_phase == EventPhase.Fading && _phaseH >= _fadeH) { _phase = EventPhase.None; _phaseH = 0f; Plugin.Note("Aurora: event over."); }
        }

        private static void EventLevel(out float inten, out float act)
        {
            inten = 0f; act = 0f;
            switch (_phase)
            {
                case EventPhase.Rising:
                    float r = Mathf.SmoothStep(0f, 1f, _phaseH / _riseH);
                    inten = r; act = Mathf.Lerp(0.3f, 1f, r); break;
                case EventPhase.Peak:
                    inten = 1f; act = 1f; break;
                case EventPhase.Fading:
                    float q = Mathf.Clamp01(_phaseH / _fadeH);
                    inten = 1f - Mathf.SmoothStep(0f, 1f, q); act = Mathf.Lerp(1f, 0.35f, q); break;
            }
        }

        // ------------------------------------------------------------ natural nights

        private static void Natural(float hour, out float inten, out float act)
        {
            inten = 0f; act = 0f;
            int night = NightId();
            float chance = Mathf.Clamp01(CfgChance.Value) * Mathf.Lerp(Mathf.Clamp01(CfgSummerFactor.Value), 1f, CapeMercySeason.Snow);
            if (Hash01(night, 1) >= chance) return;
            float strength = Mathf.Lerp(0.35f, 1f, Hash01(night, 2));
            float x = HoursSince(hour, CfgNightStart.Value - 1f);      // hours since dusk
            float span = HoursUntil(CfgNightStart.Value - 1f, CfgNightEnd.Value + 1f);
            if (x > span) return;
            float env = Mathf.SmoothStep(0f, 1f, x / 1.5f) * (1f - Mathf.SmoothStep(0f, 1f, (x - (span - 2f)) / 2f));
            float burstAt = Mathf.Lerp(1.5f, 4.5f, Hash01(night, 3));   // the night's substorm, hours after dusk
            float burst = Mathf.Exp(-Mathf.Pow((x - burstAt) / 0.6f, 2f));
            act = strength * (0.45f + 0.55f * burst);
            inten = env * strength * (0.5f + 0.5f * burst);
        }

        // ------------------------------------------------------------ helpers

        private static float Hour() { return Sun.sun != null ? Mathf.Repeat(Sun.sun.localTime, 24f) : 12f; }

        /// <summary>The night from evening of day d to the morning of d+1 has one number.</summary>
        private static int NightId() { return Mathf.FloorToInt(CapeMercySeason.AbsDay + 0.5f); }

        private static float HoursSince(float hour, float from) { return Mathf.Repeat(hour - from, 24f); }
        private static float HoursUntil(float hour, float to) { return Mathf.Repeat(to - hour, 24f); }

        /// <summary>0 by day .. 1 in full dark (1 h ramps before DarkFromHour and after DarkUntilHour).</summary>
        private static float Darkness(float hour)
        {
            float s = CfgNightStart.Value, e = CfgNightEnd.Value;
            float since = HoursSince(hour, s - 1f), len = HoursUntil(s - 1f, e + 1f);
            if (since > len) return 0f;
            return Mathf.Clamp01(since) * Mathf.Clamp01(len - since);
        }

        private static float RegionFade()
        {
            Vector3 c; float r;
            if (!CapeMercyEnv.RegionCircle(out c, out r) || Plugin.MainCam == null) return 0f;
            Vector3 d = Plugin.MainCam.transform.position - c; d.y = 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r, r * 1.5f, d.magnitude));
        }

        private static float Hash01(int n, int salt)
        {
            unchecked
            {
                uint h = (uint)n * 0x9E3779B1u ^ (uint)salt * 0x85EBCA77u ^ 0xA5C3u;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        internal static string Describe()
        {
            if (CfgOn == null || !CfgOn.Value) return "aurora off";
            int night = NightId();
            float chance = Mathf.Clamp01(CfgChance.Value) * Mathf.Lerp(Mathf.Clamp01(CfgSummerFactor.Value), 1f, CapeMercySeason.Snow);
            return "aurora intensity " + Intensity.ToString("F2") + ", activity " + Activity.ToString("F2")
                + ", event " + _phase + (_phase != EventPhase.None ? " (" + _source + ", " + _phaseH.ToString("F2") + " h)" : "")
                + ", tonight natural " + (Hash01(night, 1) < chance ? "YES" : "no") + " (chance " + chance.ToString("F2") + ")"
                + ", darkness " + Darkness(Hour()).ToString("F2") + ", sky cloud " + _skyCloud.ToString("F2")
                + ", clearing " + ClearSky.ToString("F2") + ", glow " + (CfgGlow.Value ? "on" : "off") + ", in monolith zone " + _inZone
                + ", F6 scene " + CapeMercyWeather.TestAurora;
        }

        // Our own clearing for the game's weather (climate model off). With it on, its prefix calls ApplyClearSky too; both orders give the same.
        [HarmonyPatch(typeof(Weather), "ApplyParticles")]
        private static class AuroraClearSkyPatch
        {
            [HarmonyPrefix, HarmonyPriority(Priority.Last)]
            private static void Prefix(Weather __instance)
            {
                try { ClearSkyNow(__instance); }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the aurora's clear sky: " + e); }
            }

            private static void ClearSkyNow(Weather __instance)
            {
                if (__instance == null || !GameState.playing) return;
                if (_fParticles == null)
                    _fParticles = typeof(Weather).GetField("finalParticles", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (_fParticles == null) return;
                ApplyClearSky(_fParticles.GetValue(__instance) as WeatherParticlesSettings);
            }
        }
    }
}
