# Effects thread: lights, smoke, lamps, lit windows

## Effects thread (VFX + SFX; from 2026-12-12, user's decision)
- Every effect is handled by ONE separate thread (session) from now on: lights (lighthouse, lamps, lit windows, fire glow),
  smoke, particles, emissive/glow materials, sounds. Other threads only call the effect helpers (e.g. ChimneySmoke) and
  leave changing them to the Effects thread.
- Existing effects (2026-12-12): Lighthouse.cs (point light, beams, far glow/halo, lens); TradeHouse.Smoke.cs (ChimneySmoke +
  SmokeWind, used by BuildModel and the whale tryworks); TradeHouse.LitWindows.cs (emissive panes + glow quads);
  oil lamps (below); fireplace fires (below); snow globe shake flakes (Effects/GlobeSnow.cs, docs/snowglobes.md); cold breath (below). sounds: see "Ice sounds" below.
- NEW (to be tested) OIL LAMPS (TradeHouse.Lamps.cs; user: model = the game's 'lantern M big', lit evening to morning, places:
  entrances outside + walkable rooms inside + harbour/paths). MakeLamp = static copy of the lantern's LOOKS + from the game's own
  ShipItemLight (private fields via AccessTools): its flame ParticleSystem (Instantiate of that child, everything but renderers/
  particles stripped), its lit "paper" material on the glass slot, a point Light with the game lantern's colour/intensity (the
  report line "lamps:" gives the values found); a camera-facing additive glow (Lighthouse.GlowTexture). TickLamps (Island.Tick):
  [Lamps] OnHour 18 / OffHour 6, FadeMinutes 20, AlwaysOn false (true for testing), Flicker 0.08, only the nearest MaxLights 48 (Dev.File)
  real lights within LightDistance 140 m (Dev.File; the cfg key is no longer read) (the rest: flame + glow), Brightness, RangeScale, Glow 0.5, GlowSize 1.1, Model.
  Validator side: BuildingKit.Lantern = one PartKind.Lamp box BuildingRules.LanternW/H/D (0.35 x 0.56 x 0.28), material
  "lantern" (not drawn: the game model goes there); LightSpec has Top/Side/Outdoor; LampDrop 0.16 (0.15 hit the GAP band
  under a bracket arm). All 4 houses `-- <house> lamps` NO FAULTS. Places: trading house 2 over the counter (truss 3.75/6.25,
  z -1.2), warehouse (-3.75, 0.5), wall lamps beside the front door (5.75) and the barn door (-2.5) at 2.75 under the porch;
  inn: hall trusses -2.25 / 2.25, entrance wall lamp in the porch right of the door (1.3, 2.5); the old back-door lamp gone;
  fish house: over the big table (-6, 0) + barn door wall lamp (2.4); boathouse: walkway + workshop (inside), side door wall
  lamp (-3.25) and gate lamp on the gate wall (z 2.85, 3.2 m). Lantern posts: the game's 'lantern post' + a lantern under the
  arm end (PostHook: found from the post's mesh, the report says where): the whale station's post (lit now) and [Lamps] Posts
  "-116.5,134,0; -84,134,0" on the dock (temporary, rocks skip 3 m). Game round 1 (user): dock posts turned 90 deg right ->
  [Lamps] Posts2 "-116.5,134,90; -84,134,90" (renamed key); lit windows were blinding white -> [Buildings] LitWindowsBrightness3
  0.35 (was 1), LitWindowsGlow2 0.35 (was 0.6), renamed keys. User: lamps lit one hour earlier -> [Lamps] OnHour2 17 (renamed key). User screenshot: the dock lanterns hung 9 cm outside the game's hook ring -> PostHook moves the hook 0.09 m towards the post (RingInset in TradeHouse.Lamps.cs).

## Northern lights (CapeMercyAuroraFx.cs + Environment/CapeMercyAurora.cs, 2026-12-18, tested in game: F6 peak scene, glow, monolith trigger, natural night OK)
- Model (Environment): natural nights (per-night hash, NaturalChance 0.3 in winter x SummerFactor 0.2 without snow; needs dark
  21:00-05:00 with 1 h ramps, the local sky clears while dark, visibility counts the cloud left after clearing and needs nothing falling); forced event `CapeMercyAurora.Trigger(source)`
  (monolith zone, Shift+F6 for testing): Armed (waits for full dark; too late = next evening) -> Rising 0.75 h -> Peak 2.5 h -> Fading 1 h
  (game hours), one per night, clears local clouds/rain/snow while it runs. F6 scene "aurora peak" ignores the clock.
- Clear sky: `ApplyClearSky` in a Weather.ApplyParticles prefix (also called from the F5 prefix); idempotent, inside the region only.
- Picture: 5 arc ribbons north + 2 corona ribbons overhead (activity > 0.75), meshes rebuilt per frame, follow the camera; radius
  min(SkyRadiusM 1500, far plane x 0.35). Sprites/Default (NO fog: fogged shaders hid it), queue 2850: after the star sky (2800), before clouds. Green body, purple fringe and red tops by activity.
- Colours: green/teal body (drifting patches) dominates; purple fringe and red tops are narrow accents, short colour steps so they do not muddy the green (user wish). Look and sliders verified in game.
- Glow (no longer experimental, tested OK): `[Aurora] Glow` (Dev.User, default ON): one green directional light from the north, 65 deg from the north; sliders `GlowIntensity`, `ColorTeal`, `ColorAccents` (Dev.User).
- After game test 1: Brightness 0.8, WidthFactor 1.2 (horizontal), softer stripes (low-frequency, low-contrast ray texture).
- Monolith trigger (verified in game): entering the 25 m circle (`[Aurora] TriggerRadiusM`) round the real monolith spot (`Monolith.TryGetSpot`, i.e. `[Monolith] X/Z`, off when the monolith is disabled) calls Trigger("monolith") (CapeMercyAurora.ZoneTick).
- Natural aurora night verified in game (sky clears, aurora visible, sky restores afterwards); the 0.3 frequency and the timing too.

## Fireplace fires (TradeHouse.Fire.cs, 2026-12-15, DONE: user game test OK)
- Inn, market hall, trading house: DECORATION only; burns only while the camera is inside that building (floor parts' outline, for the frame rate) (user's choice: no cooking, no fuel, nothing saved). The dwellings' fireplaces are solid blocks, no fire.
- BuildModel -> BuildFires: every part named "fireplace firebox floor" gets a fire; the opening's top = "fireplace hood" / "fireplace", the front = "fireplace hearth". Keep these part names.
- Copied from the game's stove_small_m (StoveFuelTrigger: private fireParticles, light; the AudioSource on the same object). The stove has no logs of its own:
  the game moves the inserted fuel item to the trigger's place, so the 3 logs are static copies of 'fuel wood'.
- The flame is measured (Simulate 4 s + GetParticles) and scaled to the opening; the report line "fireplace fires:" gives the sizes. At most one fire is on (flame, soft shadow light, sound); the logs always show.
- Internal settings (Dev.File) [Fireplaces]: Enabled, FlameSize, Brightness, Volume (defaults 1.5 / 1.5 / 0.2 = the user's choice); Internal: Stove, Log, LogScale, Flicker, SoundDistance.
- Check in game: flame height in the opening (the trading house's is the lowest), logs, light through walls, sound.

- Range (tested in game, OK): smoke is hidden past 1000 m (SmokeRange in TradeHouse.Smoke.cs, all styles; the zigzag also fades from 750 m). Without it the
  ZigzagMinPixels floor kept the line visible across the whole map. Verified in game.

## Cold breath (Effects/ColdBreath.cs)
- By the temperature at the mouth: none above +7 C, 25 % at 0 C, full at -15 C. Outside AirTemperature.At, in our buildings the room's own
  (AirTemperature.InRoom, the thermometer's values: docs/thermometer.md), so heated rooms have none and unheated ones a thinner breath.
- Only in Cape Mercy's region (CapeMercyEnv.PlayerInside; the user's wish, not in Fort Aestrin etc.). Player: one breath per 4 s, 2 s after ~6 s of running. None under water, asleep, or under other roofs (ship's
  cabin, houses of other islands: temperature unknown, count as warm; CapeMercySnowfall.Sheltered).
- NPCs: all of ours, by their room (in practice the fish worker), within 12 m, in step with NpcLife's chest.
- One particle system only draws; the puffs are moved in code in Refs.shiftingWorld's space (inherit the mouth's speed, slowed to half
  the wind) and fade within 0.5 m of the eye. Cfg (live): [Breath] Enabled (default on), Strength. No breathing sound (only if asked).
- Seen from outside (Sailwind Player Model's follow view, V, or the ship view): the mouth = PipeExhaleEffect.instance, which that mod puts at the
  figure's mouth in LateUpdate; read in Application.onBeforeRender (order -1000). No figure (mod missing) = no breath. Shelter is measured at
  the figure's head (CapeMercySnowfall.ShelterAt). Not at the camera: that hangs behind the figure.
- Verified in game: the player's own view; from outside the breath at the mouth while the camera turns, its size, switching views, on a sailing boat;
  breath by room temperature (trading house warehouse against its heated room, fish house), the fish worker, shelter from outside (inn), running, wind and night.

## Chimney smoke zigzag (TradeHouse.SmokeZigzag.cs, 2026-12-16, tested in game, OK) = DEFAULT
- Reference: The Long Dark menu scene (youtube plvbZ7Hb8MM from 0:35): one thin ANGULAR slate line, darker than the sky, see-through.
  Small zigzags at the chimney; wide, thicker, crossing itself and fading at the top (~11 m, ~22 s from bottom to top).
- A corner leaves the chimney every ZigzagStep s, rises and moves outwards with age; straight pieces join the corners. Each corner
  remembers the drift (wind + slow sway) when it left, so a wind change bends the column from below, no jumps.
- Own camera-facing mesh (blunt corners mitred, sharp ones overlap): LineRenderer pinches at sharp corners. Minimum width in pixels.
- Dev.File [Smoke] ZigzagWidth, ZigzagWidthEnd and [Smoke] Zigzag*: Height, Lifetime, Step, Spread (sideways), Fold (up/down = crossings), Opacity,
  WindSpeed, MinPixels. Night brightness is shared with the ribbon (RibbonNightBrightness).

## Chimney smoke scribble (TradeHouse.Smoke.cs, 2026-12-14; NOT the default any more: Style = Ribbon)
- Look = one fixed-length SCRIBBLE per chimney (like The Long Dark): ChimneySmoke() -> RibbonSmoke() = a LineRenderer
  (96 points, a scribbled spiral, warm cream, fades at both ends) + SmokeScribble, which re-draws the points ~8x/s.
  Path = chimney -> free end; progress along it surges forward and falls back (sine) + Perlin side offsets, so the line crosses
  itself. Noise scrolls slowly (RibbonBoil) = the scribble "boils" gently. No lifetime, nothing spawns or dies.
- Wind (SmokeWind.Current(), cached 0.5 s, smoothed): sets the lean (axis = up + downwind) and the LENGTH:
  RibbonLengthCalm + RibbonLengthWind * clamp01(|wind| / 12). The /12 is a guess: tune after seeing real wind values.
- Dev.File keys [Smoke]: Style (Zigzag|Ribbon|Puff; Puff = old grey clouds), RibbonWidth 0.2 (at the chimney) -> RibbonWidthEnd 1.0 (metres, linear), funnel: diameter RibbonFunnelStart 0.3 -> FunnelEndCalm 8 / FunnelEndWind 4 (by |wind|; scaled by RibbonScribble/0.5), RibbonSpiralTurns 5 + RibbonSpiralScribble 0.5 (spring shape distorted by noise, travels up one turn / 12 s), RibbonLengthCalm 12, RibbonLengthWind 30,
  RibbonScribble 0.5 (low on purpose: tight loops cause graphics bugs), RibbonBoil 0.033 (eased toward the new shape at 20 Hz), RibbonMinOpacity 0.35 (floor), RibbonWindLean 1. Opacity (old key) also scales it.
  Night: RibbonNightBrightness 0.3 (tint via MaterialPropertyBlock, hours 20:00-06:00 from Sun.sun.localTime, 1 h ramps).
- Check in game: one line per chimney, scribble look, length grows with wind, no jumps when wind changes, night look (unlit cream).

## Ice sounds (CapeMercySfx.cs, 2026-12-13; user tested 2026-12-16: whale OK, under water only)
- Only on the ice and the sea, NEVER on land / inside houses (IslandIce.LandAt = land height, smooth over the shore). The bay's shore-fast ice (IslandIce.IsFast) counts as land. Files in
  CapeMercy\sfx (copied by the build, read with UnityWebRequest; every file of a folder is loaded, ogg/mp3/wav):
  wind\ (3 ogg, Ice_Wind_01-03), ice_cracks\ (10 short ogg, Ice_Crack_01-10), edge\ (10 ogg, Ice_Ocean_Splashing_01-10),
  floes\ (10 ogg, Ice_floes_ambient_01-10), floes_hits\ (4 ogg, Ice_Floe_Break_01-04), underwater\ (10 Ice_Air_Bubbles + 10 Ice_Ocean_Underwater_splash
  ogg; Air_Bubbles = the bubbles layer, the code picks it by the Ice_Air_Bubbles prefix, the rest = splash), underwater_whale\ (10 Whale_Ambient ogg).
  Naming rule: Category_NN(.ext); the code loads whole folders, so names are free. Repo = game folder (synced 2026-12-13).
  Sources: Audio\SFX folders of the user (Icefield, Icefield_inner, Icefield_water, Wind). Whole sfx folder ~43 MB.
- SFX update (2026-12-13, commits 4bfb891, 1c3a0f3): the files were synced from the game folder; old Ice_Ocean_Ambient_01-03 (edge)
  and the 17 MB Lower_Sardine_Lake_Ice_Cracking.wav (ice_cracks) were removed; underwater\ is no longer empty. The crack code
  (SpawnCrack) plays a clip of 12 s or less WHOLE, a longer recording as a random 5-10 s piece, so short clips are not cut.
- Zones from the camera's island-local x,z, 4x/s, weights fade over [Sound] FadeSeconds: ice sheet inside = wind loops (gusts) + far
  3D ice cracks (3D, 25-90 m round the listener, every [Sound] Crack Min/MaxSeconds); edge (EdgeWidth 70 m both sides of the
  ice<->water change, also the bay channel) = edge loops; open sea outside radius*0.9 = floe loops + breaking-ice one-shots.
  Distance to the edge = rings of 8 directions of OpenAt.
- Only inside Cape Mercy's area: all weights fade out over the last 600 m of the floe field ([IceFloes] FieldRadius, 5 km), so other regions are silent.
- Every loop plays as its own AudioSource (different pitch + start time). [Sound] keys: Enabled, Volume, WindVolume, FloeLoopVolume,
  EdgeVolume, CrackVolume, FloeBreakVolume, EdgeWidth, FadeSeconds, Crack/FloeBreak Min/MaxSeconds, Debug (zone weights in the log).
- UNDERWATER: when the camera is below the island root's y (sea level); the surface layers are muffled to 10% then (fast fade
  ~0.25 s). Three layers, all [Sound] Dev.User (player-set), each x UnderwaterVolume:
  - Ice_Ocean_Underwater_splash loops (UnderwaterSplashVolume): ONLY at the edge of the ice sheet (edge weight, both sides, EdgeWidth).
  - Ice_Air_Bubbles loops (UnderwaterBubblesVolume): the ice sheet and its edge (wind + edge weights), NOT the floe field.
  Splash = edge zone only; bubbles = ice sheet + edge, not the floe field.
- WHALE (sfx\underwater_whale, one song at a time, WhaleVolume x WhaleGain 2.5 in code): under water only, near the floes and
  below the ice sheet, never on the surface or on the ice. 3D 80-250 m, follows the listener. Wait 30-60 s
  (Dev.File WhaleMin/MaxMinutes 0.5/1, countdown only in the zone), first song 5-15 s, fades in/out over 2.5 s.
  sfx\underwater_whale = 10 Whale_Ambient_01-10 ogg (~850-900 KB each), copied from Audio\SFX\Icefield_underwater (2026-12-13).
- Pitfalls: the long mp3/ogg 8 h files in Audio\SFX are NOT used (licence unknown). Missing folder = log note "sound folder missing". Adding or
  removing a file needs only a rebuild (the build copies CapeMercy\sfx), no code change. Whale tested in the game 2026-12-16 (new save). Other ice sounds: only the whale is confirmed so far.

## Silence round the wreck (WreckSilence.cs; to be tested in game)
- Ends for good in a save when the player picks up the Cape Mercy chart (`WreckChart.Taken`, modData "CapeMercy.ChartTaken"); the sounds return suddenly, in 0.5 s (user).
- EVERY sound (ours, the game's, footsteps, other mods) fades out near the wreck: from 120 m, nothing left within 35 m of its middle.
- Harmony postfix on the game's `AudioVolumeMaster.Update`, which writes AudioListener.volume every frame; we multiply it after that. The player's volume setting is untouched.
- Dev.File `[WreckSilence]`: Enabled, SilentWithin 35, StartsAt 120, VolumeLeft 0. Pitfall: a source with ignoreListenerVolume would still be heard (the game has none).

## Snow storm sound (CapeMercySfx.cs, 2026-12-18; tested in game 2026-12-18)
- Clips: sfx\wind\SnowStorm (7 ogg, Winter_Storm_Wind_01-07). LoadFolder does not enter sub-folders, so wind\ (ice wind) never picks them up; they have their own load.
- Plays in a whiteout (CapeMercyWeather.WhiteK, full at 0.5; only inside the region), also on land and in the village, unlike the ice sounds. 3 voices play at once; every 25 s one fades out (4 s) and restarts with another clip, so it does not repeat. The ice wind drops to 30% during a storm.
- Indoors it is muffled by CapeMercySnowfall.ShelterAmt (5 rays, 8 m; see weather-report.md): at full shelter 35% volume and a 600 Hz low-pass (AudioLowPassFilter per voice), smooth over ~0.5 s. Under water: the same 10% as the other surface sounds.
- [Sound] StormEnabled (true), StormVolume (0.8), StormIndoorMuffle (1; 0 = off, 1 = full). Needs [Sound] Enabled. Test: F6 scene "whiteout, -10 C", walk into a house / the ship cabin.

## Bone lamp posts (2026-12-19)
- 5 whale-rib posts at the dock, evenly spaced between the user's F9 points (-81.0, 143.0) and (-135.8, 140.2), one lantern each on a 1 m rope,
  bent towards the water (+z). Model `Landmarks/BonePostModel.cs` (shares `BeaconModel.Wd/Th`), game code `Effects/TradeHouse.BonePost.cs`
  (called in Island.cs after the dock). Lamps = normal `MakeLamp` children of the post. Ropes do not swing.
- Market hall entrance: porch wall lamp (`MarketHallPlan`, like the inn), confirmed in game; no bone post there.
- All lamps within LightDistance are lit (MaxLights 48, Dev.File), dimming over the last 40 m; a low cap made them switch on/off round the player (confirmed in game: no flicker any more).
- House lamps (`BuildLamps`) are on. The old dock lantern posts stay removed (`_lampPosts` always empty; `[Lamps] Posts2` ignored).
- Confirmed in game: the 5 bone posts at the dock (shape, spacing, lamp height). Open: swinging ropes (not planned yet); light distance 140 m confirmed in game.
- Pitfall: window / lantern glass is Standard FADE (straight alpha). Premultiplied "Transparent" adds the full fog colour and sky reflection, so far panes glowed at dusk. Confirmed fixed in game.

## Christmas tree (Landmarks/ChristmasTreeModel.cs + Effects/TradeHouse.ChristmasTree.cs)
- Log trunk 11 m (~11.5 m in all, reach ~3.8 m), 14 tiers of lashed whale ribs (117, 3.5 -> 0.75 m), sloping ~35 deg down and nearly level at the end;
  each tier turns 0.382 of a rib gap so ribs do not stack. Only 16 buoys + 18 paper lanterns (lantern e red/green/yellow) on spread-out
  crooks with free room below, one yellow lantern on top; the other ribs stay bare.
- The model reports faults (`build-check` picture: `dotnet run --project tools\BuildingCheck --no-build -- xmastree` -> rajzok\karacsonyfa.png).
- Tree lanterns below 6 m (and every third above, and the top one) have a real Light, the rest flame + coloured glow only. 11 presents (static copies of the game's boxes, solid)
  stand round the log (GiftKeys / GiftAt). The coloured
  lanterns are an exception to fittings.md "no coloured lights". Place: [ChristmasTree] X / Z (default market square -96, 121).
- Verified in game: the tree (size, ribs, decorations), its lantern light and the presents.
