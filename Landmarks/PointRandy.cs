using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Easter egg "Point Randy" (docs/point_randy.md): a frozen man sitting on a rock. The figure is a copy of one of
    // the game's modular NPCs with its own parts switched on, posed once by turning the bones (no animation).
    internal static class PointRandy
    {
        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<float> _x, _z, _bearing;

        private static Transform _site;   // waits for a template NPC while _pending
        private static bool _pending;
        private static float _nextTry;
        private static int _tries;

        private static readonly string[] Common =
        {
            "Chr_HandLeft_Male_00", "Chr_HandRight_Male_00", "Chr_ArmLowerLeft_Male_00", "Chr_ArmLowerRight_Male_00",
            "Chr_Eyebrow_Male_05"
        };
        private static readonly string[] Outfit =
        {
            "Chr_LegRight_Male_04", "Chr_LegLeft_Male_04", "Chr_Hips_Male_08", "Chr_ArmUpperLeft_Male_20",
            "Chr_ArmUpperRight_Male_20", "Chr_Torso_Male_27", "Chr_FacialHair_Male_08", "Chr_Head_Male_00", "Chr_Hair_10"
        };

        internal static void BindConfig(ConfigFile cfg)
        {
            _enabled = cfg.Bind("PointRandy", "Enabled", true, "Build the frozen man of Point Randy.");
            _x = cfg.Bind("PointRandy", "X", -211.4f, "Island-local position.");
            _z = cfg.Bind("PointRandy", "Z", -435.3f, "Island-local position.");
            _bearing = cfg.Bind("PointRandy", "Bearing", 0f, "Direction he looks (0 = north).");
        }

        // after the ice and the rocks are built (he sits on the highest thing near the spot)
        internal static string Build(Transform island)
        {
            if (_enabled == null || !_enabled.Value) return "Point Randy: switched off";
            // the highest solid point within 1.5 m of the spot: the top of the rock there
            Physics.SyncTransforms();
            float y = float.MinValue, px = _x.Value, pz = _z.Value;
            string on = "nothing";
            for (float dx = -1.5f; dx <= 1.5f; dx += 0.25f)
                for (float dz = -1.5f; dz <= 1.5f; dz += 0.25f)
                {
                    if (dx * dx + dz * dz > 2.25f) continue;
                    Vector3 o = island.TransformPoint(new Vector3(_x.Value + dx, 60f, _z.Value + dz));
                    foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        float top = island.InverseTransformPoint(h.point).y;
                        if (h.collider.transform.IsChildOf(island) && top > y && top < 8f)
                        { y = top; px = _x.Value + dx; pz = _z.Value + dz; on = h.collider.name; }
                    }
                }
            if (y == float.MinValue) y = 1f;

            var site = new GameObject("Cape Mercy Point Randy");
            site.transform.SetParent(island, false);
            site.transform.localPosition = new Vector3(px, y, pz);
            site.transform.localRotation = Quaternion.Euler(0f, _bearing.Value, 0f);
            _site = site.transform;
            _pending = true;
            _tries = 0;
            return string.Format("Point Randy: seat at x {0:F1}, z {1:F1}, height {2:F2} m on '{3}'; the figure follows when an NPC template is loaded",
                px, pz, y, on);
        }

        internal static void Tick()
        {
            if (!_pending || _site == null || Time.time < _nextTry) return;
            _nextTry = Time.time + 5f;
            GameObject template = Template();
            if (template == null)
            {
                if (++_tries == 60) { _pending = false; Plugin.Note("WARNING: Point Randy: no NPC template found."); }
                return;
            }
            _pending = false;
            string a = Figure(template);
            Plugin.Note("Cape Mercy Point Randy: built from '" + template.transform.root.name + "': " + a + ".");
        }

        // best: the merchant who really wears this outfit (his materials are then the right ones), else any loaded NPC
        private static GameObject Template()
        {
            return Resources.FindObjectsOfTypeAll<Animator>()
                .Select(an => an.gameObject)
                .Where(g => g.name.StartsWith("Modular NPC", StringComparison.Ordinal))
                .Where(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.name == "Chr_Torso_Male_27"))
                .OrderByDescending(g => (g.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Any(r => r.name == "Chr_Torso_Male_27" && r.gameObject.activeSelf) ? 2 : 0) + (g.activeInHierarchy ? 1 : 0))
                .FirstOrDefault();
        }

        // ------------------------------------------------------------ the sitting figure
        private static string Figure(GameObject template)
        {
            var seat = new GameObject("randy");
            seat.transform.SetParent(_site, false);

            // copied under an inactive holder, so no script of the NPC ever runs
            var holder = new GameObject("randy body");
            holder.SetActive(false);
            holder.transform.SetParent(seat.transform, false);
            GameObject body = UnityEngine.Object.Instantiate(template, holder.transform);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            body.SetActive(true);
            foreach (MonoBehaviour mb in body.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) UnityEngine.Object.DestroyImmediate(mb);
            foreach (Animator an in body.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(an);
            foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var wanted = new HashSet<string>(Common.Concat(Outfit));
            var mats = new Dictionary<Material, Material>();   // the NPC's own material -> our frosted copy
            string used = "";
            int on = 0;
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                bool use = wanted.Contains(r.name);
                r.gameObject.SetActive(use);
                if (!use) continue;
                for (Transform p = r.transform.parent; p != null && p != body.transform; p = p.parent) p.gameObject.SetActive(true);
                r.enabled = true;
                Material own = r.sharedMaterial, frosted = null;
                if (own != null && !mats.TryGetValue(own, out frosted))
                {
                    mats[own] = frosted = Frozen(own);
                    used += " '" + own.name + "' (" + own.shader.name + ", texture " + (own.HasProperty("_MainTex") && own.mainTexture != null ? own.mainTexture.name : "-") + ")";
                }
                if (frosted != null) r.sharedMaterial = frosted;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) smr.updateWhenOffscreen = true;
                on++;
            }
            holder.SetActive(true);
            string missing = Pose(seat.transform, body.transform);
            return on + "/" + wanted.Count + " parts, materials:" + used + (missing.Length > 0 ? ", missing bones:" + missing : "");
        }

        private static Material Frozen(Material source)
        {
            var m = new Material(source) { name = "cape mercy point randy" };
            Paint(m, "_Color_Hair", new Color(0.03f, 0.025f, 0.025f), 0.08f);
            Paint(m, "_Color_Skin", new Color(0.82f, 0.66f, 0.60f), 0.35f);
            Paint(m, "_Color_Stubble", new Color(0.66f, 0.52f, 0.48f), 0.35f);
            Paint(m, "_Color_Primary", new Color(0.10f, 0.22f, 0.55f), 0.18f);    // jacket
            Paint(m, "_Color_Secondary", new Color(0.08f, 0.16f, 0.40f), 0.18f);
            Paint(m, "_Color_Leather_Primary", new Color(0.18f, 0.27f, 0.42f), 0.18f);
            Paint(m, "_Color_Leather_Secondary", new Color(0.14f, 0.18f, 0.28f), 0.18f);
            return m;
        }

        private static void Paint(Material m, string prop, Color c, float frost)
        {
            if (m.HasProperty(prop)) m.SetColor(prop, Color.Lerp(c, new Color(0.80f, 0.90f, 1f), frost));
        }

        // Sitting on a rock, shins hanging, slumped forward. Directions are in the seat's own space (z = forward), so the pose does
        // not depend on the template's rest pose or bone axes.
        private static string Pose(Transform seat, Transform body)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in body.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            string missing = "";
            Func<string, Transform> bone = n =>
            {
                Transform t;
                if (bones.TryGetValue(n, out t)) return t;
                missing += " " + n;
                return null;
            };
            Action<string, float> lean = (n, deg) =>
            {
                Transform t = bone(n);
                if (t != null) t.rotation = Quaternion.AngleAxis(deg, seat.right) * t.rotation;
            };
            Action<string, string, Vector3> aim = (n, child, dir) =>
            {
                Transform t = bone(n), c = bone(child);
                if (t != null && c != null) t.rotation = Quaternion.FromToRotation(c.position - t.position, seat.TransformDirection(dir)) * t.rotation;
            };

            lean("Spine_01", 10f);
            lean("Spine_02", 10f);
            lean("Spine_03", 6f);
            lean("Neck", 8f);
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "_L" : "_R";
                float x = i == 0 ? -1f : 1f;
                aim("UpperLeg" + s, "LowerLeg" + s, new Vector3(0.22f * x, 0.05f, 1f));
                aim("LowerLeg" + s, "Ankle" + s, new Vector3(0f, -1f, 0.25f));
                aim("Shoulder" + s, "Elbow" + s, new Vector3(0.25f * x, -1f, 0.2f));
                aim("Elbow" + s, "Hand" + s, new Vector3(-0.15f * x, -0.55f, 1f));
            }

            Transform hips = bone("Hips");
            if (hips != null) body.position += seat.TransformPoint(new Vector3(0f, 0.12f, 0f)) - hips.position;
            return missing;
        }
    }
}
