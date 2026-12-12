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
        private static ConfigEntry<bool> _cfgOn, _cfgFallen, _cfgFlipBow, _cfgColliders, _cfgSurvey;
        private static ConfigEntry<float> _cfgX, _cfgZ, _cfgHeading, _cfgList, _cfgPitch, _cfgLift, _cfgDraft;
        private static ConfigEntry<float> _cfgStumpH, _cfgStumpJag, _cfgStumpAft, _cfgWeather;
        private static ConfigEntry<string> _cfgBoat, _cfgSkip, _cfgNoCollider;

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
            _cfgList = cfg.Bind(S, "ListDeg", 13f, "How much the ship lists (heels) to one side, degrees (positive = to port, negative = to starboard).");
            _cfgPitch = cfg.Bind(S, "PitchDeg", 3f, "Bow raised by this many degrees (the ice pushed it up).");
            _cfgLift = cfg.Bind(S, "LiftM", 0.4f, "The ship's waterline is this many metres ABOVE the ice top (the ice squeezed the hull up).");
            _cfgDraft = cfg.Bind(S, "WaterlineM", -1f, "The source boat's waterline above its keel (metres). -1 = automatic (from where the source boat floats).");
            _cfgBoat = cfg.Bind(S, "Boat", "medi medium", "Which of the game's boats the wreck is made from: its scene name after 'BOAT ' (medi medium = the Aestrin brig).");
            _cfgFlipBow = cfg.Bind(S, "FlipBow", false, "true if the wreck's bow and stern came out the wrong way round (the report says how the bow was found).");
            _cfgSkip = cfg.Bind(S, "SkipParts", @"sail|cloth|water|mask|trigger|splash|wind|flag|telltale|lantern|light|hammock|embark|shadow|\bcol\b|_col|col_",
                "Parts of the source boat NOT copied (regular expression on the part's path, case ignored).");
            _cfgNoCollider = cfg.Bind(S, "NoColliderParts", @"rope|line|shroud|stay|ratline|boom|yard|gaff|spar|sprit|block|pulley|winch|cleat|oar",
                "Copied parts that get NO collider (thin things you should not stand on; regular expression).");
            _cfgColliders = cfg.Bind(S, "Colliders", true, "Whether you can walk on the wreck (mesh colliders on the island layer).");
            _cfgStumpH = cfg.Bind(S, "StumpHeight", 2.6f, "Height of the broken third mast's stump above the deck (metres).");
            _cfgStumpJag = cfg.Bind(S, "StumpSplinters", 0.45f, "How jagged the broken end is (metres).");
            _cfgStumpAft = cfg.Bind(S, "StumpAft", 0.7f, "Where the third mast stands: aft of the main mast by this share of the fore-main mast distance.");
            _cfgFallen = cfg.Bind(S, "FallenMast", true, "The broken-off upper part of the third mast lies across the rail down onto the ice.");
            _cfgWeather = cfg.Bind(S, "Weathering", 0.35f, "How grey, faded and dull the wreck's materials are (0 = like the new boat, 1 = all grey).");
            _cfgSurvey = cfg.Bind(S, "Survey", true, "Write BepInEx\\CapeMercy_wreck_survey.txt (the source boat's parts).");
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
            public MeshRenderer r; public Mesh mesh; public Matrix4x4 m; public string path; public Bounds b; public bool collider;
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
            string seen;
            GameObject src = FindBoat(out seen);
            if (src == null)
            {
                if (Time.unscaledTime > _giveUp) _done = true;
                return "wreck: the boat 'BOAT " + _cfgBoat.Value + "' is not in memory yet (try " + _tries + "; boats seen: " + seen + ")"
                    + (_done ? " - gave up" : ", retrying every 15 s");
            }
            _done = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var notes = new List<string>();
            Transform st = src.transform;
            Matrix4x4 inv = st.worldToLocalMatrix;

            // renderers of the lower levels of detail are skipped
            var lodSkip = new HashSet<Renderer>();
            foreach (LODGroup lg in src.GetComponentsInChildren<LODGroup>(true))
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
            survey.AppendLine("Cape Mercy wreck survey - source: '" + src.name + "' at " + st.position + ", scale " + st.lossyScale + ", rotation " + st.rotation.eulerAngles);
            survey.AppendLine("boats seen: " + seen);
            survey.AppendLine("columns: USED/skip reason | path | mesh (vertices) | local centre | local size | materials/shaders");
            int nSkipRx = 0, nSkipOff = 0, nSkipLod = 0, nSkipBatch = 0;
            foreach (Renderer rr in src.GetComponentsInChildren<Renderer>(true))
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

                Matrix4x4 m = inv * rr.transform.localToWorldMatrix;
                Bounds b = new Bounds(); bool has = false;
                if (mesh != null) Grow(ref b, ref has, m, mesh.bounds);
                var mats = new List<string>();
                foreach (Material mt in rr.sharedMaterials)
                    if (mt != null) mats.Add(mt.name.Replace(" (Instance)", "") + "/" + (mt.shader != null ? mt.shader.name : "?"));
                survey.AppendLine((why == null ? "USED" : why) + " | " + path + " | " + (mesh != null ? mesh.name + " (" + mesh.vertexCount + ")" : "-")
                    + " | " + V(b.center) + " | " + V(b.size) + " | " + string.Join(", ", mats.ToArray()));
                if (why != null) continue;
                parts.Add(new Part { r = mr, mesh = mesh, m = m, path = path, b = b, collider = !noColRx.IsMatch(path) && b.size.magnitude > 0.6f });
            }
            survey.AppendLine("colliders on the source: " + src.GetComponentsInChildren<Collider>(true).Length
                + ", cloth: " + src.GetComponentsInChildren<Cloth>(true).Length
                + ", line renderers: " + src.GetComponentsInChildren<LineRenderer>(true).Length);
            if (parts.Count == 0)
            {
                WriteSurvey(survey);
                return "wreck: '" + src.name + "' has no copyable parts (see CapeMercy_wreck_survey.txt)";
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
                if (pl.Contains("rudder")) { sign = A(p.b.center) < A(B.center) ? 1f : -1f; bowFrom = "rudder '" + p.r.name + "'"; break; }
                if (pl.Contains("bowsprit")) { sign = A(p.b.center) > A(B.center) ? 1f : -1f; bowFrom = "bowsprit '" + p.r.name + "'"; break; }
            }
            if (_cfgFlipBow.Value) { sign = -sign; bowFrom += ", flipped"; }
            Vector3 fwd = axis * sign;

            // masts: the parts named "mast", grouped by their place along the hull
            var groups = new List<List<Part>>();
            foreach (Part p in parts)
            {
                if (!p.path.ToLowerInvariant().Contains("mast") || p.b.size.y < 2f) continue;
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
            float wl = _cfgDraft.Value >= 0f ? B.min.y + _cfgDraft.Value : (0f - st.position.y) / Mathf.Max(0.01f, st.lossyScale.y);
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
            Vector3 sc = st.lossyScale;
            Vector3 pivot = new Vector3(B.center.x, wl, B.center.z);
            Vector3 target = new Vector3(x, iceY + _cfgLift.Value, z);

            _wreck = new GameObject("Cape Mercy wreck (Horror)");
            _wreck.transform.SetParent(_root, false);
            _wreck.transform.localPosition = Vector3.zero;
            var frame = new GameObject("hull (" + src.name + ")");
            frame.transform.SetParent(_wreck.transform, false);
            frame.transform.localRotation = R;
            frame.transform.localScale = sc;
            frame.transform.localPosition = target - R * Vector3.Scale(pivot, sc);

            var matCache = new Dictionary<Material, Material>();
            int nCol = 0, tris = 0;
            foreach (Part p in parts)
            {
                var go = new GameObject(p.r.name);
                go.layer = 14;
                go.transform.SetParent(frame.transform, false);
                go.transform.localPosition = p.m.MultiplyPoint3x4(Vector3.zero);
                go.transform.localRotation = p.m.rotation;
                go.transform.localScale = p.m.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = Weathered(p.r.sharedMaterials, matCache);
                mr.shadowCastingMode = p.r.shadowCastingMode;
                for (int s = 0; s < p.mesh.subMeshCount; s++) tris += (int)(p.mesh.GetIndexCount(s) / 3);
                if (_cfgColliders.Value && p.collider && p.mesh.isReadable)
                {
                    go.AddComponent<MeshCollider>().sharedMesh = p.mesh;
                    nCol++;
                }
            }
            if (_cfgColliders.Value)
                foreach (Part p in parts) if (p.collider && !p.mesh.isReadable) { notes.Add("some meshes are not readable (no collider)"); break; }

            // --- the third mast: a broken stump aft of the main mast
            string stumpNote = "no third mast (no masts found)";
            if (groups.Count > 0)
            {
                List<Part> main = groups[groups.Count - 1];
                Part lower = main[0];
                foreach (Part p in main) if (p.b.min.y < lower.b.min.y) lower = p;
                float mainA = A(lower.b.center);
                float spacing = groups.Count > 1 ? Mathf.Abs(A(groups[0][0].b.center) - mainA) : 0.5f * B.size[alongX ? 0 : 2];
                float sternEnd = sign > 0 ? (alongX ? B.min.x : B.min.z) : (alongX ? B.max.x : B.max.z);
                float stumpA = mainA - sign * spacing * _cfgStumpAft.Value;
                // not closer than 3.5 m to the stern end
                if ((stumpA - sternEnd) * sign < 3.5f) stumpA = sternEnd + sign * 3.5f;
                Vector3 shift = axis * (stumpA - mainA);
                Vector3 mastC = lower.b.center + shift;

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
                if (cut > lower.b.max.y - 1f) cut = lower.b.max.y - 1f;

                Mesh stump, top;
                if (lower.mesh.isReadable) CutMast(lower, deckY - 0.4f, cut, out stump, out top);
                else
                {
                    // the game's mesh cannot be read: a tapered round spar made in code, centred like the mast
                    float rad = Mathf.Clamp(0.5f * Mathf.Min(lower.b.size.x, lower.b.size.z), 0.14f, 0.32f);
                    stump = Spar("wreck mast stump", rad, rad * 0.97f, deckY - 0.4f, cut, lower.b.center.x, lower.b.center.z, true);
                    float len = lower.b.max.y - cut;
                    top = len > 0.5f ? Spar("wreck fallen mast", rad * 0.96f, rad * 0.6f, 0f, len, 0f, 0f, false) : null;
                    notes.Add("mast mesh not readable: the stump is a spar made in code (r " + rad.ToString("F2") + " m)");
                }
                var sgo = new GameObject("third mast stump");
                sgo.layer = 14;
                sgo.transform.SetParent(frame.transform, false);
                sgo.transform.localPosition = shift;
                sgo.AddComponent<MeshFilter>().sharedMesh = stump;
                sgo.AddComponent<MeshRenderer>().sharedMaterials = Weathered(lower.r.sharedMaterials, matCache);
                if (_cfgColliders.Value) sgo.AddComponent<MeshCollider>().sharedMesh = stump;
                stumpNote = "third mast stump from '" + lower.r.name + "' at " + (stumpA * sign).ToString("F1") + " (main " + (mainA * sign).ToString("F1")
                    + "), deck " + deckY.ToString("F2") + " (" + deckFrom + "), broken at " + _cfgStumpH.Value.ToString("F1") + " m";

                if (_cfgFallen.Value && top != null)
                {
                    // from the stump's top outwards over the low side and a little aft, down onto the ice
                    Vector3 topW = frame.transform.TransformPoint(new Vector3(mastC.x, cut, mastC.z));
                    Vector3 topL = _wreck.transform.InverseTransformPoint(topW);
                    Quaternion yaw = Quaternion.Euler(0f, _cfgHeading.Value, 0f);
                    Vector3 low = yaw * (_cfgList.Value >= 0f ? Vector3.left : Vector3.right), aft = yaw * Vector3.back;
                    Vector3 hd = (low + 0.45f * aft).normalized;
                    float len = top.bounds.size.y;
                    float iceThere = IceTop(topL.x + hd.x * len * 0.8f, topL.z + hd.z * len * 0.8f, _wreck.transform);
                    float drop = topL.y - iceThere;
                    float sa = Mathf.Clamp(drop / Mathf.Max(0.1f, len), 0.05f, 0.95f);
                    Vector3 dir = hd * Mathf.Sqrt(1f - sa * sa) + Vector3.down * sa;
                    var fgo = new GameObject("fallen mast");
                    fgo.layer = 14;
                    fgo.transform.SetParent(_wreck.transform, false);
                    fgo.transform.localPosition = topL;
                    fgo.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                    fgo.transform.localScale = sc;
                    fgo.AddComponent<MeshFilter>().sharedMesh = top;
                    fgo.AddComponent<MeshRenderer>().sharedMaterials = Weathered(lower.r.sharedMaterials, matCache);
                    if (_cfgColliders.Value) fgo.AddComponent<MeshCollider>().sharedMesh = top;
                    stumpNote += "; fallen part " + len.ToString("F1") + " m, " + (Mathf.Asin(sa) * Mathf.Rad2Deg).ToString("F0") + " deg down";
                }
            }

            if (_cfgSurvey.Value) WriteSurvey(survey);
            return "wreck (Horror) from '" + src.name + "': " + parts.Count + " parts, " + tris + " triangles, " + nCol + " colliders"
                + " (skipped: " + nSkipRx + " by name/shader, " + nSkipOff + " off, " + nSkipLod + " lod, " + nSkipBatch + " batched); size "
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

        // the main mast's mesh (in the source boat's frame) cut into a stump (from 'bottom' to 'cut', splintered top)
        // and the broken-off upper part (its cut end at the origin, pointing up +y)
        private static void CutMast(Part p, float bottom, float cut, out Mesh stump, out Mesh top)
        {
            Vector3[] v = p.mesh.vertices;
            Vector3[] n = p.mesh.normals;
            Vector2[] uv = p.mesh.uv;
            int[] tri = p.mesh.triangles;
            Matrix4x4 nm = p.m.inverse.transpose;
            float jag = Mathf.Max(0f, _cfgStumpJag.Value);
            float cx = p.b.center.x, cz = p.b.center.z;
            var vs = new Vector3[v.Length]; var vt = new Vector3[v.Length]; var nn = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = p.m.MultiplyPoint3x4(v[i]);
                nn[i] = n != null && n.Length == v.Length ? nm.MultiplyVector(n[i]).normalized : Vector3.up;
                float ang = Mathf.Atan2(w.z - cz, w.x - cx);
                float j = jag * (0.5f + 0.3f * Mathf.Sin(ang * 3f + 1.1f) + 0.2f * Mathf.Sin(ang * 5f + 0.4f));
                // stump: the splinters stick up, the top part's end is the matching negative
                vs[i] = new Vector3(w.x, Mathf.Clamp(w.y, bottom, cut + j), w.z);
                Vector3 tp = new Vector3(w.x, Mathf.Max(w.y, cut + j - jag * 0.8f), w.z);
                vt[i] = new Vector3(tp.x - cx, tp.y - cut, tp.z - cz);
            }
            stump = MakeMesh("wreck mast stump", vs, nn, uv, tri);
            top = cut < p.b.max.y - 0.5f ? MakeMesh("wreck fallen mast", vt, nn, uv, tri) : null;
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
