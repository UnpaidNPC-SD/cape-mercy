# Config (BepInEx\config\hu.lampoilisland.hordo.cfg)

- Keep the plugin GUID "hu.lampoilisland.hordo": changing it would rename the config file. Edit the cfg only while the game is closed.
- Test with a NEW save: prices and barrels can get stuck in an old save.
- The cfg holds ONLY the live player settings: [Port] ReserveDelivery, [Doors] PushDistance/CloseDelay/Damping, [Sound], [Season] Enabled/FollowClimateMod, [Weather] ClimateModel (default ON), [Aurora] Glow/GlowIntensity/ColorTeal/ColorAccents, [Breath] Enabled/Strength.
- Developer mode = [Developer] DevTools (default OFF): gates every test hotkey (`Dev.KeyDown`). In the F1 menu it is ONE foldout, closed at every start, drawn by `Dev.DrawPanel` (the Configuration Manager cannot fold a section): DevTools, [Weather] TestKey, [Season] ForceSnow / TestDayOffset. A new test setting: `Dev.User.Bind(..., Dev.InPanel("text"))` + a row in DrawPanel.
- Dev keys: F6 weather scenes (Shift: aurora), F7 report, F8 timelapse, F11 floe field. F9 (position) always works. Removed 2026-12-23: F5, F10 (snowfall test, wreck capture), F9 shop survey, U, J.
- Internal since 2026-12-23 (were in the F1 menu): [Fireplaces], [Smoke] ZigzagWidth/End, [Environment] Arctic*; the defaults are the user's tuned values.
- Sound: `UnderwaterSplashVolume` and `UnderwaterBubblesVolume` are new keys (written to an existing cfg on first start);
  the old `UnderwaterOceanVolume` and `UnderwaterCrackleVolume` keys are gone.
- Everything else is internal: `Dev.File.Bind(...)` (Dev.cs), hidden and in memory; the default in the code IS the value
  (tune it in code + rebuild). A new setting is internal by default; `Dev.User.Bind` only if the player may change it AND
  the code re-reads it every frame.
