using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using PsychoticLab;
using UnityEngine;

namespace LampOilIsland
{
    // The Inuit clothes for the PLAYER, if the mod "Sailwind Player Model" is installed: six more choices, always the last ones of
    // their rows, in its Character screen (Hood, Torso: two coats, Hips, Legs, Gloves). That mod offers what stands in the part lists of the
    // body it copied from the game, so our pieces are added to those lists; colours and patterns are then its own work. Its colours:
    // Cloth = coat, Trim = the pale inserts and the trousers, Leather = boots, mittens and bands, Metal = the fur.
    // Nothing of that mod is copied or saved; without it this file does nothing. An outfit saved with our pieces and loaded
    // without Cape Mercy only shows another piece there.
    internal static class InuitWearable
    {
        internal const string PlayerModelGuid = "com.diamondminer99.playermodel";
        private const string Mark = "Chr_CapeMercy_Inuit_";

        private static FieldInfo _template;
        private static GameObject _done, _failed;

        internal static void TryPatch()
        {
            try
            {
                if (!Chainloader.PluginInfos.ContainsKey(PlayerModelGuid)) return;
                Type body = AccessTools.TypeByName("SailwindPlayerModel.BodyTemplate"), look = AccessTools.TypeByName("SailwindPlayerModel.PlayerAppearance");
                MethodInfo ensure = body == null ? null : AccessTools.Method(body, "Ensure"), limbs = look == null ? null : AccessTools.Method(look, "PinUnexposedGroups");
                _template = body == null ? null : AccessTools.Field(body, "_template");
                if (ensure == null || limbs == null || _template == null)
                {
                    Plugin.Note("Inuit clothes for the player: this version of Sailwind Player Model is not known, they are not offered.");
                    return;
                }
                var h = new Harmony("hu.lampoilisland.hordo.playermodel");
                h.Patch(limbs, postfix: new HarmonyMethod(typeof(InuitWearable), nameof(AfterLimbs)));
                h.Patch(ensure, postfix: new HarmonyMethod(typeof(InuitWearable), nameof(AfterEnsure)));
                MethodInfo paint = AccessTools.Method(look, "ApplyPartColors");
                if (paint != null) h.Patch(paint, postfix: new HarmonyMethod(typeof(InuitWearable), nameof(AfterPartColors)));
                else Plugin.Note("Sailwind Player Model: the left leg's colours cannot be mended in this version.");
            }
            catch (Exception e) { Plugin.Note("ERROR: Inuit clothes for the player are not offered: " + e.Message); }
        }

        // the body all characters are copied from has just been made: add our pieces, once
        private static void AfterEnsure()
        {
            if (_done != null) return;
            var body = _template.GetValue(null) as GameObject;
            if (body == null || body == _failed) return;
            try
            {
                Plugin.Note("Inuit clothes for the player: " + Add(body));
                _done = body;
            }
            catch (Exception e) { _failed = body; Plugin.Note("ERROR: Inuit clothes for the player were not added: " + e); }
        }

        private static string Add(GameObject root)
        {
            CharacterCustomizer c = root.GetComponentInChildren<CharacterCustomizer>(true);
            if (c == null) return "the body has no CharacterCustomizer, not added";
            var plan = new List<KeyValuePair<List<GameObject>, SkinnedMeshRenderer>>();
            var made = new List<GameObject>();
            Transform body = c.transform;
            string missing = "";
            Action<List<GameObject>, string, OPart?, OPart?> piece = (list, name, part, also) =>
            {
                if (missing.Length > 0) return;
                if (list == null || list.Count == 0 || list[0] == null) { missing = " list for " + name; return; }
                string bones;
                SkinnedMeshRenderer r = InuitOutfit.Hang(body, Mark + name, t => part != null && t.part == part.Value || also != null && t.part == also.Value, Cell, c.mat, out bones);
                if (r == null) { missing = bones; return; }
                if (part == null) r.sharedMesh = null;   // an empty place: the piece beside it holds it all
                made.Add(r.gameObject);
                plan.Add(new KeyValuePair<List<GameObject>, SkinnedMeshRenderer>(list, r));
            };
            piece(c.allGender.headCoverings_No_Hair, "Hood", OPart.Hood, null);
            foreach (CharacterObjectGroups g in new[] { c.male, c.female })
            {
                string s = g == c.male ? "_Male" : "_Female";
                piece(g.torso, "Coat" + s, OPart.Coat, null);
                piece(g.torso, "CoatHoodDown" + s, OPart.Coat, OPart.HoodDown);   // after the plain one, whose number is in saved outfits
                piece(g.arm_Upper_Right, "SleeveRight" + s, OPart.SleeveR, null);
                piece(g.arm_Upper_Left, "SleeveLeft" + s, OPart.SleeveL, null);
                piece(g.arm_Lower_Right, "NoArmRight" + s, null, null);
                piece(g.arm_Lower_Left, "NoArmLeft" + s, null, null);
                piece(g.hand_Right, "MittenRight" + s, OPart.MittenR, null);
                piece(g.hand_Left, "MittenLeft" + s, OPart.MittenL, null);
                piece(g.hips, "Trousers" + s, OPart.Trousers, null);
                // both boots in the right one: that mod gives its colours for Legs only to the right leg's list
                // (AfterPartColors mends that, but saved outfits and a version it does not know are safe this way)
                piece(g.leg_Right, "Mukluks" + s, OPart.BootR, OPart.BootL);
                piece(g.leg_Left, "NoLeg" + s, null, null);
                if (g.leg_Right.Count != g.leg_Left.Count) missing = " equal numbers of left and right legs";
            }
            if (missing.Length > 0)   // all or nothing
            {
                foreach (GameObject g in made) UnityEngine.Object.DestroyImmediate(g);
                return "not added, missing:" + missing;
            }
            foreach (KeyValuePair<List<GameObject>, SkinnedMeshRenderer> p in plan)
            {
                // beside the game's own parts: the game builds its lists anew from the children of this object, in their order
                GameObject go = p.Value.gameObject;
                go.transform.SetParent(p.Key[0].transform.parent, true);
                go.transform.SetAsLastSibling();
                go.SetActive(false);
                p.Key.Add(go);
            }
            return plan.Count + " parts added to the Character screen (the last choice of Hood, Hips, Legs and Gloves, the last two of Torso).";
        }

        // Arms (and hands without chosen gloves) are not chosen by the player: that mod takes them by the number of the torso,
        // counted round. Our coat gets our sleeves, and every other torso exactly the arms it had without our pieces.
        private static void AfterLimbs(CharacterCustomizer c, bool rightHandPicked, bool leftHandPicked)
        {
            try
            {
                CharacterObjectGroups g = c.isFemale ? c.female : c.male;
                if (g == null || g.arm_Upper_Right == null || !Ours(g.arm_Upper_Right)) return;
                int torso = Mathf.Max(0, c.isFemale ? c.femaleTorso : c.maleTorso);
                bool coat = torso < g.torso.Count && IsOurs(g.torso[torso]);
                Func<List<GameObject>, int, int> pick = (l, now) => !Ours(l) ? now : coat ? l.Count - 1 : torso % (l.Count - 1);
                if (c.isFemale)
                {
                    c.femaleArm_Upper_Right = pick(g.arm_Upper_Right, c.femaleArm_Upper_Right); c.femaleArm_Upper_Left = pick(g.arm_Upper_Left, c.femaleArm_Upper_Left);
                    c.femaleArm_Lower_Right = pick(g.arm_Lower_Right, c.femaleArm_Lower_Right); c.femaleArm_Lower_Left = pick(g.arm_Lower_Left, c.femaleArm_Lower_Left);
                    if (!rightHandPicked) c.femaleHand_Right = pick(g.hand_Right, c.femaleHand_Right);
                    if (!leftHandPicked) c.femaleHand_Left = pick(g.hand_Left, c.femaleHand_Left);
                }
                else
                {
                    c.maleArm_Upper_Right = pick(g.arm_Upper_Right, c.maleArm_Upper_Right); c.maleArm_Upper_Left = pick(g.arm_Upper_Left, c.maleArm_Upper_Left);
                    c.maleArm_Lower_Right = pick(g.arm_Lower_Right, c.maleArm_Lower_Right); c.maleArm_Lower_Left = pick(g.arm_Lower_Left, c.maleArm_Lower_Left);
                    if (!rightHandPicked) c.maleHand_Right = pick(g.hand_Right, c.maleHand_Right);
                    if (!leftHandPicked) c.maleHand_Left = pick(g.hand_Left, c.maleHand_Left);
                }
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR: the arms of the Inuit coat could not be set: " + e.Message); }
        }

        // That mod gives the colours chosen for Legs to the right leg only, with every trousers and boots of the game too: the left
        // leg gets the same here. (It has just painted all right legs alike, so the first one tells the colours.)
        private static void AfterPartColors(CharacterCustomizer c)
        {
            try
            {
                CharacterObjectGroups g = c == null ? null : c.isFemale ? c.female : c.male;
                if (g == null || g.leg_Right == null || g.leg_Left == null) return;
                SkinnedMeshRenderer from = null;
                foreach (GameObject o in g.leg_Right) if (o != null && (from = o.GetComponent<SkinnedMeshRenderer>()) != null) break;
                if (from == null) return;
                MaterialPropertyBlock block = null;
                if (from.HasPropertyBlock()) { block = new MaterialPropertyBlock(); from.GetPropertyBlock(block); }
                foreach (GameObject o in g.leg_Left)
                {
                    SkinnedMeshRenderer to = o == null ? null : o.GetComponent<SkinnedMeshRenderer>();
                    if (to != null && (block != null || to.HasPropertyBlock())) to.SetPropertyBlock(block);
                }
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR: the left leg could not be coloured: " + e.Message); }
        }

        private static bool Ours(List<GameObject> l) { return l != null && l.Count > 1 && IsOurs(l[l.Count - 1]); }
        private static bool IsOurs(GameObject g) { return g != null && g.name.StartsWith(Mark, StringComparison.Ordinal); }

        // The game's character shader colours by place in one 1024 x 1024 picture; these are the middles of its plain patches (pixels
        // from the top left, read off the game's picture with all colours painted in).
        private static readonly Vector2 Primary = At(305, 647), Secondary = At(350, 647), Leather1 = At(396, 647), Leather2 = At(441, 647),
            Metal1 = At(305, 692), Metal2 = At(350, 692), MetalDark = At(396, 692);

        private static Vector2 At(float x, float y) { return new Vector2(x / 1024f, 1f - y / 1024f); }

        internal static Vector2 Cell(OTri t)
        {
            bool boot = t.part == OPart.BootR || t.part == OPart.BootL, mitten = t.part == OPart.MittenR || t.part == OPart.MittenL;
            switch (t.color)
            {
                case InuitOutfitGeom.Hide: return Primary;
                case InuitOutfitGeom.Pale: return mitten ? Leather1 : t.part == OPart.Trousers ? Primary : Secondary;
                case InuitOutfitGeom.White: return Secondary;
                case InuitOutfitGeom.Dark: return MetalDark;
                case InuitOutfitGeom.Ruff: return Metal1;
                case InuitOutfitGeom.Ruff2: return Metal2;
                case InuitOutfitGeom.Red: return boot ? Primary : Leather1;
                case InuitOutfitGeom.Seal: return mitten ? Leather2 : Leather1;
                default: return Leather2;
            }
        }
    }
}
