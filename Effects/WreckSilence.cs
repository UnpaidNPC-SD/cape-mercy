using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The dead silence round the wreck: every sound of the game (ours, the game's, other mods') fades out as the listener comes near.
    // The game writes AudioListener.volume every frame (AudioVolumeMaster.Update); we only multiply it right after that, so the
    // player's own volume setting is never touched and the sound is back by itself outside the zone, in the menu or without the island.
    // Picking up the Cape Mercy chart in the wreck ends it for good in that save (WreckChart.Taken): the sounds come back suddenly.
    internal static class WreckSilence
    {
        private static ConfigEntry<bool> _on;
        private static ConfigEntry<float> _silent, _start, _left;
        private static float _gain = 1f;
        private const float FadeSeconds = 1f;                    // a full change (loading, teleport) takes at least this long
        private const float ReturnSeconds = 0.5f;                // the sounds coming back when the chart is picked up

        internal static void BindConfig()
        {
            const string S = "WreckSilence";
            _on = Dev.File.Bind(S, "Enabled", true, "Every sound fades out near the wreck.");
            _silent = Dev.File.Bind(S, "SilentWithin", 35f, "Metres from the wreck's middle: full silence inside this.");
            _start = Dev.File.Bind(S, "StartsAt", 120f, "Metres from the wreck's middle where the sounds begin to fade (the ice edge is ~137 m away).");
            _left = Dev.File.Bind(S, "VolumeLeft", 0f, "What is left of the volume in the silent part (0 = nothing, 1 = everything).");
        }

        private static float Target()
        {
            Transform root = Island.RootTransform;
            Camera cam = Plugin.MainCam;
            float x, z;
            if (_on == null || !_on.Value || WreckChart.Taken || root == null || cam == null || !Wreck.TryGetSpot(out x, out z)) return 1f;
            Vector3 p = root.InverseTransformPoint(cam.transform.position);
            float d = new Vector2(p.x - x, p.z - z).magnitude;
            float k = Mathf.InverseLerp(_silent.Value, _start.Value, d);
            return Mathf.Lerp(_left.Value, 1f, k * k);           // squared: loudness is heard on a log scale, a straight line would seem to drop only at the end
        }

        [HarmonyPatch(typeof(AudioVolumeMaster), "Update")]
        private static class VolumePatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                _gain = Mathf.MoveTowards(_gain, Target(), Time.unscaledDeltaTime / (WreckChart.Taken ? ReturnSeconds : FadeSeconds));
                if (_gain < 1f) AudioListener.volume *= _gain;
            }
        }
    }
}
