using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The snowman at the user's F9 spot, looking at the bay (docs/snowman.md; model: SnowmanModel.cs). He stands on the snow surface, so he
    // goes up and down with the season's snow; on bare ground only his things lie there. The hat is the user's saved look "Snowman Hat"
    // (a part of the game's modular figure), the nose is the looks of the game's carrot.
    internal static class Snowman
    {
        private const float StandsFrom = 0.10f;   // snow (m) on the spot from which he stands
        private const float MoundR = 0.9f, RimUnder = 0.04f;   // the foot of his mound (SnowmanModel.Mound: 0.10 m under his foot) stays this deep in the snow
        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<float> _x, _z, _bearing;

        private static Transform _figure, _things, _hat, _nose;   // under one holder: that is the land piece which sinks far away
        private static int _seen, _hatTries;
        private static bool _hatDone;
        private static float _hatNext;
        private static string _state;

        internal static void BindConfig(ConfigFile cfg)
        {
            _enabled = cfg.Bind("Snowman", "Enabled", true, "Build the snowman.");
            _x = cfg.Bind("Snowman", "X", -39.56f, "Metres east of the island's centre (3 m west of the user's F9 spot: there the snow melts evenly).");
            _z = cfg.Bind("Snowman", "Z", 50.83f, "Metres north of the island's centre.");
            _bearing = cfg.Bind("Snowman", "Bearing", 340f, "The direction he looks (0 = north). From the spot the bay is in free view at 336..351.");
        }

        internal static bool Blocks(float x, float z)
        {
            if (_enabled == null || !_enabled.Value) return false;
            float dx = x - _x.Value, dz = z - _z.Value;
            return dx * dx + dz * dz < 4f;
        }

        internal static string Build(Transform root)
        {
            _figure = _things = _hat = _nose = null;
            _seen = -1; _hatTries = 0; _hatDone = false; _hatNext = 0f; _state = null;
            if (_enabled == null || !_enabled.Value) return "snowman: off";
            float x = _x.Value, z = _z.Value;
            Terrain ter = root.GetComponentInChildren<Terrain>();
            Physics.SyncTransforms();
            float gy; Vector3 up = Vector3.up; RaycastHit h;
            if (Physics.Raycast(root.TransformPoint(new Vector3(x, 80f, z)), -root.up, out h, 200f, 1 << 14, QueryTriggerInteraction.Ignore))
            {
                gy = root.InverseTransformPoint(h.point).y;
                up = root.InverseTransformDirection(h.normal);
            }
            else gy = TradeHouse.GroundAt(ter, root, x, z);

            var holder = new GameObject("Cape Mercy snowman").transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3(x, gy, z);
            holder.localRotation = Quaternion.Euler(0f, _bearing.Value, 0f);

            float tile;
            Material snow = SnowMaterial(ter, out tile), coal = Lighthouse.Plain("snowman stones", new Color(0.05f, 0.05f, 0.055f), 0f, 0.25f),
                     branch = Lighthouse.Plain("snowman driftwood", new Color(0.42f, 0.35f, 0.27f), 0f, 0.05f);
            Func<string, Material> mat = k => k == "snow" ? snow : k == "coal" ? coal : branch;
            Func<string, float> size = k => k == "snow" ? tile : 1f;
            _figure = TradeHouse.TriModel(holder, "snowman", SnowmanModel.Build(), Vector3.zero, Quaternion.identity, mat, size, true).transform;
            foreach (MeshFilter f in _figure.GetComponentsInChildren<MeshFilter>())
                if (f.name.EndsWith(" snow", StringComparison.Ordinal)) Smooth(f.sharedMesh);
            Quaternion slope = Quaternion.FromToRotation(Vector3.up, Quaternion.Inverse(holder.localRotation) * up);
            _things = TradeHouse.TriModel(holder, "snowman's things", SnowmanModel.Remains(), Vector3.zero, slope, mat, size, true).transform;

            // solid; it reaches down through the snow, which has no collider
            var solid = new GameObject("snowman collider");
            solid.transform.SetParent(_figure, false);
            var cap = solid.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.45f, 0f); cap.height = 2.1f; cap.radius = 0.38f;

            _hat = new GameObject("snowman's hat").transform;
            _hat.SetParent(_figure, false);
            string nose = MakeNose();
            Place();
            return "snowman: x " + x.ToString("F1") + ", z " + z.ToString("F1") + ", ground " + gy.ToString("F2") + " m, looks " + _bearing.Value.ToString("F0") + " deg; nose: " + nose;
        }

        // after SnowSurface.Tick
        internal static void Tick()
        {
            if (_figure == null) return;
            if (!_hatDone && _hatTries < 60 && Time.time >= _hatNext)
            {
                _hatNext = Time.time + 5f;   // the figure it is taken from may load later
                _hatTries++;
                try { _hatDone = MakeHat(); }
                catch (Exception e) { _hatDone = true; Plugin.Note("ERROR: the snowman's hat was not made: " + e); }
                if (!_hatDone && _hatTries == 60) Plugin.Note("WARNING: snowman: no figure found to take the hat from.");
            }
            int v = SnowSurface.On ? SnowSurface.Built : CapeMercySnow.Version;
            if (v == _seen) return;
            _seen = v;
            Place();
        }

        // on the snow, or his things on the bare ground; only the children of the holder move (IslandRange sinks the holder itself)
        private static void Place()
        {
            float over;
            string state;
            if (SnowSurface.On)
            {
                over = SnowSurface.Over(_x.Value, _z.Value);
                state = SnowSurface.Built == 0 ? "waits for the snow surface" : over >= StandsFrom ? "stands" : "melted";
                // at the edge of a melting patch the snow falls away beside him: he sinks in until no part of the mound hangs in the air
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    over = Mathf.Min(over, SnowSurface.Top(_x.Value + MoundR * Mathf.Sin(a), _z.Value + MoundR * Mathf.Cos(a), _x.Value, _z.Value) + 0.10f - RimUnder);
                }
            }
            else
            {
                over = 0f;   // no snow surface: the snow is only painted on the ground
                state = !CapeMercySnow.Active || CapeMercySnow.CoverAt(_x.Value, _z.Value) > 0.5f ? "stands" : "melted";
            }
            bool stands = state == "stands", melted = state == "melted";
            _figure.gameObject.SetActive(stands);
            _things.gameObject.SetActive(melted);
            if (stands) _figure.localPosition = new Vector3(0f, over, 0f);

            Transform at = melted ? _things : _figure;
            _hat.SetParent(at, false);
            _hat.localPosition = melted ? V(SnowmanModel.HatOnGround) : new Vector3(0f, (float)SnowmanModel.HatSeatY, 0f);
            _hat.localRotation = melted ? Quaternion.Euler(0f, 35f, 0f) : Quaternion.Euler(-4f, 0f, 5f);   // pushed back a little, askew
            if (_nose != null)
            {
                Vector3 dir = V(melted ? SnowmanModel.CarrotLies : SnowmanModel.NoseDir);   // the tip points here; in the mesh it is at -z
                _nose.SetParent(at, false);
                _nose.localRotation = Quaternion.LookRotation(-dir, Vector3.up);
                _nose.localPosition = melted ? V(SnowmanModel.CarrotOnGround)
                    : new Vector3(0f, (float)SnowmanModel.NoseY, 0f) + dir * (float)(SnowmanModel.NoseTip - SnowmanModel.CarrotTip * SnowmanModel.NoseScale);
            }
            if (state == _state) return;
            _state = state;
            Plugin.Note("Snowman: " + state + (stands ? ", " + over.ToString("F2") + " m over the ground" : "") + ".");
        }

        private static string MakeNose()
        {
            Mesh mesh; Material[] mats;
            if (!TradeHouse.ItemMesh("carrot", out mesh, out mats)) return "no carrot in the game";
            var go = new GameObject("snowman's nose");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            _nose = go.transform;
            _nose.SetParent(_figure, false);
            float len = mesh.bounds.size.z;
            _nose.localScale = Vector3.one * (float)(SnowmanModel.NoseScale * (SnowmanModel.CarrotTip + SnowmanModel.CarrotTop) / Mathf.Max(0.001f, len));
            return "mesh '" + mesh.name + "', length " + len.ToString("F3");
        }

        // A copy of a game figure that keeps only the hat. Its mesh is not readable, so it stays a skinned mesh on its bones; the whole
        // figure is turned and moved so that the hat stands upright with the brim's middle at the _hat pivot, whatever its pose was.
        private static bool MakeHat()
        {
            GameObject src = NpcLooks.Source();
            if (src == null) return false;
            var asleep = new GameObject("hat body");   // copied under an inactive parent, so no script of the figure ever runs
            asleep.SetActive(false);
            asleep.transform.SetParent(_hat, false);
            GameObject body = UnityEngine.Object.Instantiate(src, asleep.transform);
            body.name = "cape mercy snowman hat";
            Transform b = body.transform;
            b.localPosition = Vector3.zero; b.localRotation = Quaternion.identity; b.localScale = Vector3.one;
            foreach (MonoBehaviour mb in body.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
            {
                if (mb == null) continue;
                if (mb is PsychoticLab.CharacterCustomizer) mb.enabled = false; else UnityEngine.Object.DestroyImmediate(mb);
            }
            foreach (Collider c in body.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Rigidbody rb in body.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (AudioSource a in body.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.DestroyImmediate(a);
            foreach (Light l in body.GetComponentsInChildren<Light>(true)) UnityEngine.Object.DestroyImmediate(l);
            foreach (Animator a in body.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(a);
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true)) if (!(r is SkinnedMeshRenderer)) UnityEngine.Object.DestroyImmediate(r);
            body.SetActive(true);
            asleep.SetActive(true);
            string look = NpcLooks.Dress(b, "snowman hat");
            foreach (PsychoticLab.CharacterCustomizer c in body.GetComponentsInChildren<PsychoticLab.CharacterCustomizer>(true)) UnityEngine.Object.DestroyImmediate(c);   // it looks for the parts that are gone

            SkinnedMeshRenderer hat = body.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault();
            if (hat == null) { UnityEngine.Object.Destroy(asleep); Plugin.Note("WARNING: snowman: the figure has no such hat (" + look + ")."); return true; }
            hat.updateWhenOffscreen = true;   // its stored bounds belong to a standing figure
            Mesh mesh = hat.sharedMesh;
            Bounds mb0 = mesh.bounds;
            Transform[] bones = hat.bones;
            int head = Array.FindIndex(bones, t => t != null && t.name == "Head");
            Matrix4x4[] bind = mesh.bindposes;
            bool byBone = head >= 0 && bind != null && head < bind.Length;
            Matrix4x4 m = b.worldToLocalMatrix * (byBone ? bones[head].localToWorldMatrix * bind[head] : hat.transform.localToWorldMatrix);   // mesh -> body
            // in the mesh the hat is upright, its front at +z, 0.537 m wide on a man; the brim's middle is 13% up
            float scale = 0.537f * (float)SnowmanModel.HatScale / Mathf.Max(0.001f, mb0.size.x * m.lossyScale.x);
            Quaternion turn = Quaternion.Inverse(m.rotation);
            Vector3 seat = m.MultiplyPoint3x4(new Vector3(mb0.center.x, mb0.min.y + 0.13f * mb0.size.y, 0f));
            b.localScale = Vector3.one * scale;
            b.localRotation = turn;
            b.localPosition = -(turn * (seat * scale));
            Plugin.Note("Snowman's hat: '" + mesh.name + "', size " + scale.ToString("F2") + (byBone ? "" : " (placed WITHOUT the head bone)") + "; " + look + ".");
            return true;
        }

        // the ground's own snow picture, as RockSnow makes it
        private static Material SnowMaterial(Terrain ter, out float tile)
        {
            TerrainData td = CapeMercySnow.TerrainData != null ? CapeMercySnow.TerrainData : ter != null ? ter.terrainData : null;
            TerrainLayer l = td != null && td.terrainLayers != null && td.terrainLayers.Length > 2 ? td.terrainLayers[2] : null;
            var m = new Material(Shader.Find("Standard")) { name = "cape mercy snowman snow" };
            tile = 2f;
            if (l != null && l.diffuseTexture != null)
            {
                m.mainTexture = l.diffuseTexture;
                tile = Mathf.Max(0.5f, l.tileSize.x);
                if (l.normalMapTexture != null) { m.SetTexture("_BumpMap", l.normalMapTexture); m.EnableKeyword("_NORMALMAP"); }
            }
            else m.color = new Color(0.7f, 0.72f, 0.76f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
            return m;
        }

        // TriModel shades every triangle flat; packed snow is round
        private static void Smooth(Mesh mesh)
        {
            Vector3[] v = mesh.vertices, n = mesh.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Func<Vector3, Vector3Int> key = p => Vector3Int.RoundToInt(p * 5000f);
            for (int i = 0; i < v.Length; i++) { Vector3 s; sum.TryGetValue(key(v[i]), out s); sum[key(v[i])] = s + n[i]; }
            for (int i = 0; i < v.Length; i++) n[i] = sum[key(v[i])].normalized;
            mesh.normals = n;
            mesh.RecalculateTangents();
        }

        private static Vector3 V(V3 p) { return new Vector3((float)p.x, (float)p.y, (float)p.z); }
    }
}
