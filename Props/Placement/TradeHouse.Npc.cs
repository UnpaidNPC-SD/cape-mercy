using System;
using System.Linq;
using UnityEngine;

namespace LampOilIsland
{
    // Standing NPC figures behind the counters. A figure is a copy of one of the game's own modular NPCs with its outfit as it
    // is; its scripts, colliders and bodies are removed, so it is only the picture: trading is done by the separate Shopkeeper
    // trigger (TradeHouse.InnShop.cs). The animator is kept (idle); without a controller the arms are lowered by code.
    internal static partial class TradeHouse
    {
        // puts a figure at feet (house frame), looking towards yaw (0 = +z, the house's front). template: preferred NPC root name.
        private static void AddNpc(string label, string template, Vector3 feet, float yaw)
        {
            var site = new GameObject("npc " + label);
            site.transform.SetParent(_root, false);
            site.transform.localPosition = feet;
            site.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var npc = site.AddComponent<NpcFigure>();
            npc.label = label; npc.template = template;
        }

        // waits for a loaded NPC template, copies it, then puts its feet on the floor once the animator has posed it
        internal sealed class NpcFigure : MonoBehaviour
        {
            internal string label, template;
            private float _next, _ground;
            private int _tries;
            private Transform _body;

            private void Update()
            {
                if (_body != null || Time.time < _next) return;
                _next = Time.time + 5f;
                try
                {
                    GameObject src = Template(template);
                    if (src != null) Build(src);
                    else if (++_tries == 60) { Plugin.Note("WARNING: NPC " + label + ": no NPC template found."); enabled = false; }
                }
                catch (Exception e) { Plugin.Note("ERROR: NPC " + label + " was not created: " + e); enabled = false; }
            }

            // best: the preferred NPC, else any loaded man
            private static GameObject Template(string name)
            {
                return Resources.FindObjectsOfTypeAll<Animator>()
                    .Select(a => a.gameObject)
                    .Where(g => g.name.StartsWith("Modular NPC", StringComparison.Ordinal))
                    .Where(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .Any(r => r.gameObject.activeSelf && r.name.StartsWith("Chr_Torso_Male", StringComparison.Ordinal)))
                    .OrderByDescending(g => g.transform.parent != null && g.transform.parent.name.StartsWith(name, StringComparison.Ordinal) ? 1 : 0)
                    .FirstOrDefault();
            }

            private void Build(GameObject src)
            {
                // copied under an inactive holder, so no script of the NPC ever runs
                var holder = new GameObject("npc body");
                holder.SetActive(false);
                holder.transform.SetParent(transform, false);
                GameObject body = Instantiate(src, holder.transform);
                body.name = "cape mercy npc";
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                body.transform.localScale = src.transform.lossyScale;
                foreach (MonoBehaviour mb in body.GetComponentsInChildren<MonoBehaviour>(true).Reverse()) if (mb != null) DestroyImmediate(mb);
                foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                foreach (Rigidbody rb in body.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
                foreach (AudioSource au in body.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(au);

                string anim = "none";
                foreach (Animator a in body.GetComponentsInChildren<Animator>(true))
                {
                    a.applyRootMotion = false;
                    a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    a.enabled = a.runtimeAnimatorController != null;
                    if (a.enabled) anim = a.runtimeAnimatorController.name;
                }
                body.SetActive(true);
                holder.SetActive(true);
                if (anim == "none") ArmsDown(body.transform);

                // the player cannot walk through the figure
                var solid = new GameObject("npc solid");
                solid.transform.SetParent(transform, false);
                var cap = solid.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.9f, 0f); cap.height = 1.8f; cap.radius = 0.25f;

                _body = body.transform;
                _ground = Time.time + 1f;
                Plugin.Note("Cape Mercy NPC " + label + ": copied from '" + (src.transform.parent != null ? src.transform.parent.name : src.name)
                    + "', animator " + anim + ", scale " + body.transform.localScale.y.ToString("F2") + ".");
            }

            private void LateUpdate()
            {
                if (_body == null || _ground <= 0f || Time.time < _ground) return;
                _ground = 0f;
                Transform[] ankles = _body.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "Ankle_L" || t.name == "Ankle_R").ToArray();
                if (ankles.Length == 0) { Plugin.Note("NPC " + label + ": no ankle bones, height not adjusted."); return; }
                // the ankle joint sits about 9 cm over the sole
                float low = ankles.Min(t => transform.InverseTransformPoint(t.position).y);
                _body.localPosition += new Vector3(0f, 0.09f - low, 0f);
                Plugin.Note("NPC " + label + ": feet moved by " + (0.09f - low).ToString("F2") + " m to the floor.");
            }

            private void ArmsDown(Transform body)
            {
                var bones = body.GetComponentsInChildren<Transform>(true);
                foreach (string s in new[] { "_L", "_R" })
                {
                    Transform sh = bones.FirstOrDefault(t => t.name == "Shoulder" + s), el = bones.FirstOrDefault(t => t.name == "Elbow" + s);
                    if (sh == null || el == null) continue;
                    Vector3 dir = transform.TransformDirection(new Vector3(s == "_L" ? -0.15f : 0.15f, -1f, 0f));
                    sh.rotation = Quaternion.FromToRotation(el.position - sh.position, dir) * sh.rotation;
                }
            }
        }
    }
}
