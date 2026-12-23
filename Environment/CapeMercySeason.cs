using System;
using System.Globalization;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // CLIMATE AND SEASONS, step 1: THE SEASON CLOCK (no visible change yet).
    //
    // Cape Mercy has two seasons, winter and summer, with a thaw and a freeze-up between them
    // (the user's choice "B": a long arctic winter).
    //
    // The calendar is the SAME as the SailwindClimate mod's (github.com/bryon82/SailwindClimate,
    // GUID com.raddude.climate), so installing it later changes nothing:
    //   day of the year = GameState.day % year length (no offset);
    //   92-day year: Winter 0-22, Spring 23-45, Summer 46-68, Autumn 69-91 (23 days each);
    //   365-day year: Winter 355-80, Spring 81-171, Summer 172-263, Autumn 264-354.
    // If Climate is installed, its own "Days In A Year" setting is read (through its public BepInEx
    // config, no compile-time reference); otherwise our [Season] DaysInYear is used.
    //
    // Our snow cover (0 = bare summer tundra, 1 = full winter snow):
    //   Climate's Winter                       -> 1
    //   Spring, first half                     -> 1
    //   Spring, second half                    -> thaw, 1 -> 0 (smooth)
    //   Summer                                 -> 0
    //   Autumn, first half                     -> freeze-up, 0 -> 1 (smooth)
    //   Autumn, second half                    -> 1
    // The time of day is included, so the change is continuous (no jump at midnight).
    //
    // Hard rules (never conflict with Climate): we do not touch winds, fog, rain or clouds here,
    // we never use item indexes 820-825, and our save key (if ever needed) is "CapeMercy.Season".
    internal static class CapeMercySeason
    {
        internal const string ClimateGuid = "com.raddude.climate";
        internal const string SaveKey = "CapeMercy.Season"; // reserved, not used yet

        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<int> CfgDays;
        internal static ConfigEntry<bool> CfgUseClimate;
        internal static ConfigEntry<float> CfgForceSnow;
        internal static ConfigEntry<int> CfgDayOffset;
        // the test values count only in developer mode: hidden settings must not change the season
        private static float ForcedSnow { get { return Dev.Tools && CfgForceSnow != null ? CfgForceSnow.Value : -1f; } }
        private static int DayOffset { get { return Dev.Tools && CfgDayOffset != null ? CfgDayOffset.Value : 0; } }
        internal static ConfigEntry<KeyCode> CfgKey, CfgLapseKey;
        internal static ConfigEntry<float> CfgLapseSec;
        private static bool _lapse;
        private static float _lapseDays;      // timelapse offset (days), added to the game day; not saved
        private static float _lapseLeft;
        private static int _lapseLogDay = int.MinValue;

        internal enum Phase { Winter, Thaw, Summer, FreezeUp }

        /// <summary>Snow cover 0..1 at Cape Mercy right now (1 when the season system is off).</summary>
        internal static float Snow { get; private set; } = 1f;
        internal static Phase Current { get; private set; } = Phase.Winter;
        internal static string ClimateSeason { get; private set; } = "";
        internal static int YearLength { get; private set; } = 92;
        internal static string Source { get; private set; } = "own";
        /// <summary>Continuous day count (game day + test offset + timelapse + time of day / 24).</summary>
        internal static float AbsDay { get; private set; }
        /// <summary>Day of the year, 0..YearLength (continuous).</summary>
        internal static float DayOfYear { get; private set; }

        private static bool _climateChecked;
        private static ConfigEntry<int> _climateDays;
        private static int _lastLoggedDay = int.MinValue;
        private static float _nextUpdate;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("Season", "Enabled", true,
                "Two seasons at Cape Mercy (winter / summer) by the game's date. Off = always full winter.");
            CfgDays = Dev.File.Bind("Season", "DaysInYear", 92,
                "Length of the year in game days, used only when the Climate mod is NOT installed "
                + "(same default as Climate: 92; Climate also allows 365). Minimum 8.");
            CfgUseClimate = cfg.Bind("Season", "FollowClimateMod", true,
                "If the Climate mod (com.raddude.climate) is installed, use its 'Days In A Year' setting.");
            CfgForceSnow = cfg.Bind("Season", "ForceSnow", -1f,
                Dev.Hidden("For testing: -1 = by the date; 0..1 = fixed snow cover (0 = summer, 1 = winter). Back to -1 at every game start. Needs DevTools."));
            CfgForceSnow.Value = -1f;   // a test switch must not stay on: a left-over 0 removed all the snow of the island
            CfgDayOffset = cfg.Bind("Season", "TestDayOffset", 0,
                Dev.Hidden("For testing: added to the game day before the season is computed (0 = off). It does NOT change the game's date. Needs DevTools."));
            // these two are the only settings that can take the snow away: say in the log when they move
            CfgForceSnow.SettingChanged += (o, e) => Plugin.Note("Season setting changed: ForceSnow = " + CfgForceSnow.Value.ToString(CultureInfo.InvariantCulture));
            CfgDayOffset.SettingChanged += (o, e) => Plugin.Note("Season setting changed: TestDayOffset = " + CfgDayOffset.Value);
            CfgKey = Dev.File.Bind("Season", "ReportKey", KeyCode.F7,
                "For testing: this key writes the current season into the log (None = off).");
            CfgLapseKey = Dev.File.Bind("Season", "TimelapseKey", KeyCode.F8,
                "For testing: this key starts / stops a TIMELAPSE: one whole year runs in TimelapseSeconds, the snow cover and its depth "
                + "follow (the game's date does not change); every game day is written into the log (None = off).");
            CfgLapseSec = Dev.File.Bind("Season", "TimelapseSeconds", 120f,
                "For testing: how many real seconds one year takes in the timelapse (10..1200).");
            CapeMercySnow.BindConfig(Dev.File);
            CapeMercySnowfall.BindConfig(Dev.File);
            CapeMercyWeather.BindConfig(Dev.File);
            CapeMercyClimateExperiment.BindConfig();
            SnowSky.BindConfig();
            CapeMercyAurora.BindConfig();
            ColdBreath.BindConfig();
        }

        internal static void Tick()
        {
            if (CfgOn == null) return;
            try { LoadHush.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the load hush: " + e); }
            try { CapeMercyClimateExperiment.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in experimental wind test: " + e); }
            try { CapeMercySnow.Tick(); RockSnow.Tick(); SnowSurface.Tick(); RoofSnow.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the seasonal snow: " + e); }
            try { CapeMercySnowfall.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the snowfall: " + e); }
            try { CapeMercyWeather.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the local weather: " + e); }
            try { CapeMercyGroundDrift.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the ground drift: " + e); }
            try { ColdBreath.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the cold breath: " + e); }
            try { CapeMercyAurora.Tick(); }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the aurora: " + e); }
            if (CfgKey.Value != KeyCode.None && Dev.KeyDown(CfgKey.Value))
            {
                try
                {
                    Update(); Plugin.Note("Season (key): " + Describe());
                    Plugin.Note(CapeMercyClimateExperiment.Describe(AbsDay, YearLength, Sun.sun != null ? Sun.sun.localTime : 12f));
                    Plugin.Note("Snowfall (key): " + CapeMercySnowfall.Describe());
                    CapeMercyWeather.Update(); Plugin.Note("Weather (key): " + CapeMercyWeather.Describe());
                    Plugin.Note("Clouds (key): " + CloudMeter.Describe() + "; " + CapeMercyClimateExperiment.GateReport());
                    if (NotificationUi.instance != null && !float.IsNaN(CloudMeter.Cover))
                        NotificationUi.instance.ShowNotification("Clouds: about " + Mathf.RoundToInt(CloudMeter.Cover * 100f) + "% of the sky\n(" + CloudMeter.Alive + " clouds)", 5f);
                    Plugin.Note("Ground drift (key): " + CapeMercyGroundDrift.Describe());
                    Plugin.Note(SnowSurface.Describe());
                    Plugin.Note("Aurora (key): " + CapeMercyAurora.Describe());
                }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the season clock: " + e); }
            }
            if (CfgLapseKey.Value != KeyCode.None && Dev.KeyDown(CfgLapseKey.Value))
            {
                _lapse = !_lapse;
                if (_lapse)
                {
                    _lapseDays = 0f; _lapseLeft = Mathf.Max(1, YearLength); _lapseLogDay = int.MinValue;
                    Plugin.Note("TIMELAPSE start: one year (" + YearLength + " days) in " + Mathf.Clamp(CfgLapseSec.Value, 10f, 1200f) + " s.");
                }
                else { _lapseDays = 0f; Plugin.Note("TIMELAPSE stopped."); }
            }
            if (_lapse && !Dev.Tools) { _lapse = false; _lapseDays = 0f; }
            if (_lapse)
            {
                try
                {
                    float step = YearLength / Mathf.Clamp(CfgLapseSec.Value, 10f, 1200f) * Time.unscaledDeltaTime;
                    _lapseDays += step; _lapseLeft -= step;
                    Update();
                    int ld = Mathf.FloorToInt(_lapseDays);
                    if (ld != _lapseLogDay)
                    {
                        _lapseLogDay = ld;
                        Plugin.Note("TIMELAPSE day +" + ld + ": " + Describe() + ", depth " + (CapeMercySnow.Depth() * 100f).ToString("0") + " cm, " + CapeMercyWeather.Short());
                        Plugin.Note(CapeMercyClimateExperiment.Describe(AbsDay, YearLength, Sun.sun != null ? Sun.sun.localTime : 12f));
                    }
                    if (_lapseLeft <= 0f) { _lapse = false; _lapseDays = 0f; Plugin.Note("TIMELAPSE finished (back to the game's date)."); }
                }
                catch (Exception e) { _lapse = false; _lapseDays = 0f; Plugin.NoteOnce("ERROR in the timelapse: " + e); }
                return;
            }
            if (Time.unscaledTime < _nextUpdate) return;
            _nextUpdate = Time.unscaledTime + 1f;
            try
            {
                Update();
                int day = GameState.day;
                if (GameState.playing && day != _lastLoggedDay)
                {
                    _lastLoggedDay = day;
                    Plugin.Note("Season: " + Describe());
                }
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR in the season clock: " + e); }
        }

        internal static string Describe()
        {
            return "game day " + GameState.day + (DayOffset != 0 ? " (+" + DayOffset + " test offset)" : "")
                + ", year " + YearLength + " days (" + Source + "), Climate-style season " + ClimateSeason
                + ", Cape Mercy: " + Current + ", snow " + Snow.ToString("0.00", CultureInfo.InvariantCulture)
                + (ForcedSnow >= 0f ? " (forced by [Season] ForceSnow)" : "");
        }

        private static void Update()
        {
            YearLength = ReadYearLength();
            AbsDay = GameState.day + DayOffset + _lapseDays + DayFraction();
            float d = Mod(AbsDay, YearLength);
            DayOfYear = d;

            int season; float progress, seasonLen; int seasonDay;
            Locate(d, YearLength, out season, out progress, out seasonLen, out seasonDay);
            ClimateSeason = SeasonName(season) + " " + seasonDay + "/" + Mathf.RoundToInt(seasonLen);
            Phase phase;
            Snow = SnowOf(season, progress, out phase);
            Current = phase;
        }

        /// <summary>Local time as a part of GameState.day. The game counts the day at GLOBAL midnight, but localTime wraps at local
        /// midnight: used alone, the date fell back a whole day between the two. So this may be a little under 0 or over 1.</summary>
        private static float DayFraction()
        {
            if (Sun.sun == null) return 0.5f;
            float ahead = Mathf.Repeat(Sun.sun.localTime - Sun.sun.globalTime + 12f, 24f) - 12f;
            return (Sun.sun.globalTime + ahead) / 24f;
        }

        /// <summary>The ice floe field's clock: the snow cover by the GAME's date (test offset and ForceSnow count, the F8
        /// timelapse does not), the ice year, which starts in the middle of summer (smallest field), and whether it is in its
        /// second, melting half (after mid-winter).</summary>
        internal static void IceClock(out float snow, out int iceYear, out bool melting)
        {
            int year = ReadYearLength();
            float abs = GameState.day + DayOffset + DayFraction();
            int season; float progress, len; int sd;
            Locate(Mod(abs, year), year, out season, out progress, out len, out sd);
            Phase ph;
            snow = CfgOn == null ? 1f : SnowOf(season, progress, out ph);
            float summerMid = year == 365 ? 218f : 2.5f * year / 4f;
            float age = (abs - summerMid) / year;
            iceYear = Mathf.FloorToInt(age);
            melting = age - iceYear >= 0.5f;
        }

        private static float SnowOf(int season, float progress, out Phase phase)
        {
            float snow;
            switch (season)
            {
                case 0: snow = 1f; phase = Phase.Winter; break;
                case 1:
                    if (progress < 0.5f) { snow = 1f; phase = Phase.Winter; }
                    else { snow = 1f - Smooth((progress - 0.5f) * 2f); phase = Phase.Thaw; }
                    break;
                case 2: snow = 0f; phase = Phase.Summer; break;
                default:
                    if (progress < 0.5f) { snow = Smooth(progress * 2f); phase = Phase.FreezeUp; }
                    else { snow = 1f; phase = Phase.Winter; }
                    break;
            }
            if (!CfgOn.Value) { snow = 1f; phase = Phase.Winter; }
            if (ForcedSnow >= 0f) snow = Mathf.Clamp01(ForcedSnow);
            return snow;
        }

        // Season index (0 Winter, 1 Spring, 2 Summer, 3 Autumn), progress 0..1 inside it, its length,
        // and the 1-based day inside it, with Climate's boundaries.
        private static void Locate(float d, int year, out int season, out float progress, out float len, out int seasonDay)
        {
            float[] starts;
            if (year == 365) starts = new float[] { 355f, 81f, 172f, 264f };
            else { float q = year / 4f; starts = new float[] { 0f, q, 2f * q, 3f * q }; }

            season = 0; progress = 0f; len = year / 4f; seasonDay = 1;
            for (int s = 0; s < 4; s++)
            {
                float a = starts[s], b = starts[(s + 1) % 4];
                float l = Mod(b - a, year);
                float into = Mod(d - a, year);
                if (into < l)
                {
                    season = s; len = l; progress = into / l; seasonDay = (int)into + 1;
                    return;
                }
            }
        }

        private static int ReadYearLength()
        {
            if (CfgUseClimate.Value)
            {
                if (!_climateChecked)
                {
                    _climateChecked = true;
                    try
                    {
                        BepInEx.PluginInfo info;
                        if (Chainloader.PluginInfos.TryGetValue(ClimateGuid, out info) && info != null && info.Instance != null)
                        {
                            var def = new ConfigDefinition("Settings", "Days In A Year");
                            ConfigFile c = info.Instance.Config;
                            if (c != null && c.ContainsKey(def)) _climateDays = c[def] as ConfigEntry<int>;
                            Plugin.Note("Season: the Climate mod " + info.Metadata.Version + " is installed; "
                                + (_climateDays != null ? "its year length is used (" + _climateDays.Value + " days)."
                                                        : "its 'Days In A Year' setting was NOT found, our own is used."));
                        }
                        else Plugin.Note("Season: the Climate mod is not installed, our own calendar is used ([Season] DaysInYear "
                            + CfgDays.Value + ").");
                    }
                    catch (Exception e) { Plugin.Note("Season: could not read the Climate mod's settings (" + e.Message + "), our own calendar is used."); }
                }
                if (_climateDays != null)
                {
                    Source = "Climate mod";
                    return _climateDays.Value == 92 ? 92 : 365; // Climate treats every other value as 365
                }
            }
            Source = "own";
            return Math.Max(8, CfgDays.Value);
        }

        private static string SeasonName(int s)
        {
            switch (s) { case 0: return "Winter"; case 1: return "Spring"; case 2: return "Summer"; default: return "Autumn"; }
        }

        private static float Mod(float a, float m) { float r = a % m; return r < 0f ? r + m : r; }
        private static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
    }
}
