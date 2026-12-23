# Config (BepInEx\config\hu.lampoilisland.hordo.cfg)

- Keep the plugin GUID "hu.lampoilisland.hordo": changing it would rename the config file. Edit the cfg only while the game is closed.
- Test with a NEW save: prices and barrels can get stuck in an old save.
- The cfg holds ONLY the live player settings: [Port] EconomyModel (Legacy / Vanilla) / ReserveDelivery, [Sound], [Season] Enabled/FollowClimateMod, [Weather] ClimateModel (default ON), [Aurora] Glow/GlowIntensity/ColorTeal/ColorAccents, [Breath] Enabled/Strength.
- F1 menu (Core/SettingsMenu.cs): every section is ONE foldout, closed at every start (the Configuration Manager cannot fold a section, so the section's first setting draws them all). A new player setting: `SettingsMenu.Bind(section, key, default, text, min, max)`, bool, float or enum (one button per value).
- Developer mode = [Developer] DevMode (default OFF; renamed from DevTools on 2026-12-23 to drop old "true" values): gates every test hotkey (`Dev.KeyDown`). Its foldout also holds [Weather] TestKey, [Season] ForceSnow / TestDayOffset. A new test setting: `Dev.User.Bind(..., SettingsMenu.InDevPanel("text"))` + a row in `DrawDev`.
- Dev keys: F6 weather scenes (Shift: aurora), F7 report, F8 timelapse, F11 floe field. F9 (position) always works. Removed 2026-12-23: F5, F10 (snowfall test, wreck capture), F9 shop survey, U, J.
- Internal since 2026-12-23 (were in the F1 menu): [Doors], [Fireplaces], [Smoke] ZigzagWidth/End, [Environment] Arctic*; the defaults are the user's tuned values.
- Sound: `UnderwaterSplashVolume` and `UnderwaterBubblesVolume` are new keys (written to an existing cfg on first start);
  the old `UnderwaterOceanVolume` and `UnderwaterCrackleVolume` keys are gone.
- Everything else is internal: `Dev.File.Bind(...)` (Dev.cs), hidden and in memory; the default in the code IS the value
  (tune it in code + rebuild). A new setting is internal by default; `SettingsMenu.Bind` only if the player may change it AND
  the code re-reads it every frame.
