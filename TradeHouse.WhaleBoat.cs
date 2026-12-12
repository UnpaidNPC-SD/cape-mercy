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

        private static void BindWhaleBoatConfig(ConfigFile cfg)
        {
            _cfgWhaleBoat = cfg.Bind("Boathouse", "WhaleBoat", true, "The whaleboat (8.5 m, built in code) on the boathouse slipway, bow towards the gate.");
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
