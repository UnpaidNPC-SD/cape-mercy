using System;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    /// <summary>TEMPORARY diagnostic (bug: day -> dusk colours jump): logs the colours the game really applied.
    /// "Palette JUMP" = a value moved much within half a second; "Palette trace" = a baseline every 0.25 game hour.</summary>
    [HarmonyPatch(typeof(Weather), "UpdateWeather")]
    internal static class PaletteProbe
    {
        private static readonly string[] Names = { "fog", "ambient", "sun", "water", "skyTint", "exposure", "atmosphere", "temperature", "fogDensity x100" };
        private static float[] _last;
        private static float _next, _lastTime;
        private static int _lastQuarter = -1, _jumps;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(OceanColorPalette ___finalPalette)
        {
            if (!GameState.playing || GameState.currentlyLoading || GameState.sleeping || Sun.sun == null) { _last = null; return; }
            if (Time.time < _next) return;
            _next = Time.time + 0.5f;
            Color fog = RenderSettings.fogColor, amb = RenderSettings.ambientLight, sun = ___finalPalette.sunColor, water = ___finalPalette.waterColor;
            Material m = RenderSettings.skybox;
            Color tint = m != null && m.HasProperty("_SkyTint") ? m.GetColor("_SkyTint") : Color.black;
            float exp = m != null && m.HasProperty("_Exposure") ? m.GetFloat("_Exposure") : 0f;
            float atm = m != null && m.HasProperty("_AtmosphereThickness") ? m.GetFloat("_AtmosphereThickness") : 0f;
            float[] v =
            {
                fog.r, fog.g, fog.b, amb.r, amb.g, amb.b, sun.r, sun.g, sun.b, water.r, water.g, water.b,
                tint.r, tint.g, tint.b, exp, atm, ___finalPalette.temperature, RenderSettings.fogDensity * 100f
            };
            float time = Sun.sun.localTime;
            if (_last != null && _jumps < 60)
            {
                string moved = "";
                for (int i = 0; i < v.Length; i++)
                {
                    float limit = i == 17 ? 0.8f : 0.035f;
                    if (Mathf.Abs(v[i] - _last[i]) < limit) continue;
                    int n = i < 15 ? i / 3 : i - 10;
                    moved += " " + Names[n] + " " + F(_last[i]) + "->" + F(v[i]) + ";";
                }
                if (moved.Length > 0)
                {
                    _jumps++;
                    Plugin.Note("Palette JUMP at " + F(_lastTime) + " -> " + F(time) + " h:" + moved + " " + State());
                }
            }
            _last = v;
            _lastTime = time;
            int quarter = (int)(time * 4f);
            if (quarter == _lastQuarter || time < 12f || time > 21f) return;
            _lastQuarter = quarter;
            Plugin.Note("Palette trace " + F(time) + " h: " + State() + ", fog " + fog + ", ambient " + amb + ", sun " + sun + ", skyTint " + tint
                        + ", exposure " + F(exp) + ", atmosphere " + F(atm) + ", temperature " + F(___finalPalette.temperature));
        }

        private static string State()
        {
            Weather w = Weather.instance;
            return "dawn " + F(Sun.sun.GetDawnLerp()) + ", night " + F(Sun.sun.GetNightLerp()) + ", dayBorder " + F(Sun.sun.dayBorder)
                   + (w != null && w.currentRegion != null ? ", region " + w.currentRegion.gameObject.name : "");
        }

        private static string F(float x) { return x.ToString("0.00", CultureInfo.InvariantCulture); }
    }
}
