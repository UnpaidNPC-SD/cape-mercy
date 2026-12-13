# Sailwind internals we learned

SHARED FILE: only the coordinating session edits it. Other threads put a proposal in their reply or in their own topic file.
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
  object AddComponent returns null. (The Cape Mercy port was created at slot 34, the book on the crate.)
- ShipItem: spawn at the root (not under shiftingWorld), sold=true, then SaveablePrefab.RegisterToSave().
- Tamarack creates a port by adding Port, IslandEconomy, IslandMarket, IslandMarketWarehouseArea to an
  empty object in code (PortMake), with its own clickable trade office (EconomyUI is global).
