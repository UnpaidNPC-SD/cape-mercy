# Sailwind internals we learned

Facts only, no history. One fact lives in one place; topic files link here instead of copying.

- Region (lights, fog, weather colours): RegionBlender, switches only when a Region trigger is crossed.
- Water: Crest; waves are damped in shallow water (AttenuationInShallows 0.95) by sea floor depth.
  Shallow damping never reaches zero (Crest 4 keeps 10% + AttenuationInShallows 0.95 -> ~15% of open-sea waves even over land).
  Swell = OceanUpdaterCrest.inertiaWaves (ShapeGerstnerBatched[], own _weight); Tamarack lowers that weight near its reef.
  Wave weights (OceanUpdaterCrest windWaves and inertiaWaves) are recomputed every frame -> a one-time change is
  overwritten; only multiply the current value and write it back each frame (as Tamarack and WaveCalm do).
  Simple Tides applies to any region named "Region Medi" (-1.45...+0.35 m).
- GameState.distanceToLand looks only at the registered IslandHorizon elements; an island without one counts as open
  sea. Wind, the long swell (DCTInertiaUpdate), shore sounds and the Simple Tides tide (10 km range) all depend on it.
- Port.ports is originally Port[34] (Refs.portCount), every slot taken (8 = Tamarack). Slot 7
  "Test Port" is used by Terra Incognita too -> NOT usable. New port: a slot above 34 with the Custom
  Island API (avoid 67, another mod uses it).
- The goods array is 65 long; good index -> item index: i<=30 the same, otherwise +170.
- Price: IslandMarket.GetGoodPriceAtSupply from the base price and the stock; the display comes from PriceReports.
- GoPointerButton (clickable button): RequireComponent(Renderer) -> only on a visible model; on an empty
  object AddComponent returns null. (Cape Mercy uses the fixed slot 40.) CIAPI's own way: IslandManager.InitialiseIsland(go, index, region, Currency, ..),
  NewRegion(name, Currency, int[] ports), sceneIndexes = registered indexes (signatures only; behaviour not tested).
- ShipItem: spawn at the root (not under shiftingWorld), sold=true, then SaveablePrefab.RegisterToSave().
- Tamarack creates a port by adding Port, IslandEconomy, IslandMarket, IslandMarketWarehouseArea to an
  empty object in code (PortMake), with its own clickable trade office (EconomyUI is global).

## Weather ownership (Sailwind Assembly-CSharp, inspected 2026-12-16)
- `Region` owns four `WeatherSet` references (`clearWeather`, `cloudyWeather`, `rainWeather`, `stormWeather`) plus storm/wind parameters and four VolufogSets. CapeMercyEnv clones its WeatherSets and VolufogSets in `MakeArctic`; this is the local data boundary to preserve.
- `RegionBlender.Update()` calls `UpdateBlend()`. The blender tracks `initialRegion`, `blendedRegion`, `currentTargetRegion`, and `player`; each Region contains the weather sets blended at runtime.
- `Weather` fields include `currentRegion`, `targetWeatherSet`, `previousWeatherSet`, `finalParticles`, `debugOverrideSet`, and the upper/lower cloud plus rain/rainSplash particle systems. Methods include `ChangeRegion`, `ChangeWeather`, `UpdateWeather`, `ApplyWeather`, `ApplyParticles`, and `Update`.
- `WeatherStorms` separately owns `outCurrentWeather`, `outCurrentLerp`, `blendedSet`, `regionBlend`, `currentStorm`, `currentStormRange`, and `volufogSet`; `ApplyStorm()` is the storm selection/blend path. Do not write these global/current-storm fields to model local precipitation without proving region scope.
- `WeatherParticlesSettings` contains `rainDensity`, `cloudDensity`, `cloudColor`; the active WeatherSet blend is assigned to `finalParticles` before `Weather.ApplyParticles()` consumes it.
- The game's `Rain` component has separate `Update` / `LateUpdate`, rain particle arrays, `rainSplash`, and audio fields. The installed rain-collector mod is outside Assembly-CSharp; its consumer path remains to be inspected before allowing modeled rain to affect gameplay.
- These are reflected type/member observations and IL/call-order checks from 2026-12-16. The local visual experiment currently patches `Weather.ApplyParticles()`; see the scope note below.
- Call order: `RegionBlender.Update()` delegates to `UpdateBlend()`, which blends all four WeatherSets from `blendedRegion` and `currentTargetRegion` into `blendedRegion`'s sets. `WeatherStorms.ApplyStorm()` then reads `Weather.instance.currentRegion` and blends clear/cloudy/rain/storm sets into its own `WeatherStorms.blendedSet`, before calling `Weather.ChangeWeather(blendedSet)`.
- `Weather.ChangeWeather()` snapshots the current mix, sets `targetWeatherSet`, and begins a blend. `Weather.UpdateWeather()` blends previous/target palettes and `WeatherParticlesSettings`, assigns `finalParticles`, then calls `ApplyWeather()`. `ApplyWeather()` applies palette and particles, and copies `finalParticles.rainDensity` to static `Weather.rainIntensity`. Thus adjusting only Cape Mercy's source WeatherSets affects the normal regional blend safely; forcing `finalParticles` is a later-stage override and can affect the global player weather if region scope is not confirmed.
- `Weather.ApplyParticles()` uses `finalParticles.cloudDensity` for both cloud emission rates and `finalParticles.rainDensity` for in/out rain and splash emission. It also sets lower-cloud particle start colour from `cloudColor`. This is the visual output path, distinct from region selection.
- F5 local climate test, 2026-12-16: a Harmony prefix on `Weather.ApplyParticles()` runs only while F5 is enabled and `CapeMercyEnv.PlayerInside()`. The model treats `CloudyPct` as the frequency of cloudy/overcast days, generates persistent daily clear/cloudy/overcast states, and sets cloud density from that state (full overcast = 1.00). The same daily cloud state conditions wet-day probability; monthly wet-day normals remain the baseline, and temperature selects rain/mixed/snow. Modeled rain sets `finalParticles.rainDensity`; dry/snow/mixed phases set it to zero, while `CapeMercySnowfall` supplies the snow/sleet visuals. The game's own method configures its emitters from those values. This changes only the player's active visual weather while in the local region, and is reverted by later unmodified weather applications. It is an opt-in test, not a local WeatherSet edit; verify entry/exit and F5 restoration in game.
- `ISA_RainCollector` inspection: `Plugin.SceneLoaded()` finds the scene object named `Rain Sound` and caches its AudioSources as `rainAudioSources`. `CollectionCalculation()` and `BarrelRainCollection()` read the three source `volume` values (`lightRain`, `mediumRain`, `heavyRain`) to calculate collection; they do not read `Weather.rainIntensity` directly. `MugDilution()` also uses those source volumes. CapeMercySnowfall's rain-audio suppression uses `AudioSource.mute`, so that mute alone does not change the collector's volume inputs. Consequently, changing only Cape Mercy's visual rain density would not necessarily change collection; any later gameplay integration needs an explicit, region-aware collector bridge and a test that collection returns to baseline outside the region.

## Market and trade (Assembly-CSharp, inspected 2026-12-20)
- Port object = Port + IslandMarket (supply, prices) + IslandEconomy (demand, re-rolled 1..base each new day) + IslandMarketWarehouseArea.
- currentSupply[65] may go negative (= shortage, high price). EconCycle every ~0.2 time units: supply += production * rnd(0..0.42)
  * InverseLerp(softCap*0.33, 0, |supply|) -> a full shelf barely grows, an empty one fills fastest. 50 cycles preheat at Start.
- Price: base item value (food crate: value*amount+20, x2) shifted by a quadratic curve to the soft cap, * priceVariationMult.
  Buy = price*(1+spread), sell = price at supply+1 *(1-spread), spread 0.5%..0.01% (1000..30000). Buyable only if supply >=
  supplyPurchaseLimit; Good.uniqueOriginPort locks a good to one port.
- knownPrices[34]: only the own report is live; others arrive via trader boats / player (ReceivePriceReports keeps newer, approved).
- TraderBoat: fixed destinations[]; on arrival sells all, hands over carried reports; picks next port by (known dest sell - local
  buy - wealthMult fees), fills by profit up to weight. Paused while EconomyUI is open or in a shipyard. A port gets boats only if
  listed in some boat's destinations.
- Mission rewards: (dest sell - local price)*count*missionProfitShare + distance*missionDistanceFee, *missionFinalMult; local <140
  distance vs world lists; mail mission when no goods; paid in region currency (CurrencyMarket, 4 fixed currencies, exchange fee).

## Recovery, world border, footsteps, fish, rumours (Assembly-CSharp, inspected 2026-12-21)
- Recovery.RecoverPlayer (hunger, thirst, scurvy, malnutrition, world border): goes to GameState.lastVisitedPort's RecoveryPort, else the closest one.
  RecoveryPort sets lastVisitedPort when the player is within 1000 m (checked every 30 s). Costs 5/10/15/20 % of all money by distance (5/30/70 km).
  Recovery.ports (private static) is never emptied: a destroyed entry breaks FindClosestPort, remove your own.
- WorldBorder: lon -12..32, lat 26..46, else recovery after 120 s. Cape Mercy (51 N) therefore NEEDS Border Expander (it moves the limits by Refs.islands).
- FootstepsAudio: ray down 1.25 m; tag "Stone" = stone, "Terrain" = sand (wet in shallow water), everything else = wood. No snow sound. Ours: ground, ice sheet and floes "Terrain", rocks "Stone".
- OceanFishes: fish by latitude (peakLatitude) or, inside a LocalFishesRegion (inner/outer radius, influence), that region's own list.
- TavernRumorsDude (needs PortRumors on the port): a full bought drink given -> trader boat rumour, or 50 % one of its specialRumors.
- InteriorEffectsTrigger: GameState.indoors + the indoor / semi-indoor sound mix by open doors.

## Island loading at start-up (Assembly-CSharp + Tamarack 0.22.19 decompiled, Player.log, inspected 2026-12-21)
- `LoadingScene` loads "the ocean" scene: it holds every island ROOT (IslandHorizon, tall terrain, Port, market) at once. The scenery
  (houses, shopkeepers) is one additive scene per island, build index = `islandIndex`; `IslandSceneryScene` keeps it on its root.
- `IslandHorizon.LateUpdate`: `LoadSceneAsync` when the player is < islandLoadDistance (1800 m), or `startingIsland && !GameState.playing`;
  else `UnloadSceneAsync`. 12 s cooldown after each. islandIndex <= 0 = no scene, not in `Refs.islands`, but still counts for distanceToLand.
- `IslandPerformanceSwitcher`: details active < islandLoadDistance, tall terrain < fullySunkDistance (10 km); in between it sinks with the curvature.
- Main menu: scenes 21, 5, 11, 3 load (21, 11, 3 look like the startingIsland ones; 5 went away when the menu region changed).
- New game: 7 s camera move -> `playing = true`, no black screen. Load: black -> `SaveLoadManager.LoadGame` -> fixed 1.5 s -> `playing = true`,
  `currentlyLoading = false` -> ~2 s -> fade in. It does NOT wait for `GameState.loadingScenes`; only Recovery does.
- Tamarack has no scene and no build index; everything is built in code by its plugin `Update`:
  - in the menu already: port 8, the region trigger, the save entries (lighthouse 1252, tent 1254);
  - `playing` true: tries every 2 s, at ANY distance: ground (one frame, ~4 s), next frame the rest + IslandHorizon (index -1), then the lighthouse;
  - larch wood < 3600 m (default far setting) in a coroutine, pier and camp < 1800 m, the small docks < 1800 m of their own place;
  - never unloaded, only SetActive: details past 1800 m, land past 10 km;
  - after a LOAD: loose items kinematic (`Debugger.kinematicItemsTimer`) until it stands, 15 s at most ("the load hold let go").
- Cape Mercy starts on the same condition (playing, not currentlyLoading, every 2 s), so the order of the two is not fixed: both orders seen.
