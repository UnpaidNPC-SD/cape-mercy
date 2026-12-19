using System;
using System.Globalization;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // ARCTIC SUN (trial): midnight sun in summer, a few hours of light in winter, around Cape Mercy only.
    //
    // The game's Sun.Update turns the sun round a celestial pole tilted by the player's latitude, always on the sky's
    // equator (12 h up, 12 h down). After it we move the sun towards / away from the pole by a DECLINATION that follows
    // the season. The game darkens the sky by the CLOCK, so we also recompute its night / dawn lerps from the sun's real
    // height: the "virtual hour" is the morning hour at which the unchanged sun would stand this high. With declination 0
    // that reproduces the game exactly. The game clock, days and the save are not touched.
    internal static class ArcticSun
    {
        // Degrees at 51 N: +40 = the sun just stays above the horizon at midnight; -37 = about 3 h of sun, 2 deg high.
        private const float SummerDeg = 40f, WinterDeg = 37f;
        // Full effect within FullDeg degrees of the island, none beyond NoneDeg (the sun moves gradually while sailing).
        private const float FullDeg = 2f, NoneDeg = 8f;

        internal enum Mode { Calendar, Summer, Winter, Off }

        private static ConfigEntry<bool> CfgOn;
        private static ConfigEntry<KeyCode> CfgKey;
        private static Mode _mode = Mode.Calendar;
        private static float _decl, _weight, _height;

        /// <summary>True while the sun at the player's place is moved by us.</summary>
        internal static bool Active { get; private set; }

        internal static void BindConfig()
        {
            CfgOn = Dev.User.Bind("ArcticSun", "Enabled", false,
                "Around Cape Mercy the sun does not set in summer and shows for only about 3 hours in winter.");
            CfgKey = Dev.File.Bind("ArcticSun", "TestKey", KeyCode.F4,
                "For testing: steps calendar -> forced summer -> forced winter -> off (None = off).");
        }

        internal static void Tick()
        {
            if (CfgKey == null || CfgKey.Value == KeyCode.None || !GameState.playing || !Input.GetKeyDown(CfgKey.Value)) return;
            _mode = (Mode)(((int)_mode + 1) % 4);
            Plugin.Note("Arctic sun (key): mode " + _mode + (CfgOn.Value ? "" : " (but [ArcticSun] Enabled is off)"));
            _logNext = true;
        }

        private static bool _logNext = true;

        // -1 (mid-winter) .. +1 (mid-summer); flat during the winter and summer seasons, sliding in spring and autumn
        private static float SeasonSwing()
        {
            if (_mode == Mode.Summer) return 1f;
            if (_mode == Mode.Winter) return -1f;
            if (CapeMercySeason.CfgOn == null || !CapeMercySeason.CfgOn.Value) return 0f;
            int year = Mathf.Max(1, CapeMercySeason.YearLength);
            float summerMid = year == 365 ? 218f : 2.5f * year / 4f;
            float c = Mathf.Cos((CapeMercySeason.DayOfYear - summerMid) / year * 2f * Mathf.PI);
            return Mathf.Clamp(c * 1.4143f, -1f, 1f);
        }

        private static void Apply(Sun sun, Transform player, Quaternion sunLightLocalRot, ref float nightLerp, ref float dawnLerp)
        {
            Active = false;
            if (!CfgOn.Value || _mode == Mode.Off || player == null || Island.CfgLat == null) return;
            Vector3 globe = FloatingOriginManager.instance.GetGlobeCoords(player);
            float dx = globe.x - Island.CfgLon.Value, dz = globe.z - Island.CfgLat.Value;
            _weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FullDeg, NoneDeg, Mathf.Sqrt(dx * dx + dz * dz)));
            float swing = SeasonSwing();
            _decl = swing * (swing > 0f ? SummerDeg : WinterDeg) * _weight;
            if (Mathf.Abs(_decl) < 0.01f) return;

            Transform pivot = sun.transform.parent;
            // the direction to the sun, and the north celestial pole (the axis of the daily turn, the end above the horizon)
            Vector3 toSun = -pivot.forward;
            Vector3 pole = pivot.right.y >= 0f ? pivot.right : -pivot.right;
            float rad = _decl * Mathf.Deg2Rad;
            Vector3 moved = toSun * Mathf.Cos(rad) + pole * Mathf.Sin(rad);
            pivot.rotation = Quaternion.FromToRotation(toSun, moved) * pivot.rotation;

            // as in the game, with the new rotation
            float t = Mathf.InverseLerp(sun.nightLightOffHeight - 500f, sun.nightLightOffHeight, sun.dummySun.position.y);
            sun.sunLight.localRotation = Quaternion.Lerp(
                Quaternion.Inverse(pivot.rotation) * Quaternion.LookRotation(Vector3.up), sunLightLocalRot, t);

            _height = Mathf.Asin(Mathf.Clamp(moved.y, -1f, 1f)) * Mathf.Rad2Deg;
            float cosLat = Mathf.Max(0.1f, Mathf.Cos(globe.z * Mathf.Deg2Rad));
            float hour = 12f - Mathf.Acos(Mathf.Clamp(moved.y / cosLat, -1f, 1f)) * Mathf.Rad2Deg / 15f;
            // blend with the game's own values, so that there is no jump where the effect starts
            float k = Mathf.Clamp01(Mathf.Abs(_decl) / 5f);
            nightLerp = Mathf.Lerp(nightLerp, Mathf.InverseLerp(sun.sunriseStart, sun.dawnBorder, hour), k);
            dawnLerp = Mathf.Lerp(dawnLerp, Mathf.InverseLerp(sun.dayBorder, sun.dawnBorder, hour), k);
            Active = true;

            if (_logNext)
            {
                _logNext = false;
                Plugin.Note("Arctic sun: " + Describe(sun));
            }
        }

        private static string Describe(Sun sun)
        {
            var c = CultureInfo.InvariantCulture;
            // dummySun is the game's far sun: its direction must agree with ours (check of the assumption "light = pivot forward")
            float off = Vector3.Angle(sun.dummySun.position - sun.transform.parent.position, -sun.transform.parent.forward);
            return "mode " + _mode + ", declination " + _decl.ToString("F1", c) + " deg, strength " + _weight.ToString("F2", c)
                + ", sun height " + _height.ToString("F1", c) + " deg, clock " + sun.localTime.ToString("F2", c)
                + ", night " + sun.GetNightLerp().ToString("F2", c) + ", dummySun off by " + off.ToString("F0", c) + " deg";
        }

        [HarmonyPatch(typeof(Sun), "Update")]
        private static class SunUpdate
        {
            [HarmonyPostfix]
            private static void Postfix(Sun __instance, Transform ___player, Quaternion ___initialSunLightLocalRot,
                ref float ___nightLerp, ref float ___dawnLerp)
            {
                if (CfgOn == null) return;
                try { Apply(__instance, ___player, ___initialSunLightLocalRot, ref ___nightLerp, ref ___dawnLerp); }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the arctic sun: " + e); }
            }
        }
    }
}
