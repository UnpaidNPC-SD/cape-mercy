using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace LampOilIsland
{
    // Expedition cargo in the wreck's hold: real, pickable game items (food, drink, fuel, medicine crates and barrels)
    // standing on the hold floor. The floor is found with rays from inside the hull (only the hull's own colliders count),
    // a spot is used only if the item's box fits there without touching the hull. Items are spawned like Plugin.SpawnBarrel:
    // sold, registered for saving. Existing items already standing on a spot (a loaded save) are not doubled.
    internal static class WreckCargo
    {
        private static readonly string[] Keys =
        {
            "crate pork", "crate sausages", "crate cheese (good)", "barrel water", "crate grain", "barrel rum", "crate dates (good)",
            "barrel water", "crate of firewood", "crate medicine", "barrel beer", "crate generic goods", "crate lamb (good)",
            "crate coconuts (good)", "barrel wine", "crate tea (good)"
        };

        private static string Key(string name)
        {
            return Regex.Replace(Regex.Replace(name.ToLowerInvariant(), @"^\d+\s+", ""), @"\s*\(\d+\)$", "").Trim();
        }

        // The hold floor stands just above the sea (island-local y 0 = sea level when the island was built), so the cargo is dry.
        private const float FloorY = 0.25f;

        // root: the wreck object (island-local space). A dark plank floor is laid inside the hull, a few warm lights hang under the deck,
        // and the crates stand on the floor where they fit under the deck.
        internal static string Build(Transform root, Transform frame, float x, float z, float headingDeg, int maxItems)
        {
            if (PrefabsDirectory.instance == null || PrefabsDirectory.instance.directory == null) return "cargo: the game's item list is not ready";
            Physics.SyncTransforms();
            float hr = headingDeg * Mathf.Deg2Rad;
            Vector3 fw = new Vector3(Mathf.Sin(hr), 0f, Mathf.Cos(hr)), rt = new Vector3(Mathf.Cos(hr), 0f, -Mathf.Sin(hr));
            Transform shifting = Refs.shiftingWorld;
            GameObject[] dir = PrefabsDirectory.instance.directory;

            Func<Vector3, Vector3, float, float> Cast = (o, d, maxD) =>
            {
                float bd = -1f;
                foreach (RaycastHit h in Physics.RaycastAll(root.TransformPoint(o), root.TransformDirection(d), maxD, 1 << 14, QueryTriggerInteraction.Ignore))
                    if (h.collider.transform.IsChildOf(frame) && (bd < 0f || h.distance < bd)) bd = h.distance;
                return bd;
            };

            // ---- the floor: half widths of the hull at floor height + 0.5 m, from rays inwards from outside
            float hy = FloorY + 0.5f;
            Vector3 c0 = new Vector3(x, hy, z);
            float db = Cast(c0 + fw * 40f, -fw, 80f), ds = Cast(c0 - fw * 40f, fw, 80f);
            if (db < 0f || ds < 0f) return "cargo: hull tips not found at the floor height, no floor";
            float tipB = 40f - db, tipS = ds - 40f;
            const int St = 48;
            var stA = new List<float>(); var stR = new List<float>(); var stL = new List<float>();
            for (int i = 0; i < St; i++)
            {
                float a = Mathf.Lerp(tipS + 1.2f, tipB - 1.2f, i / (float)(St - 1));
                Vector3 c = c0 + fw * a;
                float dr = Cast(c + rt * 20f, -rt, 40f), dl = Cast(c - rt * 20f, rt, 40f);
                if (dr < 0f || dl < 0f) continue;
                stA.Add(a); stR.Add(Mathf.Max(0f, 20f - dr - 0.45f)); stL.Add(Mathf.Max(0f, 20f - dl - 0.45f));
            }
            if (stA.Count < 4) return "cargo: hull outline not found at the floor height, no floor";
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i < stA.Count; i++)
            {
                Vector3 c = new Vector3(x, FloorY, z) + fw * stA[i];
                verts.Add(c - rt * stL[i]); verts.Add(c + rt * stR[i]);
                uvs.Add(new Vector2(0f, stA[i] / 1.5f)); uvs.Add(new Vector2(1f, stA[i] / 1.5f));
            }
            for (int i = 0; i < stA.Count - 1; i++)
            {
                int l0 = 2 * i, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                // facing up whatever the heading: pick the winding by the normal
                Vector3 nrm = Vector3.Cross(verts[l1] - verts[l0], verts[r0] - verts[l0]);
                if (nrm.y >= 0f) { tris.Add(l0); tris.Add(l1); tris.Add(r0); tris.Add(r0); tris.Add(l1); tris.Add(r1); }
                else { tris.Add(l0); tris.Add(r0); tris.Add(l1); tris.Add(r0); tris.Add(r1); tris.Add(l1); }
            }
            var fm = new Mesh { name = "wreck hold floor" };
            fm.SetVertices(verts); fm.SetUVs(0, uvs); fm.SetTriangles(tris, 0);
            fm.RecalculateNormals(); fm.RecalculateBounds();
            var fgo = new GameObject("wreck hold floor");
            fgo.layer = 14;
            fgo.transform.SetParent(root, false);
            fgo.AddComponent<MeshFilter>().sharedMesh = fm;
            var fmat = new Material(Shader.Find("Standard")) { name = "wreck hold floor" };
            fmat.color = new Color(0.16f, 0.12f, 0.09f, 1f);
            if (fmat.HasProperty("_Glossiness")) fmat.SetFloat("_Glossiness", 0.05f);
            fgo.AddComponent<MeshRenderer>().sharedMaterial = fmat;
            fgo.AddComponent<MeshCollider>().sharedMesh = fm;

            // ---- warm lights along the hold, under the deck
            int nLight = 0;
            for (int k = 0; k < 4; k++)
            {
                float a = Mathf.Lerp(tipS + 6f, tipB - 6f, k / 3f);
                var lg = new GameObject("wreck hold light " + k);
                lg.transform.SetParent(root, false);
                lg.transform.localPosition = new Vector3(x, FloorY + 1.0f, z) + fw * a;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point; l.range = 9f; l.intensity = 1.1f; l.color = new Color(1f, 0.78f, 0.5f);
                l.shadows = LightShadows.None;
                nLight++;
            }

            // ---- the cargo
            var placed = new List<Bounds>();
            int n = 0, outside = 0, noRoof = 0, blocked = 0, missing = 0, low = 0;
            string names = "";
            for (int ia = -9; ia <= 9 && n < maxItems; ia++)
                for (int ic = -2; ic <= 2 && n < maxItems; ic++)
                {
                    float a = ia * 1.5f + 0.4f, cr = ic * 1.2f;
                    int si = 0;
                    for (int q = 1; q < stA.Count; q++) if (Mathf.Abs(stA[q] - a) < Mathf.Abs(stA[si] - a)) si = q;
                    if (Mathf.Abs(stA[si] - a) > 2f || cr > stR[si] - 0.7f || -cr > stL[si] - 0.7f) { outside++; continue; }
                    Vector3 p = new Vector3(x, FloorY, z) + fw * a + rt * cr;
                    float up = Cast(p + Vector3.up * 0.05f, Vector3.up, 3.5f);
                    if (up < 0f) { noRoof++; continue; }

                    string key = Keys[n % Keys.Length];
                    GameObject src = null;
                    foreach (GameObject g in dir) if (g != null && Key(g.name) == key) { src = g; break; }
                    if (src == null) { missing++; continue; }

                    Vector3 wp = root.TransformPoint(p + Vector3.up * 0.05f);
                    float yaw = headingDeg + ((ia + ic) % 2 == 0 ? 0f : 90f);
                    GameObject go = UnityEngine.Object.Instantiate(src, wp, Quaternion.Euler(0f, yaw, 0f));
                    go.name = src.name;
                    Bounds wb = WorldBounds(go);
                    go.transform.position += Vector3.up * (root.TransformPoint(p).y + 0.02f - wb.min.y);
                    wb = WorldBounds(go);
                    Physics.SyncTransforms();

                    bool bad = wb.size.y + 0.12f > up;     // must fit under the deck
                    if (bad) low++;
                    if (!bad)
                        foreach (Collider c in Physics.OverlapBox(wb.center + Vector3.up * 0.06f, wb.extents * 0.92f - new Vector3(0f, 0.06f, 0f), Quaternion.identity, 1 << 14, QueryTriggerInteraction.Ignore))
                            if (c.transform.IsChildOf(frame)) { bad = true; blocked++; break; }
                    if (!bad) foreach (Bounds qb in placed) if (qb.Intersects(wb)) { bad = true; blocked++; break; }
                    if (!bad)
                        foreach (Collider c in Physics.OverlapBox(wb.center, wb.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        {   // an item of a loaded save already standing here
                            ShipItem other = c.GetComponentInParent<ShipItem>();
                            if (other != null && other.gameObject != go) { bad = true; blocked++; break; }
                        }
                    if (bad) { UnityEngine.Object.Destroy(go); continue; }

                    if (shifting != null) go.transform.SetParent(shifting, true);
                    ShipItem item = go.GetComponent<ShipItem>();
                    if (item != null) item.sold = true;
                    SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
                    if (sp != null) sp.RegisterToSave();
                    placed.Add(wb);
                    names += (names.Length > 0 ? ", " : "") + src.name;
                    n++;
                }
            return "cargo: hold floor " + stA.Count + " stations at y " + FloorY.ToString("F2") + ", " + nLight + " lights, " + n + " items (" + names
                + "); skipped: outside " + outside + ", no roof " + noRoof + ", too low " + low + ", blocked " + blocked + ", model missing " + missing;
        }

        private static Bounds WorldBounds(GameObject go)
        {
            bool first = true; Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}
