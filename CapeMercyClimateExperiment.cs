using System.Globalization;
using UnityEngine;

namespace LampOilIsland
{
    /// <summary>
    /// Read-only experimental King William Island / Gjoa Haven climate model.
    /// It is only reported by F7 and the F8 timelapse; it never changes live game weather or wind.
    /// </summary>
    internal static class CapeMercyClimateExperiment
    {
        // Canadian 1991-2020 Gjoa Haven monthly normals.
        private static readonly float[] MeanC =
            { -32.8f, -33.4f, -29.1f, -20.2f, -9.0f, 1.7f, 8.3f, 6.5f, 0.4f, -8.4f, -20.7f, -28.1f };
        private static readonly float[] MaxC =
            { -29.5f, -30.1f, -25.3f, -15.9f, -5.6f, 4.6f, 12.3f, 9.7f, 2.5f, -5.7f, -17.2f, -24.7f };
        private static readonly float[] MinC =
            { -36.0f, -36.3f, -32.9f, -24.4f, -12.3f, -1.1f, 4.2f, 3.3f, -1.7f, -11.1f, -24.2f, -31.4f };
        // Gridded/hourly-average 10 m wind estimates (m/s), converted from monthly mph values.
        private static readonly float[] WindMs =
            { 5.6f, 5.5f, 5.5f, 5.4f, 5.0f, 4.5f, 4.3f, 4.7f, 5.5f, 5.7f, 5.5f, 5.4f };

        private const float NeFrequency = 0.15f;          // provisional, user requested NE as a secondary mode
        private const float FrontDays = 4.5f;
        private const float WindShelterPrimary = 0.72f;  // provisional harbor estimate; tune after bay geometry review
        private const float WindShelterNe = 0.82f;

        internal struct Sample
        {
            internal float TemperatureC;
            internal float ExposedWindMs;
            internal float HarborWindMs;
            internal float DirectionDeg;
            internal bool NortheastMode;
            internal float ShelterFactor;
            internal int ExposedBeaufort;
            internal int HarborBeaufort;
            internal string Potential;
        }

        internal static Sample Evaluate(float dayOfYear, int yearLength, float localHour)
        {
            int year = Mathf.Max(1, yearLength);
            float day = Mathf.Repeat(dayOfYear, year);
            float monthPos = day / year * 12f - 0.5f;
            float mean = Interpolate(MeanC, monthPos);
            float max = Interpolate(MaxC, monthPos);
            float min = Interpolate(MinC, monthPos);
            float windMean = Interpolate(WindMs, monthPos);

            // Monthly normal max/min bound the diurnal excursion. Polar-day/night damping avoids an Earth-like large daily swing.
            float halfRange = Mathf.Max(0f, (max - min) * 0.5f);
            float lightFactor = Mathf.Lerp(0.35f, 0.75f, Mathf.Clamp01(Mathf.Abs(Mathf.Cos((day / year - 0.5f) * 2f * Mathf.PI))));
            float daily = halfRange * lightFactor * 0.35f
                * Mathf.Cos((Mathf.Repeat(localHour, 24f) - 15f) / 24f * 2f * Mathf.PI);

            float front = InterpolateNoise(day / FrontDays, 1103) * Mathf.Lerp(0.55f, 0.9f, Mathf.InverseLerp(-35f, 10f, mean));
            float temperature = mean + daily + front;

            // The chosen wind regime is stable for several days. Angles are meteorological FROM directions.
            int modeBlock = Mathf.FloorToInt(day / 3.5f);
            float selector = Hash01(modeBlock * 17 + 231);
            bool ne = selector < NeFrequency;
            float withinMode = Hash01(modeBlock * 47 + 113);
            float direction = ne ? Mathf.Lerp(35f, 55f, withinMode) : Mathf.Lerp(225f, 315f, withinMode);

            // Smooth multi-day fronts plus short gust variation, centered on the seasonal mean.
            float windFront = InterpolateNoise(day / 2.2f, 2909) * 1.1f;
            float gust = 0.18f * Mathf.Sin((day * 24f + localHour) * 2f * Mathf.PI / 3.2f);
            float exposedWind = Mathf.Max(0f, windMean + windFront + gust);
            float shelter = ne ? WindShelterNe : WindShelterPrimary;
            float harborWind = exposedWind * shelter;

            return new Sample
            {
                TemperatureC = temperature,
                ExposedWindMs = exposedWind,
                HarborWindMs = harborWind,
                DirectionDeg = direction,
                NortheastMode = ne,
                ShelterFactor = shelter,
                ExposedBeaufort = Beaufort(exposedWind),
                HarborBeaufort = Beaufort(harborWind),
                Potential = PotentialName(temperature, harborWind)
            };
        }

        internal static string Describe(float dayOfYear, int yearLength, float localHour)
        {
            Sample s = Evaluate(dayOfYear, yearLength, localHour);
            return "EXPERIMENT ONLY (read-only): Gjoa Haven T " + F(s.TemperatureC) + " C; exposed wind " + F(s.ExposedWindMs)
                + " m/s Bft" + s.ExposedBeaufort + "; harbor estimate " + F(s.HarborWindMs) + " m/s Bft" + s.HarborBeaufort
                + " (shelter x" + F(s.ShelterFactor) + "); from " + DirectionName(s.DirectionDeg) + " "
                + F(s.DirectionDeg) + " deg; " + s.Potential + "; day " + F(Mathf.Repeat(dayOfYear, Mathf.Max(1, yearLength)))
                + "/" + Mathf.Max(1, yearLength) + ". No game weather/wind writes.";
        }

        private static string PotentialName(float t, float wind)
        {
            if (t <= -18f && wind <= 3f) return "diamond-dust wind/temperature window (sky not modeled)";
            if (t <= -12f && wind <= 5f) return "sea-smoke wind/temperature window (open water required)";
            if (t < -2f && wind >= 7.5f) return "blowing-snow wind/temperature window";
            return "no wind-temperature window";
        }

        private static float Interpolate(float[] values, float monthPos)
        {
            int i = Mathf.FloorToInt(monthPos);
            float t = monthPos - i;
            float a = values[Mod(i, 12)], b = values[Mod(i + 1, 12)];
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(a, b, t);
        }

        private static float InterpolateNoise(float x, int salt)
        {
            int i = Mathf.FloorToInt(x);
            float t = x - i;
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(Hash01(i * 92821 + salt) * 2f - 1f, Hash01((i + 1) * 92821 + salt) * 2f - 1f, t);
        }

        private static int Beaufort(float ms)
        {
            if (ms < 0.3f) return 0;
            if (ms < 1.6f) return 1;
            if (ms < 3.4f) return 2;
            if (ms < 5.5f) return 3;
            if (ms < 8f) return 4;
            if (ms < 10.8f) return 5;
            if (ms < 13.9f) return 6;
            if (ms < 17.2f) return 7;
            if (ms < 20.8f) return 8;
            if (ms < 24.5f) return 9;
            if (ms < 28.5f) return 10;
            if (ms < 32.7f) return 11;
            return 12;
        }

        private static string DirectionName(float deg)
        {
            if (deg >= 22.5f && deg < 67.5f) return "NE";
            if (deg >= 225f && deg < 247.5f) return "SW";
            if (deg >= 247.5f && deg < 292.5f) return "W";
            return "NW";
        }

        private static int Mod(int value, int modulus) { int r = value % modulus; return r < 0 ? r + modulus : r; }
        private static string F(float value) { return value.ToString("0.0", CultureInfo.InvariantCulture); }
        private static float Hash01(int value)
        {
            unchecked
            {
                uint x = (uint)value;
                x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16;
                return (x & 0x00ffffff) / 16777215f;
            }
        }
    }
}
