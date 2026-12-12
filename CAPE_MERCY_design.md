# CAPE MERCY (working name: Norrvik) – environment and geography design (v1.0, concept)

*The user's design, 2026-12-10. Addition: if it can be made without Unity, even better.*

## 1. Basic idea
A remote, harsh arctic island surrounded by a huge, continuous sea ice sheet, with a single sailable
passage on the north side into a sheltered port. Outside it a second, broken-up ice floe field where
navigation is still possible. The way to the port always leads to the north side.
Not a fantasy ice world, not an alpine landscape: a bare, rocky, low tundra island.

## 2. Area and proportions
~10 × 10 km (100 km²). Target: 12.5% land, 45% ice sheet, 42.5% outer ice field.
Island about 3.6 × 2.8 km; the exact coastline and zones are finalised during design.
(Built so far: an island of about 930 × 960 m from the user's height map.)

## 3. The land
Irregular, indented coastline. Bare, rocky; low–medium hills, gentle tundra plateaus, steep rocky
shores in places, frozen lakes, hollows. Little vegetation (low shrubs, lichen, grass). Snow-covered
and bare rocky parts alternate. Highest point about 80–120 m (the user later asked for a gentle island
with a peak of about 20–25 m).

## 4. Inner ice sheet
Encloses the land through 360°, no other passage. Not flat: large plates, long cracks, pile-ups, low
and high pressure ridges, steep ice walls in places, snow-filled hollows. Ridges mainly on the west and
north-west side. A massive, impassable obstacle.

## 5. Outer ice floe field
Broken ice: larger and smaller floes with open water between them, denser and sparser groups, sailable
lanes. Reachable from any direction, but in the end it leads to the north side of the ice sheet.

## 6. Harbour channel – the only entrance
In the northern part of the ice sheet, running north–south, not perfectly straight but easy to follow.
Originally 180–220 m wide, ~1.9 km long, 6–12 m deep (built: 25 ± 6 m wide, gently winding).
Piled-up ice on both sides, striking ice walls at the entrance; recognisable from the outer field.

## 7. The fishing village (Norrvik Havn)
North shore, at the inner end of the channel. Sheltered basin (250–300 m), wooden quays and piers,
fish store and processing, trade office, small shop and workshop, houses, nets and drying racks,
storehouses, lighting and navigation marks. 8–12 buildings; simple, a little worn.

## 8. Lighthouse
On the south-west shore, on a rocky rise, a distant navigation point (visible from the outer ice field
when arriving from the west). Separate smaller lights and navigation posts at the port entrance.

## 9. The Horror – a wreck frozen in the ice
In the outer ice field, east or south-east, far from the village, in a small ice pool.
A 19th-century three-master, listing, one mast broken/fallen, torn rigging, abandoned.
(A nod to the Franklin expedition's ship Terror.) The crew's fate stays unexplained.

## 10. Wind
Prevailing: NW, W, SW. Stronger pile-ups and more exposed shores on the west/north-west side.
The entrance stays in the north in any case.

## 11. Mood
Cold, bare, isolated, calm but unfriendly, believable; rich in detail but not crowded.
Colours: bluish-white ice, dull white snow, grey rock, muted brown-green tundra.
Avoid: alpine mountains, dense forest, fantasy icebergs, too regular coastlines, a crowded village,
freely drifting ice floes.

## 11/b. Seasons (added 2026-12-10)
Two seasons, winter and summer, by the game's date. We have to define the year (e.g. how many game
days make a year), because Sailwind has no seasons of its own.
- Gradual change: the share of snow grows and shrinks with the date (in autumn it starts on the north
  slopes and higher parts, in spring it retreats).
- This can be combined with swapping the layer pictures (summer and winter texture sets) during play.
- Later: weather to match the season (snowfall).

## 12. Technique (original idea)
A fixed, hand-made world (no random generation). Originally: Unity Scene, Terrain, static ice meshes
with colliders, AssetBundle. The floes do not move.
The mod loads the finished world, places it and fits it into Sailwind's systems.
(Done instead: everything is built in code from fixed data files, without Unity.)

## 13. Principles
1. A continuous ice sheet on every side. 2. A single passage, in the north. 3. The channel runs
north–south. 4. The entrance is reachable from any direction across the outer field. 5. The ice sheet
is broken up by pile-ups and cracks. 6. Lighthouse on the south-west shore. 7. The Horror in the
eastern/south-eastern outer ice field. 8. A fixed, pre-made world.
