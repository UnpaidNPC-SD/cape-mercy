using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // An aurora night empties the sky (birth rate 0). Seen in the game: afterwards the rate was back, but not one cloud was born for
    // minutes, so the morning stayed clear and dry until the save was loaded again. This watches for a cloud layer that should give
    // birth but stays empty, and wakes it: first Play() with culling off, then a restart. The sky fills in the normal ~2 minutes.
    // Called every 1.5 s, only inside the island's region with the climate model on.
    internal static class CloudRevive
    {
        private const float MinRate = 0.2f;                 // births / s; at this rate a working layer has a cloud after 5 s
        private const float WakeAfterS = 8f, RestartAfterS = 20f;

        private class Watch { internal float Since; internal int Step; }
        private static readonly Dictionary<ParticleSystem, Watch> _empty = new Dictionary<ParticleSystem, Watch>();

        private static float _last;

        internal static void Check()
        {
            ParticleSystem[] all = CloudMeter.Systems();
            if (all == null) return;
            if (Time.time - _last > 5f || Time.time < _last) _empty.Clear();   // was outside the region, or another game
            _last = Time.time;
            foreach (ParticleSystem ps in all)
            {
                if (ps == null) continue;
                Watch w;
                bool watched = _empty.TryGetValue(ps, out w);
                if (ps.particleCount > 0 || !ps.gameObject.activeInHierarchy || ps.emission.rateOverTime.constantMax < MinRate)
                {
                    if (watched && w.Step > 0 && ps.particleCount > 0) Plugin.Note("Clouds: '" + ps.name + "' gives birth again (after step " + w.Step + ").");
                    if (watched) _empty.Remove(ps);
                    continue;
                }
                if (!watched) { _empty[ps] = new Watch { Since = Time.time }; continue; }
                float t = Time.time - w.Since;              // game time: a pause does not count
                if (w.Step == 0 && t > WakeAfterS)
                {
                    w.Step = 1;
                    Plugin.Note("Clouds: '" + ps.name + "' is empty at " + ps.emission.rateOverTime.constantMax.ToString("0.00") + " births/s (" + State(ps) + "): woken.");
                    var main = ps.main;
                    main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;   // an empty layer has no size, so it can count as out of view
                    ps.Play(false);
                }
                else if (w.Step == 1 && t > RestartAfterS)
                {
                    w.Step = 2;
                    Plugin.Note("Clouds: '" + ps.name + "' is still empty (" + State(ps) + "): restarted.");
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = ps.main;
                    main.prewarm = false;                   // no full sky in one frame
                    ps.Play(false);
                }
                else if (w.Step == 2 && t > RestartAfterS * 2f)
                {
                    w.Step = 3;
                    Plugin.Note("WARNING clouds: '" + ps.name + "' stays empty after a restart (" + State(ps) + ").");
                }
            }
        }

        internal static string State(ParticleSystem ps)
        {
            return (ps.isPlaying ? "playing" : ps.isPaused ? "PAUSED" : "STOPPED") + (ps.isEmitting ? "" : ", NOT EMITTING")
                + ", culling " + ps.main.cullingMode + ", loop " + ps.main.loop + ", t " + ps.time.ToString("0.0");
        }
    }
}
