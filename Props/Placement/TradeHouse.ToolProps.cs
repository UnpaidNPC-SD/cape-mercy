using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The tools of ToolModels.cs in the world. Snow shovels: woodsheds, boathouse, whale station, dock, igloo.
    // Pickaxes and digging shovels: round the wreck (Landmarks\Wreck\WreckTools.cs) and at the Thing pit (Landmarks\Thing.cs). Looks only, no colliders.
    internal static partial class TradeHouse
    {
        private const float ShovelLean = 13f;
        private const float ShovelFoot = 0.31f;     // the foot's distance from a wall the grip rests on

        internal static void PlaceTool(Transform parent, string name, List<BoatTri> tris, Vector3 localPos, Quaternion localRot)
        {
            if (_mWall == null) MakeMaterials();
            SmallModelMaterials();
            TriModel(parent, name, tris, localPos, localRot, SmallMat, SmallTile, true);
        }

        // a snow shovel leaning on a wall: foot = building-local, yawOut = the way out of the wall (0 = +z, 90 = +x)
        private static void LeanSnowShovel(Vector3 foot, float yawOut)
        {
            PlaceTool(_root, "snow shovel", ToolModels.SnowShovel(), foot, Quaternion.Euler(0f, yawOut, 0f) * Quaternion.Euler(-ShovelLean, 0f, 0f));
        }

        // a snow shovel stuck upright into the snow
        internal static void PlantSnowShovel(Transform parent, Vector3 pos, float yaw)
        {
            PlaceTool(parent, "snow shovel", ToolModels.SnowShovel(), pos + Vector3.down * 0.12f, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(8f, 0f, 5f));
        }

        // two by the crab pot heaps on the dock ice
        private static string DockShovels(Terrain ter, Transform island)
        {
            var spots = new[] { new Vector3(-137.6f, 140.6f, 25f), new Vector3(-105.8f, 140.4f, -40f) };   // x, z, yaw
            foreach (Vector3 s in spots)
                PlantSnowShovel(island, new Vector3(s.x, GroundAt(ter, island, s.x, s.y), s.y), s.z);
            return spots.Length + " snow shovels on the dock";
        }
    }
}
