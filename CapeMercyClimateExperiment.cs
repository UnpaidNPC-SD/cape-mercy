using System.Globalization;
using UnityEngine;

namespace LampOilIsland
{
    /// <summary>
    /// Read-only experimental Gjoa Haven climate model. It calculates comparison values for F7/F8 only:
    /// it never writes to the game's weather, wind, region, snow, fog, rain, or particles.
    /// </summary>
    internal static class CapeMercyClimateExperiment
    {
        private static readonly float[] MonthlyMeanC =
            { -32.8f, -33.4f, -29.1f, -20.2f, -9.0f, 1.7f, 8.3f, 6.5f, 0.4f, -8.4f, -20.7f, -28.1f };
        private static readonly float[] MonthlyWindMs =
            { 5.6f, 5.5f, 5.5f, 5.4f, 5.0f, 4.5f, 4.3f, 4.7f, 5.5f, 5.7f, 5.5f, 5.4f };
        private const float TestNeFrequency = 0.15f;

        internal static string Describe(float dayOfYear, int yearLength)
        {
            int year = Mathf.Max(1, yearLength);
            float day = Mathf.Repeat(dayOfYear, year);
            float monthPos = day / year * 12f - 0.5f;
            int left = Mathf.FloorToInt(monthPos);
            float blend = monthPos - left;
            int a = Mod(left, 12), b = Mod(left + 1, 12);
            float temp = Mathf.Lerp(MonthlyMeanC[a], MonthlyMeanC[b], blend);
            float wind = Mathf.Lerp(MonthlyWindMs[a], MonthlyWindMs[b], blend);

            // Repeatable direction preview: dominant SW-W-NW sector, occasional NE; never northerly.
            int dayIndex = Mathf.FloorToInt(day);
            float selector = Hash01(dayIndex * 17 + 231);
            float direction = selector < TestNeFrequency
                ? Mathf.Lerp(35f, 55f, Hash01(dayIndex * 31 + 79))
                : Mathf.Lerp(225f, 315f, Hash01(dayIndex * 47 + 113));
            int beaufort = wind < 0.3f ? 0 : wind < 1.6f ? 1 : wind < 3.4f ? 2 : wind < 5.5f ? 3 : wind < 8f ? 4 : 5;

            return "EXPERIMENT ONLY (no game weather/wind writes): Gjoa Haven monthly baseline "
                + temp.ToString("0.0", CultureInfo.InvariantCulture) + " C, exposed wind "
                + wind.ToString("0.0", CultureInfo.InvariantCulture) + " m/s (Beaufort " + beaufort + "), "
                + (selector < TestNeFrequency ? "NE" : "SW-W-NW") + " direction preview "
                + direction.ToString("0", CultureInfo.InvariantCulture) + " deg; day "
                + day.ToString("0.0", CultureInfo.InvariantCulture) + "/" + year + ".";
        }

        private static int Mod(int value, int modulus) { int r = value % modulus; return r < 0 ? r + modulus : r; }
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
