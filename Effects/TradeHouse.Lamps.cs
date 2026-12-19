using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Oil lamps (Effects thread; the user: the game's 'lantern M big', lit from evening to morning; at the entrances outside,
    // in the walkable rooms, at the harbour). Every lamp is a static copy of the game's lantern LOOKS plus the pieces of the
    // game's own lit lantern (ShipItemLight): its flame particles (Instantiate of that child, scripts stripped), its lit
    // "paper" material on the glass, and a Light with the game lantern's colour / intensity. Not items: nothing can be picked up.
    //  - rule-based houses: BuildingKit.HangingLamp / WallLamp put a LightSpec (Top, Side) into the model; BuildModel calls MakeLamp.
    //  - lantern posts: the game's 'lantern post' with a lantern under the end of its arm (found from the post's mesh):
    //    the whale station's post and [Lamps] Posts on the dock.
    // TickLamps (Island.Tick): lit factor from the game hour (fade), flicker, glass/flame on/off, only the nearest
    // [Lamps] MaxLights real lights within LightDistance (the rest keep their flame and glow), a soft glow facing the camera.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgLampsOn, _cfgLampsAlways;
        private static ConfigEntry<float> _cfgLampOnHour, _cfgLampOffHour, _cfgLampFade, _cfgLampBright, _cfgLampRange, _cfgLampFlicker,
                                          _cfgLampDist, _cfgLampGlow, _cfgLampGlowSize;
        private static ConfigEntry<int> _cfgLampMax;
        private static ConfigEntry<string> _cfgLampModel, _cfgLampPosts;
        private static List<Spot> _lampPosts = new List<Spot>();

        private static void BindLampsConfig(ConfigFile cfg)
        {
            _cfgLampsOn = cfg.Bind("Lamps", "Enabled", true, "Oil lamps of the buildings and the harbour (replaces [Buildings] Lamps).");
            _cfgLampModel = cfg.Bind("Lamps", "Model", "lantern M big", "The game's lantern item whose looks, flame and light the lamps copy (item name without its number).");
            _cfgLampsAlways = cfg.Bind("Lamps", "AlwaysOn", false, "true = lit day and night (for testing); false = only from OnHour to OffHour.");
            _cfgLampOnHour = cfg.Bind("Lamps", "OnHour2", 17f, "The lamps are lit at this hour (game time; user: one hour earlier than 18).");
            _cfgLampOffHour = cfg.Bind("Lamps", "OffHour", 6f, "... and put out at this hour (may be after midnight).");
            _cfgLampFade = cfg.Bind("Lamps", "FadeMinutes", 20f, "Lighting up / going out takes this many game minutes.");
            _cfgLampBright = cfg.Bind("Lamps", "Brightness", 1f, "Light intensity compared with the game's own lantern (1 = the same).");
            _cfgLampRange = cfg.Bind("Lamps", "RangeScale", 1f, "Multiplies every lamp's light range (the houses give 5-8 m).");
            _cfgLampFlicker = cfg.Bind("Lamps", "Flicker", 0.08f, "How much the flame's light flickers (0 = steady, 0.08 = a gentle oil-lamp flicker).");
            _cfgLampDist = Dev.File.Bind("Lamps", "LightDistance", 140f, "Real lights only within this many metres of the camera (further: flame and glow only). Internal (Dev.File): the default is the value.");
            _cfgLampMax = Dev.File.Bind("Lamps", "MaxLights", 48, "Safety cap on lamp lights at once: above the number of lamps, so none switch on/off around the player.");
            _cfgLampGlow = cfg.Bind("Lamps", "Glow", 0.5f, "Strength of the soft glow round a lit lantern, seen from afar (0 = none).");
            _cfgLampGlowSize = cfg.Bind("Lamps", "GlowSize", 1.1f, "Size of the glow in metres.");
            _cfgLampPosts = cfg.Bind("Lamps", "Posts2", "-116.5,134,90; -84,134,90",
                "Lantern posts on the dock: 'x,z,bearing; ...' (island metres; bearing = the arm's direction). Default: between the fish house "
                + "and the trading house, and east of the trading house towards the inn (temporary places: give F9 points). User round 1: turned 90 deg right (bearing 0 -> 90).");
            _lampPosts = new List<Spot>();   // old dock lantern posts removed (user); VillageBlocks no longer keeps room for them
        }

        private static bool LampsOn { get { return _cfgLampsOn != null && _cfgLampsOn.Value; } }

        // ------------------------------------------------------------ the game's lantern

        private sealed class LanternSrc
        {
            public Kind k; public Light light; public ParticleSystem flame; public Renderer glass; public Material glassOn, glassOff;
            public Color color = new Color(1f, 0.74f, 0.45f); public float intensity = 0.9f, range = 6f;
        }

        private static LanternSrc _lanSrc;
        private static bool _lanTried;
        private static string _lampNotes = "";

        private static T Field<T>(object o, string name) where T : class
        {
            try { var f = AccessTools.Field(o.GetType(), name); return f != null ? f.GetValue(o) as T : null; } catch { return null; }
        }

        private static LanternSrc LanternSource()
        {
            if (_lanTried) return _lanSrc;
            if (PrefabsDirectory.instance == null) return null;
            _lanTried = true;
            Kind k = ItemKind(_cfgLampModel.Value);
            if (k == null) { _lampNotes = "lantern '" + _cfgLampModel.Value + "' NOT FOUND (simple lanterns built in code)"; return null; }
            LanternSrc s = ReadLantern(k);
            _lampNotes = "lantern '" + k.name + "' (" + k.b.size.x.ToString("F2") + " x " + k.b.size.y.ToString("F2") + " x " + k.b.size.z.ToString("F2") + " m): "
                         + (s.light != null ? "light colour " + s.color + ", intensity " + s.intensity.ToString("F2") + ", range " + s.range.ToString("F1") : "none (own warm light)")
                         + ", flame " + (s.flame != null ? "'" + s.flame.name + "'" : "none") + ", glass " + (s.glass != null ? "'" + s.glass.name + "'" : "none");
            _lanSrc = s;
            return s;
        }

        // another lantern item (e.g. the coloured paper lanterns of the Christmas tree), by its PROPS_list.md KEY; null if missing
        private static readonly Dictionary<string, LanternSrc> _lanByKey = new Dictionary<string, LanternSrc>();
        private static LanternSrc LanternSource(string key)
        {
            if (string.IsNullOrEmpty(key)) return LanternSource();
            LanternSrc s;
            if (_lanByKey.TryGetValue(key, out s)) return s;
            if (PrefabsDirectory.instance == null) return null;
            Kind k = ItemKind(key);
            s = k != null ? ReadLantern(k) : null;
            _lanByKey[key] = s;
            return s;
        }

        // the looks, flame, light and lit / unlit glass of a lantern item
        private static LanternSrc ReadLantern(Kind k)
        {
            var s = new LanternSrc { k = k };
            ShipItemLight sil = k.src.GetComponentInChildren<ShipItemLight>(true);
            if (sil != null)
            {
                s.light = Field<Light>(sil, "light");
                s.flame = Field<ParticleSystem>(sil, "particles");
                s.glass = Field<Renderer>(sil, "paperRenderer");
                s.glassOn = Field<Material>(sil, "paperOnMat");
                s.glassOff = Field<Material>(sil, "paperOffMat");
            }
            if (s.light == null) s.light = k.src.GetComponentInChildren<Light>(true);
            if (s.flame == null) s.flame = k.src.GetComponentInChildren<ParticleSystem>(true);
            if (s.light != null) { s.color = s.light.color; s.intensity = s.light.intensity; s.range = s.light.range; }
            return s;
        }

        // ------------------------------------------------------------ one lamp

        private sealed class Lamp
        {
            public Transform t, glow; public Light light; public ParticleSystem[] flames; public Renderer glass; public Material on, off;
            public float baseInt, seed, near; public bool lit, flameOn; public int slot;
        }

        private static readonly List<Lamp> _lamps = new List<Lamp>();
        private static Material _mLampGlow;
        private static Mesh _glowQuad;

        // the lamps of a rule-based house (BuildModel, under _root, house frame)
        private static void BuildLamps(Model m)
        {
            if (!LampsOn) return;
            foreach (LightSpec ls in m.Lights) MakeLamp(_root, ls.Name, U(ls.Top), U(ls.Side), (float)ls.Range);
        }

        // a lantern hanging with its top (handle) at 'top' (parent-local), its width along 'side'
        // modelKey: another lantern item's KEY (null = [Lamps] Model); realLight false = flame, lit glass and glow only (no Light)
        private static Lamp MakeLamp(Transform parent, string name, Vector3 top, Vector3 side, float range, string modelKey = null, bool realLight = true)
        {
            side.y = 0f;
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
            side.Normalize();
            var holder = new GameObject("lamp " + name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = top;
            holder.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(side, Vector3.up), Vector3.up);   // x = side

            var lamp = new Lamp { t = holder.transform, seed = UnityEngine.Random.value * 100f };
            LanternSrc s = LanternSource(modelKey);
            Vector3 lightPos = new Vector3(0f, -(float)BuildingRules.LanternH * 0.55f, 0f);
            var flames = new List<ParticleSystem>();
            if (s != null)
            {
                Kind k = s.k;
                var model = new GameObject("lantern");
                model.transform.SetParent(holder.transform, false);
                model.transform.localPosition = -new Vector3(k.b.center.x, k.b.max.y, k.b.center.z);   // the top middle hangs at the holder
                Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
                foreach (MeshRenderer r in Looks(k.src))
                {
                    if (s.flame != null && r.transform.IsChildOf(s.flame.transform)) continue;   // comes with the flame copy
                    Matrix4x4 mm = inv * r.transform.localToWorldMatrix;
                    var part = new GameObject(r.name);
                    part.transform.SetParent(model.transform, false);
                    part.transform.localPosition = mm.MultiplyPoint3x4(Vector3.zero);
                    part.transform.localRotation = mm.rotation;
                    part.transform.localScale = mm.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                    var mr = part.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = r.sharedMaterials;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    if (r == s.glass && s.glassOn != null)
                    {
                        Material[] ms = r.sharedMaterials;
                        int slot = 0;
                        for (int i = 0; i < ms.Length; i++) if (ms[i] == s.glassOff) slot = i;
                        lamp.glass = mr; lamp.slot = slot; lamp.on = s.glassOn; lamp.off = ms.Length > slot ? ms[slot] : s.glassOff;
                    }
                }
                if (s.flame != null)
                {
                    try
                    {
                        Matrix4x4 fm = inv * s.flame.transform.localToWorldMatrix;
                        GameObject f = UnityEngine.Object.Instantiate(s.flame.gameObject);
                        f.name = "flame";
                        StripToLooks(f);
                        f.transform.SetParent(model.transform, false);
                        f.transform.localPosition = fm.MultiplyPoint3x4(Vector3.zero);
                        f.transform.localRotation = fm.rotation;
                        f.transform.localScale = fm.lossyScale;
                        f.SetActive(true);
                        foreach (ParticleSystem ps in f.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            var main = ps.main; main.playOnAwake = false;
                            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                            flames.Add(ps);
                        }
                    }
                    catch (Exception e) { Plugin.NoteOnce("Cape Mercy lamps: the flame copy failed: " + e.Message); }
                }
                if (s.light != null)
                    lightPos = holder.transform.InverseTransformPoint(model.transform.TransformPoint((inv * s.light.transform.localToWorldMatrix).MultiplyPoint3x4(Vector3.zero)));
            }
            else SimpleLantern(holder.transform);
            lamp.flames = flames.ToArray();

            if (realLight)
            {
                var lg = new GameObject("light");
                lg.transform.SetParent(holder.transform, false);
                lg.transform.localPosition = lightPos;
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = s != null ? s.color : new Color(1f, 0.74f, 0.45f);
                lamp.baseInt = (s != null ? s.intensity : 0.9f) * _cfgLampBright.Value;
                l.intensity = 0f;
                l.range = range * _cfgLampRange.Value;
                l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.Auto;
                l.enabled = false;
                lamp.light = l;
            }

            if (_cfgLampGlow.Value > 0f && LampGlowMaterial() != null)
            {
                var g = new GameObject("glow");
                g.transform.SetParent(holder.transform, false);
                g.transform.localPosition = lightPos;
                g.transform.localScale = Vector3.one * _cfgLampGlowSize.Value;
                g.AddComponent<MeshFilter>().sharedMesh = GlowQuad();
                var gr = g.AddComponent<MeshRenderer>();
                gr.sharedMaterial = modelKey != null && s != null ? TintGlow(s.color) : _mLampGlow;
                gr.shadowCastingMode = ShadowCastingMode.Off;
                gr.receiveShadows = false;
                g.SetActive(false);
                lamp.glow = g.transform;
            }
            _lamps.Add(lamp);
            _lampNow = -1f;
            return lamp;
        }

        // keeps only what draws (transforms, renderers, mesh filters, particle systems): no scripts, colliders, lights, sounds
        private static void StripToLooks(GameObject g)
        {
            foreach (Joint j in g.GetComponentsInChildren<Joint>(true)) UnityEngine.Object.DestroyImmediate(j);
            foreach (Component c in g.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is Renderer || c is MeshFilter || c is ParticleSystem) continue;
                try { UnityEngine.Object.DestroyImmediate(c); } catch { }
            }
        }

        // no game lantern: an iron cap, a glass body, an iron base (the old code lantern), with the lit pane material
        private static void SimpleLantern(Transform holder)
        {
            float h = (float)BuildingRules.LanternH;
            foreach (var p in new[] { new { y = -0.03f, s = new Vector3(0.22f, 0.06f, 0.22f), m = _mIron }, new { y = -h * 0.5f, s = new Vector3(0.17f, h - 0.14f, 0.17f), m = LitPane() },
                                      new { y = -h + 0.04f, s = new Vector3(0.22f, 0.08f, 0.22f), m = _mIron } })
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(holder, false);
                c.transform.localPosition = new Vector3(0f, p.y, 0f);
                c.transform.localScale = p.s;
                c.GetComponent<MeshRenderer>().sharedMaterial = p.m;
            }
        }

        private static Material LampGlowMaterial()
        {
            if (_mLampGlow != null) return _mLampGlow;
            Shader add = null;
            foreach (string n in new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive" })
                if ((add = Shader.Find(n)) != null) break;
            if (add == null) return null;
            _mLampGlow = new Material(add) { name = "cape mercy lamp glow", mainTexture = Lighthouse.GlowTexture(), renderQueue = 3100 };
            return _mLampGlow;
        }

        // a glow material in a coloured lantern's own light colour (one per colour; TickLamps fades them with the warm one)
        private static readonly Dictionary<Material, Color> _tintGlows = new Dictionary<Material, Color>();
        private static Material TintGlow(Color c)
        {
            foreach (var kv in _tintGlows) if (kv.Value == c) return kv.Key;
            var m = new Material(_mLampGlow) { name = "cape mercy lamp glow " + c };
            _tintGlows[m] = c;
            return m;
        }

        private static Mesh GlowQuad()
        {
            if (_glowQuad != null) return _glowQuad;
            _glowQuad = new Mesh { name = "cape mercy lamp glow" };
            _glowQuad.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) });
            _glowQuad.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            _glowQuad.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, 0);
            _glowQuad.RecalculateBounds();
            return _glowQuad;
        }

        // ------------------------------------------------------------ lantern posts

        // where the lantern hangs on the game's lantern post (item frame): under the end of the arm = the top-band vertex
        // furthest from the post's foot; its lowest point near there is the hook's end
        private static Vector3? _postHook;
        private static string _postNote = "";

        private static Vector3? PostHook(Kind post)
        {
            if (_postHook.HasValue || post == null) return _postHook;
            try
            {
                Matrix4x4 inv = post.src.transform.worldToLocalMatrix;
                var pts = new List<Vector3>();
                foreach (MeshRenderer r in Looks(post.src))
                {
                    Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                    if (!m.isReadable) continue;
                    Matrix4x4 mm = inv * r.transform.localToWorldMatrix;
                    foreach (Vector3 v in m.vertices) pts.Add(mm.MultiplyPoint3x4(v));
                }
                float lo = post.b.min.y, hi = post.b.max.y, hgt = hi - lo;
                Vector3 foot = Vector3.zero; int nf = 0;
                foreach (Vector3 p in pts) if (p.y < lo + 0.1f * hgt) { foot += p; nf++; }
                if (pts.Count == 0 || nf == 0)
                {
                    // mesh not readable: the far end of the bounds' top, on the long side
                    Vector3 c = post.b.center;
                    _postHook = post.b.size.x >= post.b.size.z ? new Vector3(post.b.max.x - 0.08f, hi - 0.25f, c.z) : new Vector3(c.x, hi - 0.25f, post.b.max.z - 0.08f);
                    _postNote = "post mesh not readable: hook guessed at " + _postHook.Value.ToString("F2");
                    return _postHook;
                }
                foot /= nf;
                Vector3 arm = foot; float best = -1f;
                foreach (Vector3 p in pts)
                {
                    if (p.y < lo + 0.75f * hgt) continue;
                    float d = (p.x - foot.x) * (p.x - foot.x) + (p.z - foot.z) * (p.z - foot.z);
                    if (d > best) { best = d; arm = p; }
                }
                float low = arm.y;
                foreach (Vector3 p in pts)
                    if (p.y > lo + 0.5f * hgt && (p.x - arm.x) * (p.x - arm.x) + (p.z - arm.z) * (p.z - arm.z) < 0.06f * 0.06f) low = Mathf.Min(low, p.y);
                // the game's hook ring sits a little inside the arm's tip (user screenshot: about 9 cm), so the lantern
                // moves that much towards the post to hang from the ring
                const float RingInset = 0.09f;
                Vector3 inward = new Vector3(foot.x - arm.x, 0f, foot.z - arm.z);
                if (inward.sqrMagnitude > 1e-6f) arm += inward.normalized * RingInset;
                _postHook = new Vector3(arm.x, low, arm.z);
                _postNote = "post foot " + foot.ToString("F2") + ", arm end " + arm.ToString("F2") + ", lantern hangs at " + _postHook.Value.ToString("F2")
                            + " (" + Mathf.Sqrt(best).ToString("F2") + " m out)";
            }
            catch (Exception e) { _postNote = "post hook search failed: " + e.Message; }
            return _postHook;
        }

        // a lantern under the arm of a post already placed with PutItem/PropAt (rot, bottom middle at 'bottom', under _root)
        private static bool LampOnPost(Kind post, Quaternion rot, Vector3 bottom, float range)
        {
            if (!LampsOn || post == null) return false;
            Vector3? h = PostHook(post);
            if (!h.HasValue) return false;
            Bounds rb = RotBounds(post, rot);
            Vector3 origin = bottom - new Vector3(rb.center.x, rb.min.y, rb.center.z);
            Vector3 top = origin + rot * h.Value;
            Vector3 armDir = rot * new Vector3(h.Value.x - post.b.center.x, 0f, h.Value.z - post.b.center.z);
            MakeLamp(_root, "post", top, Vector3.Cross(Vector3.up, armDir.normalized), range);
            return true;
        }

        // the dock's lantern posts ([Lamps] Posts), built after the village
        internal static string BuildLampPosts(Transform island)
        {
            if (!LampsOn) return "lamp posts: lamps off";
            Terrain ter = island.GetComponentInChildren<Terrain>();
            if (_mWall == null) MakeMaterials();
            _lampPosts.Clear();   // user: the old dock lantern posts are removed (the saved [Lamps] Posts2 value is ignored)
            if (_lampPosts.Count == 0) return "lamp posts: none";
            Kind post = ItemKind("lantern post");
            if (post == null) return "lamp posts: the game's 'lantern post' NOT FOUND";
            int n = 0;
            foreach (Spot s in _lampPosts)
            {
                BeginAt(ter, island, "Cape Mercy lantern post", s);
                if (PropAt(post, Quaternion.identity, Vector3.zero, false, true)) n++;
                LampOnPost(post, Quaternion.identity, Vector3.zero, 9f);
            }
            return "lamp posts: " + n + "/" + _lampPosts.Count + " (" + _postNote + ")";
        }

        // ------------------------------------------------------------ every frame

        private static float _lampNow = -1f, _cullTimer;
        private const float LampEdgeFade = 40f;   // metres before LightDistance over which a lamp's light fades out

        private static float LampFactor()
        {
            if (_cfgLampsAlways.Value) return 1f;
            if (Sun.sun == null) return 0f;
            float h = Sun.sun.localTime, on = _cfgLampOnHour.Value, off = _cfgLampOffHour.Value, fade = Mathf.Max(0.01f, _cfgLampFade.Value / 60f);
            float since = Mathf.Repeat(h - on, 24f), span = Mathf.Repeat(off - on, 24f);
            if (since > span) return 0f;
            return Mathf.Min(Mathf.Clamp01(since / fade), Mathf.Clamp01((span - since) / fade));
        }

        internal static void TickLamps()
        {
            if (_lamps.Count == 0) return;
            for (int i = _lamps.Count - 1; i >= 0; i--) if (_lamps[i].t == null) _lamps.RemoveAt(i);   // the island was rebuilt
            if (_lamps.Count == 0) return;
            float f = LampFactor();
            bool changed = Mathf.Abs(f - _lampNow) > 0.002f;
            _lampNow = f;
            Camera cam = Plugin.MainCam;
            Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;

            // the nearest MaxLights within LightDistance get a real light (checked twice a second)
            _cullTimer -= Time.deltaTime;
            if (_cullTimer <= 0f || changed)
            {
                _cullTimer = 0.5f;
                float far = _cfgLampDist.Value, maxD = far * far;
                var order = new List<KeyValuePair<float, Lamp>>();
                foreach (Lamp l in _lamps)
                {
                    float d = (l.t.position - cp).sqrMagnitude;
                    l.lit = false;
                    if (f > 0f && d < maxD) order.Add(new KeyValuePair<float, Lamp>(d, l));
                    l.near = Mathf.Clamp01((far - Mathf.Sqrt(d)) / LampEdgeFade);   // dims towards the edge instead of popping
                }
                order.Sort((a, b) => a.Key.CompareTo(b.Key));
                for (int i = 0; i < order.Count && i < _cfgLampMax.Value; i++) order[i].Value.lit = true;
            }

            bool burning = f > 0.15f;
            float t = Time.time, fl = _cfgLampFlicker.Value;
            foreach (Lamp l in _lamps)
            {
                if (l.flameOn != burning)
                {
                    l.flameOn = burning;
                    foreach (ParticleSystem ps in l.flames)
                        if (ps != null) { if (burning) ps.Play(true); else ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
                    if (l.glass != null)
                    {
                        Material[] ms = l.glass.sharedMaterials;
                        if (l.slot < ms.Length) { ms[l.slot] = burning ? l.on : l.off; l.glass.sharedMaterials = ms; }
                    }
                }
                float flick = 1f + fl * 2f * (Mathf.PerlinNoise(t * 2.3f + l.seed, l.seed) - 0.5f) + fl * 0.6f * (Mathf.PerlinNoise(t * 9f, l.seed * 1.7f) - 0.5f);
                if (l.light != null)
                {
                    l.light.enabled = l.lit;
                    if (l.lit) l.light.intensity = l.baseInt * f * flick * l.near;
                }
                if (l.glow != null)
                {
                    bool show = f > 0.01f;
                    if (l.glow.gameObject.activeSelf != show) l.glow.gameObject.SetActive(show);
                    if (show && cam != null) l.glow.rotation = Quaternion.LookRotation(l.glow.position - cp, cam.transform.up);
                }
            }
            if (_mLampGlow != null && _mLampGlow.HasProperty("_TintColor"))
            {
                float a = (1f - 0.8f * CapeMercyWeather.WhiteK) * Mathf.Clamp01(0.5f * _cfgLampGlow.Value * f * (1f + fl * (Mathf.PerlinNoise(t * 2.3f, 3.1f) - 0.5f)));
                _mLampGlow.SetColor("_TintColor", new Color(0.5f, 0.38f, 0.22f, a));
                foreach (var kv in _tintGlows) kv.Key.SetColor("_TintColor", new Color(kv.Value.r * 0.5f, kv.Value.g * 0.5f, kv.Value.b * 0.5f, a));
            }
        }

        // a line for the report
        internal static string LampReport()
        {
            return "lamps: " + (LampsOn ? _lamps.Count + " built; " + _lampNotes : "off");
        }
    }
}
