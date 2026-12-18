# Cape Mercy weather model and active plan

Updated 2026-12-17. This is the active summary of the model, its assumptions, and remaining work. The complete earlier plan—including source data, implementation detail, rejected approaches, and chronological revisions—is preserved in the [dated snapshot](archive/weather/weather-plan-2026-12-17.md). See the [current report](weather-report.md) for what is implemented and tested.

## Scope and invariants

- Cape Mercy is a local weather layer inside its own 8 km region. All overrides must restore the game's values on disable or region exit.
- Do not change global wind, fog, or rain, or gameplay precipitation, RainCollector, or wetness behavior.
- Experimental climate behavior is on by default since 2026-12-18 (switch and key in the game cfg).

## Experimental climate override

`CapeMercyClimateExperiment` currently provides F7/F8 diagnostics and an F5 test override. F5 combines modeled local wind, daily cloud states, and cloud-conditioned rain/snow visuals. Modeled rain uses the game's rain particle setup; snow and mixed precipitation use `CapeMercySnowfall`. The model reports climatological estimates rather than a local forecast.

The current implementation is a prototype, not the final climate target. Its earlier temperature tuning uses a seasonal cycle with WinterMeanC -20 °C, SummerMeanC +1 °C, DailySwingC 2 °C, and FrontAmpC 3 °C. Its wind model uses seasonal estimates, direction modes, gusts, and an approximate direction-based harbor shelter factor. The unit conversion and shelter geometry are provisional. F5 tests are described in [weather-report.md](weather-report.md).

The planned reference climate is Gjoa Haven, King William Island, Canada. The intended temperature curve follows monthly 1991–2020 mean normals, mapped to Cape Mercy's 92-day year. The intended exposed-wind profile follows monthly estimates; dominant directions are SW–W–NW, with occasional NE and no northerly mode that blocks the harbor approach. Sheltered-bay wind should be derived from the bay opening and terrain, then applied consistently to sailing and local effects. Full source links, monthly values, caveats, and proposed interpolation are in the [dated plan snapshot](archive/weather/weather-plan-2026-12-17.md).

Monthly precipitation and cloud statistics drive deterministic daily clear/cloudy/overcast and wet/dry samples in the prototype. The source does not distinguish mostly-cloudy from overcast days; the model's 40% overcast share within cloudy days is an explicit visual assumption. Precipitation timing and amounts are climatological estimates, not measured Cape Mercy weather.

## Remaining work

1. Verify modeled cloud and precipitation visuals across clear, rain, snow, and mixed states in game.
2. Verify F5 off and region exit restore wind and particle values; check audio and RainCollector/gameplay behavior.
3. Run a full F8 year and compare monthly output with the stated climate reference.
4. Confirm wind units and the Sailwind wind pipeline before treating modeled speeds as physical targets. Refine shelter from actual bay geometry, then verify boat handling and smooth region boundaries.
5. Only after those checks, decide whether to replace the prototype temperature and wind curves with the reference-based model and whether any phenomenon thresholds need tuning.

## Diagnostic controls

- **F5:** toggle the experimental combined climate override; on by default since 2026-12-18 (cfg [Weather] ClimateModel, key ClimateModelKey).
- **F6:** cycle fixed diagnostic weather scenes.
- **F7:** print current model and effect diagnostics.
- **F8:** run/report the annual model; the game date is not changed by the diagnostic timelapse.
- **F10:** snowfall diagnostic levels.

Controls and implementation details are recorded in the historical snapshot; current test status is in [weather-report.md](weather-report.md).
