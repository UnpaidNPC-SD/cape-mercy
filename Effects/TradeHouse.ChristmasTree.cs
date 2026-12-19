using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The whale-rib Christmas tree (model: Landmarks\ChristmasTreeModel.cs). Its lanterns are the game's red / green / yellow
    // paper lanterns (lantern e red / green / yellow), lit like the other lamps (TickLamps); only every third has a real
    // light, the rest glow (MaxLights). Built after the dock, like the bone lamp posts.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgTreeOn;
        private static ConfigEntry<float> _cfgTreeX, _cfgTreeZ;

        private static void BindChristmasTreeConfig(ConfigFile cfg)
        {
            _cfgTreeOn = cfg.Bind("ChristmasTree", "Enabled", true, "The whale-rib Christmas tree with buoys and coloured paper lanterns.");
            _cfgTreeX = cfg.Bind("ChristmasTree", "X", -96f, "Middle of the tree: metres east of the island's centre (default: the middle of the market square; the user's F9 point goes here).");
            _cfgTreeZ = cfg.Bind("ChristmasTree", "Z", 121f, "Middle of the tree: metres north of the island's centre.");
        }

        internal static string BuildChristmasTree(Transform root)
        {
            if (_cfgTreeOn == null || !_cfgTreeOn.Value) return "christmas tree: off";
            float x = _cfgTreeX.Value, z = _cfgTreeZ.Value;
            Physics.SyncTransforms();
            float gy; RaycastHit h;
            if (Physics.Raycast(root.TransformPoint(new Vector3(x, 80f, z)), -root.up, out h, 200f, 1 << 14, QueryTriggerInteraction.Ignore)) gy = root.InverseTransformPoint(h.point).y;
            else gy = GroundAt(root.GetComponentInChildren<Terrain>(), root, x, z);

            ChristmasTreeInfo info;
            List<BoatTri> tris = ChristmasTreeModel.Build(new ChristmasTreeOptions(), out info);
            SmallModelMaterials();
            var mats = new Dictionary<string, Material>
            {
                { "log", Lighthouse.Plain("christmas tree log", new Color(0.36f, 0.25f, 0.16f), 0f, 0.08f) },
                { "logend", Lighthouse.Plain("christmas tree log end", new Color(0.72f, 0.58f, 0.40f), 0f, 0.1f) },
                { "bone", Lighthouse.Plain("christmas tree bone", new Color(0.80f, 0.76f, 0.66f), 0f, 0.2f) },
                { "rope", Lighthouse.Plain("christmas tree rope", new Color(0.74f, 0.66f, 0.50f), 0f, 0.05f) },
                { "timber", Lighthouse.Plain("christmas tree buoy pole", new Color(0.42f, 0.30f, 0.20f), 0f, 0.1f) },
                { "buoy", _mBuoy }, { "buoy2", _mBuoy2 },
            };
            GameObject go = TriModel(root, "Cape Mercy christmas tree", tris, new Vector3(x, gy, z), Quaternion.identity,
                                     k => { Material mm; return mats.TryGetValue(k, out mm) && mm != null ? mm : mats["bone"]; }, k => 2f, true);

            // solid: the log and the ribs (not the ropes and buoys)
            var col = new GameObject("collider");
            col.transform.SetParent(go.transform, false);
            var mesh = new Mesh { name = "christmas tree collider" };
            var vs = new List<Vector3>(); var ix = new List<int>();
            foreach (BoatTri t in tris)
            {
                if (t.Mat != "bone" && t.Mat != "log" && t.Mat != "logend") continue;
                ix.Add(vs.Count); ix.Add(vs.Count + 1); ix.Add(vs.Count + 2);
                vs.Add(new Vector3((float)t.A.x, (float)t.A.y, (float)t.A.z)); vs.Add(new Vector3((float)t.B.x, (float)t.B.y, (float)t.B.z)); vs.Add(new Vector3((float)t.C.x, (float)t.C.y, (float)t.C.z));
            }
            if (vs.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vs); mesh.SetTriangles(ix, 0);
            col.AddComponent<MeshCollider>().sharedMesh = mesh;

            string lamps = "lamps off";
            if (LampsOn)
            {
                int n = 0, lights = 0;
                foreach (ChristmasTreeInfo.Lantern l in info.Lanterns)
                {
                    bool real = n % 3 == 0;
                    MakeLamp(go.transform, "christmas tree " + n, V(l.Top), V(l.Side), 4f, ChristmasTreeModel.LanternKeys[l.Color], real);
                    n++; if (real) lights++;
                }
                // the yellow lantern standing on the top of the log: its handle at the stand + the lantern's height
                LanternSrc ys = LanternSource(ChristmasTreeModel.LanternKeys[2]);
                float lh = ys != null ? ys.k.b.size.y : (float)ChristmasTreeModel.LanternH;
                MakeLamp(go.transform, "christmas tree top", V(info.TopStand) + Vector3.up * lh, Vector3.right, 6f, ChristmasTreeModel.LanternKeys[2], true);
                n++; lights++;
                lamps = n + " lanterns (" + lights + " with a light" + (ys == null ? "; 'lantern e yellow' NOT FOUND" : "") + ")";
            }
            return info.Report() + "; x " + x.ToString("F1") + ", z " + z.ToString("F1") + ", ground " + gy.ToString("F2") + "; " + lamps
                   + (info.Faults.Count > 0 ? "; FAULTS: " + string.Join(", ", info.Faults.ToArray()) : "");
        }

        private static Vector3 V(V3 p) { return new Vector3((float)p.x, (float)p.y, (float)p.z); }
    }
}
