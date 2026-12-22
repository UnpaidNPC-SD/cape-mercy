using System;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // A save made at Cape Mercy: the game brings back its storm (rain and thunder, it knows nothing of the frost) and turns the sound
    // up BEFORE the island and its region are built, and the sounds go on during the build's freeze. Our weather rules need the region.
    // So from the start of the load until the region stands, the saved position decides: no game rain, no new lightning, and
    // the thunder already on its way is stopped. Anywhere else, and in the main menu, nothing is touched.
    internal static class LoadHush
    {
        private const float GiveUpSeconds = 30f;                      // game time after the load; the region normally stands in 2-3 s

        /// <summary>True while a game is being loaded inside our (perhaps not yet built) region.</summary>
        internal static bool Active { get; private set; }

        private static float _waited, _startedAt;

        /// <summary>Every frame, also while loading (from CapeMercySeason.Tick).</summary>
        internal static void Tick()
        {
            if (GameState.currentlyLoading || !GameState.playing) _waited = 0f;
            else if (!CapeMercyEnv.RegionStands) _waited += Time.deltaTime;

            bool want = CapeMercyWeather.Enabled && _waited < GiveUpSeconds
                && (GameState.currentlyLoading || (GameState.playing && !CapeMercyEnv.RegionStands))
                && CapeMercyEnv.PlayerExpectedInside();
            if (want == Active) return;
            Active = want;
            if (want)
            {
                _startedAt = Time.realtimeSinceStartup;
                BetterStormQuarantine.TryPatch();                     // its own storms bring their own rain
                Plugin.Note("Load hush ON: the game's rain and thunder wait for the island's weather; thunder sounds stopped: " + StopThunder() + ".");
            }
            else Plugin.Note("Load hush OFF after " + (Time.realtimeSinceStartup - _startedAt).ToString("F1") + " s (region stands: " + CapeMercyEnv.RegionStands + ").");
        }

        // The game's two sources sit at the lightning; BetterStorm schedules its thunder up to about 40 s ahead on emitters of its own.
        private static int StopThunder()
        {
            int n = 0;
            foreach (AudioSource a in UnityEngine.Object.FindObjectsOfType<AudioSource>())
            {
                if (a.name != "Fixed thunder emitter" && a.GetComponentInParent<WanderingStormLightning>() == null) continue;
                if (a.isPlaying) n++;
                a.Stop();                                             // also the scheduled ones
            }
            return n;
        }

        // GameState.rainIntensity (rain sound, water in the boat) is read from this right afterwards.
        [HarmonyPatch(typeof(Weather), "ApplyParticles")]
        private static class NoRainPatch
        {
            [HarmonyPrefix]
            private static void Prefix(WeatherParticlesSettings ___finalParticles)
            {
                if (Active && ___finalParticles != null) ___finalParticles.rainDensity = 0f;
            }
        }
    }
}
