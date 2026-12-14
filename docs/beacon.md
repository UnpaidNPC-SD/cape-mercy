# Whale-rib beacons (channel entrance, one on each side)

- PLAN: two beacons at the north channel entrance (centre line IslandIce.ChannelCenter, half width + 4 m), west one redder
  fire + red rope, east one paler. Steady flickering fire (no beams), glare ~2-2.5 km. Effects code does fire/light.
- Step 1 DONE: BeaconModel.cs (pure C#): 3 flat curved ribs (arc, lean 28 deg, tips ~6.7 m), rope lashing + iron bands where
  they touch, iron goblet (stem wedged in the gap, bowl at the lowest height with >= 5 cm air), 3 rim clips. Bowl 1.24 m across (user: min 65 cm, up to 2x). No stones: the feet stand in the ice (placing code sinks them ~0.3 m).
  Offline: `tools\build-check.ps1 -CheckArgs beacon` -> rajzok\csontjelzofeny_nyugati/keleti.png, NO FAULTS.
- Step 2-4 DONE (untested in game): Beacon.cs. Entrance = first z on the channel centre line where the open ice's edge is
  [Beacon] EntranceBack (30 m) away; towers at centre +- (half width + [Beacon] Offset 11 m = the ice wall's crest). Built in
  Island.BuildIce after the ice; feet found by raycast on layer 14, lowest foot sunk 0.3 m; children of "Cape Mercy ice (uszo)"
  so IceTide moves them. MeshCollider from bone+iron triangles. Fire = own particle system (additive, Lighthouse.GlowTexture),
  point light (range 25, only within range+120 m of the camera), far glow billboard (GlareSize 0.5 deg, GlareMaxDistance
  2500 m, hidden behind layer-14 hills). West [Beacon] LeftColor red-orange + red rope, east RightColor pale yellow.
  Beacon.Blocks keeps rocks away. Report line in the log: "Cape Mercy beacons: ...".
- Open: smoke, game test (placement on the wall, fire look, glow range), maybe a lit-from-the-fire glow on the bowl.
