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

        // wreck: the wreck object (island-local space of root). waterY: the waterline in that space.
        internal static string Build(Transform root, Transform frame, float x, float z, float waterY, float headingDeg, int maxItems)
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

            var placed = new List<Bounds>();
            int n = 0, tried = 0, noFloor = 0, noRoof = 0, blocked = 0, missing = 0;
            string names = "";
            float rayY = waterY + 0.8f;
            // grid over the middle of the hull: along the ship every 1.5 m, across -2.4 .. 2.4 every 1.2 m
            for (int ia = -9; ia <= 9 && n < maxItems; ia++)
                for (int ic = -2; ic <= 2 && n < maxItems; ic++)
                {
                    Vector3 p = new Vector3(x, rayY, z) + fw * (ia * 1.5f + 0.4f) + rt * (ic * 1.2f);
                    float dFloor = Cast(p, Vector3.down, 4f);
                    if (dFloor < 0f) { noFloor++; continue; }
                    float floorY = p.y - dFloor;
                    // a covered hold: a roof (the deck from below) within 3.5 m above the floor
                    if (Cast(new Vector3(p.x, floorY + 0.1f, p.z), Vector3.up, 3.5f) < 0f) { noRoof++; continue; }

                    string key = Keys[n % Keys.Length];
                    GameObject src = null;
                    foreach (GameObject g in dir) if (g != null && Key(g.name) == key) { src = g; break; }
                    if (src == null) { missing++; continue; }
                    tried++;

                    // the world spot; the hull's list / heading are already in the island-local frame
                    Vector3 wp = root.TransformPoint(new Vector3(p.x, floorY + 0.05f, p.z));
                    float yaw = headingDeg + ((ia + ic) % 2 == 0 ? 0f : 90f);
                    GameObject go = UnityEngine.Object.Instantiate(src, wp, Quaternion.Euler(0f, yaw, 0f));
                    go.name = src.name;
                    Bounds wb = WorldBounds(go);
                    // bottom exactly on the floor
                    float lift = (root.TransformPoint(new Vector3(p.x, floorY, p.z)).y + 0.02f) - wb.min.y;
                    go.transform.position += Vector3.up * lift;
                    wb = WorldBounds(go);
                    Physics.SyncTransforms();

                    bool bad = false;
                    foreach (Collider c in Physics.OverlapBox(wb.center + Vector3.up * 0.06f, wb.extents * 0.92f - new Vector3(0f, 0.06f, 0f), Quaternion.identity, 1 << 14, QueryTriggerInteraction.Ignore))
                        if (c.transform.IsChildOf(frame)) { bad = true; break; }
                    if (!bad) foreach (Bounds q in placed) if (q.Intersects(wb)) { bad = true; break; }
                    if (!bad)
                    {   // an item of a loaded save already standing here
                        foreach (Collider c in Physics.OverlapBox(wb.center, wb.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        {
                            ShipItem other = c.GetComponentInParent<ShipItem>();
                            if (other != null && other.gameObject != go) { bad = true; break; }
                        }
                    }
                    if (bad) { UnityEngine.Object.Destroy(go); blocked++; continue; }

                    if (shifting != null) go.transform.SetParent(shifting, true);
                    ShipItem item = go.GetComponent<ShipItem>();
                    if (item != null) item.sold = true;
                    SaveablePrefab sp = go.GetComponent<SaveablePrefab>();
                    if (sp != null) sp.RegisterToSave();
                    placed.Add(wb);
                    names += (names.Length > 0 ? ", " : "") + src.name;
                    n++;
                }
            return "cargo: " + n + " items in the hold (" + names + "); skipped: no floor " + noFloor + ", no roof " + noRoof + ", blocked " + blocked
                + ", model missing " + missing;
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
