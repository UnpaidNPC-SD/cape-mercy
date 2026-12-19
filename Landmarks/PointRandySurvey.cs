using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using UnityEngine;

namespace LampOilIsland
{
    // READ-ONLY probe for Point Randy (docs/point_randy.md): which modular NPC parts are loaded, how they are built
    // (bones, materials, colour properties) and what the loaded NPCs wear. It changes nothing in the game.
    // Writes BepInEx\CapeMercy_npc_survey.txt at game start and on the survey key (F9).
    internal static class PointRandySurvey
    {
        // colour properties of the usual modular-character shader, listed if the material has them
        private static readonly string[] ColorProps =
        {
            "_Color", "_Color_Primary", "_Color_Secondary", "_Color_Leather_Primary", "_Color_Leather_Secondary",
            "_Color_Metal_Primary", "_Color_Hair", "_Color_Skin", "_Color_Stubble", "_Color_Scar", "_Color_BodyArt", "_Color_Eyes"
        };

        internal static void Tick()
        {
            if (ShopSurvey.CfgKey != null && Input.GetKeyDown(ShopSurvey.CfgKey.Value)) Run("key pressed");
        }

        internal static void Run(string why)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Cape Mercy - NPC part survey (read-only)   trigger: " + why + "   " + DateTime.Now.ToString("HH:mm:ss"));

                var parts = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>()
                    .Where(r => r.name.StartsWith("Chr_", StringComparison.Ordinal)).ToList();
                sb.AppendLine("Chr_* skinned renderers loaded: " + parts.Count);

                Roots(sb, parts);
                Catalogue(sb, parts);
                Materials(sb, parts);

                string path = Path.Combine(Paths.BepInExRootPath, "CapeMercy_npc_survey.txt");
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
                Plugin.Note("NPC survey written: " + path + " (" + parts.Count + " parts)");
            }
            catch (Exception e)
            {
                Plugin.Note("ERROR in the NPC survey: " + e);
            }
        }

        // every character (the object holding Modular_Characters) and the parts it has switched on
        private static void Roots(StringBuilder sb, List<SkinnedMeshRenderer> parts)
        {
            sb.AppendLine();
            sb.AppendLine("== CHARACTERS");
            var groups = parts.GroupBy(r => Root(r.transform)).ToList();
            sb.AppendLine("count: " + groups.Count);
            int shown = 0;
            foreach (var g in groups)
            {
                if (++shown > 25) { sb.AppendLine("... (more not listed)"); break; }
                Transform t = g.Key;
                sb.AppendLine();
                sb.AppendLine("-- " + PathOf(t) + "  scene '" + (t.gameObject.scene.IsValid() ? t.gameObject.scene.name : "(asset)")
                    + "'  active=" + t.gameObject.activeInHierarchy + "  parts=" + g.Count()
                    + "  animator=" + (t.GetComponentInChildren<Animator>(true) != null));
                foreach (var r in g.Where(r => r.gameObject.activeSelf))
                    sb.AppendLine("     on: " + r.name);
            }

            // bone names of one character, needed to pose him sitting
            var first = parts.FirstOrDefault(r => r.name.StartsWith("Chr_Torso") && r.rootBone != null);
            if (first == null) return;
            sb.AppendLine();
            sb.AppendLine("== BONES of " + first.name + " (root bone " + first.rootBone.name + ")");
            foreach (Transform b in first.bones)
                if (b != null) sb.AppendLine("     " + b.name + "  <- " + (b.parent != null ? b.parent.name : "-"));
        }

        private static void Catalogue(StringBuilder sb, List<SkinnedMeshRenderer> parts)
        {
            sb.AppendLine();
            sb.AppendLine("== PART NAMES (unique; 'readable' = mesh data can be read by the mod)");
            foreach (var g in parts.GroupBy(r => r.name).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                Mesh m = g.First().sharedMesh;
                sb.AppendLine("  " + g.Key + (m == null ? "  no mesh" : "  verts=" + m.vertexCount + " readable=" + m.isReadable));
            }
        }

        private static void Materials(StringBuilder sb, List<SkinnedMeshRenderer> parts)
        {
            sb.AppendLine();
            sb.AppendLine("== MATERIALS");
            var mats = parts.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
            foreach (Material m in mats.Take(20))
            {
                sb.AppendLine("-- " + m.name + "  shader '" + m.shader.name + "'"
                    + (m.HasProperty("_MainTex") && m.mainTexture != null ? "  texture " + m.mainTexture.name : ""));
                foreach (string p in ColorProps)
                    if (m.HasProperty(p)) sb.AppendLine("     " + p + " = " + m.GetColor(p));
            }
        }

        private static Transform Root(Transform t)
        {
            for (Transform x = t; x != null; x = x.parent)
                if (x.name.StartsWith("Modular_Characters", StringComparison.Ordinal))
                    return x.parent != null ? x.parent : x;
            return t.parent != null ? t.parent : t;
        }

        private static string PathOf(Transform t)
        {
            string s = t.name;
            for (int i = 0; t.parent != null && i < 10; i++) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }
    }
}
