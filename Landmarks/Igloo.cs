using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // A closed decorative igloo at the latest F9 location. The dark entrance is a facade;
    // the roof vent is visual and is also the origin of the shared chimney-smoke effect.
    internal static class Igloo
    {
        private const float OuterRadius = 1.9f;
        private const float Height = 2.1f;
        private const float VentRadius = 0.10f;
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
            Material dark = new Material(ice) { name = "igloo vent and doorway dark" };
            dark.color = new Color(0.055f, 0.075f, 0.09f, 1f);
            var groups = new Mesh[4];
            var verts = new List<Vector3>[4];
            var tris = new List<int>[4];
            for (int i = 0; i < 4; i++) { verts[i] = new List<Vector3>(); tris[i] = new List<int>(); }

            // Eight slightly offset courses of wedge-shaped blocks form the dome.
            const int courses = 8;
            for (int row = 0; row < courses; row++)
            {
                float y0 = Height * row / courses + 0.018f;
                float y1 = Height * (row + 1) / courses - 0.018f;
                float r0 = Radius(y0), r1 = Radius(y1);
                float mid = (r0 + r1) * 0.5f;
                int count = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * mid / 0.52f), 5, 28);
                float step = 2f * Mathf.PI / count;
                float offset = (row % 2) * step * 0.5f;
                for (int k = 0; k < count; k++)
                {
                    float a0 = k * step + offset + 0.012f;
                    float a1 = (k + 1) * step + offset - 0.012f;
                    int shade = Mathf.Abs((row * 17 + k * 13 + (row * k) % 7) % 4);
                    AddBlock(verts[shade], tris[shade], a0, a1, y0, y1, r0, r1, Mathf.Max(0.08f, r0 - 0.30f), Mathf.Max(0.06f, r1 - 0.30f));
                }
            }
            for (int i = 0; i < groups.Length; i++)
            {
                Mesh mesh = new Mesh { name = "igloo ice blocks " + i };
                mesh.SetVertices(verts[i]); mesh.SetTriangles(tris[i], 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                var part = new GameObject("ice blocks " + i);
                part.transform.SetParent(go.transform, false);
                part.layer = 14;
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = i == 0 ? ice : ShadeMaterial(ice, i);
                part.AddComponent<MeshCollider>().sharedMesh = mesh;
            }

            // A shallow arched entry and dark backing make the building visibly closed.
            AddEntrance(go.transform, ice, dark);
            AddVent(go.transform, dark);
            TradeHouse.PlantSnowShovel(go.transform, new Vector3(1.15f, 0f, OuterRadius + 0.35f), 20f);
            try { TradeHouse.ChimneySmoke(go.transform, new Vector3(0f, Height + 0.015f, 0f), 0.45f); }
            catch (Exception e) { Plugin.NoteOnce("Igloo smoke could not be built: " + e.Message); }

            return "igloo: closed ice-block dome at x " + _x.Value.ToString("F1") + ", z " + _z.Value.ToString("F1")
                + " (F9 point), ground " + ground.ToString("F1") + " m, vent smoke enabled";
        }

        private static float Radius(float y)
        {
            float t = Mathf.Clamp01(y / Height);
            return Mathf.Max(VentRadius * 1.35f, OuterRadius * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)));
        }

        private static void AddBlock(List<Vector3> v, List<int> t, float a0, float a1, float y0, float y1, float ro0, float ro1, float ri0, float ri1)
        {
            int n = v.Count;
            v.Add(new Vector3(ro0 * Mathf.Sin(a0), y0, ro0 * Mathf.Cos(a0)));
            v.Add(new Vector3(ro0 * Mathf.Sin(a1), y0, ro0 * Mathf.Cos(a1)));
            v.Add(new Vector3(ro1 * Mathf.Sin(a1), y1, ro1 * Mathf.Cos(a1)));
            v.Add(new Vector3(ro1 * Mathf.Sin(a0), y1, ro1 * Mathf.Cos(a0)));
            v.Add(new Vector3(ri0 * Mathf.Sin(a0), y0, ri0 * Mathf.Cos(a0)));
            v.Add(new Vector3(ri0 * Mathf.Sin(a1), y0, ri0 * Mathf.Cos(a1)));
            v.Add(new Vector3(ri1 * Mathf.Sin(a1), y1, ri1 * Mathf.Cos(a1)));
            v.Add(new Vector3(ri1 * Mathf.Sin(a0), y1, ri1 * Mathf.Cos(a0)));
            Quad(t, n, 0, 1, 2, 3); Quad(t, n, 4, 7, 6, 5);
            Quad(t, n, 0, 3, 7, 4); Quad(t, n, 1, 5, 6, 2);
            Quad(t, n, 0, 4, 5, 1); Quad(t, n, 3, 2, 6, 7);
        }

        private static void Quad(List<int> t, int n, int a, int b, int c, int d)
        {
            t.Add(n + a); t.Add(n + b); t.Add(n + c); t.Add(n + a); t.Add(n + c); t.Add(n + d);
        }

        private static void AddEntrance(Transform parent, Material ice, Material dark)
        {
            var entry = new GameObject("closed arched entrance");
            entry.transform.SetParent(parent, false);
            // The dark arched opening is a flat, non-enterable facade at the dome's north side.
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "dark entrance backing"; panel.transform.SetParent(entry.transform, false);
            panel.layer = 14;
            panel.transform.localPosition = new Vector3(0f, 0.49f, OuterRadius - 0.025f);
            panel.transform.localScale = new Vector3(0.84f, 0.96f, 0.055f);
            panel.GetComponent<Renderer>().sharedMaterial = dark;
            for (int s = -1; s <= 1; s += 2)
            {
                var jamb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                jamb.name = "entry ice jamb"; jamb.transform.SetParent(entry.transform, false);
                jamb.layer = 14;
                jamb.transform.localPosition = new Vector3(s * 0.47f, 0.51f, OuterRadius + 0.015f);
                jamb.transform.localScale = new Vector3(0.22f, 1.08f, 0.28f);
                jamb.GetComponent<Renderer>().sharedMaterial = ice;
                jamb.GetComponent<Collider>().enabled = false;
            }
            var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.name = "entry ice arch"; lintel.transform.SetParent(entry.transform, false);
            lintel.layer = 14;
            lintel.transform.localPosition = new Vector3(0f, 1.08f, OuterRadius + 0.01f);
            lintel.transform.localScale = new Vector3(1.13f, 0.22f, 0.28f);
            lintel.GetComponent<Renderer>().sharedMaterial = ShadeMaterial(ice, 2);
            lintel.GetComponent<Collider>().enabled = false;
        }

        private static void AddVent(Transform parent, Material dark)
        {
            var vent = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            vent.name = "dark roof vent"; vent.transform.SetParent(parent, false);
            vent.transform.localPosition = new Vector3(0f, Height + 0.002f, 0f);
            vent.transform.localScale = new Vector3(VentRadius * 2f, 0.006f, VentRadius * 2f);
            vent.GetComponent<Renderer>().sharedMaterial = dark;
            vent.GetComponent<Collider>().enabled = false;
        }

        private static Material MakeIce()
        {
            Shader s = Shader.Find("Standard");
            var m = new Material(s) { name = "Cape Mercy igloo ice" };
            m.color = new Color(0.63f, 0.72f, 0.79f, 1f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.18f);
            return m;
        }

        private static Material ShadeMaterial(Material source, int shade)
        {
            var m = new Material(source) { name = "igloo ice shade " + shade };
            float k = shade == 1 ? 0.92f : shade == 2 ? 1.04f : 0.97f;
            m.color = source.color * k;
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
