using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The game side of the rule-based houses: a Model (BuildingModel.cs) becomes meshes (one per material, like the other
    // houses), one collider mesh (layer 14) and lights; then the building validator runs on it with the real terrain,
    // writes BepInEx\CapeMercy_building_check.txt and (optionally) puts red markers at the faults.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgCheckOn, _cfgMarkers;
        private static bool _checkFileStarted;

        private static void BindValidatorConfig(ConfigFile cfg)
        {
            _cfgCheckOn = cfg.Bind("Validator", "Enabled", true, "Check the rule-based houses after they are built: the faults go to BepInEx\\CapeMercy_building_check.txt "
                                   + "(thresholds: BuildingRules.cs in the source).");
            _cfgMarkers = cfg.Bind("Validator", "ShowMarkers", true, "Put a red ball at every fault the validator finds (only there are faults).");
        }

        // island-local ground height (terrain) at island-local (x, z)
        private static Func<double, double, double> GroundSampler(Terrain ter, Transform island)
        {
            if (ter == null) return (x, z) => 0.0;
            return (x, z) =>
            {
                Vector3 wp = island.TransformPoint(new Vector3((float)x, 0f, (float)z));
                return ter.SampleHeight(wp) + ter.transform.position.y - island.position.y;
            };
        }

        private static Material _mBone;

        private static Material ModelMat(string mat)
        {
            switch (mat)
            {
                case "stone": return _mStone;
                case "floor": return FloorsLikeDeck && _mDeck != null ? _mDeck : _mFloor;
                case "deck": return _mDeck ?? _mFloor;
                case "wall": return _mWall;
                case "timber": return _mTimber;
                case "roof": return _mRoof;
                case "trim": return _mTrim;
                case "glass": return _mGlass;
                case "dark": return LitPane();   // the rooms you cannot enter: a softly lit pane
                case "iron": return _mIron;
                case "pile": return _mPile ?? _mTimber;
                case "bone": return _mBone ?? (_mBone = Lighthouse.Plain("whale bone", new Color(0.78f, 0.74f, 0.64f), 0f, 0.2f));
                default: return _mTimber;
            }
        }

        private static float ModelTile(string mat)
        {
            return mat == "stone" ? 2.4f : mat == "wall" || mat == "roof" ? 2f : mat == "deck" || (mat == "floor" && FloorsLikeDeck && _mDeck != null) ? DeckTile : 1f;
        }

        private static Vector3 U(V3 p) { return new Vector3((float)p.x, (float)p.y, (float)p.z); }

        // the parts -> meshes under _root (Begin() first), one collider mesh, the lights; returns the triangle count
        private static int BuildModel(Model m)
        {
            foreach (Part p in m.Parts)
            {
                Material mat = ModelMat(p.Mat);
                MB mb = _b.Get(mat);
                float tile = ModelTile(p.Mat);
                for (int f = 0; f < p.Faces.Count; f++) mb.Poly(p.Faces[f], U(p.FaceN[f]), tile, p.Mat == "roof");
            }
            int tris = _b.Flush(_root);

            // one collider mesh for every solid part and the walking slopes over the steps
            var cv = new List<Vector3>();
            var ct = new List<int>();
            var solids = new List<Part>();
            foreach (Part p in m.Parts) if (p.Solid) solids.Add(p);
            solids.AddRange(m.Ramps);
            foreach (Part p in solids)
                foreach (V3[] f in p.Faces)
                {
                    int i0 = cv.Count;
                    foreach (V3 q in Part.DrawOrder(f)) cv.Add(U(q));   // same side as the drawn faces
                    for (int k = 1; k + 1 < f.Length; k++) { ct.Add(i0); ct.Add(i0 + k); ct.Add(i0 + k + 1); }
                }
            var cm = new Mesh { name = m.Name + " collider" };
            if (cv.Count > 65000) cm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            cm.SetVertices(cv); cm.SetTriangles(ct, 0);
            cm.RecalculateBounds();
            var cgo = new GameObject("collider");
            cgo.layer = 14;
            cgo.transform.SetParent(_cols, false);
            cgo.AddComponent<MeshCollider>().sharedMesh = cm;

            AddWindowGlows(m);
            foreach (SmokeSpec sm in m.Smokes) ChimneySmoke(_root, U(sm.P), (float)sm.Size);

            foreach (LightSpec ls in m.Lights)
            {
                var lg = new GameObject("lamp " + ls.Name);
                lg.transform.SetParent(_root, false);
                lg.transform.localPosition = U(ls.P);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.74f, 0.45f);
                l.range = (float)ls.Range;
                l.intensity = 0.9f;
                l.shadows = LightShadows.None;
            }
            return tris;
        }

        // runs the validator, appends to the check file, puts markers; returns a one-line summary for the report
        private static string CheckModel(Model m, Transform island)
        {
            if (_cfgCheckOn != null && !_cfgCheckOn.Value) return "validator: off";
            List<BuildingIssue> issues;
            try { issues = BuildingCheck.Run(m); }
            catch (Exception e) { return "validator FAILED: " + e.Message; }
            string rep = BuildingCheck.Report(m, issues);
            string file = "";
            try
            {
                file = Path.Combine(BepInEx.Paths.BepInExRootPath, "CapeMercy_building_check.txt");
                if (!_checkFileStarted)
                {
                    File.WriteAllText(file, "Cape Mercy building check, " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n(thresholds: BuildingRules.cs)\r\n\r\n");
                    _checkFileStarted = true;
                }
                File.AppendAllText(file, rep.Replace("\n", "\r\n") + "\r\n");
            }
            catch (Exception e) { file = "not written: " + e.Message; }

            if (issues.Count > 0 && (_cfgMarkers == null || _cfgMarkers.Value))
            {
                Material red = Lighthouse.Plain("validator marker", new Color(0.9f, 0.05f, 0.05f), 0f, 0.2f);
                red.EnableKeyword("_EMISSION");
                red.SetColor("_EmissionColor", new Color(0.8f, 0f, 0f));
                foreach (BuildingIssue i in issues)
                {
                    GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    UnityEngine.Object.Destroy(s.GetComponent<Collider>());
                    s.name = "fault: " + i.Type + " " + i.Part;
                    s.transform.SetParent(island, false);
                    s.transform.localPosition = U(i.Island);
                    s.transform.localScale = Vector3.one * 0.25f;
                    s.GetComponent<Renderer>().sharedMaterial = red;
                }
            }
            return "validator: " + (issues.Count == 0 ? "NO FAULTS" : issues.Count + " FAULT(S), see " + file);
        }
    }
}
