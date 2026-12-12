# Textures and painterly style

- NEW (to be tested): real wood pictures from the user (zips in the plugin's CapeMercy folder, extracted to
  CapeMercy\textures): TradeHouse.Textures.cs, [Textures] FloorTexture Planks023A (indoor floors), DeckTexture
  Planks023B (outdoor planks: porches, walkways, slipways, whale deck = _mDeck), PileTexture Wood060 (Pile() piles AND
  the dock posts in CapeMercyDock), RoofTexture WoodSiding013 (all roofs). Piles/roofs are TURNED 90 deg (Turn():
  transpose; normal map x/y swapped) so the grain runs up the pile and the shingle rows run along the ridge.
- NEW (to be tested): round 2 of the user's pictures: [Textures] WallTexture WoodSiding005 (house walls, horizontal siding),
  StoneTexture Bricks102 (plinths), TimberTexture Wood098 (beams/posts/doors/furniture + lighthouse door), IronTexture
  Metal053C (tinted darker; houses + lighthouse), CopperTexture Metal047B (lighthouse roof), NetTexture Net004B (alpha from
  _Opacity.jpg, cutout, 1 m per picture), RopeTexture Rope001 (_mRope), LogsTexture Logs001 (woodshed stacks).
  [Lighthouse] WallTexture2 PaintedPlaster017, BaseTexture2 Bricks102 (renamed keys). Every pack falls back to the drawn one.
- NEW (to be tested): PAINTERLY style (user: Cape Mercy looked too realistic next to the game's hand-painted look; they
  sent game screenshots: flat colour patches, soft gradients, sharp simple edges, weak relief). IslandTerrain.Painterly()
  runs in LoadColor/LoadNormal: block average (soft), Kuwahara filter (paint radius; flat patches, edges kept, wraps for
  tiling), contrast towards the mean, saturation; normals averaged + flattened. building=true for TradeHouse.Pack and
  Lighthouse.StoneMaterial, else ground/ice/floes. [Style] Painterly, BuildingSoftness 4, BuildingPaint 2,
  BuildingContrast 0.7, BuildingSaturation 0.85, BuildingRelief 0.35, GroundSoftness 4, GroundPaint 2, GroundContrast 0.8,
  GroundRelief 0.5. Preview: CapeMercy\stilus_elonezet.png (scratchpad stylepreview2.ps1).
- NEW (to be tested): lighthouse round 6 (user: the stone was far too warm, a small gap, wants RED STRIPES - a white
  tower is lost in the snow): [Lighthouse] RedStripes 3 (shaft 1.1..14.55 m in 2n+1 equal bands, odd ones red = copy of
  the wall material with StripeColor 0.62/0.13/0.11), plinth profile now closes inwards onto the shaft (was an open
  ring 0.07 m wide). Building stone (lighthouse granite + TradeHouse StoneTexture) hue-shifted to cold grey-blue
  (IslandTerrain.StoneHue, [Style] StoneColdness 0.85, brightness 0.9). Plinth looked pixelated close up ->
  [Style] BuildingSoftness2 2, BuildingPaint2 3 (renamed keys; 512 px pictures).
- DECK SEAMS (user, whale station in the game: the slipway planks did not look like planks, no lines between them):
  Planks023B has 12 evenly spaced boards per picture with very faint seams that the painterly style wipes out. TradeHouse.
  DeckSeams paints a dark seam between the rows after loading: [Textures] DeckBoards 12 (0 = off), DeckSeamWidth 4 (px of
  1024), DeckSeamDarkness 0.35; the deck picture now covers [Textures] DeckTileM 2 m (boards ~17 cm; was 1 m = 8 cm). Applies
  to every "deck" surface (porches, walkways, slipways, whale deck). On flat faces uv =
  (z, x), so the board rows run along house z (across the slipways, parallel to the cleats).
  User (game test): "the texture is good, use it for the other floors too": [Textures] FloorsLikeDeck true = the "floor"
  parts (indoor floors of the rule-based houses) use _mDeck and DeckTileM as well (FloorTexture only when false).
