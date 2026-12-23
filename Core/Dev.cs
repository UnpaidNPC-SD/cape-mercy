using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Two config files:
    //  - User: the real BepInEx config of the mod (hu.lampoilisland.hordo.cfg), shown in the Configuration Manager.
    //    ONLY settings that the player may change and that take effect at once (read every frame) belong here.
    //  - File: a hidden, in-memory file for every internal / developer value. It is never written to disk and
    //    never shown in the Configuration Manager. The default value in the code IS the value: to tune it, edit
    //    the default in the Bind call and rebuild.
    // New settings are internal by default: use Dev.File.Bind(...) (or the cfg passed down from Island.BindConfig).
    internal static class Dev
    {
        internal static ConfigFile User;

        private static ConfigEntry<bool> _tools;
        /// <summary>The player switch for every developer / test hotkey of the mod (off by default).</summary>
        internal static bool Tools { get { return _tools != null && _tools.Value; } }

        /// <summary>Every hotkey of the mod goes through here, so none works while Dev tools are off.</summary>
        internal static bool KeyDown(KeyCode key) { return Tools && key != KeyCode.None && Input.GetKeyDown(key); }

        /// <summary>Description of a test setting in the player's cfg: not listed on its own in the F1 menu, it is drawn inside
        /// the "Developer" foldout (DrawPanel).</summary>
        internal static ConfigDescription InPanel(string text)
        {
            return new ConfigDescription(text, null, new ConfigurationManagerAttributes { Browsable = false });
        }

        internal static void BindUser(ConfigFile config)
        {
            User = config;
            _tools = config.Bind("Developer", "DevTools", false, new ConfigDescription(
                "Turns on the developer / test hotkeys (F6, F7, F8, F11). Off for normal play.", null,
                new ConfigurationManagerAttributes { CustomDrawer = DrawPanel, HideSettingName = true, HideDefaultButton = true }));
        }

        // ------------------------------------------------------------ the foldout in the F1 menu
        // The Configuration Manager cannot fold one section, so the DevTools entry draws the whole panel, closed at every start.
        private static bool _open, _waitKey;

        private static void DrawPanel(ConfigEntryBase entry)
        {
            bool open = _open;   // the same controls must be drawn through one GUI event, even when the click changes _open
            GUILayout.BeginVertical();
            if (GUILayout.Button((open ? "[-]" : "[+]") + " Developer tools" + (Tools ? " (on)" : ""), GUILayout.ExpandWidth(true)))
            {
                _open = !open; _waitKey = false;
            }
            if (open)
            {
                bool on = GUILayout.Toggle(_tools.Value, " DevTools: test hotkeys on");
                if (on != _tools.Value) _tools.Value = on;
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
            GUILayout.Label(label, GUILayout.Width(170f));
            if (GUILayout.Button(waiting ? "press a key (Esc: cancel)" : key.Value.ToString()))
            {
                _waitKey = !waiting;
                GUIUtility.keyboardControl = 0;   // or the search box would take the key
            }
            if (GUILayout.Button("None", GUILayout.Width(60f))) { key.Value = KeyCode.None; _waitKey = false; }
            GUILayout.EndHorizontal();
        }

        private static void SnowRow(ConfigEntry<float> snow)
        {
            if (snow == null) return;
            float v = snow.Value;
            GUILayout.BeginHorizontal();
            GUILayout.Label("ForceSnow: " + (v < 0f ? "by the date" : v.ToString("0.00")), GUILayout.Width(170f));
            float n = GUILayout.HorizontalSlider(Mathf.Clamp01(v), 0f, 1f, GUILayout.ExpandWidth(true));
            if (Mathf.Abs(n - Mathf.Clamp01(v)) > 0.0001f) snow.Value = n;
            if (GUILayout.Button("By date", GUILayout.Width(60f))) snow.Value = -1f;
            GUILayout.EndHorizontal();
        }

        private static void DayRow(ConfigEntry<int> days)
        {
            if (days == null) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("TestDayOffset: " + days.Value, GUILayout.Width(170f));
            if (GUILayout.Button("-10")) days.Value -= 10;
            if (GUILayout.Button("-1")) days.Value -= 1;
            if (GUILayout.Button("+1")) days.Value += 1;
            if (GUILayout.Button("+10")) days.Value += 10;
            if (GUILayout.Button("0", GUILayout.Width(60f))) days.Value = 0;
            GUILayout.EndHorizontal();
        }

        private static ConfigFile _file;
        internal static ConfigFile File
        {
            get
            {
                if (_file == null)
                {
                    _file = new ConfigFile(Path.Combine(Paths.ConfigPath, "hu.lampoilisland.hordo.internal.cfg"), false);
                    _file.SaveOnConfigSet = false;
                }
                return _file;
            }
        }
    }
}

// Read by the Configuration Manager through reflection, by class and field name (its documented way): do not rename.
internal sealed class ConfigurationManagerAttributes
{
    public bool? Browsable;
    public bool? HideSettingName;
    public bool? HideDefaultButton;
    public System.Action<BepInEx.Configuration.ConfigEntryBase> CustomDrawer;
}
