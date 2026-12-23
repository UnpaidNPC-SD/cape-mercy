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

        // One shared tag on every developer setting: the Configuration Manager reads it each time its window opens,
        // so the settings are listed only while Dev tools are on.
        private static readonly ConfigurationManagerAttributes _devOnly = new ConfigurationManagerAttributes { Browsable = false };

        /// <summary>Description of a developer setting in the player's cfg: hidden in the F1 menu while Dev tools are off.</summary>
        internal static ConfigDescription Hidden(string text) { return new ConfigDescription(text, null, _devOnly); }

        internal static void BindUser(ConfigFile config)
        {
            User = config;
            _tools = config.Bind("Developer", "DevTools", false,
                Hidden("Turns on the developer / test hotkeys. Off for normal play; Ctrl+Shift+D switches it in the game."));
            _devOnly.Browsable = _tools.Value;
            _tools.SettingChanged += (o, e) => _devOnly.Browsable = _tools.Value;
        }

        /// <summary>Ctrl+Shift+D shows / hides the whole developer mode (the only key that works while it is off).</summary>
        internal static void Tick()
        {
            if (_tools == null || !Input.GetKeyDown(KeyCode.D)) return;
            if (!Input.GetKey(KeyCode.LeftControl) && !Input.GetKey(KeyCode.RightControl)) return;
            if (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift)) return;
            _tools.Value = !_tools.Value;
            string msg = "Cape Mercy developer mode: " + (_tools.Value ? "ON" : "OFF");
            Plugin.Note(msg);
            if (NotificationUi.instance != null) NotificationUi.instance.ShowNotification(msg, 4f);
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
}
