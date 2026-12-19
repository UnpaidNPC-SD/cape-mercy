using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The fires of the open fireplaces (inn, market hall, trading house): always burning, decoration only (no items, nothing saved,
    // no cooking). Looks, light and sound are copied from the game's own stove (StoveFuelTrigger: fireParticles, light, its
    // AudioSource); the three logs are static copies of the game's 'fuel wood'.
    //  - BuildModel calls BuildFires: every "fireplace firebox floor" part gets a fire. Its size is the firebox, the opening's top
    //    is the bottom of the hood over it, the front is the side of the "fireplace hearth" part. No plan has to know about it.
    //  - The flame is measured (a simulated moment of the copied particles) and scaled to fit the opening.
    //  - TickFires (Island.Tick): only the fire of the building the player is in burns (flame, light, sound), for the frame rate.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgFireOn;
        private static ConfigEntry<float> _cfgFireSize, _cfgFireBright, _cfgFireVolume;
        private static ConfigEntry<float> _cfgFireFlicker, _cfgFireSoundDist, _cfgFireLogScale;
        private static ConfigEntry<string> _cfgFireStove, _cfgFireLog;

        private static void BindFireConfig(ConfigFile cfg)
        {
            _cfgFireOn = Dev.User.Bind("Fireplaces", "Enabled", true, "Burning fires in the fireplaces of the inn, the market hall and the trading house (only in the building you are in).");
            _cfgFireSize = Dev.User.Bind("Fireplaces", "FlameSize", 1.5f, new ConfigDescription("Size of the flames (1 = fitted to the fireplace's opening).", new AcceptableValueRange<float>(0.3f, 2f)));
            _cfgFireBright = Dev.User.Bind("Fireplaces", "Brightness", 1.5f, new ConfigDescription("Light of the fires (1 = the same as the game's stove).", new AcceptableValueRange<float>(0f, 3f)));
            _cfgFireVolume = Dev.User.Bind("Fireplaces", "Volume", 0.2f, new ConfigDescription("Loudness of the crackling fire.", new AcceptableValueRange<float>(0f, 1f)));
            _cfgFireStove = cfg.Bind("Fireplaces", "Stove", "stove_small_m", "The game's stove whose flame, light and sound the fires copy (item name without its number).");
            _cfgFireLog = cfg.Bind("Fireplaces", "Log", "fuel wood", "The game's item used for the three logs.");
            _cfgFireLogScale = cfg.Bind("Fireplaces", "LogScale", 1.25f, "Size of the logs (1 = the game's 43 cm fuel wood).");
            _cfgFireFlicker = cfg.Bind("Fireplaces", "Flicker", 0.18f, "How much the firelight flickers (0 = steady).");
            _cfgFireSoundDist = cfg.Bind("Fireplaces", "SoundDistance", 9f, "The fire is heard up to this many metres.");
        }

        private sealed class Fire
        {
            public Transform t, flame, home; public Bounds inside; public Light light; public AudioSource audio; public float baseInt, seed, fit, lit;
        }

        private static readonly List<Fire> _fires = new List<Fire>();
        private static string _fireNotes = "";

        private static void BuildFires(Model m)
        {
            if (_cfgFireOn == null) return;
            if (_fires.TrueForAll(x => x.t == null)) { _fires.Clear(); _fireNotes = ""; }   // first house, or the island was rebuilt
            foreach (Part p in m.Parts)
            {
                if (p.Name != "fireplace firebox floor") continue;
                try { MakeFire(m, p); }
                catch (Exception e) { Plugin.NoteOnce("ERROR: the fire in the " + m.Name + " was not built: " + e); }
            }
        }

        private static void MakeFire(Model m, Part floor)
        {
            Vector3 lo = U(floor.Min), hi = U(floor.Max), mid = (lo + hi) * 0.5f;
            float top = float.MaxValue;
            Vector3 front = Vector3.forward;
            foreach (Part p in m.Parts)
            {
                if (p.Name == "fireplace hood" || p.Name == "fireplace") top = Mathf.Min(top, (float)p.Min.y);
                else if (p.Name == "fireplace hearth")
                {
                    Vector3 d = (U(p.Min) + U(p.Max)) * 0.5f - mid;
                    front = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Sign(d.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(d.z));
                }
            }
            bool alongX = Mathf.Abs(front.x) > 0.5f;
            float w = alongX ? hi.z - lo.z : hi.x - lo.x, depth = alongX ? hi.x - lo.x : hi.z - lo.z;
            float h = top == float.MaxValue ? 0.7f : top - hi.y;

            // the fire's frame: origin on the middle of the firebox floor, z = out of the opening, x = along it
            var go = new GameObject("fireplace fire");
            go.transform.SetParent(_root, false);
            go.transform.localPosition = new Vector3(mid.x, hi.y, mid.z);
            go.transform.localRotation = Quaternion.LookRotation(front, Vector3.up);
            var fire = new Fire { t = go.transform, home = _root, inside = Indoors(m), seed = UnityEngine.Random.value * 100f, fit = 1f };

            float logTop = BuildLogs(go.transform);

            Kind stove = ItemKind(_cfgFireStove.Value);
            StoveFuelTrigger trig = stove != null ? stove.src.GetComponentInChildren<StoveFuelTrigger>(true) : null;
            string note = m.Name + " " + w.ToString("F2") + " x " + h.ToString("F2") + " m: ";
            if (trig == null) note += "stove '" + _cfgFireStove.Value + "' " + (stove == null ? "NOT FOUND" : "has no StoveFuelTrigger") + " (light only)";
            else note += BuildFlame(fire, stove, trig, w, h, depth, logTop);

            Light src = trig != null ? Field<Light>(trig, "light") : null;
            var lg = new GameObject("light");
            lg.transform.SetParent(go.transform, false);
            lg.transform.localPosition = new Vector3(0f, h * 0.55f, depth * 0.2f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = src != null ? src.color : new Color(1f, 0.6f, 0.25f);
            fire.baseInt = src != null ? src.intensity : 1.5f;
            l.range = src != null ? src.range : 8f;
            l.intensity = 0f;
            l.shadows = LightShadows.Soft;   // the brickwork keeps the light out of the rooms behind it
            l.shadowNearPlane = 0.1f;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;
            fire.light = l;
            note += ", light " + fire.baseInt.ToString("F2") + " range " + l.range.ToString("F1") + (src == null ? " (own)" : "");

            AudioSource a = trig != null ? trig.GetComponent<AudioSource>() : null;
            if (a != null && a.clip != null)
            {
                AudioSource s = lg.AddComponent<AudioSource>();
                s.clip = a.clip;
                s.outputAudioMixerGroup = a.outputAudioMixerGroup;
                s.playOnAwake = false;
                s.loop = true;
                s.pitch = a.pitch;
                s.spatialBlend = 1f;
                s.dopplerLevel = 0f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 1f;
                s.maxDistance = _cfgFireSoundDist.Value;
                s.enabled = false;
                fire.audio = s;
                note += ", sound '" + a.clip.name + "'";
            }
            else note += ", no sound";

            _fires.Add(fire);
            _fireNotes += (_fireNotes.Length > 0 ? " | " : "") + note;
        }

        // the building's inside, in its own frame: over the floors, up to its highest part
        private static Bounds Indoors(Model m)
        {
            var b = new Bounds();
            bool any = false;
            float top = 0f;
            foreach (Part p in m.Parts)
            {
                top = Mathf.Max(top, (float)p.Max.y);
                if (p.Kind != PartKind.Floor) continue;
                Vector3 lo = U(p.Min), hi = U(p.Max);
                if (!any) { b.SetMinMax(lo, hi); any = true; }
                else { b.Encapsulate(lo); b.Encapsulate(hi); }
            }
            Vector3 min = b.min - new Vector3(0.2f, 0.5f, 0.2f), max = b.max + new Vector3(0.2f, 0f, 0.2f);
            max.y = top;
            b.SetMinMax(min, max);
            return b;
        }

        // two logs side by side along the opening, the third askew on top of them; returns the height of the lower logs
        private static float BuildLogs(Transform parent)
        {
            Kind k = ItemKind(_cfgFireLog.Value);
            if (k == null) { _fireNotes += "'" + _cfgFireLog.Value + "' NOT FOUND, no logs; "; return 0.08f; }
            Vector3 s = k.b.size;
            // the log's longest axis -> x
            Quaternion lie = s.x >= s.y && s.x >= s.z ? Quaternion.identity : s.y >= s.z ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(0f, 90f, 0f);
            Bounds rb = RotBounds(k, lie);
            float sc = _cfgFireLogScale.Value, lh = rb.size.y * sc;
            Log(parent, k, lie, rb.center, sc, new Vector3(0.02f, lh * 0.5f, 0.1f), 4f);
            Log(parent, k, lie, rb.center, sc, new Vector3(-0.03f, lh * 0.5f, -0.1f), 183f);
            Log(parent, k, lie, rb.center, sc, new Vector3(0f, lh * 1.45f, 0f), 38f);
            return lh;
        }

        private static void Log(Transform parent, Kind k, Quaternion lie, Vector3 center, float scale, Vector3 at, float yaw)
        {
            var g = new GameObject("log");
            g.transform.SetParent(parent, false);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            g.transform.localRotation = rot * lie;
            g.transform.localScale = Vector3.one * scale;
            g.transform.localPosition = at - rot * (center * scale);
            Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
            foreach (MeshRenderer r in Looks(k.src))
            {
                Matrix4x4 mm = inv * r.transform.localToWorldMatrix;
                var part = new GameObject(r.name);
                part.transform.SetParent(g.transform, false);
                part.transform.localPosition = mm.MultiplyPoint3x4(Vector3.zero);
                part.transform.localRotation = mm.rotation;
                part.transform.localScale = mm.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterials = r.sharedMaterials;
                mr.shadowCastingMode = ShadowCastingMode.Off;   // they lie in the fire: their shadows would only darken the hearth
            }
        }

        // a copy of the stove's fire particles, scaled to the opening
        private static string BuildFlame(Fire fire, Kind stove, StoveFuelTrigger trig, float w, float h, float depth, float logTop)
        {
            ParticleSystem src = Field<ParticleSystem>(trig, "fireParticles"), smoke = Field<ParticleSystem>(trig, "smokeParticles");
            if (src == null) return "no flame particles in the stove";
            var holder = new GameObject("flame");
            holder.transform.SetParent(fire.t, false);
            GameObject f = UnityEngine.Object.Instantiate(src.gameObject, holder.transform);
            f.name = "fire";
            StripToLooks(f);
            foreach (MeshRenderer r in f.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            if (smoke != null && smoke != src && smoke.transform.IsChildOf(src.transform))   // the chimney smokes already
                foreach (ParticleSystem c in f.GetComponentsInChildren<ParticleSystem>(true))
                    if (c.name == smoke.name && c.gameObject != f) { UnityEngine.Object.DestroyImmediate(c.gameObject); break; }

            Matrix4x4 fm = stove.src.transform.worldToLocalMatrix * src.transform.localToWorldMatrix;
            Vector3 scale = src.main.scalingMode == ParticleSystemScalingMode.Hierarchy ? fm.lossyScale
                          : src.main.scalingMode == ParticleSystemScalingMode.Local ? src.transform.localScale : Vector3.one;
            f.transform.localPosition = Vector3.zero;
            f.transform.localRotation = fm.rotation;
            f.transform.localScale = scale;
            f.SetActive(true);
            foreach (ParticleSystem ps in f.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;   // the world origin moves with the player
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;       // everything follows FlameSize
                main.loop = true;
                main.playOnAwake = true;
                main.prewarm = true;                                          // full flame as soon as one walks in
            }

            // the flame's real extents: a simulated moment of the copied particles, in the holder's frame
            var top = f.GetComponent<ParticleSystem>();
            top.Simulate(4f, true, true);
            var buf = new ParticleSystem.Particle[Mathf.Max(1, top.main.maxParticles)];
            int n = top.GetParticles(buf);
            float size = (Mathf.Abs(scale.x) + Mathf.Abs(scale.y) + Mathf.Abs(scale.z)) / 3f;
            var b = new Bounds();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = holder.transform.InverseTransformPoint(f.transform.TransformPoint(buf[i].position));
                var pb = new Bounds(p, Vector3.one * buf[i].GetCurrentSize(top) * size * 0.7f);   // the picture's edge is soft
                if (i == 0) b = pb; else b.Encapsulate(pb);
            }
            float baseY = logTop * 0.8f;
            string note;
            if (n > 0 && b.max.y > 0.02f)
            {
                fire.fit = Mathf.Clamp(Mathf.Min((h - baseY) * 0.92f / b.max.y, w * 0.85f / Mathf.Max(0.05f, b.size.x), depth * 0.95f / Mathf.Max(0.05f, b.size.z)), 0.3f, 2f);
                f.transform.localPosition = new Vector3(-b.center.x, 0f, -b.center.z);
                note = "flame " + b.size.x.ToString("F2") + " x " + b.max.y.ToString("F2") + " x " + b.size.z.ToString("F2") + " m (" + n + " particles) fitted x" + fire.fit.ToString("F2");
            }
            else note = "flame not measured (" + n + " particles), fitted x1";
            holder.transform.localPosition = new Vector3(0f, baseY, 0f);
            holder.transform.localScale = Vector3.one * fire.fit * _cfgFireSize.Value;
            top.Play(true);
            fire.flame = holder.transform;
            return note;
        }

        internal static void TickFires()
        {
            if (_fires.Count == 0) return;
            for (int i = _fires.Count - 1; i >= 0; i--) if (_fires[i].t == null) _fires.RemoveAt(i);   // the island was rebuilt
            Camera cam = Plugin.MainCam;
            if (cam == null) return;
            Vector3 cp = cam.transform.position;
            bool on = _cfgFireOn.Value;
            Fire near = null;
            float best = float.MaxValue;
            foreach (Fire f in _fires)
            {
                if (!on || f.home == null || !f.inside.Contains(f.home.InverseTransformPoint(cp))) continue;
                float d = Vector3.Distance(f.t.position, cp);
                if (d < best) { best = d; near = f; }
            }
            float t = Time.time, fl = _cfgFireFlicker.Value, heard = _cfgFireSoundDist.Value;
            foreach (Fire f in _fires)
            {
                bool burns = f == near;
                if (f.flame != null && f.flame.gameObject.activeSelf != burns) f.flame.gameObject.SetActive(burns);   // the logs stay
                if (f.t.gameObject.activeSelf != on) f.t.gameObject.SetActive(on);
                if (!burns)
                {
                    f.lit = 0f;
                    f.light.enabled = false;
                    if (f.audio != null) f.audio.enabled = false;
                    continue;
                }
                if (f.flame != null)
                {
                    float s = f.fit * _cfgFireSize.Value;
                    if (Mathf.Abs(f.flame.localScale.x - s) > 0.001f) f.flame.localScale = Vector3.one * s;
                }
                f.lit = Mathf.MoveTowards(f.lit, 1f, Time.deltaTime * 2f);
                bool lit = f.lit > 0f && _cfgFireBright.Value > 0f;
                if (f.light.enabled != lit) f.light.enabled = lit;
                if (lit)
                {
                    float flick = 1f + fl * 1.4f * (Mathf.PerlinNoise(t * 2.1f + f.seed, f.seed) - 0.5f) + fl * 0.8f * (Mathf.PerlinNoise(t * 8f, f.seed * 1.7f) - 0.5f);
                    f.light.intensity = f.baseInt * _cfgFireBright.Value * f.lit * flick;
                }
                if (f.audio != null)
                {
                    bool play = _cfgFireVolume.Value > 0f && (f.t.position - cp).sqrMagnitude < (heard + 2f) * (heard + 2f);
                    if (f.audio.enabled != play) { f.audio.enabled = play; if (play) f.audio.Play(); }
                    if (play) f.audio.volume = _cfgFireVolume.Value;
                }
            }
        }

        // a line for the report
        internal static string FireReport()
        {
            return "fireplace fires: " + _fires.Count + " built; " + _fireNotes;
        }
    }
}
