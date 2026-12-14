using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The Horror: a ship frozen into the inner ice sheet south-east of the island (Wreck thread).
    // Built at runtime from the LOOKS of one of the game's own boats (default: the Aestrin "medi medium" = the brig):
    // every visible mesh of the boat is copied (no scripts, no physics of the boat), the materials are copied and
    // weathered. The brig has two masts; a THIRD (mizzen) mast is added as a broken STUMP aft of the main mast
    // (made from the main mast's own mesh, cut off with a splintered end), and the broken-off upper part lies
    // across the rail down onto the ice. The hull lists, its bow pushed up a little by the ice.
    // Place: the user's F9 point (island-local 865.2, -588.6), inside the solid ice ~137 m from its edge, on purpose.
    // A survey of the source boat (every part: path, mesh, size, materials) goes to BepInEx\CapeMercy_wreck_survey.txt.
    // If the boat is not in memory yet at build time, it retries every 15 s for 10 minutes (Tick).
    internal static class Wreck
    {
        private static ConfigEntry<bool> _cfgCargo; private static ConfigEntry<int> _cfgCargoMax;
        private static ConfigEntry<bool> _cfgOn, _cfgFallen, _cfgFlipBow, _cfgColliders, _cfgSurvey, _cfgRidge;
        private static ConfigEntry<float> _cfgRidgeH, _cfgRidgeW, _cfgHullFit, _cfgSnowDepth, _cfgSnowCover;
        private static ConfigEntry<bool> _cfgDeckSnow;
        private static ConfigEntry<bool> _cfgSails, _cfgFromFile, _cfgBreak3;
        private static ConfigEntry<string> _cfgSkipCap;
        private static ConfigEntry<float> _cfgBoomY, _cfgSailTear;
        private static ConfigEntry<float> _cfgX, _cfgZ, _cfgHeading, _cfgList, _cfgPitch, _cfgLift, _cfgDraft;
        private static ConfigEntry<float> _cfgStumpH, _cfgStumpJag, _cfgStumpAft, _cfgWeather, _cfgFallenLen;
        private static ConfigEntry<string> _cfgBoat, _cfgSkip, _cfgNoCollider, _cfgStumpFrom;

        private static Transform _root;
        private static GameObject _wreck;
        private static bool _done;
        private static float _nextTry, _giveUp;
        private static int _tries;

        internal static void BindConfig(ConfigFile cfg)
        {
            const string S = "Wreck";
            _cfgOn = cfg.Bind(S, "Enabled", true, "Whether the Horror (the wreck frozen in the ice) is built.");
            _cfgX = cfg.Bind(S, "X", 865.2f, "Place of the wreck's middle: island-local x (metres east of the island's centre; F9 prints it).");
            _cfgZ = cfg.Bind(S, "Z", -588.6f, "Place of the wreck's middle: island-local z (metres north of the island's centre).");
            _cfgHeading = cfg.Bind(S, "Heading", 215f, "Bearing the bow points to (degrees, clockwise from north).");
            _cfgList = cfg.Bind(S, "ListDeg", 0f,"How much the ship lists (heels) to one side, degrees (positive = to port, negative = to starboard).");
            _cfgPitch = cfg.Bind(S, "PitchDeg", 0f,"Bow raised by this many degrees (the ice pushed it up).");
            _cfgLift = cfg.Bind(S, "WaterlineVsIceM", -0.75f, "The ship's waterline relative to the ice top (metres; negative = the hull sits deeper in the ice). Not much lower than -0.75: the hold must stay above the sea."); 
            _cfgDraft = cfg.Bind(S, "WaterlineM", -1f, "The source boat's waterline above its keel (metres). -1 = automatic (from where the source boat floats).");
            _cfgBoat = cfg.Bind(S, "Boat", "medi medium", "Which of the game's boats the wreck is made from: its scene name after 'BOAT ' (medi medium = the Aestrin brig).");
            _cfgFlipBow = cfg.Bind(S, "FlipBow", false, "true if the wreck's bow and stern came out the wrong way round (the report says how the bow was found).");
            _cfgSkip = cfg.Bind(S, "SkipParts2", @"sail|cloth|water|mask|trigger|splash|wind|flag|telltale|lantern|light|hammock|embark|shadow|\bcol\b|_col|col_|tp_target|purchase|\bui\b|fender",
                "Parts of the source boat NOT copied (regular expression on the part's path, case ignored). Also left out: parts with Unity's "
                + "'Default-Material' (helpers the game hides, e.g. the white climbing-target capsules) and parts outside the hull (mooring ropes "
                + "thrown to a dock), except bowsprit/stays/rigging/rudder.");
            _cfgNoCollider = cfg.Bind(S, "NoColliderParts", @"rope|line|shroud|stay|ratline|boom|yard|gaff|spar|sprit|block|pulley|winch|cleat|oar",
                "Copied parts that get NO collider (thin things you should not stand on; regular expression).");
            _cfgColliders = cfg.Bind(S, "Colliders", true, "Whether you can walk on the wreck (mesh colliders on the island layer).");
            _cfgStumpH = cfg.Bind(S, "StumpHeight", 2.6f, "Height of the broken third mast's stump above the deck (metres).");
            _cfgStumpJag = cfg.Bind(S, "StumpSplinters", 0.45f, "How jagged the broken end is (metres).");
            _cfgStumpFrom = cfg.Bind(S, "StumpFrom", "mast_mizzen_0",
                "The source boat's own (hidden) mast option the stump is cut from, with its metal bands (the brig's mizzen). If not found, "
                + "the main mast is copied aft by StumpAft.");
            _cfgStumpAft = cfg.Bind(S, "StumpAft", 0.7f, "Only without StumpFrom: the stump stands aft of the main mast by this share of the fore-main mast distance.");
            _cfgFallenLen = cfg.Bind(S, "FallenLength", 8f, "Length of the broken-off mast piece (metres; the rest of the mast is gone).");
            _cfgFallen = cfg.Bind(S, "FallenMast", true, "The broken-off upper part of the third mast lies across the rail down onto the ice.");
            _cfgWeather = cfg.Bind(S, "Weathering", 0.35f, "How grey, faded and dull the wreck's materials are (0 = like the new boat, 1 = all grey).");
            _cfgCargo = cfg.Bind(S, "HoldCargo", true, "Pickable expedition crates and barrels (food, drink, fuel, medicine) in the wreck's hold.");
            _cfgCargoMax = cfg.Bind(S, "HoldCargoMax", 14, "How many cargo items at most.");
            _cfgRidge = cfg.Bind(S, "IceRidge", true, "An ice pressure ridge (snowy rubble mound) round the hull.");
            _cfgRidgeH = cfg.Bind(S, "IceRidgeHeight", 2.4f, "Highest point of the ridge at the bow (metres above the ice; lower at the stern).");
            _cfgRidgeW = cfg.Bind(S, "IceRidgeWidth", 5.5f, "Typical width of the ridge outside the hull (metres).");
            _cfgHullFit = cfg.Bind(S, "IceRidgeHullFit", 0.8f, "How wide the hull is AT THE ICE compared to its widest box (0.8 = 80 %); the ridge starts there.");
            _cfgDeckSnow = cfg.Bind(S, "DeckSnow", true, "Snow lying on the decks.");
            _cfgSnowDepth = cfg.Bind(S, "DeckSnowDepth", 0.16f, "Typical snow depth on the deck (metres; deeper on the low side).");
            _cfgSnowCover = cfg.Bind(S, "DeckSnowCover", 0.65f, "Share of the deck covered by snow (0..1).");
            _cfgSails = cfg.Bind(S, "TornSails", true, "Two torn sails (gaff main + jib) hang on the masts (code-made cloth, the game's sail material).");
            _cfgBoomY = cfg.Bind(S, "SailBoomY", 8.5f, "Height of the main boom above the source boat's keel (metres); the main sail hangs from the gaff above it.");
            _cfgSailTear = cfg.Bind(S, "SailTear", 0.5f, "How much of the sails is ripped away (0 = nearly whole, 1 = only rags at the top).");
            _cfgFromFile = cfg.Bind(S, "FromCapturedModel", true, "Build the wreck from the boat model saved with the capture key (CapeMercy_wreck_model.bin) instead of the game's own boat in memory.");
            _cfgBreak3 = cfg.Bind(S, "BreakThirdMast", false, "Captured model only: the third (mizzen) mast is cut to a stump with a fallen piece (false = it stands as built, with its sail).");
            _cfgSkipCap = cfg.Bind(S, "SkipCaptured", @"water|mask|trigger|splash|telltale|lantern|light|hammock|embark|shadow|\bcol\b|_col|col_|tp_target|purchase|\bui\b|fender|mooring",
                "Captured model only: parts NOT built (regular expression on the part's path, case ignored).");
            _cfgSurvey = cfg.Bind(S, "Survey", true, "Write BepInEx\\CapeMercy_wreck_survey.txt (the source boat's parts).");
            WreckCapture.BindConfig(cfg);
        }

        // Island.BuildIce calls it after the ice (the ice top is found with a raycast).
        internal static string Build(Transform root)
        {
            if (!_cfgOn.Value) return "wreck: off";
            _root = root;
            _giveUp = Time.unscaledTime + 600f;
            _nextTry = Time.unscaledTime + 15f;
            return TryBuild();
        }

        // Island.Tick: retries while the source boat is not found
        internal static void Tick()
        {
            WreckCapture.Tick();
            if (_done || _root == null || !_cfgOn.Value) return;
            float t = Time.unscaledTime;
            if (t < _nextTry || t > _giveUp) return;
            _nextTry = t + 15f;
            string r;
            try { r = TryBuild(); }
            catch (Exception e) { _done = true; r = "ERROR: the wreck was not built: " + e; }
            if (_done) Plugin.Note("Cape Mercy " + r + ".");
        }

        // ------------------------------------------------------------ finding the source boat

        private sealed class Part
        {
            public string name; public Material[] mats; public UnityEngine.Rendering.ShadowCastingMode shadow = UnityEngine.Rendering.ShadowCastingMode.On; public bool baked; public Mesh mesh; public Matrix4x4 m; public string path; public Bounds b; public bool collider;
        }

        private static string PathOf(Transform t, Transform root)
        {
            var sb = new StringBuilder(t.name);
            for (Transform p = t.parent; p != null && p != root; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        private static GameObject FindBoat(out string seen)
        {
            string want = "boat " + _cfgBoat.Value.Trim().ToLowerInvariant();
            GameObject best = null; int bestN = 0;
            var names = new List<string>();
            foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (g == null || !g.scene.IsValid()) continue;
                if (_root != null && g.transform.IsChildOf(_root)) continue;
                string n = g.name.ToLowerInvariant();
                if (!n.StartsWith("boat ")) continue;
                if (g.transform.parent != null && g.transform.parent.name.ToLowerInvariant().StartsWith("boat ")) continue;
                if (names.Count < 40) names.Add(g.name);
                if (!n.StartsWith(want) || n.Contains("npc") || n.Contains("walk")) continue;
                int k = g.GetComponentsInChildren<MeshRenderer>(true).Length;
                if (k > bestN) { best = g; bestN = k; }
            }
            seen = names.Count == 0 ? "none" : string.Join(", ", names.ToArray());
            return best;
        }

        private static void Grow(ref Bounds b, ref bool has, Matrix4x4 m, Bounds mb)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
            }
        }

        // ------------------------------------------------------------ building

        private static string TryBuild()
        {
            _tries++;
            string seen = "";
            WreckModel model = null; string modelNote = "";
            if (_cfgFromFile.Value)
            {
                string mf0 = WreckModel.FindFile();
                if (mf0 != null)
                {
                    try
                    {
                        model = WreckModel.Load(mf0);
                        // the game's own meshes are not all in memory yet (scene still loading): wait and retry
                        if (model.unresolved > model.parts.Count / 10 && Time.unscaledTime <= _giveUp)
                            return "wreck: " + model.unresolved + " of " + model.parts.Count + " captured meshes not in memory yet (try " + _tries + "), retrying every 15 s";
                        modelNote = "from the captured model " + mf0 + " (" + model.parts.Count + " parts, " + model.unresolved + " meshes not found)";
                    }
                    catch (Exception me) { Plugin.Note("wreck: captured model not usable (" + me.Message + "), using the game's boat"); model = null; }
                }
            }
            GameObject src = model != null ? null : FindBoat(out seen);
            if (src == null && model == null)
            {
                if (Time.unscaledTime > _giveUp) _done = true;
                return "wreck: the boat 'BOAT " + _cfgBoat.Value + "' is not in memory yet (try " + _tries + "; boats seen: " + seen + ")"
                    + (_done ? " - gave up" : ", retrying every 15 s");
            }
            _done = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var notes = new List<string>();
            Transform st = src != null ? src.transform : null;
            Matrix4x4 inv = st != null ? st.worldToLocalMatrix : Matrix4x4.identity;
            string srcName = model != null ? model.boat : src.name;

            // renderers of the lower levels of detail are skipped
            var lodSkip = new HashSet<Renderer>();
            foreach (LODGroup lg in (src != null ? src.GetComponentsInChildren<LODGroup>(true) : new LODGroup[0]))
            {
                LOD[] lods = lg.GetLODs();
                var keep = new HashSet<Renderer>();
                if (lods.Length > 0) foreach (Renderer r in lods[0].renderers) if (r != null) keep.Add(r);
                for (int i = 1; i < lods.Length; i++) foreach (Renderer r in lods[i].renderers) if (r != null && !keep.Contains(r)) lodSkip.Add(r);
            }

            var skipRx = new Regex(_cfgSkip.Value, RegexOptions.IgnoreCase);
            var noColRx = new Regex(_cfgNoCollider.Value, RegexOptions.IgnoreCase);
            var parts = new List<Part>();
            var survey = new StringBuilder();
            survey.AppendLine("Cape Mercy wreck survey - source: '" + srcName + "'" + (st != null ? " at " + st.position + ", scale " + st.lossyScale + ", rotation " + st.rotation.eulerAngles : " " + modelNote));
            survey.AppendLine("boats seen: " + seen);
            survey.AppendLine("columns: USED/skip reason | path | mesh (vertices) | local centre | local size | materials/shaders");
            int nSkipRx = 0, nSkipOff = 0, nSkipLod = 0, nSkipBatch = 0, nSkipOut = 0;
            var miz = new List<Part>();
            string mizName = _cfgStumpFrom.Value.Trim().ToLowerInvariant();
            if (model != null)
            {
                var capRx = new Regex(_cfgSkipCap.Value, RegexOptions.IgnoreCase);
                foreach (WreckModel.MPart mp in model.parts)
                {
                    string why = mp.mesh == null ? "no mesh" : (capRx.IsMatch(mp.path) ? "skip" : null);
                    if (why == "skip") nSkipRx++;
                    Bounds b = new Bounds(); bool has = false;
                    if (mp.mesh != null) Grow(ref b, ref has, mp.m, mp.mesh.bounds);
                    survey.AppendLine((why == null ? "USED" : why) + " | " + mp.path + " | " + mp.meshName + " (" + mp.meshVerts + ")" + (mp.baked ? " BAKED" : "")
                        + " | " + V(b.center) + " | " + V(b.size));
                    if (mp.mesh == null) continue;
                    string nm = mp.path.Substring(mp.path.LastIndexOf('/') + 1);
                    var np = new Part { name = nm, mats = mp.mats, mesh = mp.mesh, m = mp.m, path = mp.path, b = b, baked = mp.baked };
                    if (_cfgBreak3.Value && mizName.Length > 0 && mp.path.ToLowerInvariant().Contains(mizName))
                    {
                        // the third mast is cut: its bare spar and bands make the stump, its sail and rigging are not built
                        if (!mp.baked && !Regex.IsMatch(mp.path, "sail|flag|rope|winch|crow|static_rig|stay|shroud", RegexOptions.IgnoreCase)) miz.Add(np);
                        continue;
                    }
                    if (why != null) continue;
                    np.collider = !mp.baked && !noColRx.IsMatch(mp.path) && b.size.magnitude > 0.6f;
                    parts.Add(np);
                }
            }
            foreach (Renderer rr in (src != null ? src.GetComponentsInChildren<Renderer>(true) : new Renderer[0]))
            {
                string path = PathOf(rr.transform, st);
                var mr = rr as MeshRenderer;
                MeshFilter mf = rr.GetComponent<MeshFilter>();
                Mesh mesh = mf != null ? mf.sharedMesh : null;
                if (rr is SkinnedMeshRenderer) mesh = ((SkinnedMeshRenderer)rr).sharedMesh;
                string why = null;
                if (mr == null) why = rr.GetType().Name;
                else if (mesh == null) why = "no mesh";
                else if (!rr.enabled || !rr.gameObject.activeInHierarchy) { why = "off"; nSkipOff++; }
                else if (lodSkip.Contains(rr)) { why = "lod>0"; nSkipLod++; }
                else if (rr.isPartOfStaticBatch || mesh.name.StartsWith("Combined Mesh")) { why = "batched"; nSkipBatch++; }
                else if (skipRx.IsMatch(path)) { why = "skip"; nSkipRx++; }
                else
                    foreach (Material mt in rr.sharedMaterials)
                        if (mt != null && mt.shader != null && Regex.IsMatch(mt.shader.name, "water|mask|depth", RegexOptions.IgnoreCase)) { why = "shader"; nSkipRx++; break; }
                if (why == null)
                    foreach (Material mt in rr.sharedMaterials)
                        if (mt != null && mt.name.StartsWith("Default-Material")) { why = "helper"; nSkipRx++; break; }


                Matrix4x4 m = inv * rr.transform.localToWorldMatrix;
                Bounds b = new Bounds(); bool has = false;
                if (mesh != null) Grow(ref b, ref has, m, mesh.bounds);
                var mats = new List<string>();
                foreach (Material mt in rr.sharedMaterials)
                    if (mt != null) mats.Add(mt.name.Replace(" (Instance)", "") + "/" + (mt.shader != null ? mt.shader.name : "?"));
                survey.AppendLine((why == null ? "USED" : why) + " | " + path + " | " + (mesh != null ? mesh.name + " (" + mesh.vertexCount + ")" : "-")
                    + " | " + V(b.center) + " | " + V(b.size) + " | " + string.Join(", ", mats.ToArray()));
                // the hidden mizzen mast (and its metal bands): the stump is cut from it
                if (mr != null && mesh != null && mizName.Length > 0 && path.ToLowerInvariant().Contains(mizName)
                    && !Regex.IsMatch(path, "sail|flag|rope|winch|crow|static_rig|stay|shroud", RegexOptions.IgnoreCase))
                    miz.Add(new Part { name = rr.name, mats = rr.sharedMaterials, mesh = mesh, m = m, path = path, b = b });
                if (why != null) continue;
                parts.Add(new Part { name = rr.name, mats = rr.sharedMaterials, shadow = rr.shadowCastingMode, mesh = mesh, m = m, path = path, b = b, collider = !noColRx.IsMatch(path) && b.size.magnitude > 0.6f });
            }
            if (src != null)
                survey.AppendLine("colliders on the source: " + src.GetComponentsInChildren<Collider>(true).Length
                    + ", cloth: " + src.GetComponentsInChildren<Cloth>(true).Length
                    + ", line renderers: " + src.GetComponentsInChildren<LineRenderer>(true).Length);
            // parts outside the hull (e.g. mooring ropes thrown to the dock the source boat lies at) are left out
            Part hullP = null;
            foreach (Part p in parts) if (Regex.IsMatch(p.path, @"(^|/)hull$", RegexOptions.IgnoreCase)) { hullP = p; break; }
            if (hullP != null)
            {
                Bounds hb = hullP.b;
                hb.Expand(new Vector3(0.6f, 0f, 0.6f));
                for (int i = parts.Count - 1; i >= 0; i--)
                {
                    Vector3 c = parts[i].b.center;
                    if (c.x >= hb.min.x && c.x <= hb.max.x && c.z >= hb.min.z && c.z <= hb.max.z) continue;
                    // (not a bare "rig": it is also in "right" - the mooring ropes of the right side slipped through)
                    if (Regex.IsMatch(parts[i].path, model != null ? @"sprit|stay|static_rig|shroud|rudder|sail|cloth|rope|boom|gaff|yard|flag" : @"sprit|stay|static_rig|shroud|rudder", RegexOptions.IgnoreCase)) continue;
                    survey.AppendLine("left out (outside the hull): " + parts[i].path);
                    parts.RemoveAt(i); nSkipOut++;
                }
            }
            if (parts.Count == 0)
            {
                WriteSurvey(survey);
                return "wreck: '" + srcName + "' has no copyable parts (see CapeMercy_wreck_survey.txt)";
            }

            // the hull's box in the source boat's frame
            Bounds B = new Bounds(); bool hasB = false;
            foreach (Part p in parts) Grow(ref B, ref hasB, Matrix4x4.identity, p.b);
            bool alongX = B.size.x > B.size.z;
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;
            Func<Vector3, float> A = v => alongX ? v.x : v.z;
            // the bow: the rudder is at the stern, the bowsprit at the bow; else +axis
            float sign = 1f; string bowFrom = "+axis (default)";
            foreach (Part p in parts)
            {
                string pl = p.path.ToLowerInvariant();
                if (pl.Contains("rudder")) { sign = A(p.b.center) < A(B.center) ? 1f : -1f; bowFrom = "rudder '" + p.name + "'"; break; }
                if (pl.Contains("bowsprit")) { sign = A(p.b.center) > A(B.center) ? 1f : -1f; bowFrom = "bowsprit '" + p.name + "'"; break; }
            }
            if (_cfgFlipBow.Value) { sign = -sign; bowFrom += ", flipped"; }
            Vector3 fwd = axis * sign;

            // masts: the parts named "mast", grouped by their place along the hull
            var groups = new List<List<Part>>();
            foreach (Part p in parts)
            {
                if (!p.path.ToLowerInvariant().Contains("mast") || p.b.size.y < 8f) continue;
                List<Part> g = null;
                foreach (List<Part> q in groups) if (Mathf.Abs(A(q[0].b.center) - A(p.b.center)) < 1.2f) { g = q; break; }
                if (g == null) { g = new List<Part>(); groups.Add(g); }
                g.Add(p);
            }
            // sort from bow to stern
            groups.Sort((a, b) => (A(b[0].b.center) * sign).CompareTo(A(a[0].b.center) * sign));
            var mastInfo = new List<string>();
            foreach (List<Part> g in groups)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (Part p in g) { lo = Mathf.Min(lo, p.b.min.y); hi = Mathf.Max(hi, p.b.max.y); }
                mastInfo.Add("at " + (A(g[0].b.center) * sign).ToString("F1") + " (" + lo.ToString("F1") + ".." + hi.ToString("F1") + " m, " + g.Count + " parts)");
            }

            // the waterline in the source frame
            float wl = _cfgDraft.Value >= 0f ? B.min.y + _cfgDraft.Value : (st == null ? 0f : (0f - st.position.y) / Mathf.Max(0.01f, st.lossyScale.y));
            string wlFrom = _cfgDraft.Value >= 0f ? "set" : "from the source's float height";
            if (wl < B.min.y + 0.5f || wl > B.min.y + 6f) { wl = B.min.y + 2.5f; wlFrom = "guessed (keel + 2.5)"; }

            // --- the ice top at the place
            float x = _cfgX.Value, z = _cfgZ.Value;
            Physics.SyncTransforms();
            float iceY = IceTop(x, z, null);
            float iceMin = iceY, iceMax = iceY;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f, d = (i % 2 == 0 ? 0.5f * B.size.x : 0.5f * B.size.z) + 4f;
                float y = IceTop(x + Mathf.Cos(a) * d, z + Mathf.Sin(a) * d, null);
                iceMin = Mathf.Min(iceMin, y); iceMax = Mathf.Max(iceMax, y);
            }

            // --- placing: bow -> Heading, list, pitch
            Quaternion q0 = Quaternion.FromToRotation(fwd, Vector3.forward);
            Quaternion R = Quaternion.Euler(0f, _cfgHeading.Value, 0f) * Quaternion.Euler(-_cfgPitch.Value, 0f, _cfgList.Value) * q0;
            Vector3 sc = st != null ? st.lossyScale : Vector3.one;
            Vector3 pivot = new Vector3(B.center.x, wl, B.center.z);
            Vector3 target = new Vector3(x, iceY + _cfgLift.Value, z);

            _wreck = new GameObject("Cape Mercy wreck (Horror)");
            _wreck.transform.SetParent(_root, false);
            _wreck.transform.localPosition = Vector3.zero;
            var frame = new GameObject("hull (" + srcName + ")");
            frame.transform.SetParent(_wreck.transform, false);
            frame.transform.localRotation = R;
            frame.transform.localScale = sc;
            frame.transform.localPosition = target - R * Vector3.Scale(pivot, sc);

            var matCache = new Dictionary<Material, Material>();
            int nCol = 0, tris = 0;
            foreach (Part p in parts)
            {
                var go = new GameObject(p.name);
                go.layer = 14;
                go.transform.SetParent(frame.transform, false);
                go.transform.localPosition = p.m.MultiplyPoint3x4(Vector3.zero);
                go.transform.localRotation = p.m.rotation;
                go.transform.localScale = p.m.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = Weathered(p.mats, matCache);
                mr.shadowCastingMode = p.shadow;
                for (int s = 0; s < p.mesh.subMeshCount; s++) tris += (int)(p.mesh.GetIndexCount(s) / 3);
                if (_cfgColliders.Value && p.collider && p.mesh.isReadable)
                {
                    go.AddComponent<MeshCollider>().sharedMesh = p.mesh;
                    nCol++;
                }
            }
            if (_cfgColliders.Value)
                foreach (Part p in parts) if (p.collider && !p.mesh.isReadable) { notes.Add("some meshes are not readable (no collider)"); break; }

            // --- the third mast: a broken stump. Best: the source boat's own hidden mizzen mast (its designed place);
            // else the main mast copied aft.
            string stumpNote = "no third mast (no masts found)";
            var pieces = new List<Part>();
            Vector3 shift = Vector3.zero;
            string pieceFrom = null;
            bool keepThird = model != null && !_cfgBreak3.Value;      // captured model: the third mast stands as built
            if (keepThird) stumpNote = "third mast stands as built";
            else if (miz.Count > 0)
            {
                pieces.AddRange(miz);
                pieces.Sort((p1, p2) => p2.b.size.y.CompareTo(p1.b.size.y));   // the mast itself first, then its bands
                pieceFrom = "the hidden '" + pieces[0].name + "'" + (pieces.Count > 1 ? " + " + (pieces.Count - 1) + " fittings" : "");
            }
            else if (groups.Count > 0)
            {
                List<Part> main = groups[groups.Count - 1];
                Part lower = main[0];
                foreach (Part p in main) if (p.b.min.y < lower.b.min.y) lower = p;
                float mainA = A(lower.b.center);
                float spacing = groups.Count > 1 ? Mathf.Abs(A(groups[0][0].b.center) - mainA) : 0.5f * B.size[alongX ? 0 : 2];
                float sternEnd = sign > 0 ? (alongX ? B.min.x : B.min.z) : (alongX ? B.max.x : B.max.z);
                float stumpA = mainA - sign * spacing * _cfgStumpAft.Value;
                if ((stumpA - sternEnd) * sign < 3.5f) stumpA = sternEnd + sign * 3.5f;   // not closer than 3.5 m to the stern end
                shift = axis * (stumpA - mainA);
                pieces.Add(lower);
                pieceFrom = "the main mast '" + lower.name + "' moved aft by " + Mathf.Abs(stumpA - mainA).ToString("F1") + " m";
            }
            if (pieces.Count > 0)
            {
                Part mast = pieces[0];
                Vector3 mastC = mast.b.center + shift;

                // the deck under the stump (a ray down onto the wreck's own colliders)
                Physics.SyncTransforms();
                float deckY = wl + 1.5f; string deckFrom = "guessed";
                Vector3 from = frame.transform.TransformPoint(new Vector3(mastC.x, B.max.y + 1f, mastC.z));
                Vector3 down = -frame.transform.up;
                float best = float.MaxValue;
                foreach (RaycastHit h in Physics.RaycastAll(from, down, B.size.y + 30f, 1 << 14, QueryTriggerInteraction.Ignore))
                    if (h.collider.transform.IsChildOf(_wreck.transform) && h.distance < best)
                    { best = h.distance; deckY = frame.transform.InverseTransformPoint(h.point).y; deckFrom = "'" + h.collider.name + "'"; }
                float cut = deckY + _cfgStumpH.Value;
                if (cut > mast.b.max.y - 1f) cut = mast.b.max.y - 1f;
                float flen = Mathf.Clamp(_cfgFallenLen.Value, 0.5f, Mathf.Max(0.5f, mast.b.max.y - cut));

                var stumpGo = new GameObject("third mast stump");
                stumpGo.transform.SetParent(frame.transform, false);
                stumpGo.transform.localPosition = shift;
                GameObject fallenGo = null;
                if (_cfgFallen.Value)
                {
                    // from the stump's top outwards over the low side and a little aft, down onto the ice
                    Vector3 topW = frame.transform.TransformPoint(new Vector3(mastC.x, cut, mastC.z));
                    Vector3 topL = _wreck.transform.InverseTransformPoint(topW);
                    Quaternion yaw = Quaternion.Euler(0f, _cfgHeading.Value, 0f);
                    Vector3 low = yaw * (_cfgList.Value >= 0f ? Vector3.left : Vector3.right), aft = yaw * Vector3.back;
                    // The hull flares outwards below the rail, so a steep mast would cut into it. Try several headings (more aft)
                    // and slopes (flatter) and take the one that does not touch the wreck, ending closest to the ice.
                    float wlen = flen * Mathf.Abs(sc.y);
                    float bestScore = float.MaxValue, sa = 0.05f; Vector3 hd = (low + 0.45f * aft).normalized, dir = Vector3.down;
                    int bestHits = int.MaxValue;
                    foreach (float aftShare in new[] { 0.45f, 0.9f, 1.6f, 3f })
                    {
                        Vector3 h2 = (low + aftShare * aft).normalized;
                        float ice2 = IceTop(topL.x + h2.x * wlen * 0.8f, topL.z + h2.z * wlen * 0.8f, _wreck.transform);
                        float sa0 = Mathf.Clamp((topL.y - ice2) / wlen, 0.05f, 0.95f);
                        for (float s = sa0; s >= 0.04f; s -= 0.04f)
                        {
                            Vector3 d2 = h2 * Mathf.Sqrt(1f - s * s) + Vector3.down * s;
                            int hits = MastHits(topL, d2, wlen);
                            float score = hits * 1000f + (topL.y + d2.y * wlen - ice2);
                            if (score < bestScore) { bestScore = score; bestHits = hits; sa = s; hd = h2; dir = d2; }
                            if (hits == 0) break;   // flatter only lifts the end off the ice
                        }
                    }
                    if (bestHits > 0) Plugin.Note("wreck: the fallen mast still touches the hull at " + bestHits + " collider(s)");
                    fallenGo = new GameObject("fallen mast");
                    fallenGo.transform.SetParent(_wreck.transform, false);
                    fallenGo.transform.localPosition = topL;
                    fallenGo.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                    fallenGo.transform.localScale = sc;
                    stumpNote = "fallen part " + flen.ToString("F1") + " m, " + (Mathf.Asin(sa) * Mathf.Rad2Deg).ToString("F0") + " deg down; ";
                }
                else stumpNote = "";

                int made = 0;
                foreach (Part pc in pieces)
                {
                    Mesh stump, top;
                    if (pc.mesh.isReadable) CutMast(pc, mast.b.center.x, mast.b.center.z, deckY - 0.4f, cut, flen, out stump, out top);
                    else if (pc == mast)
                    {
                        // the game's mesh cannot be read: a tapered round spar made in code, centred like the mast
                        float rad = Mathf.Clamp(0.5f * Mathf.Min(pc.b.size.x, pc.b.size.z), 0.14f, 0.32f);
                        stump = Spar("wreck mast stump", rad, rad * 0.97f, deckY - 0.4f, cut, pc.b.center.x, pc.b.center.z, true);
                        top = Spar("wreck fallen mast", rad * 0.96f, rad * 0.8f, 0f, flen, 0f, 0f, false);
                        notes.Add("mast mesh not readable: the stump is a spar made in code (r " + rad.ToString("F2") + " m)");
                    }
                    else continue;
                    Material[] mats = Weathered(pc.mats, matCache);
                    AddPiece(stumpGo.transform, pc.name + " (stump)", stump, mats, pc == mast);
                    if (fallenGo != null && top != null) AddPiece(fallenGo.transform, pc.name + " (fallen)", top, mats, pc == mast);
                    made++;
                }
                // where the fallen piece really is (for the report): its renderers' bounds in island metres
                if (fallenGo != null)
                {
                    Bounds fb = new Bounds(); bool fh = false; int fr = 0;
                    foreach (Renderer rr in fallenGo.GetComponentsInChildren<Renderer>())
                    {
                        Bounds wb = rr.bounds; fr++;
                        if (!fh) { fb = wb; fh = true; } else fb.Encapsulate(wb);
                    }
                    if (fh)
                    {
                        Vector3 lo = _root.InverseTransformPoint(fb.min), hi = _root.InverseTransformPoint(fb.max);
                        Vector3 ce = _root.InverseTransformPoint(fb.center);
                        float yawDeg = _cfgHeading.Value;
                        float bear = (Mathf.Atan2(ce.x - x, ce.z - z) * Mathf.Rad2Deg + 360f) % 360f;
                        notes.Add("fallen piece: " + fr + " renderers, centre island " + ce.x.ToString("F1") + ", " + ce.z.ToString("F1")
                            + " (y " + ce.y.ToString("F1") + "), size " + fb.size.x.ToString("F1") + " x " + fb.size.y.ToString("F1") + " x " + fb.size.z.ToString("F1")
                            + ", lowest " + Mathf.Min(lo.y, hi.y).ToString("F1") + " (ice " + iceY.ToString("F1") + "), lies " + ((bear - yawDeg + 360f) % 360f < 180f ? "on the starboard" : "on the port")
                            + " side at bearing " + bear.ToString("F0") + " from the wreck's middle");
                    }
                    else notes.Add("fallen piece: NO renderers made");
                }
                stumpNote = "third mast stump from " + pieceFrom + " (" + made + " pieces) at " + (A(mastC) * sign).ToString("F1")
                    + ", deck " + deckY.ToString("F2") + " (" + deckFrom + "), broken " + _cfgStumpH.Value.ToString("F1") + " m above it; " + stumpNote;
            }

            // --- snow material shared by the ice ridge and the deck snow
            Material snowM = null;
            if (_cfgRidge.Value || _cfgDeckSnow.Value)
            {
                try
                {
                    string dd = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Wreck).Assembly.Location), "CapeMercy");
                    snowM = IceFloes.SnowMaterial(dd);
                }
                catch (Exception se) { notes.Add("snow material ERROR: " + se.Message); }
                if (snowM == null) notes.Add("ridge/deck snow: no snow material");
            }

            // --- the ice pressure ridge round the hull
            if (_cfgRidge.Value && snowM != null)
            {
                try
                {
                    // measure the hull's outline at the ice: rays inwards from outside at four heights above the ice, widest taken
                    float hr = _cfgHeading.Value * Mathf.Deg2Rad;
                    Vector3 fw3 = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr)), rt3 = new Vector3(Mathf.Cos(hr), 0f, -Mathf.Sin(hr));
                    float[] hs = { 0.05f, 0.4f, 0.9f, 1.5f };   // widest of these: the ridge leans on the hull's outermost planks
                    Transform frT = frame.transform;
                    Func<Vector3, Vector3, float, float> Cast = (o, d, maxD) =>
                    {
                        float bd = -1f;
                        foreach (RaycastHit h in Physics.RaycastAll(_root.TransformPoint(o), _root.TransformDirection(d), maxD, 1 << 14, QueryTriggerInteraction.Ignore))
                            if (h.collider.transform.IsChildOf(frT) && (bd < 0f || h.distance < bd)) bd = h.distance;
                        return bd;
                    };
                    float tipB = float.MinValue, tipS = float.MaxValue;
                    foreach (float hh in hs)
                    {
                        Vector3 c0 = new Vector3(x, iceY + hh, z);
                        float db = Cast(c0 + fw3 * 40f, -fw3, 80f), ds = Cast(c0 - fw3 * 40f, fw3, 80f);
                        if (db >= 0f) tipB = Mathf.Max(tipB, 40f - db);
                        if (ds >= 0f) tipS = Mathf.Min(tipS, ds - 40f);
                    }
                    if (tipB == float.MinValue || tipS == float.MaxValue) { tipB = 0.5f * B.size[alongX ? 0 : 2] * Mathf.Abs(sc.x); tipS = -tipB; notes.Add("ridge: hull tips not found, box used"); }
                    const int M = 33;
                    var along = new float[M]; var wR = new float[M]; var wL = new float[M]; var cR = new float[M]; var cL = new float[M];
                    for (int i = 0; i < M; i++)
                    {
                        float a = Mathf.Lerp(tipS, tipB, i / (float)(M - 1));
                        along[i] = a;
                        if (i == 0 || i == M - 1) continue;      // pointed ends: width 0
                        for (int hi = 0; hi < hs.Length; hi++)
                        {
                            Vector3 c0 = new Vector3(x, iceY + hs[hi], z) + fw3 * a;
                            float dr = Cast(c0 + rt3 * 20f, -rt3, 40f), dl = Cast(c0 - rt3 * 20f, rt3, 40f);
                            if (dr >= 0f) { wR[i] = Mathf.Max(wR[i], 20f - dr); if (hi < 2) cR[i] = Mathf.Max(cR[i], 20f - dr); }
                            if (dl >= 0f) { wL[i] = Mathf.Max(wL[i], 20f - dl); if (hi < 2) cL[i] = Mathf.Max(cL[i], 20f - dl); }
                        }
                    }
                    notes.Add(WreckIce.Build(_wreck.transform, _wreck.transform, snowM, new Vector2(x, z), _cfgHeading.Value, along, wR, wL,
                        _cfgList.Value >= 0f ? -1f : 1f, _cfgRidgeH.Value, _cfgRidgeW.Value, 5));
                    // the ice sheet must not show inside the hull: its top is pushed far down under the hull (+ a margin hidden by the ridge)
                    notes.Add(WreckIce.CutIce(_root, _wreck.transform, new Vector2(x, z), _cfgHeading.Value, along, cR, cL, 0.1f));   // cut = the hull at ice level only (not the wider upper works)
                }
                catch (Exception re) { notes.Add("ridge ERROR: " + re.Message); }
            }

            // --- expedition cargo in the hold (pickable items)
            try
            {
                if (_cfgCargo.Value) notes.Add(WreckCargo.Build(_wreck.transform, frame.transform, x, z, _cfgHeading.Value, 0));   // 0 items: the crates are off until the save-reload duplication is fixed (the plank floor is still laid)
            }
            catch (Exception ce) { notes.Add("cargo ERROR: " + ce.Message); }

            // --- snow on the decks
            if (_cfgDeckSnow.Value && snowM != null)
            {
                try
                {
                    Physics.SyncTransforms();
                    Vector3 rightSrc = Vector3.Cross(Vector3.up, fwd);          // the ship's right in the source frame
                    float halfB = 0.5f * (alongX ? B.size.z : B.size.x);
                    float lowSgn = _cfgList.Value >= 0f ? -1f : 1f;             // low side: port (left) when the list is positive
                    Transform fr = frame.transform;
                    Vector3 mid = _root.InverseTransformPoint(fr.TransformPoint(B.center));
                    float rad = 0.5f * B.size.magnitude * Mathf.Abs(sc.x) * 0.9f;
                    notes.Add(WreckSnow.Build(_wreck.transform, fr, snowM, new Vector2(mid.x, mid.z), rad, 0.35f, _cfgSnowDepth.Value, _cfgSnowCover.Value,
                        wp => Mathf.Clamp(lowSgn * Vector3.Dot(fr.InverseTransformPoint(wp) - B.center, rightSrc) / Mathf.Max(0.5f, halfB), -1f, 1f), 3));
                }
                catch (Exception de) { notes.Add("deck snow ERROR: " + de.Message); }
            }

            // --- torn sails (code-made cloth with the source boat's own sail material)
            if (_cfgSails.Value && model == null)
            {
                try
                {
                    if (groups.Count < 2) notes.Add("torn sails: fewer than 2 masts found, skipped");
                    else
                    {
                        Material sm = null;
                        foreach (Renderer rr in src.GetComponentsInChildren<Renderer>(true))
                        {
                            foreach (Material mt in rr.sharedMaterials)
                                if (mt != null && mt.name.ToLowerInvariant().Contains("sail_paint")) { sm = mt; break; }
                            if (sm != null) break;
                        }
                        if (sm == null) notes.Add("torn sails: no 'sail_paint' material found, white fallback");
                        Material sailM = sm != null ? Weathered(new[] { sm }, matCache)[0] : new Material(Shader.Find("Standard"));
                        sailM = new Material(sailM) { name = "torn sail" };
                        if (sailM.HasProperty("_MainTex")) sailM.SetTexture("_MainTex", null);
                        if (sailM.HasProperty("_BumpMap")) sailM.SetTexture("_BumpMap", null);
                        if (sailM.HasProperty("_Cull")) sailM.SetFloat("_Cull", 0f);
                        if (sailM.HasProperty("_Color")) sailM.color = Color.Lerp(sailM.color, new Color(0.9f, 0.86f, 0.76f, 1f), 0.55f);   // dirty cream, not black against the sky
                        sailM.EnableKeyword("_EMISSION"); if (sailM.HasProperty("_EmissionColor")) sailM.SetColor("_EmissionColor", new Color(0.2f, 0.19f, 0.17f));
                        Material[] sparM = Weathered(groups[1][0].mats, matCache);
                        float mainHi = float.MinValue, foreHi = float.MinValue;
                        foreach (Part p in groups[1]) mainHi = Mathf.Max(mainHi, p.b.max.y);
                        foreach (Part p in groups[0]) foreHi = Mathf.Max(foreHi, p.b.max.y);
                        // the bowsprit tip: the furthest corner of the sprit parts towards the bow
                        Vector3 tip = groups[0][0].b.center + fwd * 8f; float tipA = float.MinValue; bool tipFound = false;
                        foreach (Part p in parts)
                        {
                            if (!p.path.ToLowerInvariant().Contains("sprit")) continue;
                            for (int cI = 0; cI < 8; cI++)
                            {
                                Vector3 cc = p.b.center + new Vector3(((cI & 1) == 0 ? -1f : 1f) * p.b.extents.x, ((cI & 2) == 0 ? -1f : 1f) * p.b.extents.y, ((cI & 4) == 0 ? -1f : 1f) * p.b.extents.z);
                                float da = Vector3.Dot(cc, fwd);
                                if (da > tipA) { tipA = da; tip = cc; tipFound = true; }
                            }
                        }
                        if (!tipFound) notes.Add("torn sails: no bowsprit found, jib tack guessed");
                        notes.Add(WreckSails.Build(frame.transform, fwd, Vector3.Cross(Vector3.up, fwd), groups[1][0].b.center, mainHi, groups[0][0].b.center, foreHi,
                            tip, _cfgBoomY.Value, _cfgSailTear.Value, _cfgList.Value >= 0f ? -1f : 1f, sailM, sparM, 14));
                    }
                }
                catch (Exception se2) { notes.Add("torn sails ERROR: " + se2.Message); }
            }

            if (_cfgSurvey.Value) WriteSurvey(survey);
            return "wreck (Horror) from '" + srcName + "'" + (model != null ? " " + modelNote : "") + ": " + parts.Count + " parts, " + tris + " triangles, " + nCol + " colliders"
                + " (skipped: " + nSkipRx + " by name/shader, " + nSkipOff + " off, " + nSkipLod + " lod, " + nSkipBatch + " batched, " + nSkipOut + " outside the hull); size "
                + B.size.x.ToString("F1") + " x " + B.size.y.ToString("F1") + " x " + B.size.z.ToString("F1") + " m, length along " + (alongX ? "x" : "z")
                + ", bow from " + bowFrom + "; masts " + groups.Count + ": " + string.Join(", ", mastInfo.ToArray())
                + "; waterline " + (wl - B.min.y).ToString("F2") + " m over the keel (" + wlFrom + "); ice top " + iceY.ToString("F2")
                + " (round it " + iceMin.ToString("F2") + ".." + iceMax.ToString("F2") + "); at " + x.ToString("F0") + ", " + z.ToString("F0")
                + ", heading " + _cfgHeading.Value.ToString("F0") + ", list " + _cfgList.Value.ToString("F0") + ", pitch " + _cfgPitch.Value.ToString("F0")
                + "; " + stumpNote + (notes.Count > 0 ? "; " + string.Join("; ", notes.ToArray()) : "") + "; " + sw.ElapsedMilliseconds + " ms";
        }

        private static string V(Vector3 v) { return v.x.ToString("F2") + "," + v.y.ToString("F2") + "," + v.z.ToString("F2"); }

        private static void WriteSurvey(StringBuilder sb)
        {
            try { File.WriteAllText(Path.Combine(BepInEx.Paths.BepInExRootPath, "CapeMercy_wreck_survey.txt"), sb.ToString()); }
            catch (Exception e) { Plugin.Note("wreck survey not written: " + e.Message); }
        }

        // the ice top (or anything on the island layer) at an island-local point; the ice's base height if nothing is hit
        private static float IceTop(float x, float z, Transform ignore)
        {
            Vector3 o = _root.TransformPoint(new Vector3(x, 60f, z));
            float best = float.MaxValue, y = 1.0f;
            foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 120f, 1 << 14, QueryTriggerInteraction.Ignore))
            {
                if (ignore != null && h.collider.transform.IsChildOf(ignore)) continue;
                if (h.distance < best) { best = h.distance; y = _root.InverseTransformPoint(h.point).y; }
            }
            return y;
        }

        // how many wreck colliders (hull, deck...) a mast of length 'len' from 'top' along 'dir' (wreck-local) would overlap;
        // the first 1.2 m next to the stump are not tested (the broken end rests there)
        private static int MastHits(Vector3 top, Vector3 dir, float len)
        {
            Physics.SyncTransforms();
            Vector3 a = _wreck.transform.TransformPoint(top + dir * 1.2f), b = _wreck.transform.TransformPoint(top + dir * len);
            int n = 0;
            foreach (Collider c in Physics.OverlapCapsule(a, b, 0.3f, 1 << 14, QueryTriggerInteraction.Ignore))
                if (c.transform.IsChildOf(_wreck.transform)) n++;
            return n;
        }

        private static void AddPiece(Transform parent, string name, Mesh mesh, Material[] mats, bool collider)
        {
            if (mesh == null) return;
            var go = new GameObject(name);
            go.layer = 14;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            if (collider && _cfgColliders.Value) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // a mast piece's mesh (in the source boat's frame) cut into a stump (from 'bottom' to 'cut', splintered top) and
        // the broken-off part above it, 'len' long (its cut end at the origin, pointing up +y; the far end broken too).
        // (cx, cz) = the mast's axis, so the mast and its bands break along the same line.
        private static void CutMast(Part p, float cx, float cz, float bottom, float cut, float len, out Mesh stump, out Mesh top)
        {
            Vector3[] v = p.mesh.vertices;
            Vector3[] n = p.mesh.normals;
            Vector2[] uv = p.mesh.uv;
            int[] tri = p.mesh.triangles;
            Matrix4x4 nm = p.m.inverse.transpose;
            float jag = Mathf.Max(0f, _cfgStumpJag.Value);
            var vs = new Vector3[v.Length]; var vt = new Vector3[v.Length]; var nn = new Vector3[v.Length];
            bool anyStump = false, anyTop = false;
            // a low-poly mast may have vertices only at its two ends: judge by the mesh's whole height range, not by vertices inside the band
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < v.Length; i++)
            {
                float wy = p.m.MultiplyPoint3x4(v[i]).y;
                if (wy < minY) minY = wy; if (wy > maxY) maxY = wy;
            }
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = p.m.MultiplyPoint3x4(v[i]);
                nn[i] = n != null && n.Length == v.Length ? nm.MultiplyVector(n[i]).normalized : Vector3.up;
                float ang = Mathf.Atan2(w.z - cz, w.x - cx);
                float j = jag * (0.5f + 0.3f * Mathf.Sin(ang * 3f + 1.1f) + 0.2f * Mathf.Sin(ang * 5f + 0.4f));
                float j2 = jag * (0.5f + 0.3f * Mathf.Sin(ang * 4f + 2.3f) + 0.2f * Mathf.Sin(ang * 2f + 0.9f));
                // stump: the splinters stick up; the top part's lower end is the matching negative, its far end broken too
                vs[i] = new Vector3(w.x, Mathf.Clamp(w.y, bottom, cut + j), w.z);
                if (w.y < cut + j) anyStump = true;
                float lo = cut + j - jag * 0.8f, hi = cut + len + j2;
                vt[i] = new Vector3(w.x - cx, Mathf.Clamp(w.y, lo, hi) - cut, w.z - cz);
            }
            anyTop = maxY > cut + jag && minY < cut + len;
            stump = anyStump ? MakeMesh("wreck mast stump", vs, nn, uv, tri) : null;
            top = anyTop ? MakeMesh("wreck fallen mast", vt, nn, uv, tri) : null;
            if (stump != null && stump.bounds.size.y < 0.05f) stump = null;
        }

        // a round spar along +y from y0 to y1 round (cx, cz), radius r0 -> r1; one end splintered (top or bottom)
        private static Mesh Spar(string name, float r0, float r1, float y0, float y1, float cx, float cz, bool jaggedTop)
        {
            const int N = 12;
            float jag = Mathf.Max(0f, _cfgStumpJag.Value);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float a = i * 2f * Mathf.PI / N;
                float j = jag * (0.5f + 0.3f * Mathf.Sin(a * 3f + 1.1f) + 0.2f * Mathf.Sin(a * 5f + 0.4f));
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float yb = jaggedTop ? y0 : y0 + j - jag * 0.8f, yt = jaggedTop ? y1 + j : y1;
                v.Add(new Vector3(cx, yb, cz) + d * r0); n.Add(d); uv.Add(new Vector2(i / (float)N, yb));
                v.Add(new Vector3(cx, yt, cz) + d * r1); n.Add(d); uv.Add(new Vector2(i / (float)N, yt));
            }
            for (int i = 0; i < N; i++)
            {
                int a = 2 * i, b = 2 * i + 2;
                t.Add(a); t.Add(a + 1); t.Add(b); t.Add(b); t.Add(a + 1); t.Add(b + 1);
            }
            // end caps (flat; the splinters are the jagged rim)
            int c0 = v.Count; v.Add(new Vector3(cx, y0, cz)); n.Add(Vector3.down); uv.Add(Vector2.zero);
            int c1 = v.Count; v.Add(new Vector3(cx, y1 + (jaggedTop ? jag * 0.3f : 0f), cz)); n.Add(Vector3.up); uv.Add(Vector2.one);
            for (int i = 0; i < N; i++)
            {
                t.Add(c0); t.Add(2 * i); t.Add(2 * i + 2);
                t.Add(c1); t.Add(2 * i + 3); t.Add(2 * i + 1);
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Mesh MakeMesh(string name, Vector3[] v, Vector3[] n, Vector2[] uv, int[] tri)
        {
            var m = new Mesh { name = name };
            if (v.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v; m.normals = n;
            if (uv != null && uv.Length == v.Length) m.uv = uv;
            m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }

        // copies of the materials: greyer, faded, dull (the source boat's own materials stay untouched)
        private static Material[] Weathered(Material[] src, Dictionary<Material, Material> cache)
        {
            float w = Mathf.Clamp01(_cfgWeather.Value);
            var res = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                Material s = src[i];
                if (s == null) continue;
                Material c;
                if (!cache.TryGetValue(s, out c))
                {
                    c = new Material(s) { name = s.name.Replace(" (Instance)", "") + " (wreck)" };
                    if (c.HasProperty("_Color"))
                    {
                        Color k = c.color;
                        float g = 0.3f * k.r + 0.59f * k.g + 0.11f * k.b;
                        Color grey = new Color(g * 0.92f, g * 0.95f, g, k.a);
                        Color o = Color.Lerp(k, grey, w) * (1f - 0.35f * w);
                        // blue paint on the ship becomes black (blue-dominant colours only)
                        if (k.b > k.r && k.b > k.g) o = new Color(0.05f, 0.05f, 0.06f, 1f);
                        o.a = k.a;
                        c.color = o;
                    }
                    if (c.HasProperty("_Glossiness")) c.SetFloat("_Glossiness", c.GetFloat("_Glossiness") * (1f - 0.7f * w));
                    cache[s] = c;
                }
                res[i] = c;
            }
            return res;
        }
    }
}
