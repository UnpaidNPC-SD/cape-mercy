using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // The sky under precipitation clouds: weaker, colourless sun, greyer and darker sky, haze, sea and clouds. The climate model only
    // makes clouds; the game's own palette stays "clear" (bright sun, blue sky). The strength is CapeMercyClimateExperiment.SkyGrey (0..1).
    // finalPalette and finalParticles are rebuilt by the game every frame, so nothing adds up and nothing stays behind.
    internal static class SnowSky
    {
        private static ConfigEntry<float> CfgGrey;

        internal static void BindConfig()
        {
            CfgGrey = Dev.File.Bind("Weather", "SnowSkyGrey", 1f, "How much falling snow / rain dulls the sun and greys the sky at Cape Mercy (0 = not at all, 1 = normal, 1.5 = gloomy).");
        }

        private static float K
        {
            get { return CfgGrey == null || !GameState.playing || !CapeMercyEnv.PlayerInside() ? 0f : CapeMercyClimateExperiment.SkyGrey * Mathf.Clamp(CfgGrey.Value, 0f, 1.5f); }
        }

        /// <summary>Colour of the newly born lower clouds (a cloud keeps it for its ~2 minutes of life).</summary>
        internal static void TintClouds(WeatherParticlesSettings p)
        {
            float k = K;
            if (k > 0.001f) p.cloudColor = Grey(p.cloudColor, 0.8f * k, 1f - 0.25f * k);
        }

        private static Color Grey(Color c, float grey, float bright)
        {
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            grey = Mathf.Clamp01(grey);
            return new Color(Mathf.Lerp(c.r, l, grey) * bright, Mathf.Lerp(c.g, l, grey) * bright, Mathf.Lerp(c.b, l, grey) * bright, c.a);
        }

        [HarmonyPatch(typeof(Weather), "ApplyWeather")]
        private static class PalettePatch
        {
            [HarmonyPrefix]
            private static void Prefix(ref OceanColorPalette ___finalPalette)
            {
                try
                {
                    float k = K;
                    if (k <= 0.001f) return;
                    ___finalPalette.sunColor = Grey(___finalPalette.sunColor, 0.7f * k, 1f - 0.5f * k);
                    ___finalPalette.ambientColor = Grey(___finalPalette.ambientColor, 0.6f * k, 1f - 0.12f * k);
                    ___finalPalette.fog = Grey(___finalPalette.fog, 0.6f * k, 1f - 0.15f * k);
                    ___finalPalette.waterColor = Grey(___finalPalette.waterColor, 0.3f * k, 1f - 0.15f * k);
                    ___finalPalette.surfaceColor = Grey(___finalPalette.surfaceColor, 0.3f * k, 1f - 0.15f * k);
                    ___finalPalette.skyLightIntensity *= 1f - 0.12f * k;
                    Material m = ___finalPalette.skyMaterial;       // the game's own scratch copy, refilled every frame
                    if (m != null && m.HasProperty("_Exposure")) m.SetFloat("_Exposure", m.GetFloat("_Exposure") * (1f - 0.25f * k));
                }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the snow sky: " + e); }
            }
        }
    }
}
