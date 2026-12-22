using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Prop catalogue and showroom (the user's wish: "collect the game's ready props for the fishing village").
    //  - Catalogue: for every candidate (the game's items from PrefabsDirectory + objects placed on other islands,
    //    found by name) writes BepInEx\CapeMercy_props.txt: real size, triangles, materials/shaders, LODs,
    //    colliders, where it came from, and whether its looks can be copied (static-batched scene objects cannot).
    //  - Showroom: one copy of each copyable candidate in rows on the dock ice, every one with a number label
    //    (the same number as in the file), so the user can walk round them and choose.
    // The candidate names come from the offline scan (PROPS_catalogue.md). Looks only: no items, no colliders.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgPropsCatalogue, _cfgPropsShowroom;
        
        private static ConfigEntry<float> _cfgPropsX, _cfgPropsRowLength, _cfgPropsRowGap, _cfgPropsEdgeMargin;
        private static ConfigEntry<string> _cfgPropsChosen;
        private static ConfigEntry<string> _cfgPropsShows, _cfgPropsCentre;
        private static List<string> _chosenNames = new List<string>();

        // the user's first choice (2026-12-12, showroom numbers 33, 32, 31, 30, 29, 26, 25, 24, 22, 21, 47, 20, 16, 15, 11, 10, 5, 1, 51, 52, 34, 36)
        private const string ChosenDefault = "oakum; hammer; axe; pot big; pot; lantern M big; lantern oil bottle; lantern candle crate; basket A; "
            + "crate of firewood; smoking rack M; stove_small_M; broom; chair M large 2; bucket; table M large; crate generic goods; barrel water; "
            + "kettle M; salt barrel; oar; clock M";

        // the chosen props found in the game (name as in the Chosen list, lower case -> its looks); for placing them later
        internal static readonly Dictionary<string, GameObject> ChosenProps = new Dictionary<string, GameObject>();

        // the name without the leading item number and the " (n)" copy number, lower case
        private static string PropKey(string name)
        {
            return Regex.Replace(Regex.Replace(name.ToLowerInvariant(), @"^\d+\s+", ""), @"\s*\(\d+\)$", "").Trim();
        }

        // the game's items (name without the leading index starts with one of these)
        private static readonly string[] PropItemWords =
        {
            "drying rack", "smoking rack", "salt barrel", "brining jar", "north fish", "trout", "salmon",
            "crate north fish", "crate of fishing hooks", "crate of firewood", "crate generic goods", "fishing rod",
            "fuel wood", "junk driftwood", "axe", "hammer", "broom", "oar", "oakum", "pot", "kettle", "stove_small_m",
            "basket", "bucket", "lantern m big", "lantern candle", "lantern oil bottle", "table m", "chair m",
            "wall shelf m", "shelves", "barrel water", "barrel rum", "barrel beer", "mug wood", "clock m", "wind chimes",
            // round 2 (user: "the game has many more things: knives, bigger crates, ..."): every crate / barrel / box, the
            // knives, tables, chairs, beds, stoves, lanterns, mugs, the navigation tools, maps, paintings, pots, pipes...
            "crate", "barrel", "box", "slicing knife", "table", "chair", "bed ", "stove", "lantern", "lamp hanger", "mug",
            "wall shelf", "clock", "compass", "chronometer", "quadrant", "chip log", "spyglass", "map", "ink set", "pipe",
            "painting", "flower pot", "model ship", "empty bottle", "water bottle", "wine", "fishing hook", "fuel wood chopped",
            "coffee box", "tobacco", "totem"
        };
        private static readonly string[] PropItemNot = { "slice", "potato", "fillet", "pottery", "(test)", "no mesh" };

        // objects placed on other islands (exact name, without the " (n)" copy number)
        private static readonly string[] PropSceneNames =
        {
            "open barrel", "crate (static)", "crate small (static)", "big crate", "standard barrel", "standard crate",
            "barrel of water", "crate with goods", "mod_bigbarrel", "mod_bigcrate", "mod_smallbarrel", "mod_smallcrate01",
            "mod_smallcrate02", "prefab_bigbarrel_color01", "prefab_bigcrate_color01", "static package big", "logs", "lumber",
            "dock_poles", "crane", "fence planks", "fence simple", "fence stone", "clothesline", "cart", "cart_2w", "cart_4w",
            "cart_wheels", "pickaxe", "tools", "bench medi 1", "bench medi 2", "market stall medi 1", "market stall medi 2",
            "market stall medi 3", "ladder", "tent_cloth", "tent_stakes", "straw", "streetlamp medi", "lamppost a",
            "light post a", "light post a big", "candle m wall", "pref_brazier_03_lit", "flag m", "banner m post",
            "wind_vane", "wind_flag", "furniture chair m", "furniture chair m 1", "furniture_table_1", "furniture_table_4",
            "furniture_table_5", "bookshelf 2", "wall shelf", "hammock", "stone dock low", "stone dock cap", "seagulls",
            "lantern static", "well_m"
        };

        private sealed class PropCand
        {
            public Kind k; public string name, from; public int tris; public string mats; public bool lod; public int cols;
            public bool batched; public string extra; public int no; public bool shown, chosen;
        }

        private static void BindPropsConfig(ConfigFile cfg)
        {
            _cfgPropsCatalogue = cfg.Bind("Props", "Catalogue", true,
                "Write the list of the game's props that could be used in the village to BepInEx\\CapeMercy_props.txt (sizes, materials, where they come from).");
            // renamed from "Showroom" (2026-12-12, user: "take the showroom out") so the old 'true' in the cfg does not keep it on
            _cfgPropsShowroom = cfg.Bind("Props", "Showroom2", false,
                "Put one copy of every usable prop in rows (at ShowroomCentre), each with its number from CapeMercy_props.txt (looks only, for choosing). Off: the user has chosen.");
            _cfgPropsX = cfg.Bind("Props", "ShowroomX", -150f,
                "The rows start at this x (metres east of the island's centre) and run east. The last row stands just inside the ice edge, the others south of it.");
            _cfgPropsRowLength = cfg.Bind("Props", "ShowroomRowLength2", 76f, "Length of one row in metres.");
            _cfgPropsRowGap = cfg.Bind("Props", "ShowroomRowGap2", 1.6f, "Free space between two rows in metres.");
            _cfgPropsEdgeMargin = cfg.Bind("Props", "ShowroomEdgeMargin", 1.5f, "Free ice between the last row and the ice edge in metres.");
            _cfgPropsChosen = cfg.Bind("Props", "Chosen", ChosenDefault,
                "The props the user chose for the village (names without the item number, separated by ';'). Marked CHOSEN in CapeMercy_props.txt.");
            _cfgPropsCentre = cfg.Bind("Props", "ShowroomCentre", "-101.9,70.8",
                "Middle of the showroom 'x,z' (island metres; the user's F9 behind the houses, where nothing hides it). Empty = the old place on the dock ice (rows from the ice edge south, starting at ShowroomX).");
            _cfgPropsShows = cfg.Bind("Props", "ShowroomShows", "new",
                "What the showroom shows: new = every candidate NOT chosen yet (to choose more), chosen = only the chosen ones (in the order of the Chosen list), all = everything.");
            _chosenNames = new List<string>();
            foreach (string s in (_cfgPropsChosen.Value ?? "").Split(';'))
                if (s.Trim().Length > 0) _chosenNames.Add(s.Trim().ToLowerInvariant());
        }

        private static string _showroomNote = "";
        private static Rect _showroomArea;

        private static bool PropsBlocks(float x, float z)
        {
            if (_cfgPropsShowroom == null || !_cfgPropsShowroom.Value) return false;
            // the rocks are built BEFORE the showroom: with a given middle point keep a generous area free in advance
            string[] cc = (_cfgPropsCentre != null ? _cfgPropsCentre.Value ?? "" : "").Split(',');
            float a, b;
            if (cc.Length == 2 && float.TryParse(cc[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a)
                && float.TryParse(cc[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b))
                return Mathf.Abs(x - a) < _cfgPropsRowLength.Value * 0.5f + 4f && Mathf.Abs(z - b) < 18f;
            if (_showroomArea.width <= 0f) return false;
            return _showroomArea.Contains(new Vector2(x, z));
        }
        internal static string BuildProps(Transform island)
        {
            bool cat = _cfgPropsCatalogue != null && _cfgPropsCatalogue.Value, show = _cfgPropsShowroom != null && _cfgPropsShowroom.Value;
            if (!cat && !show) return "prop catalogue: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var list = new List<PropCand>();
            string err = "";
            try { FindPropItems(list); } catch (Exception e) { err += " items: " + e.Message; }
            try { FindPropScene(list, island); } catch (Exception e) { err += " scene: " + e.Message; }
            for (int i = 0; i < list.Count; i++) list[i].no = i + 1;

            // the user's choice: mark them, remember their looks, list the ones not found
            ChosenProps.Clear();
            var chosen = new List<PropCand>();
            string missing = "";
            foreach (string want in _chosenNames)
            {
                PropCand hit = null;
                foreach (PropCand c in list) if (c.k != null && !c.batched && PropKey(c.name) == want) { hit = c; break; }
                if (hit == null) { missing += (missing.Length > 0 ? ", " : "") + want; continue; }
                hit.chosen = true;
                chosen.Add(hit);
                ChosenProps[want] = hit.k.src;
            }

            int shown = 0;
            if (show)
            {
                string mode = (_cfgPropsShows != null ? _cfgPropsShows.Value : "new").Trim().ToLowerInvariant();
                List<PropCand> what = list;
                if (mode == "chosen" && chosen.Count > 0) what = chosen;
                else if (mode == "new") what = list.FindAll(c => !c.chosen);
                try { shown = Showroom(island, what); } catch (Exception e) { err += " showroom: " + e.Message; }
            }
            string file = "";
            if (cat)
            {
                try { if (Dev.Tools) file = WritePropsFile(list); } catch (Exception e) { err += " file: " + e.Message; }
            }
            int usable = 0;
            foreach (PropCand c in list) if (c.k != null && !c.batched) usable++;
            return "prop catalogue: " + list.Count + " candidates (" + usable + " can be copied), chosen " + chosen.Count + "/" + _chosenNames.Count
                   + (missing.Length > 0 ? " (NOT FOUND: " + missing + ")" : "") + ", " + (show ? shown + " in the showroom (" + _showroomNote + ")" : "showroom off")
                   + (file.Length > 0 ? ", list: " + file : "") + (err.Length > 0 ? "; ERRORS:" + err : "") + "; " + sw.ElapsedMilliseconds + " ms";
        }

        // ------------------------------------------------------------ finding them

        private static void FindPropItems(List<PropCand> list)
        {
            GameObject[] dir = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
            if (dir == null) return;
            var seen = new HashSet<string>();
            for (int i = 0; i < dir.Length; i++)
            {
                GameObject g = dir[i];
                if (g == null) continue;
                string n = Regex.Replace(g.name.ToLowerInvariant(), @"^\d+\s+", "").Trim();
                bool hit = false;
                foreach (string w in PropItemWords) if (n.StartsWith(w)) { hit = true; break; }
                if (!hit) continue;
                foreach (string w in PropItemNot) if (n.Contains(w)) { hit = false; break; }
                if (!hit || !seen.Add(n)) continue;
                list.Add(Describe(g, "item [" + i + "]", false));
            }
        }

        private static void FindPropScene(List<PropCand> list, Transform island)
        {
            var want = new HashSet<string>(PropSceneNames);
            // per name: the first copyable one wins; if all are static-batched, the first one is listed as such
            var best = new Dictionary<string, PropCand>();
            var order = new List<string>();
            foreach (GameObject g in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (g == null || !g.scene.IsValid()) continue;          // only objects placed in the world
                if (g.transform.IsChildOf(island)) continue;            // not our own things
                string n = Regex.Replace(g.name.ToLowerInvariant(), @"\s*\(\d+\)$", "").Trim();
                if (!want.Contains(n)) continue;
                // skip a part whose parent has the same name (we want the whole object)
                if (g.transform.parent != null && Regex.Replace(g.transform.parent.name.ToLowerInvariant(), @"\s*\(\d+\)$", "").Trim() == n) continue;
                PropCand have;
                if (best.TryGetValue(n, out have) && have.k != null && !have.batched) continue;
                PropCand c = Describe(g, "scene '" + g.scene.name + "'", true);
                if (have == null) { order.Add(n); best[n] = c; }
                else if (c.k != null && !c.batched) best[n] = c;
            }
            foreach (string n in order) list.Add(best[n]);
        }

        private static PropCand Describe(GameObject g, string from, bool scene)
        {
            var c = new PropCand { from = from, name = g.name };
            Bounds b;
            bool vis = VisualBounds(g, out b);
            if (vis) c.k = new Kind { src = g, b = b, name = g.name };
            c.lod = g.GetComponentInChildren<LODGroup>(true) != null;
            c.cols = g.GetComponentsInChildren<Collider>(true).Length;
            var mats = new List<string>();
            foreach (MeshRenderer r in Looks(g))
            {
                Mesh m = r.GetComponent<MeshFilter>().sharedMesh;
                if (r.isPartOfStaticBatch || m.name.StartsWith("Combined Mesh")) c.batched = true;
                for (int s = 0; s < m.subMeshCount; s++) c.tris += (int)(m.GetIndexCount(s) / 3);
                foreach (Material mt in r.sharedMaterials)
                {
                    if (mt == null) continue;
                    string d = mt.name.Replace(" (Instance)", "") + "/" + (mt.shader != null ? mt.shader.name : "?");
                    if (!mats.Contains(d)) mats.Add(d);
                }
            }
            c.mats = mats.Count == 0 ? "-" : string.Join(", ", mats.ToArray());
            // what else it has (birds, fire, sound...)
            var extra = new List<string>();
            if (g.GetComponentsInChildren<ParticleSystem>(true).Length > 0) extra.Add("particles");
            if (g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0) extra.Add("skinned mesh");
            if (g.GetComponentsInChildren<Light>(true).Length > 0) extra.Add("light");
            if (g.GetComponentsInChildren<AudioSource>(true).Length > 0) extra.Add("sound");
            if (g.GetComponentsInChildren<Animator>(true).Length > 0 || g.GetComponentsInChildren<Animation>(true).Length > 0) extra.Add("animated");
            c.extra = string.Join(", ", extra.ToArray());
            return c;
        }

        private static Vector3 Abs(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }

        // the size as the object really looks in the world (its own scale included)
        private static Vector3 RealSize(PropCand c)
        {
            return c.k == null ? Vector3.zero : Vector3.Scale(c.k.b.size, Abs(c.k.src.transform.lossyScale));
        }

        // ------------------------------------------------------------ the showroom

        private static int Showroom(Transform island, List<PropCand> list)
        {
            float x0 = _cfgPropsX.Value, cx0 = float.NaN, cz0 = float.NaN;
            string[] cc = (_cfgPropsCentre.Value ?? "").Split(',');
            if (cc.Length == 2)
            {
                float a, b;
                if (float.TryParse(cc[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a)
                    && float.TryParse(cc[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out b)) { cx0 = a; cz0 = b; }
            }
            float rowLen = Mathf.Max(10f, _cfgPropsRowLength.Value), clear = Mathf.Max(0.5f, _cfgPropsRowGap.Value);
            // 1) the layout along x: which row, where in the row
            var show = new List<PropCand>(); var px = new List<float>(); var prow = new List<int>(); var depth = new List<float>();
            float x = 0f; int row = 0;
            foreach (PropCand c in list)
            {
                if (c.k == null || c.batched) continue;
                Vector3 size = RealSize(c);
                if (size.x > 14f || size.z > 14f || size.y > 16f) { c.extra = (c.extra.Length > 0 ? c.extra + ", " : "") + "too big for the showroom"; continue; }
                float w = Mathf.Max(0.6f, size.x);
                if (x > 0f && x + w > rowLen) { x = 0f; row++; }
                show.Add(c); px.Add(x + w * 0.5f); prow.Add(row);
                if (depth.Count <= row) depth.Add(0.6f);
                depth[row] = Mathf.Max(depth[row], Mathf.Max(0.6f, size.z));
                x += w + 1.0f;
            }
            if (show.Count == 0) return 0;
            // 2a) round a given middle point: rows centred on it, the last row north
            if (!float.IsNaN(cx0))
            {
                float used = 0f;
                for (int i = 0; i < px.Count; i++) used = Mathf.Max(used, px[i]);
                x0 = cx0 - Mathf.Min(rowLen, used + 1f) * 0.5f;
            }
            // 2) the rows stand on the ice: the LAST row just inside the ice edge, the others south of it (towards the houses)
            float edge = float.MaxValue;
            for (float sx = x0 - 1f; sx <= x0 + rowLen + 1f; sx += 1f)
            {
                float e = CapeMercyDock.IceEdgeZ(sx);
                if (!float.IsNaN(e)) edge = Mathf.Min(edge, e);
            }
            if (edge == float.MaxValue) edge = 147f;
            int rows = depth.Count;
            var rz = new float[rows];
            rz[rows - 1] = edge - Mathf.Max(0.5f, _cfgPropsEdgeMargin.Value) - depth[rows - 1] * 0.5f;
            for (int r = rows - 2; r >= 0; r--) rz[r] = rz[r + 1] - depth[r + 1] * 0.5f - clear - depth[r] * 0.5f;
            if (!float.IsNaN(cz0))
            {
                // shift the whole block so that its middle is on the given point
                float mid = ((rz[0] - depth[0] * 0.5f) + (rz[rows - 1] + depth[rows - 1] * 0.5f)) * 0.5f;
                for (int r = 0; r < rows; r++) rz[r] += cz0 - mid;
                edge = rz[rows - 1] + depth[rows - 1] * 0.5f + 1f;
            }
            _showroomNote = (float.IsNaN(cz0) ? "ice edge z " + edge.ToString("F1") : "round x " + cx0.ToString("F1") + ", z " + cz0.ToString("F1")) + ", " + rows + " rows from z " + rz[0].ToString("F1") + " to " + rz[rows - 1].ToString("F1");
            _showroomArea = new Rect(x0 - 2f, rz[0] - depth[0] * 0.5f - 2f, rowLen + 4f, edge - (rz[0] - depth[0] * 0.5f) + 2f);

            Terrain ter = island.GetComponentInChildren<Terrain>();
            Begin(island, "Cape Mercy prop showroom", new Vector3(x0, 0f, 0f), 0f, false);
            Font font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            int n = 0;
            for (int i = 0; i < show.Count; i++)
            {
                PropCand c = show[i];
                Vector3 size = RealSize(c);
                float cx = px[i], z = rz[prow[i]];
                float gy = GroundAt(ter, island, x0 + cx, z);
                if (!ShowCopy(c.k, new Vector3(cx, gy, z))) continue;
                c.shown = true; n++;
                Label(font, c.no + " " + c.k.name, new Vector3(cx, gy + size.y + 0.35f, z - Mathf.Max(0.3f, size.z * 0.5f)));
                // a dark plate on the ice under it, so small things are easy to find
                Box(_mDark, new Vector3(cx, gy + 0.01f, z), new Vector3(Mathf.Max(0.6f, size.x) + 0.3f, 0.02f, Mathf.Max(0.6f, size.z) + 0.3f), false);
            }
            _b.Flush(_root);
            return n;
        }
        // a copy of the looks with the source's own scale, standing on target (showroom-local)
        private static bool ShowCopy(Kind k, Vector3 target)
        {
            try
            {
                Vector3 sc = k.src.transform.lossyScale;
                Vector3 c = Vector3.Scale(k.b.center, sc), half = Vector3.Scale(k.b.extents, Abs(sc));
                var go = new GameObject("prop " + k.src.name);
                go.transform.SetParent(_root, false);
                go.transform.localPosition = target - new Vector3(c.x, c.y - half.y, c.z);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = sc;
                Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
                int parts = 0;
                foreach (MeshRenderer r in Looks(k.src))
                {
                    Matrix4x4 m = inv * r.transform.localToWorldMatrix;
                    var part = new GameObject(r.name);
                    part.transform.SetParent(go.transform, false);
                    part.transform.localPosition = m.MultiplyPoint3x4(Vector3.zero);
                    part.transform.localRotation = m.rotation;
                    part.transform.localScale = m.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                    part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                    parts++;
                }
                if (parts == 0) { UnityEngine.Object.Destroy(go); return false; }
                return true;
            }
            catch (Exception e) { _notes += "; a showroom copy failed: " + e.Message; return false; }
        }

        private static void Label(Font font, string text, Vector3 pos)
        {
            var go = new GameObject("label " + text);
            go.transform.SetParent(_root, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.identity;   // readable from the south (from the houses)
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = font;
            tm.fontSize = 48;
            tm.characterSize = 0.035f;
            tm.anchor = TextAnchor.LowerCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.92f, 0.55f);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (font != null) mr.sharedMaterial = font.material;
        }

        // ------------------------------------------------------------ the list file

        private static string WritePropsFile(List<PropCand> list)
        {
            string path = Path.Combine(BepInEx.Paths.BepInExRootPath, "CapeMercy_props.txt");
            var sb = new StringBuilder();
            sb.AppendLine("Cape Mercy - the game's props that could be used in the village");
            sb.AppendLine("Date: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Columns: number | name | where it comes from | size W x H x D in metres | triangles | LOD | colliders | materials/shaders | notes");
            sb.AppendLine("'SHOWROOM' = a copy stands on the dock ice with this number; 'STATIC BATCH' = merged into the island's big mesh, cannot be copied.");
            sb.AppendLine();
            foreach (PropCand c in list)
            {
                Vector3 s = RealSize(c);
                var notes = new List<string>();
                if (c.chosen) notes.Add("CHOSEN");
                if (c.shown) notes.Add("SHOWROOM");
                if (c.batched) notes.Add("STATIC BATCH");
                if (c.k == null) notes.Add("no visible mesh");
                if (!string.IsNullOrEmpty(c.extra)) notes.Add(c.extra);
                sb.AppendLine(c.no.ToString().PadLeft(3) + " | " + c.name + " | " + c.from + " | "
                              + s.x.ToString("F2") + " x " + s.y.ToString("F2") + " x " + s.z.ToString("F2") + " | " + c.tris + " | "
                              + (c.lod ? "LOD" : "-") + " | " + c.cols + " | " + c.mats + " | " + string.Join(", ", notes.ToArray()));
            }
            File.WriteAllText(path, sb.ToString());
            return path;
        }
    }
}
