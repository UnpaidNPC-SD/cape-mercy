# Snow globes (collectables)

Current state only; history = git.

- Model: Props/Models/SnowGlobeModel.cs (pure C#). Drawing: `tools\build-check.ps1 -CheckArgs globe` -> rajzok/hogomb.png
  (the picture draws the glass see-through). Size is set by GlassD = Ø250 (everything scales with it): about 306 mm high,
  base Ø292; diorama space about Ø135 x 160 mm, standing on MountY.
- Game item: Props/Collectables/SnowGlobe.cs. Copy of item 138 "model ship junk (small)" (plain ShipItem), looks replaced
  by one mesh with a submesh per material on the item's root renderer (GoPointerButton needs a Renderer there), children
  and colliders removed, one BoxCollider. Mass 1.2, value 900; inventoryScale shrunk by 130/GlassD. Slot: first free of 449..446 (440-449 kept for globes).
- Glass: Lighthouse.GlassMaterial (Standard fade, see effects.md), alpha 0.13; the inside of the far wall drawn first.
- Test: [Test] SpawnSnowGlobeKey = J (internal cfg) spawns one in front of the player (sold, registered for saving).
- Item physics (game): ShipItem.Awake makes its root collider a trigger; ItemRigidbody (a separate object) copies that
  Box/Mesh/Capsule collider and holds the Rigidbody; the item follows it. Pitfall: keep the pivot in the MIDDLE of the item
  (the mesh is shifted down by Height/2) and keep the template's own BoxCollider, only resized (barrel style). With both,
  the user confirmed good physics (at the first, 16 cm size); before, it spun / flew off when put down.
- Hammer: SnowGlobeNailPatch (ShipItemHammer.CanNail) lets it be nailed down (vanilla: only big / wall items).
- NEW (to be tested): nailing with the hammer, the 25 cm size (held, put down, inventory), save/load keeps it.
- Next: dioramas (monolith first), shake snow (effects code), how to obtain (find / buy: user decides).
