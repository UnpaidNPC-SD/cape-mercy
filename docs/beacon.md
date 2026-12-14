# Whale-rib beacons (channel entrance, one on each side)

- PLAN: two beacons at the north channel entrance (centre line IslandIce.ChannelCenter, half width + 4 m), west one redder
  fire + red rope, east one paler. Steady flickering fire (no beams), glare ~2-2.5 km. Effects code does fire/light.
- Step 1 DONE: BeaconModel.cs (pure C#): 3 flat curved ribs (arc, lean 28 deg, tips ~6.7 m), rope lashing + iron bands where
  they touch, iron goblet (stem wedged in the gap, bowl at the lowest height with >= 5 cm air), 3 rim clips. Bowl 1.24 m across (user: min 65 cm, up to 2x). No stones: the feet stand in the ice (placing code sinks them ~0.3 m).
  Offline: `tools\build-check.ps1 -CheckArgs beacon` -> rajzok\csontjelzofeny_nyugati/keleti.png, NO FAULTS.
- Open: Beacon.cs (config, placement on the ice wall, collider, Blocks), fire/light/glare, docs/code-map + roadmap.
