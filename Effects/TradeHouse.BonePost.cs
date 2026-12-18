using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The one whale-rib lamp post at the dock (model: Landmarks\BonePostModel.cs): 4 lanterns on ropes. The lamps are the
    // normal MakeLamp lamps (lit by TickLamps), children of the post, so they follow it. Built after the dock (needs the ice edge).
    internal static partial class TradeHouse
    {
        private static readonly float[] BonePostXs = { -127f, -117f, -107f, -97f };
        private const float BonePostFromWater = 3.5f;

        internal static string BuildBonePost(Transform root)
        {
            if (!LampsOn) return "bone post: lamps off";
            string rep = "";
            for (int i = 0; i < BonePostXs.Length; i++) rep += (i > 0 ? "; " : "") + BuildOneBonePost(root, BonePostXs[i], i);
            return rep;
        }

        private static string BuildOneBonePost(Transform root, float BonePostX, int idx)
        {
            float ze = CapeMercyDock.IceEdgeZ(BonePostX);
            if (float.IsNaN(ze)) return "bone post: no ice edge at x " + BonePostX + ", skipped";
            float z = ze - BonePostFromWater;

            Physics.SyncTransforms();
            float gy; RaycastHit h;
            Vector3 from = root.TransformPoint(new Vector3(BonePostX, 80f, z));
            if (Physics.Raycast(from, -root.up, out h, 200f, 1 << 14, QueryTriggerInteraction.Ignore)) gy = root.InverseTransformPoint(h.point).y;
            else { Terrain ter = root.GetComponentInChildren<Terrain>(); gy = GroundAt(ter, root, BonePostX, z); }

            Material bone = Lighthouse.Plain("bone post bone", new Color(0.80f, 0.76f, 0.66f), 0f, 0.2f);
            Material rope = Lighthouse.Plain("bone post rope", new Color(0.74f, 0.66f, 0.50f), 0f, 0.05f);
            BonePostInfo info;
            List<BoatTri> tris = BonePostModel.Build(new BonePostOptions(), out info);

            GameObject go = TriModel(root, "Cape Mercy bone lamp post " + idx, tris, Vector3.zero, Quaternion.identity, k => k == "bone" ? bone : rope, k => 2f, true);
            go.transform.localPosition = new Vector3(BonePostX, gy - 0.3f, z);
            go.transform.localRotation = Quaternion.identity;

            var col = new GameObject("collider");
            col.transform.SetParent(go.transform, false);
            var mesh = new Mesh { name = "bone post collider" };
            var vs = new List<Vector3>(); var ix = new List<int>();
            foreach (BoatTri t in tris)
            {
                if (t.Mat != "bone") continue;
                ix.Add(vs.Count); ix.Add(vs.Count + 1); ix.Add(vs.Count + 2);
                vs.Add(new Vector3((float)t.A.x, (float)t.A.y, (float)t.A.z)); vs.Add(new Vector3((float)t.B.x, (float)t.B.y, (float)t.B.z)); vs.Add(new Vector3((float)t.C.x, (float)t.C.y, (float)t.C.z));
            }
            mesh.SetVertices(vs); mesh.SetTriangles(ix, 0);
            col.AddComponent<MeshCollider>().sharedMesh = mesh;

            int n = 0;
            Vector3 side = new Vector3((float)info.Side.x, 0f, (float)info.Side.z);
            foreach (V3 p in info.LampTop)
            {
                MakeLamp(go.transform, "bone post " + idx, new Vector3((float)p.x, (float)p.y, (float)p.z), side, 9f);
                n++;
            }
            return "bone post: x " + BonePostX.ToString("F0") + ", z " + z.ToString("F1") + " (" + BonePostFromWater.ToString("F1") + " m from the water, ice edge z " + ze.ToString("F1")
                   + "), ground " + gy.ToString("F2") + ", top " + info.TopY.ToString("F1") + " m, lowest lantern top " + info.LowestLampTop.ToString("F1") + " m, " + n + " lamps";
        }
    }
}
