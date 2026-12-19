using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // A minimal, closed decorative igloo: a block dome and a short arched porch with a dark doorway.
    // It cannot be entered. There is no vent model; the shared chimney smoke rises from the crown.
    internal static class Igloo
    {
        private const float OuterRadius = 1.9f;
        private const float Height = 2.1f;
        private const int Courses = 6;
        private const float BlockWidth = 0.65f;
        private const float Groove = 0.04f;       // depth and width of the joints between blocks
        private const float PorchHalfOuter = 0.60f, PorchHalfInner = 0.45f;
        private const float PorchSpring = 0.60f;  // height where the porch arch starts
        private const float PorchBack = 1.20f;    // hidden inside the dome
        private const float PorchFront = OuterRadius + 0.80f;
        private const float DoorZ = PorchFront - 0.25f;
        private const int ArchSteps = 6;
        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<float> _x, _z, _bearing;

        internal static void BindConfig(ConfigFile cfg)
        {
            _enabled = cfg.Bind("Igloo", "Enabled", false, "Build the decorative igloo (off until requested).");
            _x = cfg.Bind("Igloo", "X", -92.6f, "Island-local position from the latest F9 report.");
            _z = cfg.Bind("Igloo", "Z", -366.6f, "Island-local position from the latest F9 report.");
            _bearing = cfg.Bind("Igloo", "Bearing", 0f, "Direction of the entrance (0 = north).");
        }

        internal static bool Blocks(float x, float z)
        {
            if (_enabled == null || !_enabled.Value) return false;
            Vector3 p = Quaternion.Euler(0f, -_bearing.Value, 0f) * new Vector3(x - _x.Value, 0f, z - _z.Value);
            return p.sqrMagnitude < 7f * 7f;
        }

        internal static string Build(Transform island)
        {
            if (_enabled == null || !_enabled.Value) return "igloo: switched off";
            Terrain terrain = island.GetComponentInChildren<Terrain>();
            if (terrain == null) return "igloo: no terrain, skipped";

            float ground = Ground(terrain, island, _x.Value, _z.Value);
            Flatten(terrain, island, _x.Value, _z.Value, ground, 3.9f, 6.5f);

            var go = new GameObject("Cape Mercy igloo");
            go.transform.SetParent(island, false);
            go.transform.localPosition = new Vector3(_x.Value, ground, _z.Value);
            go.transform.localRotation = Quaternion.Euler(0f, _bearing.Value, 0f);

            Material ice = MakeIce();
            Material joint = new Material(ice) { name = "igloo ice joints" };
            joint.color = ice.color * 0.80f;
            Material dark = new Material(ice) { name = "igloo doorway dark" };
            dark.color = new Color(0.055f, 0.075f, 0.09f, 1f);

            var blocks = new Shape();
            var joints = new Shape();
            var door = new Shape();
            BuildDome(blocks, joints);
            BuildPorch(blocks, joints, door);
            AddPart(go.transform, "ice blocks", blocks, ice);
            AddPart(go.transform, "ice joints", joints, joint);
            AddPart(go.transform, "doorway", door, dark);
            AddColliders(go.transform);
            TradeHouse.PlantSnowShovel(go.transform, new Vector3(1.15f, 0f, OuterRadius + 0.35f), 20f);
            try { TradeHouse.ChimneySmoke(go.transform, new Vector3(0f, Height, 0f), 0.45f); }
            catch (Exception e) { Plugin.NoteOnce("Igloo smoke could not be built: " + e.Message); }

            return "igloo: closed ice-block dome at x " + _x.Value.ToString("F1") + ", z " + _z.Value.ToString("F1")
                + " (F9 point), ground " + ground.ToString("F1") + " m, roof smoke enabled";
        }

        // Flat-shaded mesh data: every face has its own corners, so block edges stay crisp.
        private sealed class Shape
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<int> T = new List<int>();

            // Adds a quad facing "outward", whatever order its corners come in.
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(c - a, d - b), outward) < 0f) { Vector3 s = b; b = d; d = s; }
                int n = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                T.Add(n); T.Add(n + 1); T.Add(n + 2); T.Add(n); T.Add(n + 2); T.Add(n + 3);
            }
        }

        private static float Radius(float y)
        {
            float t = Mathf.Clamp01(y / Height);
            return OuterRadius * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
        }

        // Height of the dome ring "row": equal angle steps, so the courses look equally tall.
        private static float CourseY(int row) { return Height * Mathf.Sin(0.5f * Mathf.PI * row / Courses); }

        private static Vector3 Ring(float angle, float radius, float y)
        {
            return new Vector3(radius * Mathf.Sin(angle), y, radius * Mathf.Cos(angle));
        }

        private static void BuildDome(Shape blocks, Shape joints)
        {
            // Closed backing shell just under the block faces: it is what shows in the joints.
            const int segments = 40, rings = Courses * 2;
            for (int j = 0; j < rings; j++)
            {
                float y0 = Height * Mathf.Sin(0.5f * Mathf.PI * j / rings), y1 = Height * Mathf.Sin(0.5f * Mathf.PI * (j + 1) / rings);
                float r0 = Mathf.Max(0f, Radius(y0) - Groove), r1 = Mathf.Max(0f, Radius(y1) - Groove);
                for (int k = 0; k < segments; k++)
                {
                    float a0 = 2f * Mathf.PI * k / segments, a1 = 2f * Mathf.PI * (k + 1) / segments;
                    Vector3 p = Ring(a0, r0, y0), q = Ring(a1, r0, y0), r = Ring(a1, r1, y1), s = Ring(a0, r1, y1);
                    joints.Quad(p, q, r, s, (p + q + r + s) * 0.25f);
                }
            }

            // Block faces; the last course is one cap, drawn separately.
            for (int row = 0; row < Courses - 1; row++)
            {
                float y0 = CourseY(row) + Groove * 0.5f, y1 = CourseY(row + 1) - Groove * 0.5f;
                float r0 = Radius(y0), r1 = Radius(y1);
                int count = Mathf.Max(6, Mathf.RoundToInt(Mathf.PI * (r0 + r1) / BlockWidth));
                float step = 2f * Mathf.PI / count;
                float gap = Groove * 0.5f / ((r0 + r1) * 0.5f);
                for (int k = 0; k < count; k++)
                {
                    float a0 = (k + (row % 2) * 0.5f) * step + gap, a1 = a0 + step - 2f * gap;
                    float am = (a0 + a1) * 0.5f;
                    // Two facets per block keep the outline round.
                    DomeFacet(blocks, a0, am, y0, y1, r0, r1);
                    DomeFacet(blocks, am, a1, y0, y1, r0, r1);
                }
            }
            const int cap = 10;
            float yc = CourseY(Courses - 1) + Groove * 0.5f, rc = Radius(yc);
            var top = new Vector3(0f, Height, 0f);
            for (int k = 0; k < cap; k++)
            {
                Vector3 p = Ring(2f * Mathf.PI * k / cap, rc, yc), q = Ring(2f * Mathf.PI * (k + 1) / cap, rc, yc);
                blocks.Quad(p, q, top, top, p + q + Vector3.up);
            }
        }

        private static void DomeFacet(Shape blocks, float a0, float a1, float y0, float y1, float r0, float r1)
        {
            Vector3 p = Ring(a0, r0, y0), q = Ring(a1, r0, y0), r = Ring(a1, r1, y1), s = Ring(a0, r1, y1);
            blocks.Quad(p, q, r, s, p + q + r + s);
        }

        // Porch cross-section, left foot -> arch -> right foot.
        private static Vector2[] Arch(float half)
        {
            var points = new Vector2[ArchSteps + 3];
            points[0] = new Vector2(-half, 0f);
            for (int i = 0; i <= ArchSteps; i++)
            {
                float a = Mathf.PI * (1f - (float)i / ArchSteps);
                points[i + 1] = new Vector2(half * Mathf.Cos(a), PorchSpring + half * Mathf.Sin(a));
            }
            points[ArchSteps + 2] = new Vector2(half, 0f);
            return points;
        }

        private static Vector3 At(Vector2 p, float z) { return new Vector3(p.x, p.y, z); }

        private static void BuildPorch(Shape blocks, Shape joints, Shape door)
        {
            Vector2[] outer = Arch(PorchHalfOuter), inner = Arch(PorchHalfInner);
            var centre = new Vector2(0f, PorchSpring);
            for (int i = 0; i < outer.Length - 1; i++)
            {
                Vector2 away = (outer[i] + outer[i + 1]) * 0.5f - centre;
                if (away.y < 0f) away.y = 0f;
                Vector3 o = away, forward = Vector3.forward;
                blocks.Quad(At(outer[i], PorchBack), At(outer[i + 1], PorchBack), At(outer[i + 1], PorchFront), At(outer[i], PorchFront), o);
                blocks.Quad(At(inner[i], DoorZ), At(inner[i + 1], DoorZ), At(inner[i + 1], PorchFront), At(inner[i], PorchFront), -o);
                // Front ring: a dark joint behind each wedge-shaped stone.
                joints.Quad(At(inner[i], PorchFront), At(inner[i + 1], PorchFront), At(outer[i + 1], PorchFront), At(outer[i], PorchFront), forward);
                Vector2 mid = (inner[i] + inner[i + 1] + outer[i] + outer[i + 1]) * 0.25f;
                float z = PorchFront + Groove;
                blocks.Quad(At(Vector2.Lerp(inner[i], mid, 0.08f), z), At(Vector2.Lerp(inner[i + 1], mid, 0.08f), z),
                    At(Vector2.Lerp(outer[i + 1], mid, 0.08f), z), At(Vector2.Lerp(outer[i], mid, 0.08f), z), forward);
                door.Quad(At(centre, DoorZ), At(inner[i], DoorZ), At(inner[i + 1], DoorZ), At(centre, DoorZ), forward);
            }
            door.Quad(At(centre, DoorZ), At(inner[inner.Length - 1], DoorZ), At(inner[0], DoorZ), At(centre, DoorZ), Vector3.forward);
        }

        private static void AddPart(Transform parent, string name, Shape shape, Material material)
        {
            var mesh = new Mesh { name = "igloo " + name };
            mesh.SetVertices(shape.V); mesh.SetTriangles(shape.T, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.layer = 14;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        // Two simple convex hulls, separate from the visible mesh: the dome and the porch.
        private static void AddColliders(Transform parent)
        {
            var dome = new Shape();
            const int segments = 16, rings = 5;
            for (int j = 0; j < rings; j++)
            {
                float y0 = Height * Mathf.Sin(0.5f * Mathf.PI * j / rings), y1 = Height * Mathf.Sin(0.5f * Mathf.PI * (j + 1) / rings);
                for (int k = 0; k < segments; k++)
                {
                    float a0 = 2f * Mathf.PI * k / segments, a1 = 2f * Mathf.PI * (k + 1) / segments;
                    Vector3 p = Ring(a0, Radius(y0), y0), q = Ring(a1, Radius(y0), y0), r = Ring(a1, Radius(y1), y1), s = Ring(a0, Radius(y1), y1);
                    dome.Quad(p, q, r, s, p + q + r + s);
                }
            }
            var porch = new Shape();
            Vector2[] outer = Arch(PorchHalfOuter);
            float front = PorchFront + Groove;
            for (int i = 0; i < outer.Length - 1; i++)
            {
                Vector2 away = (outer[i] + outer[i + 1]) * 0.5f - new Vector2(0f, PorchSpring);
                porch.Quad(At(outer[i], PorchBack), At(outer[i + 1], PorchBack), At(outer[i + 1], front), At(outer[i], front), away);
            }
            AddHull(parent, "dome collider", dome);
            AddHull(parent, "porch collider", porch);
        }

        private static void AddHull(Transform parent, string name, Shape shape)
        {
            var mesh = new Mesh { name = "igloo " + name };
            mesh.SetVertices(shape.V); mesh.SetTriangles(shape.T, 0);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = 14;
            var hull = go.AddComponent<MeshCollider>();
            hull.sharedMesh = mesh;
            hull.convex = true;
        }

        private static Material MakeIce()
        {
            Shader s = Shader.Find("Standard");
            var m = new Material(s) { name = "Cape Mercy igloo ice" };
            m.color = new Color(0.63f, 0.72f, 0.79f, 1f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.18f);
            return m;
        }

        private static float Ground(Terrain t, Transform island, float x, float z)
        {
            Vector3 p = island.TransformPoint(new Vector3(x, 0f, z));
            return t.SampleHeight(p) + t.transform.position.y - island.position.y;
        }

        private static void Flatten(Terrain t, Transform island, float x, float z, float localY, float inner, float outer)
        {
            TerrainData d = t.terrainData;
            Vector3 centre = t.transform.InverseTransformPoint(island.TransformPoint(new Vector3(x, 0f, z)));
            int res = d.heightmapResolution;
            float metresPerX = d.size.x / (res - 1), metresPerZ = d.size.z / (res - 1);
            int ix = Mathf.Clamp(Mathf.RoundToInt(centre.x / metresPerX), 1, res - 2);
            int iz = Mathf.Clamp(Mathf.RoundToInt(centre.z / metresPerZ), 1, res - 2);
            int rx = Mathf.CeilToInt(outer / metresPerX), rz = Mathf.CeilToInt(outer / metresPerZ);
            int x0 = Mathf.Max(0, ix - rx), z0 = Mathf.Max(0, iz - rz);
            int w = Mathf.Min(res - x0, ix + rx + 1 - x0), h = Mathf.Min(res - z0, iz + rz + 1 - z0);
            float[,] heights = d.GetHeights(x0, z0, w, h);
            float target = (island.position.y + localY - t.transform.position.y) / d.size.y;
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            {
                float dx = (x0 + i - ix) * metresPerX, dz = (z0 + j - iz) * metresPerZ;
                float r = Mathf.Sqrt(dx * dx + dz * dz);
                float blend = 1f - Mathf.SmoothStep(inner, outer, r);
                heights[j, i] = Mathf.Lerp(heights[j, i], target, blend);
            }
            d.SetHeights(x0, z0, heights);
        }
    }
}
