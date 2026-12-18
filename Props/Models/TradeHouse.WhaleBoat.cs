using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The whaleboat in the game: the triangles of WhaleBoatModel.cs (pure C#, also drawn offline by
    // tools\BuildingCheck "whaleboat" -> rajzok\balnavadasz_csonak.png) turned into one mesh per material.
    // Reusable: WhaleBoat(parent, local position of the keel's lowest point, local rotation, options).
    // Boat frame: x = towards the bow, y = up, z = to port. Looks only (no collider) for now.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgWhaleBoat;
        private static ConfigEntry<float> _cfgWhaleBoatX;
        private static Material _mBoatPaint, _mBoatSheer, _mBoatInside;
        private static ConfigEntry<string> _cfgUpturned;
        private static ConfigEntry<float> _cfgTrestleH;
        private static List<Spot> _upturned = new List<Spot>();

        private static void BindWhaleBoatConfig(ConfigFile cfg)
        {
            _cfgWhaleBoat = cfg.Bind("Boathouse", "WhaleBoat", true, "The whaleboat (8.5 m, built in code) on the boathouse slipway, bow towards the gate.");
            _cfgUpturned = cfg.Bind("Village", "UpturnedBoats", "-177.1,167.9,53; -56.3,170.1,328; -62.5,166.3,328",
                "Whaleboats laid UPSIDE DOWN on two trestles ashore (the user's F9 points): 'x,z,bearing; ...' (island metres; bearing = where the bow points, 0 = north).");
            _cfgTrestleH = cfg.Bind("Village", "UpturnedTrestleHeight", 0.75f, "Height of the trestles under the upturned boats in metres (the stem heads stay ~0.15 m off the ground).");
            _upturned = ParseSpots(_cfgUpturned.Value);
            _cfgWhaleBoatX = cfg.Bind("Boathouse", "WhaleBoatX", 1.0f, "Where the boat's middle stands on the slipway (m along the house, + = towards the gate).");
        }

        internal static GameObject WhaleBoat(Transform parent, Vector3 localPos, Quaternion localRot, BoatOptions o, out int tris)
        {
            if (_mBoatPaint == null)
            {
                _mBoatPaint = Lighthouse.Plain("boat white paint", new Color(0.86f, 0.84f, 0.79f), 0f, 0.3f);
                _mBoatSheer = Lighthouse.Plain("boat sheer strake", new Color(0.17f, 0.23f, 0.25f), 0f, 0.3f);
                _mBoatInside = Lighthouse.Plain("boat inside paint", new Color(0.70f, 0.60f, 0.42f), 0f, 0.2f);
            }
            var root = new GameObject("Cape Mercy whaleboat");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = localRot;

            var byMat = new Dictionary<string, List<BoatTri>>();
            foreach (BoatTri t in WhaleBoatModel.Build(o))
            {
                List<BoatTri> l;
                if (!byMat.TryGetValue(t.Mat, out l)) byMat[t.Mat] = l = new List<BoatTri>();
                l.Add(t);
            }
            tris = 0;
            foreach (var kv in byMat)
            {
                Material mat = BoatMat(kv.Key);
                float tile = kv.Key == "timber" ? 1f : kv.Key == "rope" ? 0.5f : 2f;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                foreach (BoatTri t in kv.Value)
                {
                    Vector3 nn = new Vector3((float)t.N.x, (float)t.N.y, (float)t.N.z);
                    // a box projection: the picture is laid on the plane the face turns to most
                    float ax = Mathf.Abs(nn.x), ay = Mathf.Abs(nn.y), az = Mathf.Abs(nn.z);
                    int i0 = v.Count;
                    foreach (V3 p in new[] { t.A, t.B, t.C })
                    {
                        Vector3 q = new Vector3((float)p.x, (float)p.y, (float)p.z);
                        v.Add(q); n.Add(nn);
                        uv.Add(ay >= ax && ay >= az ? new Vector2(q.x, q.z) / tile : az >= ax ? new Vector2(q.x, q.y) / tile : new Vector2(q.z, q.y) / tile);
                    }
                    // (A, B, C) shows towards Cross(B - A, C - A): the same order MB.Face / Part.DrawOrder give Unity
                    idx.Add(i0); idx.Add(i0 + 1); idx.Add(i0 + 2);
                }
                var mesh = new Mesh { name = "whaleboat " + kv.Key };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0);
                mesh.RecalculateBounds();
                var go = new GameObject("whaleboat " + kv.Key);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                tris += idx.Count / 3;
            }
            return root;
        }

        private static Material BoatMat(string m)
        {
            switch (m)
            {
                case "paint": return _mBoatPaint;
                case "sheer": return _mBoatSheer;
                case "inside": return _mBoatInside;
                case "iron": return _mIron ?? _mTimber;
                case "rope": return _mRope ?? _mTimber;
                default: return _mTimber;
            }
        }

        // Upturned whaleboats (user: "the boats can go to the F9 points, upside down"): keel up, the gunwales resting on two
        // trestles 2.2 m fore and aft of the middle; the loose gear (oars, harpoons, tubs) is taken out. Turned over about its
        // own length (x): boat y -> -y, z -> -z.
        internal static string UpturnedBoats(Terrain ter, Transform island)
        {
            int n = 0;
            const float TX = 2.2f;
            float sheer = (float)WhaleBoatModel.Sheer(WhaleBoatModel.UAt(TX));       // the gunwale's height over the keel there
            foreach (Spot s in _upturned)
            {
                float yaw = s.yaw - 90f;
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                // the ground under both trestles; the boat stays level over the higher one
                float g0 = GroundAt(ter, island, s.x + (rot * new Vector3(-TX, 0f, 0f)).x, s.z + (rot * new Vector3(-TX, 0f, 0f)).z);
                float g1 = GroundAt(ter, island, s.x + (rot * new Vector3(TX, 0f, 0f)).x, s.z + (rot * new Vector3(TX, 0f, 0f)).z);
                float top = Mathf.Max(g0, g1) + _cfgTrestleH.Value;           // the trestles' top = the gunwale
                Begin(island, "Cape Mercy upturned whaleboat " + (n + 1), new Vector3(s.x, 0f, s.z), yaw, false);
                int tris;
                WhaleBoat(_root, new Vector3(0f, top + sheer, 0f), Quaternion.Euler(180f, 0f, 0f),
                          new BoatOptions { Oars = false, SteeringOar = false, Harpoons = false, Tubs = false }, out tris);
                // the trestles: a cross bar under both gunwales, two splayed-looking legs each side down to the ground
                foreach (float tx in new[] { -TX, TX })
                {
                    float g = tx < 0f ? g0 : g1;
                    Box(_mTimber, new Vector3(tx, top - 0.06f, 0f), new Vector3(0.12f, 0.12f, 2.3f), true, 1f);
                    foreach (float lz in new[] { -1.0f, 1.0f })
                        foreach (float lx in new[] { -0.12f, 0.12f })
                        {
                            float h = top - 0.12f - (g - 0.1f);
                            Box(_mTimber, new Vector3(tx + lx, g - 0.1f + h * 0.5f, lz), new Vector3(0.08f, h, 0.08f), true, 1f);
                        }
                }
                // one box so nobody walks through the hull
                Box(null, new Vector3(0f, top + sheer * 0.5f, 0f), new Vector3(7.2f, sheer, 1.7f), true, 1f);
                _b.Flush(_root);
                n++;
            }
            return n + " upturned whaleboat(s) on trestles";
        }

        // the whaleboat on the boathouse slipway (called with the boathouse's root = the house frame, floor y 0)
        private static string BoathouseWhaleBoat()
        {
            if (_cfgWhaleBoat == null || !_cfgWhaleBoat.Value) return "";
            float x = _cfgWhaleBoatX.Value;
            float y = (float)BoathousePlan.SlipTop(x) + 0.01f;
            // the slipway falls towards +x: the bow points down the slope; the steering oar stays out (it would reach the back wall)
            Quaternion rot = Quaternion.Euler(0f, 0f, -(float)BoathousePlan.SlipDeg);
            int tris;
            WhaleBoat(_root, new Vector3(x, y, 0f), rot, new BoatOptions { SteeringOar = false }, out tris);
            return "; whaleboat on the slipway at x " + x.ToString("F1") + " (" + tris + " triangles)";
        }
    }
}
