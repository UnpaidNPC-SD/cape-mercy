using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // Places the whale skeleton (WhaleSkeletonModel.cs): the middle of the rib cage at the user's F9 point, lying across
    // the way they looked (bearing 159), so the head points to the west-south-west. Built after the ice.
    internal static class WhaleSkeleton
    {
        private const float X = -193.5f, Z = 163.0f, Yaw = -21f;

        // no rocks in or right round the skeleton
        internal static bool Blocks(float x, float z)
        {
            Vector3 p = Quaternion.Euler(0f, -Yaw, 0f) * new Vector3(x - X, 0f, z - Z);
            return Mathf.Abs(p.x) < 9.5f && Mathf.Abs(p.z) < 4f;
        }

        internal static string Build(Transform root)
        {
            Physics.SyncTransforms();
            Quaternion rot = Quaternion.Euler(0f, Yaw, 0f);
            Terrain ter = root.GetComponentInChildren<Terrain>();
            System.Func<float, float, float> height = (x, z) =>
            {
                RaycastHit h;
                if (Physics.Raycast(root.TransformPoint(new Vector3(x, 80f, z)), -root.up, out h, 200f, 1 << 14, QueryTriggerInteraction.Ignore))
                    return root.InverseTransformPoint(h.point).y;
                return TradeHouse.GroundAt(ter, root, x, z);
            };
            float y0 = height(X, Z), lo = 0f, hi = 0f;
            List<BoatTri> tris = WhaleSkeletonModel.Build((lx, lz) =>
            {
                Vector3 p = rot * new Vector3((float)lx, 0f, (float)lz);
                float d = height(X + p.x, Z + p.z) - y0;
                lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d);
                return d;
            }, 7);

            Material bone = Lighthouse.Plain("whale skeleton bone", new Color(0.80f, 0.76f, 0.66f), 0f, 0.2f);
            GameObject go = TradeHouse.TriModel(root, "Cape Mercy whale skeleton", tris, new Vector3(X, y0, Z), rot, k => bone, k => 2f, true);

            var col = new GameObject("collider");
            col.transform.SetParent(go.transform, false);
            var mesh = new Mesh { name = "whale skeleton collider" };
            var vs = new List<Vector3>(); var ix = new List<int>();
            foreach (BoatTri t in tris)
                foreach (V3 v in new[] { t.A, t.B, t.C })
                {
                    ix.Add(vs.Count);
                    vs.Add(new Vector3((float)v.x, (float)v.y, (float)v.z));
                }
            mesh.SetVertices(vs); mesh.SetTriangles(ix, 0);
            col.AddComponent<MeshCollider>().sharedMesh = mesh;

            return "whale skeleton: x " + X.ToString("F1") + ", z " + Z.ToString("F1") + ", ground " + y0.ToString("F2")
                   + " m (" + lo.ToString("F2") + " .. +" + hi.ToString("F2") + " along it), " + tris.Count + " triangles";
        }
    }
}
