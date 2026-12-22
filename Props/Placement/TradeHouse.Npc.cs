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
        // inuit: dressed in our own winter clothes (Props/Outfits/InuitOutfit.cs) instead of the template's
        private static GameObject AddNpc(string label, string template, Vector3 feet, float yaw, bool inuit = false)
        {
            var site = new GameObject("npc " + label);
            site.transform.SetParent(_root, false);
            site.transform.localPosition = feet;
            site.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var npc = site.AddComponent<NpcFigure>();
            npc.label = label; npc.template = template; npc.inuit = inuit;
            return site;
        }

        // a market seller keeps the game's shop hours: from 18 to 7 the figure is gone and the stall neither sells nor buys
        private static void ShopHours(GameObject keeper, GameObject figure)
        {
            var go = new GameObject(keeper.name + " hours");
            go.transform.SetParent(_root, false);
            var h = go.AddComponent<NpcHours>();
            h.keeper = keeper; h.figure = figure;
        }

        internal sealed class NpcHours : MonoBehaviour
        {
            internal GameObject keeper, figure;
            private float _next;
            private InnKeeperMarker _mark;
            private BoxCollider _box;
            private Renderer[] _rends;

            private void Update()
            {
                if (Time.time < _next || Sun.sun == null || keeper == null || figure == null) return;
                _next = Time.time + 1f;
                bool night = Sun.sun.localTime >= 18f || Sun.sun.localTime < 7f;
                if (_mark == null) _mark = keeper.GetComponent<InnKeeperMarker>();
                if (_box == null) _box = keeper.GetComponent<BoxCollider>();
                if (_mark == null) { Plugin.NoteOnce("WARNING: shop hours of " + keeper.name + ": no InnKeeperMarker, hours off."); enabled = false; return; }
                if (night == _mark.closed) return;
                // as in the game: nobody vanishes in front of the player's eyes (the figure's parts appear once its copy is built)
                if (night)
                {
                    if (_rends == null || _rends.Length == 0) _rends = figure.GetComponentsInChildren<Renderer>();
                    foreach (Renderer r in _rends) if (r != null && r.isVisible) return;
                }
                _mark.closed = night;
                figure.SetActive(!night);
                if (_box != null) _box.enabled = !night;   // the object stays: it keeps the goods registered
            }
        }

        // What the game's NPCs do (NPCAnimations): breathe, and turn the head to a player who stands close in front of them.
        // Our figures have their scripts removed; the turns here are made about the figure's own axes, so any rig fits.
        internal sealed class NpcLife : MonoBehaviour
        {
            private const float Near = 4f, MaxTurn = 70f, MaxNod = 30f;   // metres; degrees from straight ahead
            private const float BreathSeconds = 4f, BreathDeg = 1.5f;
            private Transform _head, _chest;
            private Quaternion _headRest, _chestRest;
            private bool _animated;      // an animator poses the bones anew every frame
            private float _yaw, _nod, _phase, _nextPuff;

            internal void Init(Transform body, bool animated, string label)
            {
                var bones = body.GetComponentsInChildren<Transform>(true);
                _head = bones.FirstOrDefault(t => t.name == "Head");
                _chest = bones.FirstOrDefault(t => t.name == "Spine_02");
                if (_head == null || _chest == null) Plugin.Note("WARNING: NPC " + label + ": no " + (_head == null ? "Head" : "Spine_02") + " bone, it does not move fully.");
                if (_head != null) _headRest = _head.localRotation;
                if (_chest != null) _chestRest = _chest.localRotation;
                _animated = animated;
                _phase = UnityEngine.Random.value * BreathSeconds;   // not all in step
            }

            private void LateUpdate()
            {
                if (!_animated)
                {
                    if (_chest != null) _chest.localRotation = _chestRest;
                    if (_head != null) _head.localRotation = _headRest;
                }
                float cycle = Mathf.Repeat((Time.time + _phase) / BreathSeconds, 1f);   // in up to 0.5, then out
                if (_chest != null)
                {
                    float breath = 0.5f - 0.5f * Mathf.Cos(cycle * 2f * Mathf.PI);
                    _chest.rotation = Quaternion.AngleAxis(-BreathDeg * breath, transform.right) * _chest.rotation;
                }
                if (_head == null) return;
                float yaw = 0f, nod = 0f;
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 d = transform.InverseTransformDirection(cam.transform.position - _head.position);
                    float turn = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                    if (d.sqrMagnitude < Near * Near && Mathf.Abs(turn) < MaxTurn)
                    {
                        yaw = turn;
                        nod = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -MaxNod, MaxNod);
                    }
                }
                float k = 1f - Mathf.Exp(-4f * Time.deltaTime);
                _yaw = Mathf.Lerp(_yaw, yaw, k); _nod = Mathf.Lerp(_nod, nod, k);
                _head.rotation = transform.rotation * Quaternion.Euler(_nod, _yaw, 0f) * Quaternion.Inverse(transform.rotation) * _head.rotation;
                // the head bone sits at the top of the neck: the mouth is a little higher and in front
                Quaternion face = transform.rotation * Quaternion.Euler(_nod, _yaw, 0f);
                ColdBreath.Npc(_head.position + face * new Vector3(0f, 0.06f, 0.14f), face * new Vector3(0f, -0.2f, 1f), cycle, ref _nextPuff);
            }
        }

        // waits for a loaded NPC template, copies it, then puts its feet on the floor once the animator has posed it
        internal sealed class NpcFigure : MonoBehaviour
        {
            internal string label, template;
            internal bool inuit;
            private float _next, _ground;
            private int _tries;
            private Transform _body;

            private void Update()
            {
                if (_body != null || Time.time < _next) return;
                _next = Time.time + 5f;
                try
                {
                    // our own look (NpcLooks) needs a figure with all the game's parts; without one: a plain copy, as before
                    if (NpcLooks.Has(label) && _tries < 6)
                    {
                        GameObject full = NpcLooks.Source();
                        if (full != null) Build(full, true); else _tries++;
                        return;
                    }
                    // the preferred NPC may load a little later than others: wait for it for the first tries
                    GameObject src = Template(template, _tries >= 3);
                    if (src != null) Build(src, false);
                    else if (++_tries == 60) { Plugin.Note("WARNING: NPC " + label + ": no NPC template found."); enabled = false; }
                }
                catch (Exception e) { Plugin.Note("ERROR: NPC " + label + " was not created: " + e); enabled = false; }
            }

            // best: the preferred NPC (man or woman), else (anyMan) any loaded man
            private static GameObject Template(string name, bool anyMan)
            {
                var all = Resources.FindObjectsOfTypeAll<Animator>()
                    .Select(a => a.gameObject)
                    .Where(g => g.name.StartsWith("Modular NPC", StringComparison.Ordinal))
                    .Where(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .Any(r => r.gameObject.activeSelf && r.name.StartsWith("Chr_Torso_", StringComparison.Ordinal)))
                    .ToArray();
                GameObject best = all.FirstOrDefault(g => g.transform.parent != null && g.transform.parent.name.StartsWith(name, StringComparison.Ordinal));
                if (best != null || !anyMan) return best;
                return all.FirstOrDefault(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Any(r => r.gameObject.activeSelf && r.name.StartsWith("Chr_Torso_Male", StringComparison.Ordinal)));
            }

            private void Build(GameObject src, bool look)
            {
                // copied under an inactive holder, so no script of the NPC ever runs
                var holder = new GameObject("npc body");
                holder.SetActive(false);
                holder.transform.SetParent(transform, false);
                GameObject body = Instantiate(src, holder.transform);
                body.name = "cape mercy npc";
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                // some assets carry a foreign scale (zw_merch_grc: 1.8, a giant): keep only a near-human one
                float scale = src.transform.lossyScale.y;
                body.transform.localScale = Vector3.one * (scale > 0.8f && scale < 1.15f ? scale : 1f);
                foreach (MonoBehaviour mb in body.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
                {
                    if (mb == null) continue;
                    if (look && mb is PsychoticLab.CharacterCustomizer) mb.enabled = false;   // only its part lists are used, it never runs
                    else DestroyImmediate(mb);
                }
                foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                foreach (Rigidbody rb in body.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
                foreach (AudioSource au in body.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(au);

                // only the figure: some templates bring things along (a lantern beside the merchant), which then hang in the air
                string extras = "";
                foreach (Light l in body.GetComponentsInChildren<Light>(true)) { extras += " light " + l.name + ";"; DestroyImmediate(l); }
                foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || r is SkinnedMeshRenderer) continue;
                    string path = "";
                    for (Transform t = r.transform; t != null && t != body.transform; t = t.parent) path = t.name + "/" + path;
                    bool lantern = path.ToLowerInvariant().Contains("lantern") || path.ToLowerInvariant().Contains("lamp");
                    extras += " " + path + (lantern ? " (removed);" : ";");
                    if (lantern) r.enabled = false;
                }
                if (extras.Length > 0) Plugin.Note("NPC " + label + ": the template brought along:" + extras);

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
                if (anim == "none")
                {
                    int set = NpcPose.Stand(body.transform);   // not the pose of the original: it may have its arms crossed
                    if (set < NpcPose.Count) Plugin.Note("WARNING: NPC " + label + ": standing pose set on " + set + " of " + NpcPose.Count + " bones.");
                    ArmsDown(body.transform, (look ? NpcLooks.ThickSleeves(label) : inuit) ? 0.30f : 0.15f);   // thick sleeves need more room
                }
                if (look) Plugin.Note("NPC " + label + ": " + NpcLooks.Dress(body.transform, label) + ".");
                else if (inuit) Plugin.Note("NPC " + label + ": " + InuitOutfit.Dress(body.transform) + ".");

                // the player cannot walk through the figure
                var solid = new GameObject("npc solid");
                solid.transform.SetParent(transform, false);
                var cap = solid.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.9f, 0f); cap.height = 1.8f; cap.radius = 0.25f;

                gameObject.AddComponent<NpcLife>().Init(body.transform, anim != "none", label);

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

            private void ArmsDown(Transform body, float spread)
            {
                var bones = body.GetComponentsInChildren<Transform>(true);
                foreach (string s in new[] { "_L", "_R" })
                {
                    Transform sh = bones.FirstOrDefault(t => t.name == "Shoulder" + s), el = bones.FirstOrDefault(t => t.name == "Elbow" + s);
                    if (sh == null || el == null) continue;
                    Vector3 dir = transform.TransformDirection(new Vector3(s == "_L" ? -spread : spread, -1f, 0f));
                    sh.rotation = Quaternion.FromToRotation(el.position - sh.position, dir) * sh.rotation;
                }
            }
        }
    }
}
