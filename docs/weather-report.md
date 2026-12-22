# Cape Mercy weather: current report

Status summary updated 2026-12-17. This file describes the current implementation and known verification gaps. The [dated snapshot](archive/weather/weather-report-2026-12-17.md) retains the full chronological report and earlier test notes.

## Current behavior

- The established local weather layer models temperature and precipitation phase for Cape Mercy, renders snow/sleet, applies local situation effects and distance fog, and hides/mutes game rain visuals/audio while snow is falling. Its effects are region-scoped.
- Sea smoke's seasonal/time gate was tested in game on 2026-12-17. It runs December–February, 04:00–10:00 game time; onset is at T <= -12 °C and wind < 10, with hysteresis to T <= -9 °C and wind < 13. Ground wisps require nearby open water.
- The experimental climate override is separate and opt-in. F5 enables modeled wind, daily cloud states, and cloud-conditioned precipitation visuals inside Cape Mercy; it is on by default since 2026-12-18 (cfg [Weather] ClimateModel, key ClimateModelKey, default F5). Modeled rain uses the game's particle path; modeled snow and mixed precipitation use CapeMercySnowfall. Modeled rain has the strength of the game's own (see weather.md), so rain water and rain collection follow it.
- More snow by design (user): in months with a mean below -1 C at least half of the days have precipitation (`ColdWetDayShare`), and a snow day's visual strength is 0.4-0.9. A copy of the formulas gives about 33 snow days and 5 whiteout days in a 92-day year; not yet verified in game.
- Game's wandering storms with F5 on (user choice): when the game's state at the player is `rain` / `storm`, the model ramps (60 s) to overcast, open wind 12 m/s (so the village can get a whiteout in a SW wind too) and heavy snow (rain when warm), so whiteout can follow. Lightning and thunder stay off in snow, sleet and frost (NoThunderInSnowPatch). First storm seen in game 2026-12-22 (-33 C): lightning (BetterStorm's), no snow (gate closed at 46-55 % measured cover) and stars at the horizon; all three fixed the same day and verified in game 2026-12-22 (snow at full strength, no lightning, no stars). While a save at the island loads, rain and thunder are held back too (`LoadHush.cs`, 2026-12-22): not yet verified in game.
- F6 selects diagnostic scenes, F7 reports live values, and F8 runs/reports the annual model. F10 provides snowfall diagnostics.

## Verification still needed

- Run F5 through modeled clear, rain, snow, and mixed conditions; inspect cloud and precipitation visuals and rain audio.
- Wind turns, wandering storm (rain in summer, snow in winter, no aurora clearing) and the grey sky of dry overcast days (2026-12-21): not yet verified in game.
- Verified in game 2026-12-21: gusts at the village, the weather seed read back from the save.
- The wind at the region border (7-8 km out), precipitation starting and ending at any hour, freeze-up mist, whiteout in the village (2026-12-21): not yet verified in game. A copy of the formulas over 40 seeds gives about 36 wet days (24-47) and 5 freeze-up mist mornings in a 92-day year, and the wind never sits on its lower limit.
- Verify F5 disable and region exit restore the game's original wind and particle values.
- Known, left as is: the sea smoke window (Dec-Feb, 04:00-10:00) counts months by the year fraction, while the season clock puts winter in the first quarter of a short year; the temperature rule still gates it, so no change without a design decision.
- Confirm RainCollector/gameplay precipitation remains unaffected during modeled local rain and snow.
- Recheck the latest temperature envelope with a full F8 run; the current -25…+6 °C envelope reflects earlier tuning and does not represent the newer Gjoa Haven monthly-normal proposal.

## Verified in game

- Wind shelter zones: the sheltered circle is centred on the village (`[Weather] VillageShelterX/Z`, -103 / 121 m from the island's centre; full shelter to 400 m, open wind from 600 m, shelter strength by direction). The outer border is unchanged: our wind fades into the game's wind 7000-8000 m from the region's centre. F7 prints both distances. Not yet verified in game.
- Review fixes 2026-12-18 (verified in game 2026-12-18): F5 wet-day share now uses the real month length (about 30.4 days; before, most days were wet); F5 wind fades into the game's wind over the last 1 km of the region (no jump at the border); thunder is skipped in snow/sleet/frost (NoThunderInSnowPatch).
- Unified state 2026-12-18 (verified in game 2026-12-18): CapeMercyWeather.Update reads ONE source. With F5 on (and no F6 scene) the temperature, precipitation (kind + on/off), clear sky and storm flag come from the F5 sample (CapeMercyClimateExperiment.TryGetLocal, cached, recomputed only when day/hour move); without F5 from the own temperature model and the game's weather. The snow / sleet / rain rule is one function (CapeMercyWeather.PhaseFor). Before, F5 snow set the game's rain density to 0, so Falling stayed None and whiteout, blowing snow and thunder filter ignored it. Check with F5 on: snow day shows Falling Snow in the log line, whiteout possible on overcast snow days with strong wind.
- Shelter 2026-12-18 (verified in game 2026-12-18, with the storm sound: porches stay open: CapeMercyInteriors holds each building's room = the box inside its exterior walls, registered in TradeHouse.BuildModel; at a building only the room shelters, the porch / steps / eaves zone never does; away from buildings, e.g. a ship cabin or the dock, the rays decide; open-sided sheds that are not rule-based buildings still count as roofs): `CapeMercySnowfall.Sheltered` / `ShelterAmt` use 5 rays (up + 4 tilted 0.5) within 8 m; the hit share (3 of 5 open .. 5 of 5 covered) drives a smooth amount that fades the emission of snowfall, blowing snow, sea smoke and diamond dust; renderers go off only when fully covered. Not covered by the shelter: haze / fog (global render setting) and the game's own rain sound. Check snow/sleet in storms under roofs (tall rooms, doorways), ship cabin, and on deck under a boom.
- Blowing snow at night: streaks and grains are dimmed (colour = Shade squared, alpha x Shade), so they do not glow in the dark (verified in game).
- Blowing snow height: the ground layer sits 0.5 m higher (verified in game).

## Safety and scope

All Cape Mercy overrides must remain inside its own 8 km region. Do not modify global wind, fog, or rain, or gameplay collection/wetness. The experimental climate model is on by default since 2026-12-18; the player can switch it off in the game cfg or with its key.

Detailed thresholds, test evidence, bug history, and prior iterations are preserved in the [dated report snapshot](archive/weather/weather-report-2026-12-17.md). Climate model assumptions and active work are in the [weather plan](weather-plan.md).
