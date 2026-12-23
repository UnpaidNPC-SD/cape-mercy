using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The mod's settings in the F1 menu (Configuration Manager): one foldout per section, all closed at every start.
    // The Configuration Manager cannot fold a section, so the FIRST setting of each section draws the whole foldout and
    // the others are not listed on their own (Browsable = false). The cfg file keeps its normal sections and keys.
    internal static class SettingsMenu
    {
        private const string Category = "Settings";   // one common header above the foldouts
        private const float LabelW = 190f, ButtonW = 60f;

        private sealed class Row { internal ConfigEntryBase Entry; internal float Min, Max; }
        private sealed class Section { internal string Name; internal bool Open; internal readonly List<Row> Rows = new List<Row>(); }
        private static readonly Dictionary<string, Section> _sections = new Dictionary<string, Section>();

        /// <summary>A player setting (bool, float or enum), shown in its section's foldout. min / max: ends of the slider.</summary>
        internal static ConfigEntry<T> Bind<T>(string section, string key, T def, string text, float min = 0f, float max = 1f)
        {
            Section s;
            ConfigurationManagerAttributes tag;
            if (_sections.TryGetValue(section, out s)) tag = new ConfigurationManagerAttributes { Browsable = false };
            else
            {
                s = new Section { Name = section };
                _sections[section] = s;
                Section mine = s;
                tag = Header(e => Draw(mine), 100 - _sections.Count);   // higher = nearer to the top
            }
            AcceptableValueBase range = typeof(T) == typeof(float) ? new AcceptableValueRange<float>(min, max) : null;
            ConfigEntry<T> entry = Dev.User.Bind(section, key, def, new ConfigDescription(text, range, tag));
            s.Rows.Add(new Row { Entry = entry, Min = min, Max = max });
            return entry;
        }

        private static ConfigurationManagerAttributes Header(Action<ConfigEntryBase> draw, int order)
        {
            return new ConfigurationManagerAttributes
            { CustomDrawer = draw, HideSettingName = true, HideDefaultButton = true, Category = Category, Order = order };
        }

        /// <summary>For the developer switch: it draws the developer foldout, the last one.</summary>
        internal static ConfigDescription DevDescription(string text) { return new ConfigDescription(text, null, Header(DrawDev, 0)); }

        /// <summary>For a test setting: not listed on its own, it needs a row in DrawDev.</summary>
        internal static ConfigDescription InDevPanel(string text)
        {
            return new ConfigDescription(text, null, new ConfigurationManagerAttributes { Browsable = false });
        }

        // Every drawer reads its open / waiting state once at its start: the same controls must be drawn through one GUI
        // event, even when the click changes the state.
        private static bool Fold(string title, bool open)
        {
            return GUILayout.Button((open ? "[-] " : "[+] ") + title, GUILayout.ExpandWidth(true)) ? !open : open;
        }

        private static void Draw(Section s)
        {
            bool open = s.Open;
            GUILayout.BeginVertical();
            s.Open = Fold(s.Name, open);
            if (open)
                foreach (Row r in s.Rows)
                {
                    GUIContent label = new GUIContent(r.Entry.Definition.Key, r.Entry.Description.Description);
                    GUILayout.BeginHorizontal();
                    ConfigEntry<bool> b = r.Entry as ConfigEntry<bool>;
                    ConfigEntry<float> f = r.Entry as ConfigEntry<float>;
                    GUILayout.Label(label, GUILayout.Width(LabelW));
                    if (b != null)
                    {
                        bool v = GUILayout.Toggle(b.Value, b.Value ? " On" : " Off", GUILayout.ExpandWidth(true));
                        if (v != b.Value) b.Value = v;
                    }
                    else if (f != null)
                    {
                        float v = GUILayout.HorizontalSlider(f.Value, r.Min, r.Max, GUILayout.ExpandWidth(true));
                        if (Mathf.Abs(v - f.Value) > 0.0001f) f.Value = v;
                        GUILayout.Label(f.Value.ToString("0.00"), GUILayout.Width(40f));
                    }
                    else if (r.Entry.SettingType.IsEnum)
                    {
                        // one button per choice, the chosen one pressed
                        Array all = Enum.GetValues(r.Entry.SettingType);
                        int now = Array.IndexOf(all, r.Entry.BoxedValue);
                        int pick = GUILayout.Toolbar(now, Enum.GetNames(r.Entry.SettingType), GUILayout.ExpandWidth(true));
                        if (pick != now && pick >= 0) r.Entry.BoxedValue = all.GetValue(pick);
                    }
                    if (GUILayout.Button("Reset", GUILayout.Width(ButtonW))) r.Entry.BoxedValue = r.Entry.DefaultValue;
                    GUILayout.EndHorizontal();
                }
            GUILayout.EndVertical();
        }

        // ------------------------------------------------------------ the developer foldout
        private static bool _devOpen, _waitKey;

        private static void DrawDev(ConfigEntryBase entry)
        {
            bool open = _devOpen;
            GUILayout.BeginVertical();
            _devOpen = Fold("Developer tools" + (Dev.Tools ? " (on)" : ""), open);
            if (_devOpen != open) _waitKey = false;
            if (open)
            {
                Dev.SetTools(GUILayout.Toggle(Dev.Tools, " DevMode: test hotkeys on"));
                GUILayout.Label("F6 (Shift: aurora) weather scenes, F7 report, F8 one-year timelapse, F11 ice floes");
                KeyRow("Weather scene key", CapeMercyWeather.CfgTestKey);
                SnowRow(CapeMercySeason.CfgForceSnow);
                DayRow(CapeMercySeason.CfgDayOffset);
            }
            GUILayout.EndVertical();
        }

        private static void KeyRow(string label, ConfigEntry<KeyCode> key)
        {
            if (key == null) return;
            bool waiting = _waitKey;
            Event e = Event.current;
            if (waiting && e.type == EventType.KeyDown && e.keyCode != KeyCode.None)
            {
                if (e.keyCode != KeyCode.Escape) key.Value = e.keyCode;
                _waitKey = false;
                e.Use();
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(LabelW));
            if (GUILayout.Button(waiting ? "press a key (Esc: cancel)" : key.Value.ToString()))
            {
                _waitKey = !waiting;
                GUIUtility.keyboardControl = 0;   // or the search box would take the key
            }
            if (GUILayout.Button("None", GUILayout.Width(ButtonW))) { key.Value = KeyCode.None; _waitKey = false; }
            GUILayout.EndHorizontal();
        }

        private static void SnowRow(ConfigEntry<float> snow)
        {
            if (snow == null) return;
            float v = snow.Value;
            GUILayout.BeginHorizontal();
            GUILayout.Label("ForceSnow: " + (v < 0f ? "by the date" : v.ToString("0.00")), GUILayout.Width(LabelW));
            float n = GUILayout.HorizontalSlider(Mathf.Clamp01(v), 0f, 1f, GUILayout.ExpandWidth(true));
            if (Mathf.Abs(n - Mathf.Clamp01(v)) > 0.0001f) snow.Value = n;
            if (GUILayout.Button("By date", GUILayout.Width(ButtonW))) snow.Value = -1f;
            GUILayout.EndHorizontal();
        }

        private static void DayRow(ConfigEntry<int> days)
        {
            if (days == null) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("TestDayOffset: " + days.Value, GUILayout.Width(LabelW));
            if (GUILayout.Button("-10")) days.Value -= 10;
            if (GUILayout.Button("-1")) days.Value -= 1;
            if (GUILayout.Button("+1")) days.Value += 1;
            if (GUILayout.Button("+10")) days.Value += 10;
            if (GUILayout.Button("0", GUILayout.Width(ButtonW))) days.Value = 0;
            GUILayout.EndHorizontal();
        }
    }
}
