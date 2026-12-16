# Cape Mercy local weather layer: report (2026-12-16)

Current state of the weather system. Plan and history: docs/weather-plan.md. Code map: docs/code-map.md.

## Experimental climate and wind test
`CapeMercyClimateExperiment` reports the Gjoa Haven model through F7/F8. F5 toggles its wind override inside Cape Mercy only (off by default each launch); it does not change rain, fog, precipitation, weather sets, or wind outside the region. Exposed model wind is clamped to 3.5–12 m/s, with ±6.1 m/s front variation; directional harbor shelter may lower local wind below 3.5 m/s. Within 400 m of the island centre, wind uses the full directional harbor shelter estimate; it blends smoothly to exposed modeled wind from 400 m and reaches it at 600 m. While F5 is on, diamond dust turns on at model temperature <= -18 C and harbor wind <= 3 m/s; once active, it remains on until temperature rises above -15 C or harbor wind exceeds 3.5 m/s. Clear sky and the 04:00-11:00 window are required for both transitions. F7 reports each threshold, the active weather flag, player distance, and applied shelter factor; F8 model lines include the decision. Full assumptions and test steps: docs/weather-plan.md.

### Latest experimental test (2026-12-16)
- The 92-day F8 run completed with F5 on. It logged 93 morning samples: 9 diamond-dust candidate windows, 30 sea-smoke temperature/wind windows, and no blowing-snow wind windows. These model windows do not include every effect-specific requirement.
- Diamond dust activated in the game. F7 showed strength 1.00 and 853 live particles. It flickered around the 3 m/s wind threshold; hysteresis is a possible follow-up.
- Sea-smoke weather state activated, but the F7 sample showed 0 live smoke particles. Its emitter needs open water, so visible sea smoke was not confirmed.
- ThawFog appeared in the weather log. BlowingSnow and Whiteout did not activate; the sampled wind stayed below their game thresholds. No precipitation was falling during the logged samples.
- The 400-600 m shelter transition and diamond-dust hysteresis are the current build changes; their in-game effects need testing. F8 samples only one time-of-day per simulated day.

## Principle
The game decides WHEN it rains (its wandering storms; there is no per-region rain chance table, so it cannot be tuned locally).
We decide WHAT it looks and sounds like, only inside our own region (RegionRadiusM 8 km), visual + audio only.
Never touched: global wind / fog / rain, gameplay rain (boat water, rain collector), items 820-825.

## Parts (all built, tested in game unless noted)
| Part | File | What it does |
|---|---|---|
| Season clock | CapeMercySeason.cs | Snow cover 0..1 by date (92-day year, Climate-compatible); AbsDay / DayOfYear exposed. F8 = timelapse of one year in 120 s |
| Temperature model | CapeMercyWeather.cs | T = seasonal cosine (-20 .. +1 C) + day/night swing (+-2, x0.25 in rain) + fronts (+-3 C, ~2.5 days, deterministic from the day number, nothing saved). Model envelope: -25 .. +6 C. F6 steps through test scenes (off, sea smoke, thaw fog, wet snow, sleet, whiteout, blowing snow, diamond dust) |
| Precipitation kind | CapeMercyWeather.cs | snow below -1 C, wet snow / sleet -1..+2 C, above = the game's own rain (we show nothing) |
| Situations | CapeMercyWeather.cs | SeaSmoke, ThawFog, Whiteout, BlowingSnow, DiamondDust flags with ON / OFF thresholds (no flicker); diamond dust uses the experimental Gjoa Haven gates during F5 wind testing |
| Snowfall | CapeMercySnowfall.cs | Flakes follow the model: continuous strength from the game's rain density + squalls (Perlin, 30 s); dry snow / big wet flakes / sleet streaks; volume emission around the camera, boat-speed lead, floating-origin safe, hidden under roofs; F10 test levels |
| Rain hiding | CapeMercySnowfall.cs | Game rain drop renderers hidden and rain AudioSources muted inside the region while it snows |
| Distance fog (tested: "much better") | CapeMercyWeather.cs: TargetDensity, FogTick, ApplyFog, WeatherFogPatch | Situations ask for a visibility in metres (density = 1.73 / m): snow 300-900, sea smoke 400, thaw fog 200, freeze-up mist 500, summer morning fog 400, whiteout 20 (user test 2026-12-15). Postfix on Weather.Update (the game rewrites RenderSettings.fogDensity every frame, so nothing stays behind): only ever MORE fog than the game, only in our region. F7 prints the real visibility |
| Light scattering | CapeMercyEnv.SetWeatherFog | Our volufog copies, at most x1.5. This is NOT the fog that hides distance (that mistake made all fogs invisible until d51e7b1) |
| Ground effects (tested: "good", weak -> strengthened) | CapeMercyGroundDrift.cs | Blowing snow (streaks + grains over snowy ground / ice, BlowingSnow + Whiteout), sea smoke puffs (open water only), diamond dust. Script-emitted at points found by a ray from above; children of the island root in local space. The visible snow has no collider: add CapeMercySnow.Depth() x CoverAt to the hit. F7 prints strengths, usable rays, alive counts |
| BetterStorm quarantine | BetterStormQuarantine.cs | No BetterStorm storm acts inside the region |

## Test results (user, 2026-12-15)
- Season / temperature: full year checked in the log. Winter -10..-16 C, thaw crosses 0 C mid-thaw, summer 0..+6 C, freeze-up. Snow cover 1.00 -> 0.00 -> 1.00 as designed (summer keeps 20 cm depth from the older snow system: decided to stay).
- Temperature tuning changed 2026-12-16 per user target: WinterMeanC -20, SummerMeanC +1, DailySwingC 2, FrontAmpC 3, for a theoretical full-cycle envelope of -25..+6 C. New in-game F8 retest pending; F8 samples one current time-of-day per simulated day.
- Snowfall look: first version "very artificial" (thin emit plane = swarm of dots, brownish legacy shader). v3 (volume, game rain material copy, soft flakes, snow haze) approved: "good".
- F10 level 3: 11999 + 999 flakes (cap), haze fog x2.79, no errors; rain renderers 3/3 and rain sound sources 3/3 found.
- Situation flags: no flicker in a clean test (earlier flicker came from teleporting between places, not from the thresholds).

- Whiteout (F6 scene 7, user test 2026-12-15): flakes in a 32 x 20 x 32 m box near the camera (about 14x denser); the veil (inside-out sphere, Sprites/Default, no collider) hides the sky, clouds, far glows and scattering. Veil v1 and v2 failed in the game (sky visible).
- Sea smoke, blowing snow, diamond dust: the user found them "nice but too few" -> strengthened (sea smoke 4x, blowing snow 3x, diamond dust 2.4x).
- Sea smoke was too transparent (user, 2026-12-15): alpha raised to 0.26-0.5.

## Bugs found and fixed
- **Player thrown off the island (fixed 1725d4b):** the whiteout veil used CreatePrimitive(Sphere). That adds a solid SphereCollider, and Destroy() only removes it at the end of the frame. Standing inside a 1500 m solid sphere, the physics threw the player ~1700 m up, and they fell under the island. Rule: never CreatePrimitive for big or player-sized helpers; build MeshFilter + MeshRenderer. The log now reports a height jump of more than 15 m in the first 5 s of a whiteout.
- Earlier: the whiteout radius was clamped to 20 m even though the setting said 10 m; fixed by setting the default to 20 m.

## Not yet verified
- Shelter under a roof: NOT fully right yet (user test 0, 2026-12-15). Everything else in test 0 passed (whiteout, blowing snow, sea smoke, diamond dust, rain mute, sleet, storm snow, FPS).
- Total fog while snowing is about 4.5x the game's fog (arctic 1.6 x haze 2.8): reduce [Snowfall] SnowHaze if too dense.

## Open
- NEXT (approved): docs/weather-plan.md PLAN v3 B-E: much stronger whiteout (grey sky, flakes not thinned by wind), sea smoke, blowing snow, diamond dust.
- Test in game (new save, after 1725d4b): whiteout F6 scene 7 (no teleport, veil hides the sky), then blowing snow (8), sea smoke (1), diamond dust (9).
- Whiteout tuning: if the veil colour is off, the fog colour is used directly; the veil alpha follows WhiteK (about 6 s).
Possible later improvements (user: not now; details at the end of docs/weather-plan.md):
- Wind hush / howl sound; fresh snow feedback on the cover; aurora; local cloud look via Weather.debugOverrideSet.

## Config ([Weather], [Snowfall], Dev.File)
Weather: Enabled, WinterMeanC, SummerMeanC, DailySwingC, FrontAmpC, FrontDays, SnowBelowC, RainAboveC, SeaSmokeVisibilityM, ThawFogVisibilityM, FreezeMistVisibilityM,
SummerFogVisibilityM, HeavySnowVisibilityM, WhiteoutVisibilityM, ForceTempC. Snowfall: Enabled, NaturalSnowfall, MaxFlakes, BlendSeconds, SnowHaze, FlakeMaterial (rain / legacy), TestKey F10.
Report key F7 (season, snowfall, weather line), timelapse F8, weather test scenes F6. Dev.File is memory only: ForceTempC cannot be set by the user, use F6.
