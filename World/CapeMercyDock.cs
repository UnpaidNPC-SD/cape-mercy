using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Mooring posts along the northern edge of the bay's ice strip (in front of the warehouse area): vertical
    // wooden posts down to the sea floor, with copies of the game's own mooring bollards on top (Tamarack method),
    // so the ship's line can be thrown onto them. Island-local coordinates (x east, z north).
    internal static class CapeMercyDock
    {
        private static ConfigEntry<bool> _cfgOn;
        private static ConfigEntry<float> _cfgPostTop, _cfgSpacing;
        private static ConfigEntry<string> _cfgBollard;

        // the row of mooring posts: along the northern edge of the bay's ice strip, between x -150..-74
        private const float X0 = -150f, X1 = -74f;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("Dock", "Enabled", true, "Wooden posts at the edge of the port's ice, with a mooring bollard on top.");
            _cfgPostTop = cfg.Bind("Dock", "PostHeight", 1.9f, "The tops of the posts are this many metres above the water (the bollard goes on it).");
            _cfgSpacing = cfg.Bind("Dock", "PostSpacing", 12f, "A post stands at the ice edge every this many metres.");
            _cfgBollard = cfg.Bind("Dock", "BollardTemplate", "dock_mooring M",
                "Which of the game's mooring bollards is copied (start of the name; the log lists the kinds there are).");
        }

        internal static string Build(Transform root)
        {
            if (_cfgOn == null || !_cfgOn.Value) return "dock: switched off";
            float top = _cfgPostTop.Value;
            var parent = new GameObject("Cape Mercy dock");
            parent.transform.SetParent(root, false);

            string variants;
            Transform moor = FindGameMooring(out variants);
            string woodFrom;
            // the user's pile picture (CapeMercy\textures), else the game's dock wood
            Material wood = TradeHouse.WoodPack(TradeHouse.PileTexture, true, "dock posts");
            if (wood != null) woodFrom = TradeHouse.PileTexture;
            else wood = WoodMaterial(moor, out woodFrom);

            var mb = new MeshBuilder();
            int posts = 0, nb = 0;
            float step = Mathf.Max(4f, _cfgSpacing.Value);
            int n = Mathf.Max(2, Mathf.RoundToInt((X1 - X0) / step) + 1);
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Lerp(X0, X1, i / (float)(n - 1));
                float ze = IceEdgeZ(x);
                if (float.IsNaN(ze)) continue;
                const float R = 0.24f;
                Vector3 foot = new Vector3(x, -10f, ze + R + 0.05f);   // in the water, leaning on the ice wall
                mb.Cylinder(foot, R, top + 10f, 10, 1.4f);
                var cgo = new GameObject("post collider " + posts);
                cgo.transform.SetParent(parent.transform, false);
                cgo.transform.localPosition = foot + Vector3.up * ((top + 10f) * 0.5f);
                var cc = cgo.AddComponent<CapsuleCollider>();
                cc.radius = R; cc.height = top + 10f; cc.direction = 1;
                posts++;
                if (moor != null && CopyMooring(moor, parent.transform, root, new Vector3(foot.x, top, foot.z))) nb++;
            }
            Make(parent.transform, "dock posts", mb.ToMesh("cape mercy dock posts"), wood);
            Plugin.Note("Cape Mercy dock: the game's mooring bollard kinds: " + variants);
            return "dock: " + posts + " posts at the ice edge (top " + top.ToString("F2") + " m), wood: " + woodFrom + "; bollards " + nb
                   + " (from the game's '" + (moor != null ? moor.name : "none") + "' bollard)";
        }

        // the ice edge: open water north of it (from the ice's own calculation, after the ice is built)
        internal static float IceEdgeZ(float x)
        {
            if (IslandIce.OpenAt == null) return 147f;
            for (float z = 118f; z < 200f; z += 0.25f)
                if (IslandIce.OpenAt(x, z) >= 0.5f) return z;
            return float.NaN;
        }

        private static void Make(Transform parent, string name, Mesh m, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        // ------------------------------------------------------------ the game's mooring bollard

        private static bool Usable(GPButtonDockMooring m)
        {
            if (m == null || !m.gameObject.scene.IsValid()) return false;
            string n = m.name;
            return !(n.Contains("Martello") || n.Contains("outpost") || n.Contains("Oasis farm") || n.Contains("Sailwind Farming") || n.Contains("Cape Mercy"));
        }

        private static Transform FindGameMooring(out string variants)
        {
            variants = "";
            try
            {
                string want = (_cfgBollard.Value ?? "").Trim();
                GPButtonDockMooring best = null; int bestScore = -1;
                var seen = new HashSet<string>();
                foreach (GPButtonDockMooring m in Resources.FindObjectsOfTypeAll<GPButtonDockMooring>())
                {
                    if (!Usable(m) || !m.name.StartsWith("dock_mooring", StringComparison.OrdinalIgnoreCase)) continue;
                    MeshFilter mf = m.GetComponentInChildren<MeshFilter>(true);
                    if (mf == null || mf.sharedMesh == null) continue;
                    Vector3 sz = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                    if (sz.y < 0.08f || sz.y > 2.5f || sz.x > 2.5f || sz.z > 2.5f) continue;
                    Renderer rr = mf.GetComponent<Renderer>();
                    string matN = rr != null && rr.sharedMaterial != null ? rr.sharedMaterial.name : "-";
                    // the kind: the name without numbering + mesh + material
                    string baseName = m.name; int p = baseName.IndexOf(" (", StringComparison.Ordinal);
                    if (p > 0 && baseName.Substring(p).IndexOfAny("0123456789".ToCharArray()) >= 0 && baseName.EndsWith(")")) baseName = baseName.Substring(0, p);
                    string kind = baseName + " [" + mf.sharedMesh.name + ", " + matN + ", " + sz.x.ToString("F2") + "x" + sz.y.ToString("F2") + "x" + sz.z.ToString("F2") + " m]";
                    if (seen.Add(kind)) variants += (variants.Length > 0 ? "; " : "") + kind;
                    int score = (want.Length > 0 && m.name.StartsWith(want, StringComparison.OrdinalIgnoreCase) ? 4 : 0)
                              + ((matN + mf.sharedMesh.name).ToLowerInvariant().Contains("wood") ? 2 : 0)
                              + (m.gameObject.activeInHierarchy ? 1 : 0);
                    if (score > bestScore) { best = m; bestScore = score; }
                }
                return best != null ? best.transform : null;
            }
            catch (Exception e) { variants = "error: " + e.Message; return null; }
        }

        private static bool CopyMooring(Transform src, Transform parent, Transform root, Vector3 localSpot)
        {
            try
            {
                GameObject go = UnityEngine.Object.Instantiate(src.gameObject);
                go.name = "dock_mooring (Cape Mercy)";
                foreach (cakeslice.Outline o in go.GetComponentsInChildren<cakeslice.Outline>(true)) UnityEngine.Object.DestroyImmediate(o);
                go.transform.SetParent(parent, false);
                go.transform.localScale = src.lossyScale;
                go.transform.rotation = root.rotation * Quaternion.Euler(0f, 0f, 0f) * Quaternion.Inverse(Quaternion.Euler(0f, src.eulerAngles.y, 0f)) * src.rotation;
                go.transform.position = root.TransformPoint(localSpot);
                go.SetActive(true);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
                // its bottom exactly on the top of the post
                float minY = float.MaxValue;
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) minY = Mathf.Min(minY, r.bounds.min.y);
                if (minY < float.MaxValue) go.transform.position += Vector3.up * (root.TransformPoint(localSpot).y - minY - 0.01f);
                DockMoorings.Claim(go.GetComponentInChildren<GPButtonDockMooring>(true));
                return true;
            }
            catch (Exception e)
            {
                Plugin.Note("Cape Mercy dock: copying the mooring bollard failed: " + e.Message);
                return false;
            }
        }

        // ------------------------------------------------------------ wood material: from one of the game's docks, if found

        private static Material WoodMaterial(Transform moor, out string from)
        {
            try
            {
                // around the bollard (on the same dock) the material of an object named "dock"/"plank"/"wood"
                Transform t = moor != null ? moor.parent : null;
                for (int up = 0; up < 3 && t != null; up++, t = t.parent)
                {
                    foreach (MeshRenderer r in t.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r == null || r.sharedMaterial == null || r.transform.IsChildOf(moor)) continue;
                        string n = (r.name + " " + r.sharedMaterial.name).ToLowerInvariant();
                        if (!(n.Contains("dock") || n.Contains("plank") || n.Contains("wood") || n.Contains("pier"))) continue;
                        if (n.Contains("mooring") || n.Contains("rope")) continue;
                        if (r.sharedMaterial.mainTexture == null) continue;
                        from = "the game's '" + r.sharedMaterial.name + "' material (" + r.name + ")";
                        var m = new Material(r.sharedMaterial) { name = "cape mercy dock wood" };
                        m.mainTextureScale = Vector2.one; m.mainTextureOffset = Vector2.zero;
                        return m;
                    }
                }
            }
            catch (Exception) { }
            from = "own brown (the game's dock material was not found)";
            var std = new Material(Shader.Find("Standard")) { name = "cape mercy dock wood (plain)" };
            std.color = new Color(0.36f, 0.29f, 0.22f);
            if (std.HasProperty("_Glossiness")) std.SetFloat("_Glossiness", 0.1f);
            return std;
        }

        // ------------------------------------------------------------ simple mesh builder (world-sized texture)

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> t = new List<int>();

            internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int k = 0; k < 4; k++) n.Add(nrm);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                // a, b, c, d clockwise, seen from the normal
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            internal void Box(Vector3 c, Vector3 s, float tile)
            {
                Vector3 h = s * 0.5f;
                float x0 = c.x - h.x, x1 = c.x + h.x, y0 = c.y - h.y, y1 = c.y + h.y, z0 = c.z - h.z, z1 = c.z + h.z;
                Func<float, float, Vector2> U = (p, q) => new Vector2(p / tile, q / tile);
                // top (+y) and bottom
                Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up, U(z0, x0), U(z1, x0), U(z1, x1), U(z0, x1));
                Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.down, U(z0, x0), U(z0, x1), U(z1, x1), U(z1, x0));
                // +x, -x
                Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right, U(z0, y0), U(z0, y1), U(z1, y1), U(z1, y0));
                Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left, U(z1, y0), U(z1, y1), U(z0, y1), U(z0, y0));
                // +z, -z
                Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.forward, U(x1, y0), U(x1, y1), U(x0, y1), U(x0, y0));
                Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.back, U(x0, y0), U(x0, y1), U(x1, y1), U(x1, y0));
            }

            internal void Cylinder(Vector3 bottom, float r, float hgt, int sides, float tile)
            {
                for (int k = 0; k < sides; k++)
                {
                    float a0 = k * 2f * Mathf.PI / sides, a1 = (k + 1) * 2f * Mathf.PI / sides;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 nm = (d0 + d1).normalized;
                    float u0 = k * 2f * Mathf.PI * r / sides / tile, u1 = (k + 1) * 2f * Mathf.PI * r / sides / tile;
                    Vector3 b0 = bottom + d0 * r, b1 = bottom + d1 * r, t0 = b0 + Vector3.up * hgt, t1 = b1 + Vector3.up * hgt;
                    // facing outwards: b0, t0, t1, b1 (clockwise from outside)
                    Quad(b0, t0, t1, b1, nm, new Vector2(u0, 0f), new Vector2(u0, hgt / tile), new Vector2(u1, hgt / tile), new Vector2(u1, 0f));
                }
                // top
                Vector3 c = bottom + Vector3.up * hgt;
                for (int k = 0; k < sides; k++)
                {
                    float a0 = k * 2f * Mathf.PI / sides, a1 = (k + 1) * 2f * Mathf.PI / sides;
                    Vector3 p0 = c + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r, p1 = c + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
                    int i = v.Count;
                    v.Add(c); v.Add(p1); v.Add(p0);
                    for (int q = 0; q < 3; q++) n.Add(Vector3.up);
                    uv.Add(new Vector2(c.x, c.z) / tile); uv.Add(new Vector2(p1.x, p1.z) / tile); uv.Add(new Vector2(p0.x, p0.z) / tile);
                    t.Add(i); t.Add(i + 1); t.Add(i + 2);
                }
            }

            internal Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }

    // A saved rope stores only an index into Moorings.instance.moorings (the game's fixed list), and the game reads that list
    // while it loads - but our bollards are built after the load. So the list gets 16 holders before the load; a rope tied to
    // one hangs loose on it (the holder follows the boat) until the real bollard stands, then it is tied to that one.
    internal static class DockMoorings
    {
        private const int Reserve = 16;
        private static Moorings _for;
        private static int _base, _next;
        private static GPButtonDockMooring[] _hold = new GPButtonDockMooring[Reserve];
        private static readonly System.Reflection.FieldInfo FSpring =
            typeof(PickupableBoatMooringRope).GetField("mooredToSpring", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        internal static void Ensure()
        {
            Moorings list = Moorings.instance;
            if (list == null || list.moorings == null || _for == list) return;
            _for = list; _base = list.moorings.Length; _next = 0;
            _hold = new GPButtonDockMooring[Reserve];
            var arr = new GPButtonDockMooring[_base + Reserve];
            System.Array.Copy(list.moorings, arr, _base);
            for (int i = 0; i < Reserve; i++)
            {
                var go = new GameObject("Cape Mercy mooring holder " + i);
                go.transform.SetParent(Refs.shiftingWorld, false);
                var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
                var col = go.AddComponent<SphereCollider>(); col.radius = 0.1f; col.enabled = false;
                go.AddComponent<SpringJoint>();
                GPButtonDockMooring h = go.AddComponent<GPButtonDockMooring>();
                h.mooringIndex = _base + i;
                arr[_base + i] = h; _hold[i] = h;
            }
            list.moorings = arr;
        }

        // every frame while holders are in use: a holder with a boat on it sits where the rope's end on the boat is (no pull)
        internal static void Tick()
        {
            for (int i = 0; i < Reserve; i++)
            {
                GPButtonDockMooring h = _hold[i];
                if (h == null || h.spring == null || h.spring.connectedBody == null) continue;
                h.transform.position = h.spring.connectedBody.transform.TransformPoint(h.spring.connectedAnchor);
            }
        }

        // a finished bollard takes the next free place in the list; a rope waiting on that holder is tied to it
        internal static void Claim(GPButtonDockMooring m)
        {
            Ensure();
            Moorings list = Moorings.instance;
            if (m == null || list == null || _next >= Reserve || _for != list)
            { Plugin.Note("Cape Mercy dock: a bollard could not be put in the game's mooring list (a saved rope will not find it)."); return; }
            int k = _next++;
            GPButtonDockMooring h = _hold[k];
            list.moorings[_base + k] = m;
            m.mooringIndex = _base + k;
            _hold[k] = null;
            if (h == null) return;
            if (h.spring != null && h.spring.connectedBody != null)
            {
                foreach (PickupableBoatMooringRope r in UnityEngine.Object.FindObjectsOfType<PickupableBoatMooringRope>())
                    if (FSpring != null && (SpringJoint)FSpring.GetValue(r) == h.spring)
                    {
                        h.spring.connectedBody = null;
                        r.MoorTo(m);
                        Plugin.Note("Cape Mercy dock: a saved rope was tied to bollard " + k + ".");
                        break;
                    }
            }
            UnityEngine.Object.Destroy(h.gameObject);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SaveLoadManager), "LoadGame")]
    internal static class DockMooringLoadPatch
    {
        static void Prefix() { try { DockMoorings.Ensure(); } catch (System.Exception e) { Plugin.NoteOnce("ERROR in the mooring holders: " + e); } }
    }
}
