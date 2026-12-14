using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // ==========================================================================================
    //  The two whale-rib beacons at the north channel's entrance (model: BeaconModel.cs, notes: docs/beacon.md).
    //  One stands on the ice wall on each side of the channel, where it meets the open ice's edge: the west one
    //  (port side when coming in) burns a deeper red-orange, the east one a paler yellow. A steady, flickering fire
    //  (own particles + a warm point light + a far glow), no turning beams: a ship tells it from the lighthouse.
    //  The bone feet stand straight in the ice (the lowest foot is sunk 0.3 m). The towers are children of the
    //  floating ice, so they rise and fall with the tide (IceTide). Built after the ice sheet (it needs its colliders).
    // ==========================================================================================
    internal static class Beacon
    {
        private static ConfigEntry<bool> _cfgOn, _cfgAlways;
        private static ConfigEntry<float> _cfgOffset, _cfgBack, _cfgRange, _cfgBright, _cfgFire, _cfgGlare, _cfgGlareMax, _cfgGlareBright, _cfgOnHour, _cfgOffHour, _cfgRib;
        private static ConfigEntry<Color> _cfgLeft, _cfgRight;

        private sealed class Tower
        {
            public Transform t, glare; public Light light; public ParticleSystem[] fire; public Material glareMat;
            public Color color; public float seed, occlTarget = 1f, occl = 1f, nextRay, fireY;
        }
        private static readonly List<Tower> _towers = new List<Tower>();
        private static Material _fireMat;
        private static float _night = -1f;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("Beacon", "Enabled", true, "The two whale-rib beacons at the north channel's entrance.");
            _cfgOffset = cfg.Bind("Beacon", "Offset", 11f, "Distance of each beacon from the channel's edge (metres, towards the ice wall's crest).");
            _cfgBack = cfg.Bind("Beacon", "EntranceBack", 30f, "The pair stands this many metres inside the open ice's edge.");
            _cfgRib = cfg.Bind("Beacon", "RibLength", 7.4f, "Length of the whale ribs (metres; the tips stand about 0.9 x this high).");
            _cfgAlways = cfg.Bind("Beacon", "LightAlwaysOn", true, "true = the fires burn day and night; false = only between LightOnHour and LightOffHour.");
            _cfgOnHour = cfg.Bind("Beacon", "LightOnHour", 19f, "The fires are lit at this hour (game time).");
            _cfgOffHour = cfg.Bind("Beacon", "LightOffHour", 6f, "The fires are put out at this hour (game time).");
            _cfgFire = cfg.Bind("Beacon", "FireSize", 1f, "Size of the flames (1 = default).");
            _cfgRange = cfg.Bind("Beacon", "LightRange", 25f, "Range of the fire's light (metres).");
            _cfgBright = cfg.Bind("Beacon", "LightBrightness", 2f, "Brightness of the fire's light.");
            _cfgGlare = cfg.Bind("Beacon", "GlareSize", 0.5f, "Apparent size of the far glow (degrees; 0 = off).");
            _cfgGlareMax = cfg.Bind("Beacon", "GlareMaxDistance", 2500f, "The far glow is seen up to this distance (metres), then fades out.");
            _cfgGlareBright = cfg.Bind("Beacon", "GlareBrightness", 1f, "Brightness of the far glow (1 = default).");
            _cfgLeft = cfg.Bind("Beacon", "LeftColor", new Color(1f, 0.42f, 0.16f, 1f), "Fire colour of the west (left, port) beacon: deeper red-orange.");
            _cfgRight = cfg.Bind("Beacon", "RightColor", new Color(1f, 0.78f, 0.38f, 1f), "Fire colour of the east (right, starboard) beacon: paler yellow.");
        }

        // the two places (island metres, west first) and the channel's z there; false if the channel has no outer end
        private static bool _spotsDone, _spotsOk;
        private static Vector2 _sw, _se; private static float _sz;
        private static bool Spots(out Vector2 west, out Vector2 east, out float z)
        {
            if (!_spotsDone) { _spotsDone = true; _spotsOk = FindSpots(out _sw, out _se, out _sz); }
            west = _sw; east = _se; z = _sz;
            return _spotsOk;
        }

        private static bool FindSpots(out Vector2 west, out Vector2 east, out float z)
        {
            west = east = Vector2.zero; z = 0f;
            for (float zz = 300f; zz < 6000f; zz += 2f)
            {
                float cx = IslandIce.ChannelCenter(zz);
                float d = Mathf.Sqrt(cx * cx + zz * zz);
                if (d < IslandIce.InnerEdgeR(cx, zz) - _cfgBack.Value) continue;
                float hw = IslandIce.ChannelHalfWidth(zz) + _cfgOffset.Value;
                west = new Vector2(cx - hw, zz); east = new Vector2(cx + hw, zz); z = zz;
                return true;
            }
            return false;
        }

        // rocks, paths and so on keep away from the towers
        internal static bool Blocks(float x, float z)
        {
            if (_cfgOn == null || !_cfgOn.Value) return false;
            Vector2 w, e; float zz;
            if (!Spots(out w, out e, out zz)) return false;
            float r = 2.5f * 2.5f;
            return (x - w.x) * (x - w.x) + (z - w.y) * (z - w.y) < r || (x - e.x) * (x - e.x) + (z - e.y) * (z - e.y) < r;
        }

        internal static string Build(Transform root)
        {
            if (_cfgOn == null || !_cfgOn.Value) return "beacons: switched off";
            Vector2 w, e; float zc;
            if (!Spots(out w, out e, out zc)) return "beacons: no channel entrance found, skipped";
            Transform ice = root.Find("Cape Mercy ice (uszo)");
            Transform parent = ice != null ? ice : root;
            Physics.SyncTransforms();

            Material bone = Lighthouse.Plain("beacon bone", new Color(0.80f, 0.76f, 0.66f), 0f, 0.2f);
            Material iron = Lighthouse.Plain("beacon iron", new Color(0.10f, 0.10f, 0.105f), 0.4f, 0.35f);
            Material rope = Lighthouse.Plain("beacon rope", new Color(0.74f, 0.66f, 0.50f), 0f, 0.05f);
            Material ropeRed = Lighthouse.Plain("beacon red rope", new Color(0.62f, 0.15f, 0.12f), 0f, 0.05f);
            Material oil = Lighthouse.Plain("beacon oil", new Color(0.04f, 0.03f, 0.02f), 0f, 0.6f);
            Func<string, Material> mat = k => k == "bone" ? bone : k == "iron" ? iron : k == "ropered" ? ropeRed : k == "oil" ? oil : rope;

            string rep = "";
            var ends = new Vector3[2];
            var have = new bool[2];
            for (int side = 0; side < 2; side++)
            {
                Vector2 p = side == 0 ? w : e;
                var o = new BeaconOptions { Seed = 11 + side * 5, Rope = side == 0 ? "ropered" : "rope", Yaw = 90 + side * 40, RibLength = _cfgRib.Value };
                BeaconInfo info;
                List<BoatTri> tris = BeaconModel.Build(o, out info);
                foreach (string f in info.Faults) Plugin.Note("Cape Mercy beacon FAULT: " + f);

                // the ice under the three feet (the lowest one decides; the others are sunk a little more)
                float low = float.MaxValue; int hits = 0;
                for (int i = 0; i < 3; i++)
                {
                    float gy;
                    if (IceTop(root, p.x + (float)info.FootX[i], p.y + (float)info.FootZ[i], out gy)) { low = Mathf.Min(low, gy); hits++; }
                }
                if (hits == 0) { rep += (rep.Length > 0 ? "; " : "") + (side == 0 ? "west" : "east") + " beacon: no ice under it at x " + p.x.ToString("F0") + ", z " + p.y.ToString("F0") + ", skipped"; continue; }
                float baseY = low - 0.3f;
                ends[side] = new Vector3(p.x, baseY + (float)info.ContactY, p.y);
                have[side] = true;

                var go = TradeHouse.TriModel(parent, side == 0 ? "Cape Mercy beacon west" : "Cape Mercy beacon east", tris, Vector3.zero, Quaternion.identity, mat, k => 2f, true);
                go.transform.position = root.TransformPoint(new Vector3(p.x, baseY, p.y));
                go.transform.rotation = root.rotation;
                var col = new GameObject("collider");
                col.transform.SetParent(go.transform, false);
                var mesh = new Mesh { name = "beacon collider" };
                var vs = new List<Vector3>(); var ix = new List<int>();
                foreach (BoatTri t in tris)
                {
                    if (t.Mat != "bone" && t.Mat != "iron") continue;
                    ix.Add(vs.Count); ix.Add(vs.Count + 1); ix.Add(vs.Count + 2);
                    vs.Add(new Vector3((float)t.A.x, (float)t.A.y, (float)t.A.z)); vs.Add(new Vector3((float)t.B.x, (float)t.B.y, (float)t.B.z)); vs.Add(new Vector3((float)t.C.x, (float)t.C.y, (float)t.C.z));
                }
                mesh.SetVertices(vs); mesh.SetTriangles(ix, 0);
                col.AddComponent<MeshCollider>().sharedMesh = mesh;

                var tw = new Tower { t = go.transform, color = side == 0 ? _cfgLeft.Value : _cfgRight.Value, seed = UnityEngine.Random.value * 100f, fireY = (float)info.OilY };
                BuildFire(tw);
                _towers.Add(tw);
                rep += (rep.Length > 0 ? "; " : "") + (side == 0 ? "west" : "east") + " at x " + p.x.ToString("F0") + ", z " + p.y.ToString("F0") + ", ice " + low.ToString("F2")
                       + " m, fire " + (baseY + info.OilY).ToString("F1") + " m (" + info.Report().Substring(8) + ")";
            }
            if (have[0] && have[1])
            {
                // a rope tied across the channel between the two lashings
                Vector3 mid = (ends[0] + ends[1]) * 0.5f;
                Vector3 r0 = ends[0] - mid, r1 = ends[1] - mid;
                List<BoatTri> ropeTris = BeaconModel.Rope(new V3(r0.x, r0.y, r0.z), new V3(r1.x, r1.y, r1.z), 1.5, 24);
                var rg = TradeHouse.TriModel(parent, "Cape Mercy beacon rope", ropeTris, Vector3.zero, Quaternion.identity, mat, k => 2f, true);
                rg.transform.position = root.TransformPoint(mid);
                rg.transform.rotation = root.rotation;
                rep += "; rope between the beacons";
            }
            return "beacons: channel entrance at z " + zc.ToString("F0") + "; " + rep;
        }

        // the top of the ice (or land) at an island-metre place, from a ray down on layer 14
        private static bool IceTop(Transform root, float x, float z, out float y)
        {
            y = 0f;
            Vector3 from = root.TransformPoint(new Vector3(x, 80f, z));
            RaycastHit h;
            if (!Physics.Raycast(from, -root.up, out h, 200f, 1 << 14, QueryTriggerInteraction.Ignore)) return false;
            y = root.InverseTransformPoint(h.point).y;
            return true;
        }

        // ------------------------------------------------------------ the fire (effects: the only place that makes it)

        private static void BuildFire(Tower tw)
        {
            Shader add = null;
            foreach (string n in new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive", "Sprites/Default" })
            { add = Shader.Find(n); if (add != null) break; }
            if (add == null) { Plugin.NoteOnce("Cape Mercy beacon: no additive shader, only the light"); }
            if (_fireMat == null && add != null)
            {
                _fireMat = new Material(add) { name = "cape mercy beacon fire", mainTexture = Lighthouse.GlowTexture() };
                if (_fireMat.HasProperty("_TintColor")) _fireMat.SetColor("_TintColor", new Color(0.6f, 0.6f, 0.6f, 0.6f));
                _fireMat.renderQueue = 3100;
            }
            float fs = Mathf.Max(0.2f, _cfgFire.Value);
            var fire = new List<ParticleSystem>();
            if (_fireMat != null)
            {
                var go = new GameObject("fire");
                go.transform.SetParent(tw.t, false);
                go.transform.localPosition = new Vector3(0f, tw.fireY, 0f);
                go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true; main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * fs, 1.7f * fs);
                main.startSize = new ParticleSystem.MinMaxCurve(0.55f * fs, 0.95f * fs);
                main.startColor = Color.white;
                main.maxParticles = 120;
                var em = ps.emission; em.rateOverTime = 55f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 7f; sh.radius = 0.32f;
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0f), new GradientColorKey(tw.color, 0.4f), new GradientColorKey(new Color(0.45f, 0.08f, 0.02f), 1f) },
                          new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.12f), new GradientAlphaKey(0.55f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
                var sz = ps.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.15f)));
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = _fireMat; r.renderMode = ParticleSystemRenderMode.Billboard;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                fire.Add(ps);
            }
            tw.fire = fire.ToArray();

            var lg = new GameObject("fire light");
            lg.transform.SetParent(tw.t, false);
            lg.transform.localPosition = new Vector3(0f, tw.fireY + 0.5f * fs, 0f);
            tw.light = lg.AddComponent<Light>();
            tw.light.type = LightType.Point; tw.light.color = tw.color;
            tw.light.range = Mathf.Max(3f, _cfgRange.Value);
            tw.light.intensity = 0f; tw.light.shadows = LightShadows.None; tw.light.enabled = false;

            if (_cfgGlare.Value > 0f && add != null)
            {
                tw.glareMat = new Material(add) { name = "cape mercy beacon glow", mainTexture = Lighthouse.GlowTexture() };
                tw.glareMat.renderQueue = 3200;
                var go = new GameObject("far glow");
                go.transform.SetParent(tw.t, false);
                go.AddComponent<MeshFilter>().sharedMesh = Lighthouse.QuadMesh();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = tw.glareMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                go.SetActive(false);
                tw.glare = go.transform;
            }
        }

        private static float NightFactor()
        {
            if (_cfgAlways.Value) return 1f;
            if (Sun.sun == null) return 0f;
            float h = Sun.sun.localTime, on = _cfgOnHour.Value, off = _cfgOffHour.Value;
            return Mathf.Max(Mathf.Clamp01((h - on) / 0.5f + 1f), Mathf.Clamp01((off - h) / 0.5f));
        }

        // called every frame (Island.Tick)
        internal static void Tick()
        {
            if (_towers.Count == 0) return;
            float n = NightFactor();
            Camera cam = Camera.main;
            bool lit = n > 0.01f;
            foreach (Tower tw in _towers)
            {
                if (tw.t == null) continue;
                float fl = 1f + 0.18f * (Mathf.PerlinNoise(Time.time * 7f, tw.seed) - 0.5f) * 2f + 0.08f * Mathf.Sin(Time.time * 19f + tw.seed);
                Vector3 lamp = tw.t.TransformPoint(new Vector3(0f, tw.fireY + 0.3f, 0f));
                float dist = cam != null ? Vector3.Distance(cam.transform.position, lamp) : 1e6f;
                // the real light only close up (its range is short); fire only while lit
                if (tw.light != null)
                {
                    bool on = lit && dist < _cfgRange.Value + 120f;
                    if (tw.light.enabled != on) tw.light.enabled = on;
                    if (on) tw.light.intensity = _cfgBright.Value * n * fl;
                }
                foreach (ParticleSystem ps in tw.fire)
                {
                    if (lit && !ps.isPlaying) ps.Play();
                    else if (!lit && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                UpdateGlare(tw, n, fl, cam, lamp, dist);
            }
            _night = n;
        }

        private static void UpdateGlare(Tower tw, float night, float fl, Camera cam, Vector3 lamp, float dist)
        {
            if (tw.glare == null) return;
            if (night <= 0.01f || cam == null || dist < 1f) { if (tw.glare.gameObject.activeSelf) tw.glare.gameObject.SetActive(false); return; }
            Vector3 eye = cam.transform.position, dir = (lamp - eye) / dist;
            if (Time.time >= tw.nextRay)
            {
                tw.nextRay = Time.time + 0.25f;
                bool hit = dist > 15f && Physics.Raycast(eye, dir, dist - 12f, 1 << 14, QueryTriggerInteraction.Ignore);
                tw.occlTarget = hit ? 0f : 1f;
            }
            tw.occl = Mathf.MoveTowards(tw.occl, tw.occlTarget, Time.deltaTime * 3f);
            float near = Mathf.Clamp01((dist - 25f) / 60f);
            float maxD = Mathf.Max(300f, _cfgGlareMax.Value);
            float far = 1f - Mathf.Clamp01((dist - maxD) / (0.4f * maxD));
            float vis = night * near * tw.occl * far;
            if (vis <= 0.005f) { if (tw.glare.gameObject.activeSelf) tw.glare.gameObject.SetActive(false); return; }
            if (!tw.glare.gameObject.activeSelf) tw.glare.gameObject.SetActive(true);
            float size = Mathf.Max(2.5f, 2f * dist * Mathf.Tan(_cfgGlare.Value * Mathf.Deg2Rad * 0.5f));
            float place = Mathf.Min(dist - Mathf.Min(dist * 0.5f, 2f + size * 0.5f), 300f);
            tw.glare.position = eye + dir * place;
            tw.glare.rotation = Quaternion.LookRotation(dir, cam.transform.up);
            tw.glare.localScale = Vector3.one * (size * place / dist);
            float b = Mathf.Max(0f, _cfgGlareBright.Value);
            if (tw.glareMat.HasProperty("_TintColor"))
            {
                Color c = tw.color * 0.7f; c.a = Mathf.Clamp01(0.45f * vis * b * fl);
                tw.glareMat.SetColor("_TintColor", c);
            }
        }
    }
}
