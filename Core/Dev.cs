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

        internal static void BindUser(ConfigFile config)
        {
            User = config;
            _tools = config.Bind("Developer", "DevTools", false,
                "Turns on the developer / test hotkeys (F5-F11, U: spawn barrel, J: spawn snow globe). Off for normal play.");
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
