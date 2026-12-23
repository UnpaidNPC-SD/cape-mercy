using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Small decoration models built from pure C# triangle lists (BoatTri): the old-style crab pot (CrabTrapModel.cs) and
    // the red king crab (KingCrabModel.cs). Offline pictures: tools\BuildingCheck "crabtrap" / "kingcrab".
    // TriModel = the reusable part: one mesh per material, box-projected uvs, looks only.
    // Places ([Village] CrabTraps2 / KingCrabs2): two heaps of pots on the dock ice.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<string> _cfgCrabTraps, _cfgKingCrabs;
        private static ConfigEntry<float> _cfgKingCrabScale;
        private static readonly List<Vector4> _crabTraps = new List<Vector4>();   // x, z, yaw, level (0/1) + 2 * gear
        private static List<Spot> _kingCrabs = new List<Spot>();
        private static Material _mBuoy, _mBuoy2, _mTrapStone, _mCrabShell, _mCrabBelly, _mCrabSpine, _mCrabTip, _mCrabEye, _mTrencher, _mPewter;

        private static void BindSmallModelsConfig(ConfigFile cfg)
        {
            _cfgCrabTraps = cfg.Bind("Village", "CrabTraps3",
                "-141.05,139.13,3,0,0; -141.02,139.71,3,0,0; -140.98,140.29,3,0,0; -140.95,140.87,3,0,0; "
                + "-141.06,139.42,5,1,0; -141.00,140.00,1,1,0; -140.94,140.58,4,1,0; -139.88,139.44,93,0,1; -142.07,140.56,-87,0,1; "
                + "-102.94,140.42,-6,0,0; -103.00,141.00,-6,0,0; -103.06,141.58,-6,0,0; -102.94,140.71,-8,1,0; -103.06,141.29,-4,1,0; "
                + "-101.95,141.51,84,0,1; -104.05,140.49,-96,0,1; -102.96,142.56,-6,0,0",
                "Old-style wooden crab pots (decoration), one entry per pot: 'x,z,yaw,level,gear; ...' (island metres; yaw 0 = the pot runs east-west; level 0 = on the ground, 1 = the upper row, lying in the valley between two lower pots side by side (brick bond, never higher); gear 1 = its coiled rope and buoy on its +z side, only for pots standing free). Two heaps on the dock ice, between the lantern posts and the ice edge (user: not inside the net racks' arc; at most 2 rows, each upper pot on two lower ones). Drawing: rajzok\\rakcsapda_elrendezes.svg.");
            _cfgKingCrabs = cfg.Bind("Village", "KingCrabs2", "",
                "Red king crabs (decoration): 'x,z,heading; ...' (heading = where it looks, 0 = north). Empty = none (the user had the crab removed).");
            _cfgKingCrabScale = cfg.Bind("Village", "KingCrabScale", 1.0f, "Size of the king crabs (1 = a big male: shell ~24 cm, legs ~1.1 m across).");
            _crabTraps.Clear();
            foreach (string part in (_cfgCrabTraps.Value ?? "").Split(';'))
            {
                string[] f = part.Split(',');
                if (f.Length < 2) continue;
                float x, z, y = 0f, lv = 0f, gear = 0f;
                if (!float.TryParse(f[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) continue;
                if (!float.TryParse(f[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out z)) continue;
                if (f.Length > 2) float.TryParse(f[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out y);
                if (f.Length > 3) float.TryParse(f[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out lv);
                if (f.Length > 4) float.TryParse(f[4].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out gear);
                // w = level (0 / 1) + 2 * gear; an upper pot never carries the rope and buoy
                bool up = lv >= 0.5f;
                _crabTraps.Add(new Vector4(x, z, y, (up ? 1f : 0f) + (!up && gear >= 0.5f ? 2f : 0f)));
            }
            _kingCrabs = ParseSpots(_cfgKingCrabs.Value);
        }

        private static bool SmallModelsBlock(float x, float z)
        {
            foreach (Vector4 t in _crabTraps)
                if ((x - t.x) * (x - t.x) + (z - t.y) * (z - t.y) < 4f) return true;
            foreach (Spot s in _kingCrabs)
                if ((x - s.x) * (x - s.x) + (z - s.z) * (z - s.z) < 2.25f) return true;
            return false;
        }

        // the triangles as meshes under parent (one per material); returns the root
        internal static GameObject TriModel(Transform parent, string name, List<BoatTri> tris, Vector3 localPos, Quaternion localRot,
                                            System.Func<string, Material> mat, System.Func<string, float> tile, bool shadows)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;
            var byMat = new Dictionary<string, List<BoatTri>>();
            foreach (BoatTri t in tris)
            {
                List<BoatTri> l;
                if (!byMat.TryGetValue(t.Mat, out l)) byMat[t.Mat] = l = new List<BoatTri>();
                l.Add(t);
            }
            foreach (var kv in byMat)
            {
                float tl = tile(kv.Key);
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                foreach (BoatTri t in kv.Value)
                {
                    Vector3 nn = new Vector3((float)t.N.x, (float)t.N.y, (float)t.N.z);
                    float ax = Mathf.Abs(nn.x), ay = Mathf.Abs(nn.y), az = Mathf.Abs(nn.z);
                    int i0 = v.Count;
                    foreach (V3 p in new[] { t.A, t.B, t.C })
                    {
                        Vector3 q = new Vector3((float)p.x, (float)p.y, (float)p.z);
                        v.Add(q); n.Add(nn);
                        uv.Add(ay >= ax && ay >= az ? new Vector2(q.x, q.z) / tl : az >= ax ? new Vector2(q.x, q.y) / tl : new Vector2(q.z, q.y) / tl);
                    }
                    // (A, B, C) shows towards Cross(B - A, C - A): the same order MB.Face / Part.DrawOrder give Unity
                    idx.Add(i0); idx.Add(i0 + 1); idx.Add(i0 + 2);
                }
                var mesh = new Mesh { name = name + " " + kv.Key };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0);
                mesh.RecalculateBounds();
                var go = new GameObject(name + " " + kv.Key);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat(kv.Key);
                mr.shadowCastingMode = shadows && kv.Key != "net" ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return root;
        }

        private static void SmallModelMaterials()
        {
            if (_mBuoy != null) return;
            _mBuoy = Lighthouse.Plain("buoy red paint", new Color(0.55f, 0.13f, 0.10f), 0f, 0.25f);
            _mBuoy2 = Lighthouse.Plain("buoy white paint", new Color(0.86f, 0.83f, 0.76f), 0f, 0.25f);
            _mTrapStone = Lighthouse.Plain("ballast stone", new Color(0.40f, 0.41f, 0.42f), 0f, 0.1f);
            _mCrabShell = Lighthouse.Plain("king crab shell", new Color(0.46f, 0.09f, 0.06f), 0f, 0.45f);
            _mCrabBelly = Lighthouse.Plain("king crab belly", new Color(0.86f, 0.75f, 0.58f), 0f, 0.35f);
            _mCrabSpine = Lighthouse.Plain("king crab spine", new Color(0.78f, 0.36f, 0.18f), 0f, 0.4f);
            _mCrabTip = Lighthouse.Plain("king crab tip", new Color(0.12f, 0.07f, 0.05f), 0f, 0.5f);
            _mCrabEye = Lighthouse.Plain("king crab eye", new Color(0.03f, 0.03f, 0.03f), 0f, 0.9f);
            _mTrencher = Lighthouse.Plain("wooden plate", new Color(0.60f, 0.45f, 0.29f), 0f, 0.15f);
            _mPewter = Lighthouse.Plain("pewter plate", new Color(0.47f, 0.48f, 0.49f), 0.3f, 0.4f);
        }

        private static Material SmallMat(string m)
        {
            switch (m)
            {
                case "net": return _mNet ?? _mRope ?? _mTimber;
                case "rope": return _mRope ?? _mTimber;
                case "stone": return _mTrapStone;
                case "buoy": return _mBuoy;
                case "buoy2": return _mBuoy2;
                case "shell": return _mCrabShell;
                case "belly": return _mCrabBelly;
                case "spine": return _mCrabSpine;
                case "tip": return _mCrabTip;
                case "eye": return _mCrabEye;
                case "trencher": return _mTrencher;
                case "pewter": return _mPewter;
                case "iron": return _mIron ?? _mTimber;
                default: return _mTimber;
            }
        }

        private static float SmallTile(string m) { return m == "net" ? 0.25f : m == "rope" ? 0.3f : 0.6f; }

        // called from BuildVillage (materials ready)
        internal static string CrabDecor(Terrain ter, Transform island)
        {
            SmallModelMaterials();
            int pots = 0, crabs = 0;
            foreach (Vector4 t in _crabTraps)
            {
                Quaternion rot = Quaternion.Euler(0f, t.z, 0f);
                int code = Mathf.RoundToInt(t.w);
                bool upper = (code & 1) != 0, gear = (code & 2) != 0;
                // level on the highest ground under the pot's corners; an upper pot looks across both pots under it
                // (it lies in the valley between two lower pots side by side, its sills on their tops: brick bond, 2 rows at most)
                float cz = upper ? 0.6f : 0.28f;
                float g = 0f;
                bool first = true;
                foreach (Vector3 c in new[] { new Vector3(-0.45f, 0, -cz), new Vector3(0.45f, 0, -cz), new Vector3(-0.45f, 0, cz), new Vector3(0.45f, 0, cz), new Vector3(0f, 0, 0f) })
                {
                    Vector3 w = rot * c;
                    float h = GroundAt(ter, island, t.x + w.x, t.y + w.z);
                    g = first ? h : Mathf.Max(g, h);
                    first = false;
                }
                float lift = upper ? (float)CrabTrapModel.H - 0.003f : 0f;
                Begin(island, "Cape Mercy crab pot " + (pots + 1), new Vector3(t.x, g - 0.01f + lift, t.y), t.z, false);
                var o = new TrapOptions { Rope = gear, Buoy = gear, Stones = true };
                TriModel(_root, "crab pot", CrabTrapModel.Build(o), Vector3.zero, Quaternion.identity, SmallMat, SmallTile, true);
                pots++;
                Box(null, new Vector3(0f, (float)CrabTrapModel.H * 0.5f, 0f), new Vector3(0.9f, (float)CrabTrapModel.H, 0.56f), true, 1f);
                _b.Flush(_root);
            }
            float sc = Mathf.Max(0.2f, _cfgKingCrabScale.Value);
            List<BoatTri> crab = _kingCrabs.Count > 0 ? KingCrabModel.Build(sc) : null;
            foreach (Spot s in _kingCrabs)
            {
                // heading = where it looks: the crab's +x goes along the bearing
                Begin(island, "Cape Mercy king crab " + (crabs + 1), new Vector3(s.x, GroundAt(ter, island, s.x, s.z) - 0.005f, s.z), s.yaw - 90f, false);
                TriModel(_root, "king crab", crab, Vector3.zero, Quaternion.identity, SmallMat, SmallTile, true);
                crabs++;
            }
            return pots + " crab pot(s) in " + _crabTraps.Count + " place(s), " + crabs + " king crab(s)";
        }
    }
}
