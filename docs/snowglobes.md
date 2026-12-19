# Snow globes (collectables)

Current state only; history = git.

- Model: Props/Models/SnowGlobeModel.cs (pure C#). Drawing: `tools\build-check.ps1 -CheckArgs globe` -> rajzok/hogomb.png
  (the picture draws the glass see-through). 159 mm high, base Ø152, glass Ø130; diorama space Ø70 x 83 mm, standing on MountY.
- Game item: Props/Collectables/SnowGlobe.cs. Copy of item 138 "model ship junk (small)" (plain ShipItem), looks replaced
  by one mesh with a submesh per material on the item's root renderer (GoPointerButton needs a Renderer there), children
  and colliders removed, one BoxCollider. Mass 1.2, value 900. Slot: first free of 449..446 (440-449 kept for globes).
- Glass: Lighthouse.GlassMaterial (Standard fade, see effects.md), alpha 0.13; the inside of the far wall drawn first.
- Test: [Test] SpawnSnowGlobeKey = J (internal cfg) spawns one in front of the player (sold, registered for saving).
- Item physics (game): ShipItem.Awake makes its root collider a trigger; ItemRigidbody (a separate object) copies that
  Box/Mesh/Capsule collider and holds the Rigidbody; the item follows it. Pitfall: keep the pivot in the MIDDLE of the item
  (the mesh is shifted down by Height/2); with the pivot at the bottom the globe spun in the air when put down and pushed
  the player (NOT confirmed: the template's own box is also off-centre, c(0,0.236,0), and the bug stayed). The template's
  BoxCollider is now kept and resized (barrel style). TEST probe SnowGlobeProbe (test-key globes only) logs "globe probe"
  lines for 20 s: held, body kinematic/speed/spin, what the body overlaps. Remove it once the cause is known. The log line "snow globe: template ..." lists the template's parts.
- NEW (to be tested): look of glass/brass/wood, pick-up, save/load keeps it.
- Next: dioramas (monolith first), shake snow (effects code), how to obtain (find / buy: user decides).
