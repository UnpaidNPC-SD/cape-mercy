# Snow globes (collectables)

Current state only; history = git.

- Model: Props/Models/SnowGlobeModel.cs (pure C#). Drawing: `tools\build-check.ps1 -CheckArgs globe` -> rajzok/hogomb.png
  (the picture draws the glass see-through). Size is set by GlassD = Ø250 (everything scales with it): about 306 mm high,
  base Ø292; diorama space about Ø135 x 160 mm, standing on MountY.
- Kinds and dioramas: Props/Models/SnowGlobeDioramas.cs (pure C#). `All` = kind, title, FIXED item slot (saves keep it):
  448 monolith, 447 lighthouse, 446 king crab on a crab pot, 444 igloo, 443 wreck (very simple 3-masted brig: hull from
  the ice up, deck, 3 bare masts with yards, bowsprit, ice ridge; 1:280, the hull length sets the scale), 442 the Thing
  (ice block only, dark blot on its front, one leg out of the side, ice chips). 445 = bone Christmas tree (the market
  square tree, ChristmasTreeModel with coarser ribs RibRing 5 / RibSeg 8, lanterns as coloured boxes, no lights; 1:71,
  ~18k triangles; was the whale bones, dropped before release). Each diorama is built at real size
  (y 0 = its ground, front +z) and `Fit` shrinks it into the free space and stands it on the snow floor (scale in the
  log / picture output, 1:8 .. 1:280). Drawings: `-CheckArgs globe` (all) or `globe,<id>` -> rajzok/hogomb_<id>.png.
  Colours: `Look` (also used by the picture). No lights in the dioramas (user's choice).
- Game item: Props/Collectables/SnowGlobe.cs. One item per kind, copies of item 138 "model ship junk (small)" (plain
  ShipItem), looks replaced by one mesh with a submesh per material on the item's root renderer (GoPointerButton needs a
  Renderer there), children removed, the template's BoxCollider kept and resized. Mass 1.2, value 900 (all kinds);
  inventoryScale shrunk by 130/GlassD. A taken slot -> that kind is not made (log ERROR). Heaviest: Christmas tree
  ~18k, king crab ~12k triangles; 3 vertices per triangle, so over 65000 vertices the mesh switches to 32-bit indices.
- Pitfall: the game's own item list is 390 long, so slots 438-448 (thermometers, globes) exist only because Plugin.GrowItemList lengthens it (after 0.8.2).
  Before that they were missing for every player without a mod that lengthens the list before us (player log: all 9 'not free').
- Glass: Lighthouse.GlassMaterial (Standard fade, see effects.md), alpha 0.13; the inside of the far wall drawn first.
- Test: [Test] SpawnSnowGlobeKey = J (internal cfg) spawns the NEXT kind in front of the player each press (sold, saved).
- Item physics (game): ShipItem.Awake makes its root collider a trigger; ItemRigidbody (a separate object) copies that
  Box/Mesh/Capsule collider and holds the Rigidbody; the item follows it. Pitfall: keep the pivot in the MIDDLE of the item
  (the mesh is shifted down by Height/2) and keep the template's own BoxCollider, only resized (barrel style). With both,
  the user confirmed good physics (at the first, 16 cm size); before, it spun / flew off when put down.
- Hammer: SnowGlobeNailPatch (ShipItemHammer.CanNail) lets it be nailed down (vanilla: only big / wall items).
- Game round 1 (dioramas deployed): flake size good, but flakes flew out of the glass -> GlobeSnowKeeper (same file)
  puts any flake past 0.86 R back on that sphere each frame and kills its outward speed; start speed lowered.
- Game round 2: flakes stay inside (verified). Wreck masts moved to match the game wreck (even spacing z 9.5 / 0.5 / -7.8, middle tallest), deployed.
- Shake: right click with a globe in the hand (SnowGlobeShakePatch, ShipItem.OnAltActivate postfix; free for bought
  items). Effects/GlobeSnow.cs: one burst of 160 flakes (snowfall flake texture/material, render queue 2990 = before the
  glass), local space, damped, sinking 1.6 cm/s with swirl, they settle on a collision plane at the snow floor, fade at
  6-9 s. Made on the first shake, reused. No on-screen "shake" hint (the game has no hint text for held items).
  Watch: DeftHands also uses right click on some held items.
- Verified in game: the bone Christmas tree globe.
- Collectibles only, never sold (user). Kinds now: monolith, lighthouse, kingcrab "Grand Opening", xmastree, igloo,
  wreck "Error", thing; the empty test globe (449) is dropped.
- Places: Props/Collectables/SnowGlobeSpots.cs. lighthouse = its bench; kingcrab = on Point Randy's head (small invisible
  collider); xmastree = under the tree; igloo = between the three; wreck = chart table beside the map; thing = in front
  of the ice block; monolith = at its foot. Not in the save until first picked up (modData "CapeMercy.Globe.<id>").
  NEW (deployed, to be tested).
- Found, then left loose and destroyed by the game (over 800 m from the player): back at its first place (LostFinds.cs removes the "found" note). To be tested.
- Label: the kind's title in GoPointerButton.description (set on the item prototype).
- Pitfall: never call AccessTools.FieldRefAccess in a per-frame path: it builds a new dynamic method every call and the frame time grows (SnowGlobeSpots.Watch went 1 -> 4 ms in minutes). Cache it once.
