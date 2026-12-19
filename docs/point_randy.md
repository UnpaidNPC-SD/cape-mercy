# Point Randy (easter egg) – design

Status: DESIGN APPROVED (2026-12-19). Read-only probe built (Landmarks/PointRandySurvey.cs), waiting for a game test.

## Idea
Randy Marsh (South Park) frozen in the snow, sitting, a snow globe on his head. Reference: the "frozen in the snow"
scene (user's Reddit screenshot). Place: near x -208, z -410 (easter egg map, see docs/monolith.md).

## Decisions (user)
- Pose: SITTING, slumped forward, sunk in a snow mound up to about the waist.
- Build it from the game's own NPC parts, not from our own primitives. The result is a Sailwind-style Randy; he is
  recognised by black hair, moustache, blue jacket, jeans, the pose and the snow globe, not by a cartoon face (accepted).
- Snow globe on his head with "Cape Mercy Grand Opening" or "Grand Opening": LATER step (ties in with
  "Collectables (snow globes)").
- Homage only: no textures, images or sounds taken from the show.

## Source: the game's modular characters
- `Modular_Characters` (scene file level24, material in sharedassets1): parts `Chr_Head_*` (23 male), `Chr_Eyebrow_*` (10),
  `Chr_FacialHair_*` (18), `Chr_Hair_*`, `Chr_Torso_*`, `Chr_Hips_*`, `Chr_Arm*`, `Chr_Hand*`, `Chr_Leg*`, attachments.
- No sitting animation found: bend the bones in code (hips, knees, spine, arms), then bake to ONE static mesh
  (SkinnedMeshRenderer.BakeMesh) – he is frozen, no animation needed.

## Our additions
- Icy blue-white tint, icicles on moustache and nose, frost on the clothes, snow mound (as the whale skeleton is sunk).
- Optional: quiet wind / teeth-chattering loop via CapeMercySfx.EasterEggLoop (our own sound, not from the show).
- Later: the snow globe on the head bone (glass sphere – check which transparent shader the game has; base cylinder;
  text drawn on a generated texture; tiny scene + snowflakes inside).

## Open questions (need a one-off in-game probe)
1. Are the Chr_* parts loaded when Cape Mercy is built (Resources.FindObjectsOfTypeAll), or must level24 be loaded?
2. Can hair / skin / clothes colours be changed through material properties?
3. Which part numbers give black hair + moustache + jacket + trousers? (dump names, then pick)
