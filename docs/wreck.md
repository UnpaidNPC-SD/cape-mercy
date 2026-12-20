# Wreck

- Wreck (Horror): built from the game's own ships at runtime (like Terra Incognita; idea only, no code copied).
  Own thread (Wreck). PLACE (user's F9, final, 2026-12-12): island-local x 865.2, z -588.6 (44.935 N, -2.904 E),
  1046 m from the centre, bearing 124 (SE), INSIDE the solid inner ice sheet ~137 m from its edge (edge at 1183 m
  there) - on purpose, the user did NOT want it near the edge. Nearest floe ~230 m. The village (bay) is ~1.2 km away
  behind the island. Vanilla boats in memory (scene names): dhow small/medium/large, junk small/medium/large,
  medi small/medium (Aestrin), no European three-master. User's choice: the BRIG ("medi medium") + a broken third mast stump.
  NEW (to be tested) Wreck.cs v1: Island.BuildIce calls Wreck.Build after the ice (ice top by a layer-14 raycast); not found
  -> Wreck.Tick retries every 15 s for 10 min. Copies the LOD0 MeshRenderers of the scene boat "BOAT <[Wreck] Boat>" (not
  NPC/WALK; SkipParts regex: sails, water masks, triggers...), materials copied + weathered ([Wreck] Weathering 0.35), all on
  layer 14, MeshColliders except NoColliderParts (ropes, yards...). Bow found by rudder/bowsprit ([Wreck] FlipBow). Pose:
  Heading 215, ListDeg 0 (upright; was 13 port), PitchDeg 0 (was 3, bow up). A live cfg file keeps old values: set them there too (game closed), waterline LiftM 0.4 above the ice top (waterline from the source's
  float height, or WaterlineM). Third mast: the main mast's lower mesh cut into a stump (StumpHeight 2.6 over the deck found by a
  ray onto the wreck, StumpSplinters 0.45, StumpAft 0.7 x fore-main distance aft of the main), the broken-off top lies across the
  low side down onto the ice (FallenMast); non-readable mesh -> a code-made spar. Survey of the source boat's parts ->
  BepInEx\CapeMercy_wreck_survey.txt; the report line gives size, masts, waterline, ice top, stump.
  Game round 1 (user: "the ship is atmospheric"; faults): white capsules = the game's climbing targets 'tp_target_*'
  (Default-Material) -> parts with Default-Material are skipped, SkipParts2 (renamed) adds tp_target|purchase|ui|fender (the
  shipyard's 'purchase boat UI' was copied too); floating coils = 'mooring_rope_*_right' thrown to the source's dock -> parts whose
  centre lies outside the hull ('.../hull' bounds + 0.6 m) are dropped (not sprit/stay/rig/shroud/rudder); the fallen mast was
  21.7 m sticking out -> [Wreck] FallenLength 8 (far end broken too). The brig has a HIDDEN mizzen option
  'structure_container/mast_mizzen_0' (z -10.44, 23.8 m, + metal_parts_002): [Wreck] StumpFrom = that, the stump + fallen piece are cut
  from it (and its bands) at its own place; the main-mast copy (StumpAft) is only the fallback. Brig (survey): 7.9 x 41 m with
  bowsprit, hull 29.7 m, masts fore z 6.6 / main -5.5, deck ~3.1 midships, quarterdeck ~4.6, waterline 1.82 over the keel,
  other hidden options: option_top_cabin, option_forecastle, mast_Back_1, crow's nests. Other mods' boats in memory too
  (SAN JUAN, ASTURIAS, SANTA MARIA) - not used.
  Game round 2: capsules gone; the right-side mooring coils still floated (the keep-list regex "rig" matched "right" -> now
  static_rig); the stump had a fan of bars from its top = the mizzen's own shrouds 'static_rig_011' cut with it -> rigging
  (static_rig|stay|shroud) is no longer taken from StumpFrom (kept: the mast, metal_parts_002, trim_007 chainwale).
  Game round 3: coils gone, stump good, but the fallen piece was missing ('fallen piece: NO renderers made'): the mast mesh
  has vertices only at its two ends, CutMast looked for vertices inside the band -> now by the mesh's height range.
  (The white dot seen on the hull is the game's crosshair, not a bug.)
  Game round 4: the fallen mast cut into the flared hull -> the direction is searched (heading more aft x flatter slope, OverlapCapsule
  against the wreck colliders, first 1.2 m skipped), the one with no hit and the end closest to the ice wins; log "still touches" if none. (to be tested)
  Later: torn sails/rigging,
  ice pressure ridge + snow drifts round the hull, snow on deck, horror mood (Effects thread).
  NEW (to be tested) ICE PRESSURE RIDGE (WreckIce.cs, called at the end of Wreck.TryBuild): a closed ring of snowy rubble mound
  (128 x 7 vertices, floe snow material via IceFloes.SnowMaterial, MeshCollider, layer 14) following the hull's waterline outline
  (hull box x [Wreck] IceRidgeHullFit 0.8, pointed ends). Highest at the bow ([Wreck] IceRidgeHeight 2.4), 0.7 on the low (list) side,
  low at the stern; width IceRidgeWidth 5.5 +-; its inner edge lies under the hull (height capped 0.9 m there, no poking through the
  deck). No ice blocks (the user disliked the dark ones). Report line: "pressure ridge: ...". Tune HullFit / Height / Width by eye.
  NEW (deployed, to be tested) CHART TABLE (WreckTable.cs): code-made table in the stern cabin at the user's F9 (island
  870.2, -577.8; fixed constants, moves only with the code). Floor = highest flat hull surface there with a ceiling; levels in the report
  ('chart table: ...'). Child 'map spot' (WreckTable.Spot) on the top: WreckChart lays the Cape Mercy chart there once per save (docs/shop-items.md).
  NO DECK SNOW: removed on the user's wish (both the grid and the visible-face version looked bad). Do not add it back unasked.
  Game round 5 (user: ridge reaches into the hull, deck snow looked like paper cut-outs): the ridge outline is now MEASURED: rays inwards
  from outside at 0.5/1.1/1.8/2.6 m over the ice (hull colliders), widest taken, 33 stations stern..bow, left/right separately (list);
  the ridge's inner edge starts at that line (low there, crest ~0.5 m out). Deck snow: grid 0.35 m, soft 0.4-wide thinning band instead of a
  hard noise edge. (to be tested) [Wreck] IceRidgeHullFit is no longer used.
  NEW (to be tested) TORN SAILS (WreckSails.cs, last step of Wreck.TryBuild): the game's sails are skinned cloth, so they are NOT copied; two code-made double-sided cloths with the source boat's 'sail_paint' material (weathered): gaff MAIN on the main mast (boom aft end drooped, gaff spar, 3 loose lines, cloth hangs from the gaff, lower edge ripped, holes, vertical slits = ribbons) and the JIB on the forestay (upper part only, tack at the bowsprit tip found from the 'sprit' parts). Hanging ends lean to the real down (ship lists). [Wreck] TornSails, SailBoomY 8.5, SailTear 0.5. Report: 'torn sails: ...'. Torn edge = F(u,v)>0 clipped on the grid triangles (smooth edge); sail tinted dirty cream + faint emission (it was black against the sky). Tune by eye; not yet: snow on the sails, more sails (fore square sails), torn rigging.
  NEW (to be tested) MODEL CAPTURE (class WreckCapture, at the top of WreckSails.cs; WreckCapture.cs is not in the ownership list): the user builds the full brig in the shipyard, presses [Wreck] CaptureKey (F10, Tick via Wreck.Tick) -> BepInEx\CapeMercy_wreck_model.bin (gzip) + CapeMercy_wreck_capture.txt (report). Static meshes are saved BY NAME (+ vertex count, bounds), skinned meshes (sails) are BAKED (BakeMesh, Unity 2019.1 has no useScale: scale/no-scale is picked by the bounds match). Boat = Shipyard.currentShip (private, by reflection), else the nearest 'BOAT ' object. Next: read the .bin in Wreck.TryBuild instead of the live boat (step 3); the file must reach the game folder (csproj copy line = coordinator proposal).

## Building from the captured model (to be tested)
- `WreckModel` (in WreckSails.cs) reads `BepInEx\CapeMercy_wreck_model.bin` (fresh F10 capture, ONLY if it holds the [Wreck] Boat; a 2026-12-16 F10 had caught the cog "medi small") or else `CapeMercy\wreck\model.bin` next to the DLL (repo copy; needs a csproj copy line = coordinator proposal).
- `Wreck.TryBuild` uses it when `FromCapturedModel` (default true): static meshes by name + vertex count + nearest bounds, baked sails rebuilt, materials copied by name with the saved colour. Parts matching `SkipCaptured` are left out. Falls back to the live boat if the file is missing/unreadable.
- Third mast stands as built unless `BreakThirdMast = true` (stump from the captured mizzen + fallen piece). Code-made torn sails are only used on the live-boat path.
- Open: baked sail placement/scale (BakeMesh on cloth; capture report showed 4-6 m bounds errors) must be checked in the game; survey file lists every part with its bounds.

## Round 6 (to be tested): hold cargo, tighter ice, bigger stripe
- WreckCargo.cs: real pickable items (crates/barrels of food, drink, firewood, medicine) on the hold floor; floor = ray down from waterline+0.8 on the hull colliders, roof check, box overlap; sold + RegisterToSave, skipped if a ShipItem already stands there. [Wreck] HoldCargo, HoldCargoMax. Pitfall: a save reload respawns crates that were taken away.
- Ridge now starts 0.3 m UNDER the hull and is measured at the ice contact line (heights 0.05/0.3/0.8), inner height 0.6 (cap 0.9): no water gap.
- White stripe: REMOVED (user, round 7).
- Round 7: hull 2 m deeper: new key [Wreck] WaterlineOverIceM -1.6 (old LiftM 0.4 stays orphaned in the live cfg). The ice sheet's top
  vertices under the hull (+1.8 m margin, hidden by the ridge) are pushed to ice-11 m (WreckIce.CutIce, collider updated). Ridge inner edge
  now on the hull's outermost planks (hs 0.05..1.5 m, d -0.05). Open: the hold is now below sea level, the game's sea may show in it.
- Round 8 (to be tested): the 2 m sink flooded the hold (sea inside, crates in the dark). Now key [Wreck] WaterlineVsIceM -0.75 (hull deeper than the first 0.4 over ice, but the deck stays above the sea). WreckCargo lays a dark plank floor at island-local y 0.25 (just over the sea), 4 warm point lights under the deck, crates only on that floor where they fit under the deck. Ice cut = triangles removed inside the hull outline (+0.3 m), not vertices moved; ridge min width 3.8 m covers the hole edge.

- Round 9: ice cut follows the hull at ice level only (stern hole was too wide); hold lights removed; cargo no longer reparented under shiftingWorld (items spawn at the root like the barrel, so labels work).
- Round 12 (verified in game): user: back to the first idea, NO ice cut (ice may run into the hull), ridge round it. CutIce, the tuck ring,
  skirt and overhang caps are gone. Ridge model faults fixed: point clusters + zero width at the tips (folds/hole at the stern), notches
  in the measured outline (offset rows crossed), winding decided by one vertex normal. Now: convex hull of the contact points (0.05/0.4 m
  over the ice), resampled evenly (160 points), outward normal checked against the middle, winding from the real face, inner edge 0.4 m
  inside the hull. Pitfall: keep the outline convex; a notch makes the offset rows cross.
  Verified in game: the ice sheet running through the hull (visible in the hold) is accepted; no ice cut wanted.
- STERN NAME (WreckName.cs, verified in game): "Error" hand-painted in white on the highest flat aft-facing panel of the stern centreline (rays from aft, run >= 0.45 m, width check). Letters = brush strokes painted into a texture at runtime (bristles, taper, wobble) + peeled spots and grime; Standard cutout quad 8 cm off the panel (3 cm vanished on a new save, probably sunk into the hull by rounding far from the origin; 8 cm confirmed in game). Vertices are written in local space, no world round trip. Report: 'stern name ...' (panel y, width, letter height).
- DIGGING TOOLS (WreckTools.cs, verified in game, with the village snow shovels): pickaxes + shovels (ToolModels.cs) round the hull after the ridge, two digging places; user: these two ONLY at the wreck. Snow shovels elsewhere: TradeHouse.ToolProps.cs.
