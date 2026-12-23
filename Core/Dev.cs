using System.IO;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Two config files:
    //  - User: the real BepInEx config of the mod (hu.lampoilisland.hordo.cfg), shown in the Configuration Manager.
    //    ONLY settings that the player may change and that take effect at once (read every frame) belong here.
    //    Bind them with SettingsMenu.Bind, which puts them into the foldouts of the F1 menu.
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
            // key renamed from DevTools, so a left-over "true" is dropped: the developer mode starts switched off
            _tools = config.Bind("Developer", "DevMode", false, SettingsMenu.DevDescription(
                "Turns on the developer / test hotkeys (F6, F7, F8, F11). Off for normal play."));
        }

        internal static void SetTools(bool on) { if (_tools.Value != on) _tools.Value = on; }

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
    public string Category;
    public int? Order;
    public System.Action<BepInEx.Configuration.ConfigEntryBase> CustomDrawer;
}
