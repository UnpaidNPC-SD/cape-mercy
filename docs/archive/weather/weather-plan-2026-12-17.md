# Weather plan (draft, 2026-12-14, nothing built yet)

## KING WILLIAM ISLAND CLIMATE BASIS (plan, 2026-12-16; approved reference, not implemented)

Cape Mercy's annual temperature and wind model should use Gjoa Haven, King William Island, Nunavut, as its climate analogue. Preserve the project's local-only rule: any climate wind adjustment applies in Cape Mercy's own region and fades at its boundary; never change wind elsewhere. The village sits in a sheltered bay, so distinguish exposed regional wind from the weaker wind inside the bay.

### Monthly reference curve

Use the Canadian 1991–2020 daily-mean temperature normals as 12 annual anchor points. Interpolate smoothly between month midpoints on Cape Mercy's 92-day year (roughly 7.67 game days per reference month); add modest daily variation and multi-day weather-front variation around this baseline. Do not clamp ordinary weather to the old −25…+6 °C range: the reference's winter monthly means are around −33 °C and July's mean is +8.3 °C. Keep extremes configurable and derive them from observed daily-max/min normals before implementation.

| Month | Mean °C | Month | Mean °C |
|---|---:|---|---:|
| Jan | −32.8 | Jul | +8.3 |
| Feb | −33.4 | Aug | +6.5 |
| Mar | −29.1 | Sep | +0.4 |
| Apr | −20.2 | Oct | −8.4 |
| May | −9.0 | Nov | −20.7 |
| Jun | +1.7 | Dec | −28.1 |

Source: [Environment and Climate Change Canada, Gjoa Haven 1991–2020 normals](https://climate.weather.gc.ca/climate_normals/results_1991_2020_e.html?climate_id=2302335&dispBack=0&lstProvince=&searchType=stnProv&txtCentralLatMin=0&txtCentralLatSec=0&txtCentralLongMin=0&txtCentralLongSec=0). These are monthly means, not daily limits.

### Wind profile and sheltered-bay treatment

Use the following 10 m hourly-mean monthly wind estimates as the exposed-coast seasonal envelope, not as instantaneous player wind. Values below convert Weather Spark's monthly mph averages to m/s; Beaufort force is the approximate force for that monthly mean.

| Month | Exposed mean m/s | Approx. Beaufort |
|---|---:|---:|
| Jan | 5.6 | 4 |
| Feb | 5.5 | 4 |
| Mar | 5.5 | 4 |
| Apr | 5.4 | 3 |
| May | 5.0 | 3 |
| Jun | 4.5 | 3 |
| Jul | 4.3 | 3 |
| Aug | 4.7 | 3 |
| Sep | 5.5 | 4 |
| Oct | 5.7 | 4 |
| Nov | 5.5 | 4 |
| Dec | 5.4 | 3 |

Exposed profile sources: [Weather Spark monthly Gjoa Haven wind averages](https://weatherspark.com/y/9545/Average-Weather-in-Gjoa-Haven-Nunavut-Canada-Year-Round); Beaufort intervals: [Met Office Beaufort scale](https://weather.metoffice.gov.uk/guides/coast-and-sea/beaufort-scale). Cape Mercy direction constraint (user decision, 2026-12-16): prevailing winds come from southwest through west to northwest, azimuth 225°–315°. Northeast (around 45°) is allowed as a less frequent secondary direction. Exclude northerly winds (the N sector around 337.5°–22.5°) so they do not block the harbour exit; do not interpolate direction changes through north between the NW and NE modes.

Plan for the sheltered village bay:
1. Keep the exposed regional wind envelope as the upstream climate signal. Make SW–W–NW (225°–315°) the dominant direction group; allow occasional NE (~45°) as a secondary mode; exclude the northerly sector (337.5°–22.5°) and do not interpolate across it.
2. Derive a local shelter factor from wind direction relative to the bay mouth / surrounding terrain: winds entering through the opening retain more force; winds blocked by shore / terrain are attenuated more. Blend gradually from exposed water to the inner bay and across the region edge.
3. Tune the bay's common conditions around Beaufort 2–3, with occasional Beaufort 4+ events when the wind aligns with the bay opening or a strong front passes. This is a proposed gameplay adaptation, not a measured Gjoa Haven harbour climatology.
4. Preserve genuine lulls, but treat calm as uncommon. NAV CANADA's aviation climatology reports calm in 1.5% of summer and 4.3% of winter observations at Gjoa Haven; raise those odds modestly only if F7/F8 shows that sea smoke and diamond dust are practically absent. Do not falsify wind only inside the phenomenon checks: local weather effects, particles, and sailing should read the same sheltered wind.
5. Before implementation, confirm units and how the Sailwind wind pipeline combines regional `windChaos`, trade wind, storm-distance and open-ocean amplification. Add F7 reporting for exposed/base wind, shelter factor, local effective wind, and Beaufort band; use a full-year F8 run to tune frequencies.

Wind sources: [NAV CANADA Arctic flight supplement, Gjoa Haven wind frequency by direction and calm percentages](https://www.navcanada.ca/en/lawm-arctic-en.pdf#page=186); [ECCC regional guide](https://publications.gc.ca/collections/collection_2017/eccc/En56-240-5-2017-1-eng.pdf#page=98). The calm rates are aviation observations and the monthly speed series is a gridded/hourly-average estimate; both guide the seasonal shape, not exact in-game probabilities.

### Implementation plan (plan only; no code written)

#### Phase 0 — establish a comparison baseline
1. Save the current values and model as the rollback baseline; do not remove the existing model until the replacement passes review.
2. With the current F7/F8 tools, capture one full-year run: daily temperature, wind magnitude/direction, and counts of sea smoke, diamond dust, blowing snow, and whiteout. Record current min/max and monthly averages to distinguish model changes from visual tuning.

#### Phase 1 — annual temperature model
1. Replace the single seasonal cosine with a smooth periodic curve through the 12 Gjoa Haven monthly mean anchors above, mapped onto Cape Mercy's 92-day year. Interpolate between month centers so there are no month-boundary jumps and the year loops cleanly.
2. Add the existing day/night cycle and multi-day fronts as smaller deviations around that climate curve. Use the station's daily maximum/minimum normals to select deviation bounds; do not infer daily limits from monthly means alone.
3. Keep the precipitation phase/type thresholds initially, but log temperature by month and precipitation type so later changes can be evidence-based.
4. Add an F6 or equivalent deterministic diagnostic preset for a selected month/time, preserving the normal annual simulation.

#### Phase 2 — exposed regional wind model
1. Build a monthly mean-speed curve from the 12 exposed Gjoa Haven estimates above. Convert targets into the Sailwind wind pipeline only after confirming its units and how target, gust and amplification fields combine.
2. Generate directions using two separated modes: dominant SW–W–NW (225°–315°), and a less frequent NE mode centered near 45°. As a test starting point, use 85% dominant mode / 15% NE mode, with seasonal weights configurable. Never generate from the northerly sector 337.5°–22.5° and never interpolate across it.
3. Add gust/lull variation around each monthly mean rather than treating the monthly average as constant. Keep direction within its selected mode while it varies, and make mode changes gradual in time without crossing north.
4. Compare simulated monthly mean speeds and Beaufort bands with the reference curve before adding local shelter.

#### Phase 3 — village-bay shelter
1. Determine the bay mouth direction and actual region geometry from the island layout before choosing the attenuation curve.
2. Compute shelter from wind direction relative to the bay mouth and surrounding terrain: winds entering through the opening retain more force; blocked winds are reduced more. Begin with a configurable factor, not a hard-coded assumption.
3. Blend the reduction smoothly from exposed water to the protected village and fade it to zero at the Cape Mercy region boundary. Do not affect wind outside the region.
4. Apply the same effective local wind consistently to sailing, snow drift, smoke/dust particles and situation checks. Do not fake calm only for the phenomenon gates.
5. Target Beaufort 2–3 as the common sheltered-bay condition, with occasional Beaufort 4+ when winds align with the opening or a strong front passes. This is a gameplay target to tune, not a measured harbour normal.

#### Phase 4 — weather phenomena and annual validation
1. Keep current phenomenon thresholds for the first run. Use the new local wind and temperature to see how often each condition occurs naturally.
2. Expand F7 to show date, model temperature, exposed wind, local wind, direction mode, shelter factor, Beaufort band, and active phenomena.
3. Expand F8's year summary with monthly temperature and wind mean/range, wind-direction counts, calm-window hours, and counts/duration of sea smoke, diamond dust, blowing snow and whiteout.
4. Compare logs against the reference anchors and intended sheltered-bay behaviour. If calm phenomena remain too rare, tune physical bay shelter / lull distribution first; alter phenomenon gates only with a separate documented decision.
5. Check region entry/exit, wind transitions, boat handling, and that wind returns to the game's untouched value outside the region. Review results before final tuning or deployment.

#### Order of work
Temperature model → exposed wind model → bay shelter → full-year telemetry review → only then threshold tuning. Keep each phase independently switchable or revertible during development.

#### Experimental prototype status (2026-12-16)
`CapeMercyClimateExperiment` evaluates the monthly-normal temperature curve, daily and multi-day front variation, seasonal exposed wind, multi-day direction modes (85% SW–W–NW / 15% NE), gust variation, a directional harbor shelter factor, Beaufort bands, and wind/temperature-only phenomenon windows. F7 and each F8 timelapse day report its output. F5 toggles a test-only wind override (off by default each launch): after the game's `Wind.Update`, it supplies the modeled wind inside Cape Mercy's 8 km region; within 400 m of the island centre it uses the sheltered estimate, then blends smoothly to exposed modeled wind by 600 m. Exposed wind is clamped to 3.5–12 m/s (the directional harbor shelter can lower local wind below 3.5 m/s). The exposed wind front variation is ±6.1 m/s. Diamond dust turns on at model T <= -18 C and harbor wind <= 3 m/s; once active, it stays on until T > -15 C or wind > 3.5 m/s, with the clear-sky and 04:00-11:00 gates always required. Current shelter factors are SW x0.68, W interpolated, NW x0.80, and NE x0.82. It writes the `currentWind` vector and output magnitude/direction fields only; rain, fog, weather sets, precipitation, and all wind outside the region remain game-controlled. The m/s-to-game-unit multiplier (1.94384) remains a provisional knots assumption to verify in game. Shelter and direction share are gameplay estimates, not measured local harbour climatology; exact bay geometry is approximated by distance to island centre. Run F7 and a full F8 with F5 on, then F5 off and verify original wind resumes.

#### Experimental precipitation and cloudiness model (2026-12-16)
`CapeMercyClimateExperiment` reports monthly rain, snowfall, wet-day frequency and the share of days classified mostly cloudy or overcast. The share is a frequency, not an instantaneous cloud-cover value. The original report-only implementation treated it as particle density; the current F5 model instead generates a deterministic daily clear/cloudy/overcast sequence with mild persistence. The source combines mostly-cloudy and overcast days, so the 40% overcast share within cloudy days is an explicit provisional visual assumption, not an observed normal. Overcast maps to cloud-particle density 1.00; cloudy and clear states use separate density bands with small within-day drift. Density eases to the target over 30 s.

Daily precipitation probability is derived from monthly wet-day normals scaled to Cape Mercy's compressed game-month length. It is conditioned on the cloud state: wet days are concentrated on cloudy days, with clear-day precipitation only when the monthly wet-day frequency exceeds the cloudy-day frequency. A small persistence term allows a wet episode to carry into the next day. Rain and snowfall monthly normals are divided across expected wet days; temperature selects rain, mixed precipitation, or snow. F7/F8 report frequency, current cloud state/density, wet/dry state and estimated amounts. These are climatological estimates and a visual prototype, not a local storm forecast; check the full-year frequencies and visible effects in game.

Data basis: monthly rain/snow and wet-day figures are Gjoa Haven Airport climatology from [Weather Spark](https://weatherspark.com/y/146109/Average-Weather-at-Gjoa-Haven-Airport-Nunavut-Canada-Year-Round) (precipitation days use >= 1 mm; rain/snow totals are rolling 31-day climatology). Cloudy-day share is its mostly-cloudy/overcast category. This is paired with [ECCC's Gjoa Haven 1991–2020 Climate Normals](https://climate.weather.gc.ca/climate_normals/results_1991_2020_e.html?climate_id=2302335&dispBack=0&lstProvince=&searchType=stnProv&txtCentralLatMin=0&txtCentralLatSec=0&txtCentralLongMin=0&txtCentralLongSec=0) for temperature normals; observational definitions and periods are not identical, so precipitation/cloud values are guidance rather than a strict unified normal set.

#### Local cloud and precipitation integration
Goal: make the Gjoa Haven climate model visible at Cape Mercy while retaining region isolation and giving the player an easy rollback switch. Do not feed the annual climate sample directly into global `WeatherStorms` or mutate shared Aestrin `WeatherSet` assets. `CapeMercyEnv.MakeArctic` already clones the region's clear/cloudy/rain/storm `WeatherSet`s, and keeps base snapshots in `_dawnSets`; use only those owned Cape Mercy assets and restore from those snapshots when the feature is disabled or the player leaves the region.

1. **Resolve game ownership before patching.** Reflection and IL show `RegionBlender.UpdateBlend()` blends source Region WeatherSets into its blended region. `WeatherStorms.ApplyStorm()` blends clear/cloudy/rain/storm from `Weather.currentRegion` into its `blendedSet` and calls `Weather.ChangeWeather()`. `Weather.UpdateWeather()` interpolates source `WeatherSet.particles` into `finalParticles`, then `ApplyWeather()` calls `ApplyParticles()` and updates `Weather.rainIntensity`. For the opt-in visual experiment, the current prefix adjusts `finalParticles` only at `Weather.ApplyParticles()` and only inside Cape Mercy; see docs/sailwind-internals.md. Do not patch global `WeatherStorms`. Exact collector behavior remains separate from this visual prototype.
2. **Opt-in local test.** F5 is the single combined climate switch (wind, clouds, and precipitation), off at launch. It runs only in Cape Mercy. Leaving the region returns the game to its own particle settings. No forced maximum or fixed precipitation value is used.
3. **Clouds.** Implemented as a daily state model: `CloudyDayPct` drives the frequency of cloudy days, not the instantaneous particle density. A cloudy day can be overcast (target density 1.00), cloudy (0.68–0.88), or clear days retain a small 0.04–0.32 background density. A 40% cloudy-to-overcast split is provisional because the source groups both categories. The target receives small within-day drift and eases over 30 s, then replaces `Weather.finalParticles.cloudDensity` before `Weather.ApplyParticles`. It does not read or multiply the game's original cloud density. F7 reports the state and target/applied density; visual calibration remains for the in-game check.
4. **Precipitation visuals.** Implemented: monthly wet-day probability is scaled to the compressed game month and conditioned on the daily cloud state, favouring cloudy days while allowing clear-day precipitation where the wet-day normal requires it. A small persistence term can carry a wet episode across one day. Temperature selects rain, mixed precipitation, or snow; monthly rain/snow normals estimate event intensity. Modeled rain sets `finalParticles.rainDensity` and uses the game's normal rain, outer-rain, and splash particle setup. Snow and mixed precipitation zero game rain density and feed the existing CapeMercySnowfall visuals. Dry days zero both modeled rain and snow. The override runs only while F5 is on inside Cape Mercy.
5. **Gameplay precipitation is separate and unchanged.** `ISA_RainCollector` calculates collection from `Rain Sound` AudioSource volume values (light/medium/heavy), not `Weather.rainIntensity`; snow audio mute uses `AudioSource.mute`, leaving those volume inputs intact. This pass does not patch collector or wetness behavior. Rain audio may still reflect the game's storm audio rather than the modeled local phase, so check it during the visual test before designing any audio bridge.
6. **Verification.** User should check F5 on/off, entry/exit, modeled clear/rain/snow transitions, particle visibility, sound, and RainCollector. F7/F8 report the model; they do not prove the user's visual experience. Keep this opt-in until those checks pass.

**Combined climate test:** F5 toggles experimental local wind, daily Gjoa Haven cloud states, and cloud-linked precipitation (off by default at launch). Full overcast maps to cloud density 1.00; cloudy-day frequency is not treated as cover. Rain/snow visuals follow cloud-conditioned wet/dry timing, temperature phase, and monthly normals. Outside Cape Mercy, game weather settings apply. Collector/gameplay behavior is not modeled.

**Acceptance:** with the override off, the current game weather is unchanged. With it on, only Cape Mercy changes; winter is cloudier and mostly snowy, midsummer is clearer and mostly rainy, dry overcast and occasional wet clear breaks remain plausible, transitions do not flicker, and all values restore on exit/disable. Keep it opt-in until those checks pass.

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

## SNOWFALL SYSTEM (plan from 2026-12-14; steps 0-2 built, see STATUS below)
Principle: the game's own region weather state decides WHEN (clear / cloudy / rain / storm); we only change HOW it looks and
sounds inside our 8 km region. Gameplay rain (boat water, rain collector) is untouched. Snow = visual + audio only.

### A. When it snows
1. Precipitation = the region's current state is rain or storm (the game's own chance table, we do not change it).
2. Kind by temperature, from s = CapeMercySeason.Snow (0 summer .. 1 winter):
   - DECIDED (user, 2026-12-14): s >= 0.3 -> snow; s < 0.3 -> sleet (no separate 0.6 step). [Snowfall] SnowMin 0.3.
   - Optional jitter: a per-day random offset on the thresholds (+-0.1) so the first / last snow day is not the same every year.
3. Intensity: rain -> light/medium snow, storm -> heavy snow (blizzard: low visibility, strong fog, wind sound louder).
4. Gentle transitions: blend over ~20 s (particle emission rate + fog density + audio volume), not a switch.
5. Winter extra: in deep winter (s = 1) a clear / cloudy state may produce rare light snow flurries
   ([Snowfall] FlurryChance 0.05 per game hour, only cloudy), purely cosmetic. Off by default if it looks wrong.

### B. What the player sees
1. Local particle system parented to the camera (followed, ~40 x 25 x 40 m box above the player), only while the player is
   inside RegionRadiusM; emission fades with distance from the border (last 1 km), so no hard edge. One system, pooled, never
   re-created. Flakes: soft round sprite, slow fall, wind drift = the game's wind vector (read only), slight turbulence.
2. Our own rain particles (the game's) are muted inside the region while snow is shown (rainDensity 0 on OUR WeatherSet copies,
   the originals stay; no global change). Drops on the camera/lens: off while snowing.
3. Fog / sky: rain WeatherSet / VolufogSet copies already exist (arctic tint). Add snow variants: whiter, denser low fog
   (x1.3), brighter grey sky (snow light is brighter than rain), re-tinted with the same Tinted() path (no new Instantiate).
4. Sea: no change (user decision: sea colour stays).
5. Ground: while snowing in winter the cover is already 1; in autumn/spring falling snow does NOT instantly whiten the ground
   (see D).

### C. What the player hears
1. Rain audio muted inside the region while snowing (the game's rain loop volume x0 on our region only), replaced by a soft
   wind/hush loop (own clip or the game's wind clip at low pitch), volume by intensity. Blizzard: wind howl louder.
2. Fade in/out together with the particles (same blend).

### D. Optional cover feedback (last, after A-C are tested)
Snowfall nudges the snow cover up a little: +SnowfallCoverPerHour (0.02) on a "weather bonus" added to CapeMercySeason.Snow
(clamped 0..1), decaying back to the date value over ~1 game day. Needs a CapeMercySnow API (Bonus). Autumn first snow then
whitens the island slightly earlier; spring snowfall delays the thaw a bit. Skip if the cover re-write cost is visible.

### E. Code layout (new file CapeMercySnowfall.cs, hooks: Tick + 1-2 lines in CapeMercyEnv)
- Snowfall.Tick(): every frame cheap (read state cached from the 2 s CapeMercyEnv.Tick; blend factor lerped per frame).
- Reads: region weather state (to find: Weather / region blender field), CapeMercySeason.Snow, PlayerInside(), wind vector.
- Config [Snowfall] (Dev.File): Enabled true, MinSnow 0.6, SleetMin 0.3, FlakeCount 1200 max, BoxSize, BlendSeconds 20,
  FlurryChance 0.05, Volume 0.6, CoverBonus false, ForceSnowfall -1/0/1/2 (test: off / light / heavy / blizzard).
- Report line (F7): state, kind (rain/sleet/snow), intensity, blend, particle count, audio volume.
- Safety: every hook in try/catch + log once; if a needed game field is missing -> feature turns itself off, no exceptions.

### F. Open facts to read BEFORE coding (decompile Assembly-CSharp, no guessing)
1. How the game exposes the region's current weather state and its blend (Weather / RegionBlender / WeatherSet in use).
2. Where the rain particle system and rain audio live (to mute only inside our region, not globally).
3. Does WeatherParticlesSettings have a snow-capable emitter, or do we need our own ParticleSystem + material (sprite shader
   available in the game build? else Particles/Standard Unlit from Resources; check the game's shader list).
4. Wind vector source (Wind.currentWind?) for flake drift.
5. Whether the existing BetterStorm quarantine also blocks BetterStorm "Gentle Snow" (yes by design) - so ours is the only snow.

### G. Build order (each: build-check, commit, deploy, user tests with a new save near the island)
1. Step 0: read facts F1-F4, log region state + kind decision in the F7 report only (no visuals). Test with F8 timelapse.
2. Particles (B1-B2) with ForceSnowfall to test the look and the performance (FPS on the user's machine).
3. Fog/sky snow variants (B3) + audio (C).
4. Natural trigger from the region state + season thresholds (A), blend, border fade.
5. Optional: flurries (A5), cover bonus (D).

### H. Risks
- Rain state may switch the game's own rain audio/particles from elsewhere (global objects): mute by distance only, restore on exit.
- Particle cost near the lighthouse/village: cap count, no collisions, no shadows, no per-frame allocation.
- RealisticSkies reads weather sets: only colours of our own copies change (as today).
- Looking like BetterStorm's Gentle Snow: not a problem (it is blocked in our region).
- Beginner-friendly test switch: ForceSnowfall key so the user can see snow without waiting for rain.

## SNOWFALL TUNING PLAN (after test 1, 2026-12-14; built in 8e3cfb0, 0ac5996, 0a156a2)
Test result: flakes too small, too few; blizzard (level 3) looked like a light snowfall.
Compared with BetterStorm Gentle Snow (max 20000 flakes, 150 m radius x 50 m high, 30 s life, size 0.15-0.30, alpha 0.10-0.25):
 our box is only 34x34 m, so flakes exist only right around the camera and no depth is visible.
Changes (all via config, defaults below):
1. Volume: box 34 -> 120 m side (SpawnRadius 60), height 11 -> 35 m, life 12 -> 24 s, fall ~1.4 m/s (so a flake falls the whole column).
2. Count: MaxFlakes 2500 -> 12000 (clamp 200..20000). Level scale of the rate: light 0.2, heavy 0.5, blizzard 1.0.
3. Size: 0.07-0.16 -> 0.15-0.32, alpha 0.12-0.30 (soft, haze-like like BetterStorm); distant flakes kept visible (renderer min size).
4. Look: horizontal noise 0.5 -> 0.8, vertical 0.15, frequency 0.22; wind drift 0.12 x wind (blizzard 0.3 x).
5. Night: flake colour x0.5 at night (step 1/64) so they do not glow.
6. Blizzard only: extra layer of big slow flakes (0.4-0.6) + F7 reports flakes/s and max.
Test: F10 levels 1/2/3, compare to BetterStorm Gentle Snow side by side; check FPS at level 3 (target > 50).
Fallback if FPS drops: MaxFlakes 8000, box 90 m.

## SNOWFALL STATUS (2026-12-15, code: CapeMercySnowfall.cs)
Built and tested by the user: step 0 (log only), step 2 (flakes, F10 test key, F7 report), tuning plan.
Working: F7 shows rain, snow cover, region weather, flake counts (12000 cap reached in blizzard), wind (knots?).
Look, from tests: blizzard flakes now centred on the camera (spawn plane shifted upwind by fall time x drift).
Flake texture is a solid soft disc (not the lighthouse glow, which made tiny faint dots).
Pitfalls:
- Wind.currentWind is static; its unit is not confirmed (game wind of 9 showed as 9.0 in F7).
- The big-flake layer is a child ParticleSystem, only emits at blizzard level (F10 = 3).
- Night shade is 0.5 at night, 1.0 by day (5-7 h dawn, 17-19 h dusk), applied to start colour each frame.
- BetterStorm Gentle Snow is blocked inside our region by BetterStormQuarantine; the BetterStorm reference in
  BetterStorm.dll constants: 20000 flakes, 150 m radius, 50 m high, 30 s life, 0.15-0.30 m, FallSpeed 1.25, drift 0.12 x wind.
Superseded by the LOCAL WEATHER LAYER plan below (steps 3-5 are folded into it).

## LOCAL WEATHER LAYER (plan v2, user approved 2026-12-15; file CapeMercyWeather.cs)
Why: the old plan knew only the season number (Snow 0..1, one 0.3 threshold), three fixed snow levels, fog by season only,
and nothing happened without rain. Rule stays: the GAME decides WHEN it rains, we decide WHAT it looks / sounds like,
only inside RegionRadiusM, visual + audio only (no global wind / fog / rain, no items 820-825, gameplay rain untouched).

Game facts (read by reflection, 2026-12-15):
- There is NO rain chance table. Precipitation comes from WanderingStorm objects drifting across the world; WeatherStorms
  picks the nearest storm and its distance (cloudyBorder, rainBorder) gives outCurrentWeather + outCurrentLerp.
  Region only holds clear/cloudy/rain/storm WeatherSets + VolufogSets, stormRange, stormCount, windChaos.
  => "Tune our region's rain chance" is NOT possible locally (storms are global objects): dropped.
- Weather.finalParticles (WeatherParticlesSettings: rainDensity, cloudDensity, cloudColor) = the blended result at the player.
  Weather has rain / outerRain / rainSplash ParticleSystems (to mute locally later) and debugOverrideSet (possible local
  cloud look later: only with rainDensity 0, never removing real rain).
- Wind.currentWind (static Vector3), Wind.instance.outCurrentMagnitude.

Model:
1. Temperature T (deg C) = seasonal cosine (coldest mid-winter, WinterMeanC -20 .. SummerMeanC +1; 0 C baseline is near
   midsummer, with daily swings and fronts causing shoulder-season thaws) + daily swing (min 03 h, max 15 h; +-DailySwingC 2 when
   clear, x0.25 under rain / storm) + front offset (smooth value noise over days, node every FrontDays 2.5, +-FrontAmpC 3,
   deterministic from the day number: same weather after a reload, nothing saved).
2. Precipitation kind from T, smooth: snow below SnowBelowC -1, mixed (wet snow / sleet) up to RainAboveC +2, rain above.
   SnowFraction 0..1 drives the look; intensity = the game's continuous rain density (not 3 fixed levels) + squall noise.
3. Situations (flags, each later gets its look): SeaSmoke (T <= -12, wind < 10), ThawFog (|T| < 2, wind < 6, not clear),
   Whiteout (snowing, storm, wind >= 15), BlowingSnow (cover > 0.5, T < -2, wind >= 15, any weather), DiamondDust
   (T <= -18, clear, wind < 4, 04-11 h).
4. Cover feedback: snowfall adds a decaying bonus, rain / thaw subtracts (optional, last).
5. Audio: hush while snowing, howl with wind in a whiteout; the game's rain loop muted inside the region.

Build order (each: build-check, commit, deploy, user test with F7 / F8):
1. CapeMercyWeather: T model + kind + flags in the F7 report and a log line when the kind / flags change. No visuals. [BUILT]
2. [BUILT, to be tested] Snowfall kind from the model (Snow < -1 C, Mixed -1..+2 = sleet at 0.45x, Rain above = game rain only), NaturalSnowfall default true, continuous strength = lerp(0.12, 1, rain density) x squall (Perlin, 30 s), game rain renderers hidden while snowing (CapeMercySnowfall.MuteRain; rain audio still plays: step 3).
2. Snowfall driven by the model (kind, continuous intensity, squalls), NaturalSnowfall on; sleet look; rain mute inside.
3. Fog situations through our VolufogSet copies (multipliers), whiteout.
4. Blowing snow (ground layer over land), diamond dust.
5. Optional: cover feedback, aurora, local cloud look via debugOverrideSet.
Test switch: [Weather] ForceTempC (-999 = off) to try every situation without waiting.

### Snowfall effect review (2026-12-15, CapeMercySnowfall.Visual)
- Wetness = 1 - CapeMercyWeather.SnowFraction: 0 dry powder (fall 1.4-2.6 m/s, 0.09-0.2 m), 0.5 big wet flakes around 0 C
  (2.2-3.4 m/s, 0.16-0.34 m, less tumbling), >= 0.5 sleet (Stretch billboard, 5-7 m/s, 0.025-0.05 m, grey-blue, lower alpha,
  no big-flake layer). F10 shows dry snow unless [Weather] ForceTempC is set. Fall speed is random per flake (TwoConstants on
  all 3 velocity axes: Unity requires one curve mode).
- Emit plane shifted ahead by the camera's own motion (boat speed x fall time), so a sailing boat does not outrun the snow.
- Simulation space = Custom (Refs.shiftingWorld): flakes follow floating-origin shifts instead of jumping.
- Under a roof (3 rays up within 4 m all hit) the flake renderers are hidden; a single boom / sail overhead does not count.
- Big flakes now get the night shade too; flakes are a little darker under heavy rain density.
- Test 2 (screenshots): flakes looked like a swarm of brownish dots in one patch of sky. Causes: thin top emit plane seen
  from the side, minParticleSize kept far flakes as dots, legacy particle shader tinted far flakes warm. Fixes: volume
  emission (90 x 36 x 90 m, from 6 m below the camera), shift by half the life, minParticleSize 0, grow / shrink over life,
  softer gaussian flake, material = copy of the game's rain drop material ([Snowfall] FlakeMaterial rain / legacy; log
  prints its shader), snow haze: CapeMercyEnv.SetWeatherFog(1 + SnowHaze 1.8 x blend) on OUR volufog copies only.

## STATUS (2026-12-15, user tested: snowfall look OK)
Done and in the game (commits b9dec76 .. 0005cc7):
- Season clock: F8 timelapse verified for a full year (winter 60 cm, thaw from day ~34, summer bare, freeze-up, winter).
- CapeMercyWeather: temperature model (seasonal cosine + day/night swing + fronts), precipitation kind, situation flags.
  F7 prints it; Weather log line on change. Test switch: [Weather] ForceTempC.
- Natural snowfall (NaturalSnowfall on): snow / wet snow / sleet from the model, squalls, game rain drops hidden while it snows.
- Flakes v3: volume emission, game rain material copy (FlakeMaterial rain / legacy), grow / shrink, snow haze (island fog x up to 2.8).
Open, in this order:
1. Fog situations via CapeMercyEnv.SetWeatherFog: sea smoke (T <= -12, calm), thaw fog, whiteout. Sea smoke keeps its existing temperature/wind hysteresis and runs only December-February, 04:00-10:00 game-local time; user tested this window successfully (2026-12-17). Ground wisps still require open water.
2. Audio: mute the game's rain loop inside the region while it snows; wind hush, howl in a whiteout.
3. Blowing snow (ground layer) and diamond dust.
4. Cover feedback, aurora, optional local cloud look (debugOverrideSet).
Not yet checked: sleet look (ForceTempC = +1), snow in a storm (the game's own storm state), indoors / on deck shelter.
Open question: summer keeps a 20 cm snow cover (older snow system). Intentional? Ask the user before changing.

## STEP 3 BUILT (2026-12-15, to be tested): fog situations + rain sound mute
- CapeMercyWeather.FogTick (every frame, eased ~15 s): final extra fog on OUR volufog copies = snow haze (CapeMercySnowfall.HazeMult)
  x situation fog (SeaSmoke x2.0, ThawFog x2.4, Whiteout x1.6 extra; [Weather] SeaSmokeFog / ThawFogFog / WhiteoutFog), only while
  the player is inside the region. Situation flags now have ON / OFF thresholds (no flicker).
- Rain sound: the game's Rain component (rainLight / rainMedium / rainHeavy AudioSources) is muted (AudioSource.mute) inside the
  region while it snows (snowfall blend > 0.35, unmuted below 0.2). Log: "rain sound sources found 3 / 3".
- NOT done: wind hush / howl (the game's WindSound has volumeMult / pitchMult, unknown whether it rewrites them every frame).
Test: sea smoke requires [Weather] ForceTempC -14, calm wind, December-February, and 04:00-10:00 game-local time (F7 shows the seasonal/time gate and situations); ForceTempC 0 + cloudy / calm = thaw fog;
F10 snow then rain sound must be gone.

## PLAN: remaining snow effects (2026-12-15; 1-3 BUILT in CapeMercyGroundDrift.cs, to be tested; 4 and 5 LATER, user decision)
Testing: F6 steps through fixed scenes (CapeMercyWeather.Scenes). Every effect below gets its own scene there.
ForceTempC is in Dev.File (memory only, never written to a cfg), so a user cannot set it: never ask them to.
Shared rules: one pooled ParticleSystem per effect, following the camera, SimSpace() = shiftingWorld, RainMaterialCopy() with its
own soft texture, hidden by Shelter(), only inside the region, off at strength 0. New file CapeMercyGroundDrift.cs for 1 and 2.
1. Blowing snow (flag BlowingSnow). Emit by script (~150 /s, cap ~1500) at random points 5..60 m around the camera; y = terrain
   SampleHeight (ice sheet height on the ice; open water = no particle). Wide, flat, faint streaks (1.5-4 m, alpha ~0.15), 0.1-0.6 m
   above ground, moving with Wind.currentWind, life 1.5-3 s, in gusts (Perlin 5-10 s). Strength = wind 12..25 x snow cover x
   CapeMercySnow.CoverAt (no drift from bare ground). In a whiteout: x2 and up to 2 m high. Risk: overdraw; check the FPS.
2. Sea smoke wisps (flag SeaSmoke; today only denser fog). Same emitter, opposite mask: open water only. Big soft puffs (4-8 m,
   alpha ~0.08), rising 0.3-0.8 m/s, life 6-10 s, gone above ~4 m. Then lower SeaSmokeFog to ~1.4.
3. Diamond dust (flag DiamondDust). ~300 tiny flakes within 15 m, fall 0.2 m/s, flicker through random colour over life, bright
   only towards the sun; no haze. Clear days only.
4. Cover feedback. Fresh snow 0..1 grows while snow falls (full after ~6 game hours of heavy snow), fades in 1 day, faster above
   0 C; adds up to +0.1 cover and +10 cm depth, in steps of 0.05 so the terrain is not rewritten all the time (CapeMercySnow
   rewrite cost!). Not saved. The summer 20 cm stays.
5. Wind sound: check by IL whether WindSound rewrites volumeMult / pitchMult; if so, an own looped source: hush in snow, howl in a whiteout.
Order: 1, 2 (same emitter), 3, 5, 4 (4 last: it touches the working seasonal snow).

## PLAN v3: real distance fog + stronger effects (2026-12-15, approved; A BUILT, to be tested; B-E after that test)
User test of d51e7b1: effects pretty but far too weak, fog not seen, sea smoke cut by the water line. Causes found:
- The game has TWO fogs. VolufogSet = light scattering (sun glow) only. The fog that hides distance is RenderSettings.fogDensity
  (Exp2), written by OceanColorBlender.ApplyPalette from OceanColorPalette.fogDensity. SetWeatherFog changes only the first, so "haze
  fog x4.46" in the log had no visible effect. The season multiplier (ArcticFogMultiplier) does reach both (Tinted()).
- Visibility (5 % contrast) = 1.73 / density: clear winter noon 0.00178 = ~970 m.
- Snowfall: flakes live ~18 s and drift up to 25 m/s per axis in a 90 m box: strong wind thins them to ~1/4 near the player.
- Sea smoke: 281 puffs in a 90 m radius, 28 % of each puff below the water. Streaks: 190-250 in 55 m, alpha 0.1-0.24.
- Skybox is not fogged by RenderSettings; the game's HorizonFog mesh grows with fogDensity (hides the low sky by itself).

A. Distance fog (first). Harmony postfix on OceanColorBlender.ApplyPalette: inside our region only, fogDensity = max(the game's,
   1.73 / target visibility), eased ~15 s. The game writes its own value each time, so outside the region / when off nothing remains.
   Verify first: how often ApplyPalette runs, and that no other mod writes fogDensity after it. Fog colour pulled to grey-white by
   day (kept dark at night). F7 prints the REAL RenderSettings.fogDensity and the visibility in metres, not our multiplier.
   | Situation | Visibility | When |
   |---|---|---|
   | Winter, clear | as now (~1 km) | base |
   | Sea smoke | ~400 m, low | winter / freeze-up, T < -12, calm |
   | Light / heavy snowfall | ~600 / ~300 m | follows the snowfall strength |
   | Whiteout | 60-80 m | snow storm + strong wind |
   | Thaw fog | ~200 m (150-250, in banks) | spring thaw, T around 0 |
   | Freeze-up mist | ~500 m, mornings | autumn, T around 0 |
   | Summer sea fog | ~400 m, some mornings, gone by ~10 h | summer, light wind |
   | Summer, clear | farther than winter | base |
   Banks: slow noise (2-5 min) moves the visibility inside its range. Daily curve: thickest at dawn, thinner at noon.
   ThawFog flag today needs wind < 6 and a not-clear sky: hardly ever true with the game's wind. New: wind < 10 (off 13), clear sky
   allowed from night to ~10 h. New flags FreezeMist and SummerFog, each with ON / OFF thresholds and an F6 scene.
   The light-scattering part stays, weaker (max x1.5), so the sun still glows in the fog.
B. Whiteout: flake life shortened with wind so the box stays full (same count); wide soft snow veils racing past 5-25 m from the
   eye; sky: veil towards grey-white in strong fog (try the game's storm palette of our region first).
C. Sea smoke: 4-5x puffs, higher alpha, bottom of the texture faded and the puff fully above the water (no cut line).
D. Blowing snow: 3-4x streaks, longer snakes, a thin continuous ground veil. E. Diamond dust: 2x count, brighter.
Order: A (one test by the user), then B-E together. FPS was 60 in the test; must stay near that.

### PLAN v3 step B-E, first pass (user test of the distance fog: "much better")
- Whiteout visibility default 70 -> 10 m (user request). Sea smoke was too transparent.
- Sea smoke: 4x emission, alpha 0.26-0.5, puffs 4-10 m, base sits on the water (no cut line), cap 2600.
- Blowing snow: 3x emission, alpha 0.18-0.4, wider radius, bigger streaks; diamond dust 2.4x, bigger crystals.
- Snowfall: horizontal flake drift capped at BoxSide/life (strong wind no longer empties the volume).

### Whiteout v2 (decision: rare and hard, 20 m visibility)
- Visibility 20 m (the old default 10 m was clamped to 20 m anyway; the real cause of the far view was the sky).
- Sky veil: unlit sphere around the camera in the fog colour (queue 2990, before the flakes), alpha eased with WhiteK (~6 s); hides the horizon, hills and the lighthouse against the sky. Tint may need tuning (particle shaders double the tint: we set half).
- Flake volume shrinks 90x36x90 -> 32x20x32 m in a whiteout (about 14x denser, same count).
- F7 prints "whiteout veil 0..1". Natural frequency unchanged: storm + snow + wind >= 15 (rare). Open: F8 statistics of how often each situation occurs.

### Whiteout v3 (v2 failed in the game: veil at 1.00 but sky, clouds and sun visible)
- v2 causes: the veil (queue 2990) was drawn BEFORE the clouds, with a particle shader whose tint / culling is unknown; and the light
  scattering (image effect, over the finished picture) was raised to x1.5 in a whiteout.
- v3: inside-out sphere, Sprites/Default (exact alpha), queue 2950, coloured right after the final fog colour; the two cloud systems
  fade by property block (renderer off at full); scattering x0.1; lighthouse / beacon glare, beam, lamp and window glows fade (GlowLeft).
- First full whiteout logs "Whiteout veil: queue ..." with every huge transparent renderer: read this first if the sky still shows.
- BUG fixed: the first whiteout threw the player ~1700 m up and they fell under the island. Cause: CreatePrimitive(Sphere) = solid
  collider, Destroy() works only at the end of the frame, scale 3000 in the same frame. Rule: no CreatePrimitive for big or player-sized
  helper meshes; build a MeshFilter + MeshRenderer. A height jump in the first 5 s of a whiteout is logged ("ERROR whiteout: ...").
