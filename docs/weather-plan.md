# Weather plan (draft, 2026-12-14, nothing built yet)

Rule from CLAUDE.md: never touch winds / fog / rain GLOBALLY, never items 820-825. Everything below lives only inside
our own region (CapeMercyEnv: a copy of "Region Medi", radius 8 km, own WeatherSets / VolufogSets already tinted "arctic").

## Mod conflict check (BepInEx\plugins of the user's game)
| Mod | What it does to weather | Risk for us | What to do |
|---|---|---|---|
| BetterStorm (DogEggz) | Custom storms (Squall, Hurricane, Dry Thunderstorm, Sandstorm, **Gentle Snow**, High Pressure, Magnetic Mist); AllowedRegions, ClimateSeasonMask, own fog / cloud colours, rain audio | Our region keeps the NAME "Region Medi" (Simple Tides needs it), so BetterStorm may treat the island as Aestrin: Sandstorm / Dry Thunderstorm / Hurricane could appear at 45 N | Test: log the storm id near the island (F7 report). If a wrong storm shows up, name check on our side is not possible, so prefer asking BetterStorm's region list (GameplayRegionResolver) or just disable that storm in its cfg. Our own snow must stay OFF while Gentle Snow is active (no double snow) |
| Simple Tides | Tide by region name "Region Medi" | None (island already gets Aestrin tide, IceTide.cs follows it) | Keep the region name |
| RealisticSkies | Sky / stars / moon, `Year Length = 92`, DetectWeather + WeatherParticlesSettings | Year length 92 = our DaysInYear 92: good, keep them equal. It reads the weather set's sky material: our instantiated sky materials must stay valid | Do not replace sky materials again at runtime, only tint colours |
| Windicators | Shows wind on boats | None (read-only), we do not change wind | - |
| ISA_RainCollector | Collects rain | Snow is not rain: keep real rain state untouched | Snow = visual only |
| NANDTweaks, PerformanceTweaks, others | No weather code found | None known | - |
| Climate (com.raddude.climate) | NOT installed | Calendar already follows it if it appears | - |

## Design (island weather = a season-shaped look, game's own weather states decide WHEN)
1. **Season tint** (cheap, safe): the arctic tint of our WeatherSets follows CapeMercySeason.Snow: winter = today's cold
   look, summer = lighter (desaturation 0.45 -> ~0.25, fog x1.6 -> x1.2, sun 0.85 -> 1.0). Only our own copies are touched.
2. **Snowfall instead of rain**: when the game weather inside our region is rain / storm and the season is cold
   (Snow > 0.3), show a local snow particle system around the player (fading with distance from the island) and mute the rain
   audio / drops only there. Gameplay rain value (water in boats, rain collector) stays as the game has it. Skip when a
   BetterStorm Gentle Snow storm is active.
3. **Fog banks**: thaw (spring 2nd half) and autumn freeze-up give thicker low fog via the region's VolufogSets
   (x multiplier by season), clear and crisp in deep winter. Sea smoke (arctic fog over open water next to ice) at cold + calm.
4. **Wind**: untouched (design: prevailing NW / W / SW). Only the look of smoke / flags near the island may follow the game's wind.
5. **Snowfall adds cover**: a snowfall hour nudges the season's snow cover up a little (needs CapeMercySnow API), optional, last.

## Order and checks
1. Step 1 + log line (region weather state, active BetterStorm storm, season) in the F7 report. Test: timelapse F8.
2. Step 3 (fog), then step 2 (particles). Each: build-check, commit, deploy, user tests with a new save near the island.
3. Open facts to read from the game's assemblies before coding: Region's weather chance fields (does the region choose
   clear / cloudy / rain / storm by its own probabilities?), the weather state the game exposes (Weather.instance?), BetterStorm's
   region resolver (how it identifies a region).

## Step 1 in detail: season tint (PLAN ONLY, user chose this first, 2026-12-14)
Goal: the region's arctic look follows CapeMercySeason.Snow (0 summer .. 1 winter). BetterStorm does nothing inside our region (see point 3).

How it works today: CapeMercyEnv.MakeArctic runs ONCE, makes own WeatherSet / VolufogSet copies and tints them in place
(Tinted(palette, tone, des, cool, fog, dim), fog densities x fog). The un-tinted originals are not kept.

Plan:
1. Keep the BASE values: before tinting, store each set's untouched palettes / particle settings / fog densities (a small
   struct list next to _dawnSets). Season tint = re-run Tinted from the BASE with season-interpolated parameters:
   des = Lerp(ArcticDesaturationSummer 0.25, ArcticDesaturation 0.45, s), cool = Lerp(0.35, 0.6, s),
   fog x = Lerp(1.2, 1.6, s), sun x = Lerp(1.0, 0.85, s), s = CapeMercySeason.Snow. New [Environment] keys for the summer
   values (Dev.File, defaults as above); winter values stay the existing keys, so winter looks exactly like today.
2. Re-tint only when s moved >= 0.05 since the last tint, checked from CapeMercyEnv.Tick (it already runs every 2 s), at most
   one set per frame (no hitch). Morning / evening dawn variants are re-made the same way (_dawnSets).
3. BETTERSTORM QUARANTINE (user decision, 2026-12-14: "BetterStorm must not modify anything in our island's region"):
   inside our region (distance from the island < [Environment] RegionRadiusM 8 km, same test as CapeMercyEnv.Tick) NO
   BetterStorm effect may run: no custom storm, no storm colours, fog, mist, rain audio, wind / wave / ship-water changes.
   Outside the radius BetterStorm works as before (Aestrin and the open sea untouched by us).
   Switch: [Environment] BlockBetterStorm = true (default). If BetterStorm is not installed, nothing is patched.
   a) Spawning: Harmony PREFIX (skip original, HarmonyPriority.First, [HarmonyBefore("DogEggz.BetterStorm")] where it hooks the
      same game methods) on BetterStorm's region gate (AllowsRegion / AllowedRegions / GameplayRegionResolver.GetCurrentRegion)
      so that our region is "not allowed" for EVERY custom storm (Squall, Hurricane, Dry Thunderstorm, Sandstorm, Gentle Snow,
      High Pressure, Magnetic Mist).
   b) Drifting in: a storm born outside may move over the island. Prefix on the movement / range / begin-load patches
      (CustomStormMovementPatch, CustomStormRangePatch, CustomStormBeginLoadPatch, ...) clamps it: a custom storm whose centre
      or range circle would reach our radius is pushed back / its range shrunk to the border (decision at coding time after reading the
      real code: clamp, or fade the storm out at the border).
   c) Effects on live objects: prefix (skip) on ApplyStormCloudColor(s), ApplyFogParticleColor, ApplyColorToExistingParticles,
      ApplyTintAndAlpha, CustomStormFogPatch, CustomStormRainAudioPatch, CustomStormShipWaterPatch, the Eye / Band wind patches,
      ApplyMistCloud, when the player (the camera) is inside our radius. We never write BetterStorm's data, we only skip its calls.
   d) Our own season look (points 1-2) then needs no fight with BetterStorm: nothing else recolours our region.
   e) The game's OWN weather states (clear / cloudy / rain / storm of the region) are NOT blocked: only the mod's additions.
4. Pitfalls to check before coding: the exact method names / signatures (taken from DLL strings only, so far) - decompile
   BetterStorm.dll (ilspycmd or dnSpy-like) and write the patch list from the real code; a patch that throws must be caught and
   logged, never break the game; BetterStorm's save patch (CustomStormSavePatch) must stay untouched (saves stay valid); a storm
   that is skipped must not leave a half-applied state (test: fly in and out of the 8 km border during a storm).
5. Test (user, new save, [Season] TimelapseKey F8 = one year in 2 minutes): summer greener / lighter, winter as before; a
   BetterStorm storm (or Gentle Snow) near the island does not enter the 8 km region (no storm look, no storm colours inside); far away it works as before. Report line (F7): season s, tint values, active storm.
6. Risks: the patched BetterStorm method names come from its DLL strings and must be checked against the real methods before coding (its version may rename them); a storm colour that is too uniform may hide its danger cues, so alpha / density stay BetterStorm's; RealisticSkies reads the sky material -> we only change colours of our own instances (as today); many re-tints
   would allocate -> reuse the materials, no Instantiate on re-tint.

## BUILT (to be tested in game): BetterStorm quarantine (BetterStormQuarantine.cs)
Found by reading BetterStorm's metadata: all custom storms go through ModStormController.ShouldBeActive / AllowedHere and
StormInfluenceService.TryGetCurrent (wind, fog, sea, light read it). Postfix patches (applied once from CapeMercyEnv.Tick,
by name, only if DogEggz.BetterStorm is loaded) make them return false while the player is inside RegionRadiusM; a storm
whose centre is inside the radius is pushed back to the border in ModStormController.CustomUpdate. [Environment]
BlockBetterStorm (Dev.File, true). Log line "BetterStorm quarantine: N patches" (expect 5: 2 ShouldBeActive, AllowedHere, 2 TryGetCurrent... + CustomUpdate).
Test: fly in near Cape Mercy with BetterStorm storms (BetterStorm debug storm controls) - none may show or act inside 8 km.
Pitfall: other BetterStorm patches that do not read these two (e.g. magnetic compass, sea material) are not blocked yet; check the log/behaviour.
