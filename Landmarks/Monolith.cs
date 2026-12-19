using System;
using System.Collections;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Networking;

namespace LampOilIsland
{
    // Easter egg: a plain black slab standing on the open ice, with a slow hum that fades in as the player comes close.
    // Own design (proportions 1 : 4 : 9 = thickness : width : height). Notes: docs/monolith.md.
    internal static class Monolith
    {
        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<float> _x, _z, _bearing, _width, _height, _thick, _sink, _range, _volume;

        private static Transform _root;
        private static AudioSource _src;
        private static AudioClip _clip;
        private static bool _loading;
        private static string _soundState = "not started";
        private static Vector3 _centre;     // island-local centre of the slab, for the distance test

        /// <summary>Island-local spot of the slab (config values); false when the monolith is switched off. The aurora trigger uses it.</summary>
        internal static bool TryGetSpot(out float x, out float z)
        {
            x = _x != null ? _x.Value : 0f; z = _z != null ? _z.Value : 0f;
            return _enabled != null && _enabled.Value;
        }

        internal static void BindConfig(ConfigFile cfg)
        {
            _enabled = cfg.Bind("Monolith", "Enabled", true, "Build the monolith easter egg.");
            _x = cfg.Bind("Monolith", "X", -981.8f, "Island-local position (F9 report).");
            _z = cfg.Bind("Monolith", "Z", 98.0f, "Island-local position (F9 report).");
            _bearing = cfg.Bind("Monolith", "Bearing", 248f, "Direction one wide face looks (0 = north); the other face looks the opposite way.");
            _width = cfg.Bind("Monolith", "Width", 2.2f, "Slab width in metres (proportions 1 : 4 : 9).");
            _height = cfg.Bind("Monolith", "Height", 4.9f, "Slab height in metres.");
            _thick = cfg.Bind("Monolith", "Thick", 0.54f, "Slab thickness in metres.");
            _sink = cfg.Bind("Monolith", "SinkM", 0.4f, "How deep the foot sits in the ice.");
            _range = cfg.Bind("Monolith", "SoundRange", 65f, "The hum is silent beyond this many metres (full volume within 8 m).");
            _volume = cfg.Bind("Monolith", "SoundVolume", 0.8f, "Hum volume (0..1).");
        }

        // after the ice is built: the slab stands on the ice top (layer-14 raycast)
        internal static string Build(Transform island)
        {
            if (_enabled == null || !_enabled.Value) return "monolith: switched off";
            _root = island;

            float ice = IceTop(_x.Value, _z.Value);
            float w = _width.Value, h = _height.Value, t = _thick.Value, sink = _sink.Value;

            SnowGlobeSpots.Set("monolith", island, new Vector3(_x.Value, ice, _z.Value)
                + Quaternion.Euler(0f, _bearing.Value, 0f) * new Vector3(0f, 0f, t * 0.5f + 0.45f), _bearing.Value);   // at its foot
            var go = new GameObject("Cape Mercy monolith");
            go.transform.SetParent(island, false);
            go.transform.localPosition = new Vector3(_x.Value, ice - sink, _z.Value);
            go.transform.localRotation = Quaternion.Euler(0f, _bearing.Value, 0f);
            go.layer = 14;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = Slab(w, h + sink, t);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Lighthouse.Plain("monolith", new Color(0.012f, 0.012f, 0.014f), 0f, 0.2f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, (h + sink) * 0.5f, 0f);
            col.size = new Vector3(w, h + sink, t);

            _centre = new Vector3(_x.Value, ice - sink + (h + sink) * 0.5f, _z.Value);
            var sg = new GameObject("monolith hum");
            sg.transform.SetParent(go.transform, false);
            sg.transform.localPosition = new Vector3(0f, (h + sink) * 0.5f, 0f);
            _src = sg.AddComponent<AudioSource>();
            _src.loop = true; _src.playOnAwake = false; _src.volume = 0f;
            _src.spatialBlend = 1f; _src.rolloffMode = AudioRolloffMode.Linear;
            _src.minDistance = 8f; _src.maxDistance = Mathf.Max(20f, _range.Value); _src.dopplerLevel = 0f;

            if (Plugin.Instance != null && !_loading) { _loading = true; Plugin.Instance.StartCoroutine(LoadSound()); }

            return string.Format("monolith: at x {0:F1}, z {1:F1}, ice top {2:F2} m, {3:F2} x {4:F2} x {5:F2} m (foot {6:F2} m in the ice), wide face looks {7:F0} deg; 12 triangles; hum: loading",
                _x.Value, _z.Value, ice, w, h, t, sink, _bearing.Value);
        }

        // plays the loop only while the camera is within the range + a little (saves CPU, no sound at the far side of the island)
        internal static void Tick()
        {
            if (_src == null || _clip == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            float d = Vector3.Distance(cam.transform.position, _src.transform.position);
            float range = Mathf.Max(20f, _range.Value);
            if (d < range + 10f)
            {
                _src.volume = _volume.Value;
                if (!_src.isPlaying) _src.Play();
            }
            else if (_src.isPlaying) { _src.Stop(); _src.volume = 0f; }
        }

        private static IEnumerator LoadSound()
        {
            string path = Path.Combine(Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(Monolith).Assembly.Location), "CapeMercy"), "sfx"), Path.Combine("EasterEggs", "Monolith.ogg"));
            if (!File.Exists(path)) { _soundState = "file missing"; Plugin.Note("monolith hum: file missing: " + path); yield break; }
            using (UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS))
            {
                yield return req.SendWebRequest();
                if (!string.IsNullOrEmpty(req.error)) { _soundState = "error"; Plugin.Note("monolith hum not loaded: " + req.error); yield break; }
                AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null || clip.length < 0.1f) { _soundState = "empty"; Plugin.Note("monolith hum empty"); yield break; }
                clip.name = "monolith";
                _clip = clip; _src.clip = clip;
                _soundState = "loaded";
                Plugin.Note(string.Format("monolith hum loaded: {0:F1} s, looping, audible within {1:F0} m", clip.length, _range.Value));
            }
        }

        // the ice top (or anything on the island layer) at an island-local point
        private static float IceTop(float x, float z)
        {
            Vector3 o = _root.TransformPoint(new Vector3(x, 60f, z));
            float best = float.MaxValue, y = 1.0f;
            foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 120f, 1 << 14, QueryTriggerInteraction.Ignore))
                if (h.distance < best) { best = h.distance; y = _root.InverseTransformPoint(h.point).y; }
            return y;
        }

        // one box, 6 flat quads = 12 triangles, origin at the foot centre; the +z face looks along the object's forward axis
        private static Mesh Slab(float w, float h, float t)
        {
            float x = w * 0.5f, z = t * 0.5f;
            Vector3[] c = {
                new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(x, h, -z), new Vector3(-x, h, -z),
                new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, h, z), new Vector3(-x, h, z) };
            int[][] faces = { new[] { 4, 5, 6, 7 }, new[] { 1, 0, 3, 2 }, new[] { 0, 4, 7, 3 }, new[] { 5, 1, 2, 6 }, new[] { 3, 7, 6, 2 }, new[] { 0, 1, 5, 4 } };
            var v = new System.Collections.Generic.List<Vector3>();
            var tri = new System.Collections.Generic.List<int>();
            foreach (int[] f in faces)
            {
                int b = v.Count;
                foreach (int i in f) v.Add(c[i]);
                tri.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });   // every quad is listed clockwise seen from outside
            }
            var m = new Mesh { name = "monolith slab" };
            m.SetVertices(v); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
