# Cape Mercy weather documentation

Start here for the current weather behavior. This page is the short index; open the linked detail only when working on that part of the system.

## Current state

- Cape Mercy's established local weather layer handles seasonal temperature, snow and sleet visuals, situation effects, and distance fog. The game still owns its ordinary weather and gameplay rain outside the explicitly enabled experimental climate override.
- The Gjoa Haven climate model is on by default (`[Weather] ClimateModel`, F5 toggles it): it enables modeled local wind, daily cloud states, and cloud-conditioned rain/snow visuals inside Cape Mercy. In-game verification of transitions, restoration on disable/exit, visuals, sound, and gameplay rain collection remains incomplete; see [current report](weather-report.md).
- F6 selects diagnostic weather scenes, F7 prints current diagnostics, and F8 runs/reports a year. F10 is used by snowfall diagnostics.
- Pitfall: the game's `cloudDensity` is a cloud BIRTH RATE (lower = density/s, upper = 2x density/s), not a cover. F7 `Clouds (key)` estimates the real cover from the living particles. The sky needs ~2 minutes to fill (a cloud lives ~125 s).
- Modelled snow / rain follows the measured cover (`CloudGateTick`, CapeMercyClimateExperiment.cs): starts at 60 %, stops under 52 %, full from 90 %. While it snows the cover is eased over 90 s and squalls run ~5 min (user: faster waves look nervous). `SnowSky.cs` greys sun, sky, haze and new clouds from 25 % cover on days with precipitation (`SnowSkyGrey`, internal). Pitfall: the sky is Skybox/Procedural, darkening it keeps it blue; only `_SkyTint` near (0.77, 0.50, 0.18) makes it grey. Colour strengths are first guesses, to be tuned from screenshots.
- Pitfall: after an aurora emptied the sky the cloud systems had their birth rate back but gave birth to nothing until a reload (log: 0 alive for minutes). `CloudRevive.cs` wakes an empty layer after 8 s and restarts it after 20 s; the log says `Clouds: ... woken / restarted / gives birth again` with the system's state. Not yet verified in game; the state in the log will show the real cause.
- Dry cloudy / overcast days are greyed too, weaker than under snow (`DryGrey*`, from 45 % cover).
- Pitfall: a wandering storm has its OWN cloud deck (replaced by BetterStorm's), which `CloudMeter` does not see; the measured cover stays about 50 % under it. The snow gate therefore takes the larger of the cover and the storm strength (`_gateCover`).
- Pitfall: HarmonyX runs every prefix even when one returns false, and BetterStorm makes its lightning in a prefix on `LightningStrike`. `NoThunderInSnowPatch` therefore holds the strike's countdown in `WanderingStormLightning.Update`.
- `LoadHush.cs`: on a load at the island the game's storm rain and thunder are held back from the start of the load until our region stands (before that no weather rule of ours applies, and sounds go on during the build's freeze). The log says `Load hush ON / OFF`.
- `StarVeil.cs` hides the stars (the game's and RealisticSkies') under a storm or thick snow clouds; the game fades them only by the sun, so they shone under the rim of the deck.
- Every save and every year has its own weather: all random parts of the climate model hang on the absolute day (`CapeMercySeason.AbsDay`) plus a seed kept in the save (`GameState.modData` "CapeMercy.WeatherSeed"; F7 prints it). A reload gives the same weather. A save without a seed gets one, so its weather changes once.
- A day's weather (sky and precipitation together) begins up to 11.5 h before or after midnight (`SpellStart`), the precipitation blends over +-1 h.
- Pitfall: `GameState.day` counts at GLOBAL midnight, `Sun.localTime` wraps at local midnight. `CapeMercySeason.DayFraction` keeps the date continuous; do not build a date from localTime alone.
- Wind: fronts go down only to a light wind (3.3 m/s) instead of being clamped, and gusts of 9 / 70 s plus small shifts are added in `ApplyWind`. The weather situations read `SteadyWind` (no gusts), so they do not flicker.
- Region border: the game's own wind is kept apart (`_gameOwnWind`, given back before each `Wind.Update`), so the fade over the last 1 km is a real one. Pitfall: `Wind.Update` eases from the last `Wind.currentWind`; whatever is left there becomes the game's wind.
- Freeze-up mist: mornings from 65 % of the year on (late August) while the air is within 3 C of zero; before that the thaw fog.
- Wind regime (3.5 days): the direction and shelter turn into the next one over 0.35 day (`WindTurnDays`), also over the year's end. Pitfall: the game's wandering storms drift with `Wind.currentWind`, so they follow our direction.
- Pitfall: the game's `rainDensity` is not 0..1: its rain weather is 5, storm 10. Modelled rain is scaled to 6 (10 in a wandering storm), so it also feeds `GameState.rainIntensity` (rain sound, rain water in the boat, ISA_RainCollector) like the game's own rain. Snow and sleet set it to 0.
- Wandering storms here (region copied from Medi): 2 active, radius 3000 m, range 9000 m: precipitation from 6.6 km, full from 3.9 km. A natural aurora fades out and does not clear the sky in one (`StormNow`); the forced monolith aurora still does.
- Sea smoke thins from 08:30 to 11:00 (`SeaSmokeK`); every fog of ours clears with a 15 s time constant, not 5 s.
- The region-only rule applies to all local overrides: do not alter weather outside Cape Mercy, and do not change RainCollector or other gameplay precipitation behavior.

## Choose a document

- [Current report](weather-report.md): implemented behavior, known limits, and outstanding in-game checks.
- [Active plan and model](weather-plan.md): climate assumptions, experimental override behavior, and remaining work.
- [Seasons, snow cover, and paths](seasons.md): seasonal ground state and its configuration.
- [Dated source snapshots](archive/weather/): complete originals of the reorganized documents, including historical plans, test logs, and decisions.

## Documentation rule

The three dated files in `archive/weather/` preserve the complete pre-reorganization contents as of 2026-12-17. Current documents summarize present behavior and link to that history; historical statements in the snapshots describe the state at their recorded date, not necessarily the current build.
