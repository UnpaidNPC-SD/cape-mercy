# Game prop catalogue and showroom (see also ../PROPS_list.md)

- NEW (to be tested): timber from board STRIPS (user's idea, WoodSiding006 = 8 horizontal boards): [Textures] TimberTexture2
  WoodSiding006 + TimberBoards 8. TradeHouse.TimberStrips/Strip(): each board's clean middle half is stretched to the full
  board height (the dark mossy seams and rounded edges cut away), joins blended 5 px, then the building style. MB.Grain
  (only for _mTimber when strips are used): in Quad the uv is swapped so u (the grain) runs along the longer edge of every
  face (beams, posts, Pole/Cyl too). A pack without "siding" in its name is used as a plain picture.
- NEW (to be tested): PROP CATALOGUE + SHOWROOM (TradeHouse.Props.cs; user: collect the game's ready props for the fishing
  village). Offline name scan of the game's data files -> PROPS_catalogue.md (items + objects on other islands, M = Aestrin
  style preferred; the game has NO nets/buoys/traps/boats/harpoons/whale bones -> those stay code-built). In the game (built
  after the ICE + dock, it needs CapeMercyDock.IceEdgeZ): candidates = PrefabsDirectory items whose name starts with a word in PropItemWords + scene objects whose
  name (without " (n)") is in PropSceneNames; per name the first copyable one (static-batched = "Combined Mesh" cannot be
  copied). [Props] Catalogue -> BepInEx\CapeMercy_props.txt (number, source scene/item index, real size with the source's
  scale, tris, LOD, colliders, materials/shaders, particles/light/sound). [Props] Showroom: one copy of each (looks only, no
  colliders, max 14 x 16 x 14 m) in rows on the dock ice, running east from ShowroomX -150 (RowLength2 76 m); round 1 stood
  in open water (z 146 is past the ice edge), so now the LAST row stands just inside the ice edge (min IceEdgeZ over the rows' x
  range, ShowroomEdgeMargin 1.5 m) and the others go SOUTH of it with RowGap2 1.6 m free space (row depth = its deepest prop);
  the report gives the edge z and the rows' z. A dark plate under each and a TextMesh label "number name" (readable from the
  south). Both on by default for now; switch the showroom OFF once the user has chosen.
  Round 2 (game log: edge z 142.3, rows z 132.9..138.2 = on the ice; only "the ocean" scene's objects were found, the other
  islands' scenes are not loaded at build time). USER'S FIRST CHOICE (by showroom number 33, 32, 31, 30, 29, 26, 25, 24, 22,
  21, 47, 20, 16, 15, 11, 10, 5, 1, 51, 52, 34, 36) = [Props] Chosen, stored BY NAME (numbers can change): oakum, hammer, axe,
  pot big, pot, lantern M big, lantern oil bottle, lantern candle crate, basket A, crate of firewood, smoking rack M,
  stove_small_M, broom, chair M large 2, bucket, table M large, crate generic goods, barrel water, kettle M, salt barrel, oar,
  clock M. TradeHouse.ChosenProps (name -> source GameObject) is filled for placing them later; CHOSEN in the list file; the
  report says "chosen n/22" + NOT FOUND names. Round 3 (user: "the game has many more things, knives, bigger crates... I'd choose from those too"):
  PropItemWords widened (every crate/barrel/box, knives, tables, chairs, beds, stoves, lanterns, mugs, navigation tools, maps, paintings,
  pipes, tobacco...); [Props] ShowroomShows new (default) = every candidate NOT chosen yet, chosen = only the chosen, all (the old key
  ShowroomOnlyChosen is gone). The rows grow south from the ice edge (more rows now; the report gives their z).
  Round 4 (game: 186 in the showroom, 5 rows z 115.3..134.5, hidden by the houses; user: "put it round F9"): [Props] ShowroomCentre
  "-101.9,70.8" (the user's F9 behind the houses, island metres) = the block of rows centred there; empty = the old ice-edge layout.
  Rocks are built BEFORE the props, so PropsBlocks keeps a +-(RowLength/2+4) x +-18 m area round the centre free in advance.
  Round 5 (user: "take the showroom out"): [Props] Showroom2 = false (renamed key; the old Showroom=true in the cfg is ignored).
  The catalogue file is still written ([Props] Catalogue). Switch Showroom2 on to choose again.
- SHARED PROPS LIST (for every thread): PROPS_list.md = all 226 copyable game props by group (key for ItemKind, size, source,
  CHOSEN / USED where / not usable) + how to place them in code (ItemKind, PutItem, LayFlat, TableUpright). Refer to props by KEY,
  not by showroom number. Rebuild it from BepInEx\CapeMercy_props.txt when the catalogue changes. Backups: backup_2026-12-12_09_before_props,
  backup_2026-12-12_10_props_showroom, backup_2026-12-12_11_before_showroom_on_ice, backup_2026-12-12_12_showroom_on_ice.
