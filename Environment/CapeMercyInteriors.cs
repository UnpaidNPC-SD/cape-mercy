using System;
using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // Where the rooms of the buildings are (island-local), so the weather effects can tell a room from a porch, steps or eaves:
    // snow and the storm sound are shut out only IN the room (CapeMercySnowfall.Sheltered). Filled by TradeHouse.BuildModel for
    // every rule-based building; the room is the box inside its exterior walls, the area is everything built (room + porch + steps).
    internal static class CapeMercyInteriors
    {
        private sealed class Box
        {
            public double X, Z, FloorY, C, S;
            public bool Mirror, Cold, Mild;
            public double ColdToX = double.MinValue; // the part of the room west of this house-local x is unheated (a store)
            public double IX0, IX1, IZ0, IZ1, IY1;   // the room, house-local (IY1 = top of the walls above the floor)
            public double AX0, AX1, AZ0, AZ1;        // everything built, house-local
        }

        private static readonly Dictionary<string, Box> _boxes = new Dictionary<string, Box>();

        // no fire that warms the whole room: breath shows in there (ColdBreath)
        private static readonly string[] Unheated =
            { "Cape Mercy fish house", "Cape Mercy boathouse", "Cape Mercy whale station" };

        internal static void Register(Model m, bool mirror)
        {
            try
            {
                double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue, top = 0.0;
                int walls = 0;
                foreach (WallSpec w in m.Walls)
                {
                    if (!w.Exterior) continue;
                    walls++;
                    top = Math.Max(top, w.Y1);
                    double h = w.T / 2.0;
                    if (w.Axis == 'x')
                    {
                        minX = Math.Min(minX, w.U0); maxX = Math.Max(maxX, w.U1);
                        minZ = Math.Min(minZ, w.Line - h); maxZ = Math.Max(maxZ, w.Line + h);
                    }
                    else
                    {
                        minZ = Math.Min(minZ, w.U0); maxZ = Math.Max(maxZ, w.U1);
                        minX = Math.Min(minX, w.Line - h); maxX = Math.Max(maxX, w.Line + h);
                    }
                }
                if (walls == 0) return;
                double t = BuildingRules.WallT;
                var b = new Box
                {
                    X = m.X, Z = m.Z, FloorY = m.FloorY, Mirror = mirror,
                    Cold = Array.IndexOf(Unheated, m.Name) >= 0,
                    Mild = m.Name == "Cape Mercy market hall",
                    ColdToX = m.Name == "Cape Mercy trading house" ? TradeHousePlan.PartX : double.MinValue,   // its warehouse
                    C = Math.Cos(m.Yaw * Math.PI / 180.0), S = Math.Sin(m.Yaw * Math.PI / 180.0),
                    IX0 = minX + t, IX1 = maxX - t, IZ0 = minZ + t, IZ1 = maxZ - t, IY1 = top,
                    AX0 = minX, AX1 = maxX, AZ0 = minZ, AZ1 = maxZ
                };
                foreach (Part p in m.Parts)
                    foreach (V3[] f in p.Faces)
                        foreach (V3 q in f)
                        {
                            b.AX0 = Math.Min(b.AX0, q.x); b.AX1 = Math.Max(b.AX1, q.x);
                            b.AZ0 = Math.Min(b.AZ0, q.z); b.AZ1 = Math.Max(b.AZ1, q.z);
                        }
                _boxes[m.Name + "@" + m.X.ToString("F1") + "," + m.Z.ToString("F1")] = b;   // same key: a rebuilt building replaces its old box
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR registering a building room: " + e); }
        }

        // 0 = not at any building, 1 = in a room (inside the exterior walls), 2 = at a building but not in its room
        // (porch, steps, eaves, the wall itself): there the snow stays. p = island-local position.
        internal static int Where(Vector3 p) { bool cold, mild; return Where(p, out cold, out mild); }

        internal static bool InColdRoom(Vector3 p) { bool cold, mild; return Where(p, out cold, out mild) == 1 && cold; }

        // mild = a big hall, heated less than the other houses
        internal static bool InMildRoom(Vector3 p) { bool cold, mild; return Where(p, out cold, out mild) == 1 && mild; }

        private static int Where(Vector3 p, out bool cold, out bool mild)
        {
            cold = mild = false;
            int result = 0;
            foreach (Box b in _boxes.Values)
            {
                double dx = p.x - b.X, dz = p.z - b.Z;
                double lx = dx * b.C - dz * b.S, lz = dx * b.S + dz * b.C;   // house-local (inverse of Model.ToIsland)
                if (b.Mirror) lx = -lx;
                double ly = p.y - b.FloorY;
                if (ly < -1.0 || ly > b.IY1 + 6.0) continue;
                if (lx < b.AX0 - 0.15 || lx > b.AX1 + 0.15 || lz < b.AZ0 - 0.15 || lz > b.AZ1 + 0.15) continue;
                if (lx >= b.IX0 && lx <= b.IX1 && lz >= b.IZ0 && lz <= b.IZ1 && ly > -0.6 && ly < b.IY1 + 3.0) { cold = b.Cold || lx < b.ColdToX; mild = b.Mild; return 1; }
                result = 2;
            }
            return result;
        }
    }
}
