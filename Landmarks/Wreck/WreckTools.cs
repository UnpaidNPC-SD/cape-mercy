using System;
using UnityEngine;

namespace LampOilIsland
{
    // Pickaxes and digging shovels left round the wreck, as if the crew had tried to dig the ship out of the ice
    // (user's wish: these two tools ONLY here). Two digging places, one on each side of the fore half. Looks only.
    internal static class WreckTools
    {
        private enum Pose { Struck, Planted, Lying }

        // station = index into the hull's contact outline (0 stern .. 32 bow), side +1 right / -1 left, out = metres from the hull
        private struct Spot
        {
            public int Station, Side; public float Out, Turn; public Pose Pose; public bool Pick;
            public Spot(int station, int side, float outBy, Pose pose, bool pick, float turn) { Station = station; Side = side; Out = outBy; Pose = pose; Pick = pick; Turn = turn; }
        }

        private static readonly Spot[] Spots =
        {
            new Spot(20, 1, 0.8f, Pose.Struck, true, 12f),
            new Spot(22, 1, 0.9f, Pose.Struck, true, -20f),
            new Spot(23, 1, 1.8f, Pose.Planted, false, 25f),
            new Spot(19, 1, 2.2f, Pose.Lying, false, 70f),
            new Spot(25, -1, 0.8f, Pose.Struck, true, -8f),
            new Spot(27, -1, 1.6f, Pose.Planted, false, -35f),
            new Spot(23, -1, 2.3f, Pose.Lying, true, 130f),
        };

        // centre = the wreck's middle (x, z), along / wRight / wLeft = the measured outline WreckIce used
        internal static string Build(Transform parent, Vector2 centre, float headingDeg, float[] along, float[] wRight, float[] wLeft)
        {
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector3 fwd = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr)), right = new Vector3(Mathf.Cos(hr), 0f, -Mathf.Sin(hr));
            Physics.SyncTransforms();
            int n = 0, missed = 0;
            foreach (Spot s in Spots)
            {
                float w = (s.Side > 0 ? wRight : wLeft)[s.Station];
                if (w <= 0f) w = 3.5f;
                Vector3 outward = right * s.Side;
                Vector3 p = new Vector3(centre.x, 0f, centre.y) + fwd * along[s.Station] + outward * (w + s.Out);
                Vector3 normal;
                if (!Surface(parent, p, out p.y, out normal)) { missed++; continue; }
                Vector3 dir = Quaternion.Euler(0f, s.Turn, 0f) * outward;

                Quaternion rot; Vector3 pos;
                if (s.Pose == Pose.Struck)
                {
                    // the point driven into the ice, the handle up and away from the hull
                    Vector3 handle = (dir * 0.87f + Vector3.up * 0.5f).normalized;
                    Vector3 point = Vector3.ProjectOnPlane(Vector3.down, handle).normalized;
                    rot = Quaternion.LookRotation(Vector3.Cross(point, handle), handle);
                    pos = p + Vector3.down * 0.06f - rot * new Vector3(0.285f, 0.122f, 0f);
                }
                else if (s.Pose == Pose.Planted)
                {
                    rot = Quaternion.LookRotation(dir) * Quaternion.Euler(18f, 0f, 0f);
                    pos = p + Vector3.down * 0.14f;
                }
                else
                {
                    rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.LookRotation(dir) * Quaternion.Euler(-90f, 0f, 0f);
                    float len = (float)(s.Pick ? ToolModels.PickLen : ToolModels.ShovelLen);
                    pos = p + normal * 0.035f - rot * new Vector3(0f, len * 0.5f, 0f);
                }
                TradeHouse.PlaceTool(parent, s.Pick ? "wreck pickaxe" : "wreck shovel", s.Pick ? ToolModels.Pickaxe() : ToolModels.Shovel(), pos, rot);
                n++;
            }
            return "digging tools: " + n + " round the hull" + (missed > 0 ? ", " + missed + " without ice under them" : "");
        }

        // the top of the ice or of the pressure ridge at a point (the wreck's own colliders do not count)
        private static bool Surface(Transform wreck, Vector3 p, out float y, out Vector3 normal)
        {
            float best = float.MaxValue;
            y = 0f; normal = Vector3.up;
            Vector3 o = wreck.TransformPoint(new Vector3(p.x, 60f, p.z));
            foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 120f, 1 << 14, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(wreck) && h.collider.name != "wreck ice pressure ridge") continue;
                if (h.distance >= best) continue;
                best = h.distance;
                y = wreck.InverseTransformPoint(h.point).y;
                normal = wreck.InverseTransformDirection(h.normal);
            }
            return best < float.MaxValue;
        }
    }
}
