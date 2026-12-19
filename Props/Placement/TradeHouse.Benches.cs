using UnityEngine;

namespace LampOilIsland
{
    // The bench of BenchModel.cs in the world (trading house porch, lighthouse). Solid: seat and back rest have colliders.
    internal static partial class TradeHouse
    {
        // pos = the floor point under the bench's middle, local to parent; yaw = where the sitter looks (0 = +z)
        internal static void PlaceBench(Transform parent, Vector3 pos, float yaw)
        {
            if (_mWall == null) MakeMaterials();
            SmallModelMaterials();
            GameObject go = TriModel(parent, "bench", BenchModel.Build(), pos, Quaternion.Euler(0f, yaw, 0f), SmallMat, SmallTile, true);
            float len = (float)BenchModel.Len, seat = (float)BenchModel.SeatH, top = (float)BenchModel.Height, depth = (float)BenchModel.Depth;
            BenchBox(go.transform, new Vector3(0f, seat * 0.5f, 0.02f), new Vector3(len, seat, depth - 0.08f));
            BenchBox(go.transform, new Vector3(0f, (seat + top) * 0.5f, -0.21f), new Vector3(len, top - seat, 0.10f));
        }

        private static void BenchBox(Transform bench, Vector3 center, Vector3 size)
        {
            var go = new GameObject("collider") { layer = 14 };
            go.transform.SetParent(bench, false);
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
        }
    }
}
