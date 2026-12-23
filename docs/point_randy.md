# Point Randy (easter egg) – design

Status: in game (Landmarks/PointRandy.cs): one figure (rs_merchant_fa outfit, picked by the user), no hat, sitting on
the rock at x -211.4, z -435.3, faces 193 deg, no snow mound. Clothes: material is Standard + texture NPC_Medi, so the
colour patches are repainted in a texture copy (upper body and legs separately). Next: judge colours, icicles, snow globe.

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

## Pitfall
- Fog: the template's Standard shader may have no fog (a black dot from afar), see fittings.md, "Fog".
- RockSnow removes stones lower than the snow depth in winter: the seat stone is kept by PointRandy.KeepsRock,
  otherwise he hangs in the air.

## Our additions
- Icy blue-white tint, icicles on moustache and nose, frost on the clothes, snow mound (as the whale skeleton is sunk).
- Optional: quiet wind / teeth-chattering loop via CapeMercySfx.EasterEggLoop (our own sound, not from the show).
- Later: the snow globe on the head bone (glass sphere – check which transparent shader the game has; base cylinder;
  text drawn on a generated texture; tiny scene + snowflakes inside).

## Probe result (2026-12-19, CapeMercy_npc_survey.txt)
- Characters ("Modular NPC" + Animator) are loaded without visiting a port: BOAT NPC * and island port dudes in scene
  'the ocean', zw_merch_* as assets. Use one of these as the template.
- All Chr_* meshes are NOT readable: do not merge/bake. Instantiate the whole character, disable the Animator, pose the
  bones and keep the SkinnedMeshRenderers.
- Colours: shader SyntyStudios/CustomCharacter has _Color_Primary/_Secondary/_Leather_*/_Hair/_Skin/_Stubble/_Eyes
  (copy the material, then set). Parts: Chr_Hair_01-38, Chr_FacialHair_Male_01-18, Chr_Head_Male_00-22.
- Bones: Root/Hips/Spine_01..03/Neck, Clavicle_L/R, Shoulder_L/R (leg and arm bone names: read from the copy).
- Open: which torso/legs/hair/moustache numbers look most like Randy (try in game).
