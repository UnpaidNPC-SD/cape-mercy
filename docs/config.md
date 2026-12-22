# Config (BepInEx\config\hu.lampoilisland.hordo.cfg)

- Keep the plugin GUID "hu.lampoilisland.hordo": changing it would rename the config file. Edit the cfg only while the game is closed.
- Test with a NEW save: prices and barrels can get stuck in an old save.
- The cfg holds ONLY the 41 live player settings ([Port] ReserveDelivery, default on; [Developer] DevTools, default OFF: gates every hotkey of the mod; new hotkeys use Dev.KeyDown, [Smoke] ZigzagWidth/ZigzagWidthEnd, [Doors] PushDistance/CloseDelay/Damping, [Sound] (incl. StormEnabled / StormVolume / StormIndoorMuffle), [Fireplaces] Enabled/FlameSize/Brightness/Volume, [Environment] Arctic*, [Season] Enabled/FollowClimateMod/ForceSnow/TestDayOffset, [Weather] ClimateModel (default ON) / ClimateModelKey (F5) / TestKey (F6), [Aurora] Glow (default on) / GlowIntensity / ColorTeal / ColorAccents (sliders), [Breath] Enabled (default OFF) / Strength).
- Sound: `UnderwaterSplashVolume` and `UnderwaterBubblesVolume` are new keys (written to an existing cfg on first start);
  the old `UnderwaterOceanVolume` and `UnderwaterCrackleVolume` keys are gone.
- Everything else is internal: `Dev.File.Bind(...)` (Dev.cs), hidden and in memory; the default in the code IS the value
  (tune it in code + rebuild). A new setting is internal by default; `Dev.User.Bind` only if the player may change it AND
  the code re-reads it every frame.
