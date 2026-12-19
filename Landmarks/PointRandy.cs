using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Easter egg "Point Randy" (docs/point_randy.md): a frozen man sitting in a snow mound. The figure is a copy of one of
    // the game's modular NPCs with its own parts switched on, posed once by turning the bones (no animation).
    // FIRST VERSION: two outfits side by side (A, B) so the user can pick one.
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
        private static readonly string[] OutfitA =
        {
            "Chr_LegRight_Male_11", "Chr_LegLeft_Male_11", "Chr_Hips_Male_03", "Chr_ArmUpperLeft_Male_10",
            "Chr_ArmUpperRight_Male_10", "Chr_Torso_Male_11", "Chr_FacialHair_Male_09", "Chr_Head_Male_01", "Chr_Hair_02"
        };
        private static readonly string[] OutfitB =
        {
            "Chr_LegRight_Male_04", "Chr_LegLeft_Male_04", "Chr_Hips_Male_08", "Chr_ArmUpperLeft_Male_20",
            "Chr_ArmUpperRight_Male_20", "Chr_Torso_Male_27", "Chr_FacialHair_Male_08", "Chr_Head_Male_00", "Chr_Hair_10"
        };

        internal static void BindConfig(ConfigFile cfg)
        {
            _enabled = cfg.Bind("PointRandy", "Enabled", true, "Build the frozen man of Point Randy.");
            _x = cfg.Bind("PointRandy", "X", -208f, "Island-local position.");
            _z = cfg.Bind("PointRandy", "Z", -410f, "Island-local position.");
            _bearing = cfg.Bind("PointRandy", "Bearing", 0f, "Direction he looks (0 = north).");
        }

        // after the ice is built (he sits on the ice top, layer-14 raycast)
        internal static string Build(Transform island)
        {
            if (_enabled == null || !_enabled.Value) return "Point Randy: switched off";
            Vector3 o = island.TransformPoint(new Vector3(_x.Value, 60f, _z.Value));
            float best = float.MaxValue, y = 1f;
            foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 120f, 1 << 14, QueryTriggerInteraction.Ignore))
                if (h.distance < best) { best = h.distance; y = island.InverseTransformPoint(h.point).y; }

            var site = new GameObject("Cape Mercy Point Randy");
            site.transform.SetParent(island, false);
            site.transform.localPosition = new Vector3(_x.Value, y, _z.Value);
            site.transform.localRotation = Quaternion.Euler(0f, _bearing.Value, 0f);
            _site = site.transform;
            _pending = true;
            _tries = 0;
            return string.Format("Point Randy: site at x {0:F1}, z {1:F1}, ice top {2:F2} m; figures follow when an NPC template is loaded",
                _x.Value, _z.Value, y);
        }

        internal static void Tick()
        {
            if (!_pending || _site == null || Time.time < _nextTry) return;
            _nextTry = Time.time + 5f;
            GameObject template = Template();
            Material skin = CharacterMaterial();
            if (template == null || skin == null)
            {
                if (++_tries == 60) { _pending = false; Plugin.Note("WARNING: Point Randy: no NPC template or character material found."); }
                return;
            }
            _pending = false;
            string a = Figure(template, skin, OutfitA, -0.9f, "A");
            string b = Figure(template, skin, OutfitB, 0.9f, "B");
            Plugin.Note("Cape Mercy Point Randy: built from '" + template.transform.root.name + "': " + a + "; " + b + ".");
        }

        private static GameObject Template()
        {
            return Resources.FindObjectsOfTypeAll<Animator>()
                .Select(an => an.gameObject)
                .Where(g => g.name.StartsWith("Modular NPC", StringComparison.Ordinal))
                .FirstOrDefault(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.name == "Chr_Torso_Male_27"));
        }

        private static Material CharacterMaterial()
        {
            var all = Resources.FindObjectsOfTypeAll<Material>()
                .Where(m => m.shader != null && m.shader.name == "SyntyStudios/CustomCharacter").ToList();
            return all.FirstOrDefault(m => m.name.StartsWith("NPC Medi", StringComparison.Ordinal)) ?? all.FirstOrDefault();
        }

        // ------------------------------------------------------------ one sitting figure with its mound
        private static string Figure(GameObject template, Material source, string[] outfit, float side, string label)
        {
            var seat = new GameObject("randy " + label);
            seat.transform.SetParent(_site, false);
            seat.transform.localPosition = new Vector3(side, 0f, 0f);

            // copied under an inactive holder, so no script of the NPC ever runs
            var holder = new GameObject("randy body " + label);
            holder.SetActive(false);
            holder.transform.SetParent(seat.transform, false);
            GameObject body = UnityEngine.Object.Instantiate(template, holder.transform);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            body.SetActive(true);
            foreach (MonoBehaviour mb in body.GetComponentsInChildren<MonoBehaviour>(true)) if (mb != null) UnityEngine.Object.DestroyImmediate(mb);
            foreach (Animator an in body.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(an);
            foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);

            var wanted = new HashSet<string>(Common.Concat(outfit));
            Material mat = Frozen(source);
            int on = 0;
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                bool use = wanted.Contains(r.name);
                r.gameObject.SetActive(use);
                if (!use) continue;
                for (Transform p = r.transform.parent; p != null && p != body.transform; p = p.parent) p.gameObject.SetActive(true);
                r.enabled = true;
                r.sharedMaterial = mat;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null) smr.updateWhenOffscreen = true;
                on++;
            }
            holder.SetActive(true);
            string missing = Pose(seat.transform, body.transform);
            Mound(seat.transform);
            return label + " " + on + "/" + wanted.Count + " parts" + (missing.Length > 0 ? ", missing bones:" + missing : "");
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

        // Sitting on the ground, slumped forward. Directions are in the seat's own space (z = forward), so the pose does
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
                aim("UpperLeg" + s, "LowerLeg" + s, new Vector3(0.22f * x, 0.25f, 1f));
                aim("LowerLeg" + s, "Ankle" + s, new Vector3(0f, -0.45f, 1f));
                aim("Shoulder" + s, "Elbow" + s, new Vector3(0.25f * x, -1f, 0.2f));
                aim("Elbow" + s, "Hand" + s, new Vector3(-0.15f * x, -0.55f, 1f));
            }

            Transform hips = bone("Hips");
            if (hips != null) body.position += seat.TransformPoint(new Vector3(0f, 0.2f, 0f)) - hips.position;
            return missing;
        }

        // a low lumpy snow dome over the legs and the hips
        private static void Mound(Transform seat)
        {
            const int rings = 6, seg = 20;
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float f = (float)i / rings;   // 0 = top, 1 = rim
                for (int j = 0; j < seg; j++)
                {
                    float a = 2f * Mathf.PI * j / seg;
                    float bump = 1f + 0.12f * Mathf.Sin(a * 3f + i) + 0.08f * Mathf.Sin(a * 5f + i * 2f);
                    v.Add(new Vector3(Mathf.Cos(a) * f * 0.85f * bump, 0.38f * (1f - f * f) * bump - 0.04f * f, 0.3f + Mathf.Sin(a) * f * 0.95f * bump));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a = i * seg + j, b = i * seg + (j + 1) % seg;
                    tri.Add(a); tri.Add(b); tri.Add(a + seg);
                    tri.Add(b); tri.Add(b + seg); tri.Add(a + seg);
                }
            var mesh = new Mesh { name = "randy mound" };
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("randy mound");
            go.transform.SetParent(seat, false);
            go.layer = 14;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Lighthouse.Plain("randy snow", new Color(0.82f, 0.86f, 0.92f), 0f, 0.15f);
        }
    }
}
