using System;
using System.Reflection;
using UnityEngine;

namespace LampOilIsland
{
    // The air temperature ANYWHERE, for reading only (the thermometer); it changes no weather. docs/thermometer.md.
    //  - Cape Mercy's region: CapeMercyWeather.TempC (what the local weather runs on).
    //  - elsewhere: the Climate mod's value if it is installed, else a simple one from latitude, season and hour.
    //  - between the region's edge and 1.5 x its radius: a blend, so nothing jumps.
    internal static class AirTemperature
    {
        private static bool _looked;
        private static MethodInfo _climate;

        internal static float At(Transform at)
        {
            Vector3 c; float r;
            float k = 0f;                                   // 1 = the island's air
            if (CapeMercyWeather.Enabled && CapeMercyEnv.RegionCircle(out c, out r) && r > 1f)
            {
                Vector3 d = at.position - c;
                d.y = 0f;
                k = Mathf.InverseLerp(1.5f * r, r, d.magnitude);
            }
            if (k >= 1f) return Island();
            float sea = Sea(at);
            return k <= 0f ? sea : Mathf.Lerp(sea, Island(), k);
        }

        // The same, but in the rooms of our buildings: a heated one is warm, an unheated one only keeps off the worst cold.
        internal static float WithRooms(Transform at)
        {
            bool room;
            return InRoom(At(at), at.position, out room);
        }

        /// <summary>The temperature at a world position when it is "air" outside; room = it is in a room of our buildings.
        /// Also used by ColdBreath.</summary>
        internal static float InRoom(float air, Vector3 world, out bool room)
        {
            room = false;
            Transform island = LampOilIsland.Island.RootTransform;
            if (island == null) return air;
            Vector3 p = island.InverseTransformPoint(world);
            if (CapeMercyInteriors.Where(p) != 1) return air;
            room = true;
            if (CapeMercyInteriors.InColdRoom(p)) return air < 5f ? Mathf.Lerp(air, 5f, 0.3f) : air;   // -20 outside: -12
            return Mathf.Max(air, (CapeMercyInteriors.InMildRoom(p) ? 19f : 24f) + 0.1f * air);          // -20 outside: 17 / 22, +10: 20 / 25
        }

        private static float Hour { get { return Sun.sun != null ? Sun.sun.localTime : 12f; } }

        // Outside the region CapeMercyWeather falls back to its older seasonal model: ask the climate model itself then
        private static float Island()
        {
            if (CapeMercyEnv.PlayerInside() || !CapeMercyClimateExperiment.WindTestOn) return CapeMercyWeather.TempC;
            return CapeMercyClimateExperiment.Evaluate(CapeMercySeason.AbsDay, CapeMercySeason.YearLength, Hour).TemperatureC;
        }

        private static float Sea(Transform at)
        {
            // x = degrees east, z = degrees north
            Vector3 globe = FloatingOriginManager.instance != null ? FloatingOriginManager.instance.GetGlobeCoords(at) : new Vector3(0f, 0f, 36f);
            MethodInfo m = Climate();
            if (m != null)
            {
                try { return (float)m.Invoke(null, new object[] { globe, Hour, GameState.day }); }
                catch (Exception e) { _climate = null; Plugin.Note("thermometer: the Climate mod gave no temperature, own values from now on: " + e.Message); }
            }
            float lat = Mathf.Clamp(Mathf.Abs(globe.z), 0f, 70f);
            float mean = 27f - 0.9f * Mathf.Max(0f, lat - 25f);                  // 27 C at 25 N, 17 at 36 N, 8 at 46 N
            float swing = 0.25f * Mathf.Max(0f, lat - 15f);                      // summer / winter: +-5 at 36 N
            float year = CapeMercySeason.DayOfYear / Mathf.Max(8, CapeMercySeason.YearLength);
            float t = mean - swing * Mathf.Cos((year - 1f / 12f) * 2f * Mathf.PI)   // coldest at the end of January
                    + 3.5f * Mathf.Cos((Hour - 15f) / 24f * 2f * Mathf.PI)          // warmest at 15 h
                    + 5f * (Mathf.PerlinNoise(CapeMercySeason.AbsDay / 3f, lat * 0.2f) - 0.5f);   // warmer and colder spells
            return t - 3f * Mathf.Clamp01(GameState.rainIntensity / 5f);           // rain cools
        }

        // Climate.API.WeatherService.GetTemperatureC(coords, hour, day); optional, not tested here (the mod is not installed)
        private static MethodInfo Climate()
        {
            if (_looked) return _climate;
            _looked = true;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = null;
                try { t = a.GetType("Climate.API.WeatherService", false); } catch (Exception) { }
                if (t == null) continue;
                _climate = t.GetMethod("GetTemperatureC", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(Vector3), typeof(float), typeof(int) }, null);
                break;
            }
            Plugin.Note("thermometer: temperature away from Cape Mercy from " + (_climate != null ? "the Climate mod." : "our own simple values (latitude, season, hour)."));
            return _climate;
        }
    }
}
