# Cape Mercy local weather layer: report (2026-12-15)

Current state of the weather system. Plan and history: docs/weather-plan.md. Code map: docs/code-map.md.

## Principle
The game decides WHEN it rains (its wandering storms; there is no per-region rain chance table, so it cannot be tuned locally).
We decide WHAT it looks and sounds like, only inside our own region (RegionRadiusM 8 km), visual + audio only.
Never touched: global wind / fog / rain, gameplay rain (boat water, rain collector), items 820-825.

## Parts (all built, tested in game unless noted)
| Part | File | What it does |
|---|---|---|
| Season clock | CapeMercySeason.cs | Snow cover 0..1 by date (92-day year, Climate-compatible); AbsDay / DayOfYear exposed. F8 = timelapse of one year in 120 s |
| Temperature model | CapeMercyWeather.cs | T = seasonal cosine (-14 .. +6 C) + day/night swing (+-4, x0.25 in rain) + fronts (+-6 C, ~2.5 days, deterministic from the day number, nothing saved). F6 steps through test scenes (off, sea smoke, thaw fog, wet snow, sleet, whiteout) |
| Precipitation kind | CapeMercyWeather.cs | snow below -1 C, wet snow / sleet -1..+2 C, above = the game's own rain (we show nothing) |
| Situations | CapeMercyWeather.cs | SeaSmoke, ThawFog, Whiteout, BlowingSnow, DiamondDust flags with ON / OFF thresholds (no flicker) |
| Snowfall | CapeMercySnowfall.cs | Flakes follow the model: continuous strength from the game's rain density + squalls (Perlin, 30 s); dry snow / big wet flakes / sleet streaks; volume emission around the camera, boat-speed lead, floating-origin safe, hidden under roofs; F10 test levels |
| Rain hiding | CapeMercySnowfall.cs | Game rain drop renderers hidden and rain AudioSources muted inside the region while it snows |
| Fog | CapeMercyWeather.FogTick + CapeMercyEnv.SetWeatherFog | Our volufog copies x (snow haze up to 2.8) x (situation fog: SeaSmoke 2.0, ThawFog 2.4, Whiteout 1.6), eased ~15 s, only while the player is inside |
| BetterStorm quarantine | BetterStormQuarantine.cs | No BetterStorm storm acts inside the region |

## Test results (user, 2026-12-15)
- Season / temperature: full year checked in the log. Winter -10..-16 C, thaw crosses 0 C mid-thaw, summer 0..+6 C, freeze-up. Snow cover 1.00 -> 0.00 -> 1.00 as designed (summer keeps 20 cm depth from the older snow system: decided to stay).
- Snowfall look: first version "very artificial" (thin emit plane = swarm of dots, brownish legacy shader). v3 (volume, game rain material copy, soft flakes, snow haze) approved: "good".
- F10 level 3: 11999 + 999 flakes (cap), haze fog x2.79, no errors; rain renderers 3/3 and rain sound sources 3/3 found.
- Situation flags: no flicker in a clean test (earlier flicker came from teleporting between places, not from the thresholds).

## Not yet verified
- Rain sound mute audible (no real rain happened); snow in the game's own storm; sleet look (F6 scene 4); sea smoke / thaw fog / whiteout look (F6 scenes 1, 2, 5); shelter under a roof; FPS at level 3 not reported.
- Total fog while snowing is about 4.5x the game's fog (arctic 1.6 x haze 2.8): reduce [Snowfall] SnowHaze if too dense.

## Open (detailed plan: end of docs/weather-plan.md)
1. Blowing snow: ground layer over land in strong wind (flag exists, no visual yet).
2. Sea smoke wisps over water (today only denser fog), then diamond dust (very cold, clear, calm mornings).
3. Wind hush / howl sound (game's WindSound has volumeMult / pitchMult: check if it rewrites them every frame).
4. Optional: cover feedback from snowfall, aurora, local cloud look via Weather.debugOverrideSet.

## Config ([Weather], [Snowfall], Dev.File)
Weather: Enabled, WinterMeanC, SummerMeanC, DailySwingC, FrontAmpC, FrontDays, SnowBelowC, RainAboveC, SeaSmokeFog, ThawFogFog,
WhiteoutFog, ForceTempC. Snowfall: Enabled, NaturalSnowfall, MaxFlakes, BlendSeconds, SnowHaze, FlakeMaterial (rain / legacy), TestKey F10.
Report key F7 (season, snowfall, weather line), timelapse F8, weather test scenes F6. Dev.File is memory only: ForceTempC cannot be set by the user, use F6.
