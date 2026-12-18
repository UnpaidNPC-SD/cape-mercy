using System.Text;
using UnityEngine;

namespace LampOilIsland
{
    // DIAGNOSTIC (temporary): the inner ice top turns black after the game saves. Once a second this compares a fingerprint of
    // every ice-top chunk (shader, textures, keywords, renderer state) and logs the full detail whenever it changes, so the
    // save moment shows up in the log without hooking the game's save code. F11 dumps the state on demand.
    internal static class IceTopProbe
    {
        private static float _next;
        private static int _mode;
        private static string _last = "";
        private static GameObject _root;

        internal static void Tick()
        {
            bool key = Input.GetKeyDown(KeyCode.F11);
            if (key)
            {
                // EXPERIMENT: F11 cycles the ice top material (Standard baked / the old terrain-shader ways)
                _mode = (_mode + 1) % IslandIce.TopModeNames.Length;
                try { Plugin.Note("IceTopProbe mode switch: " + IslandIce.ApplyTopMode(_mode)); }
                catch (System.Exception e) { Plugin.Note("IceTopProbe mode " + _mode + " failed: " + e); }
            }
            if (!key && Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                if (_root == null) _root = GameObject.Find("Cape Mercy ice (uszo)");
                if (_root == null) return;
                string agg = Aggregate(out MeshRenderer near);
                string detail = near != null ? Detail(near) : "no chunk";
                string fp = agg + "|" + detail;
                if (key || fp != _last)
                {
                    Plugin.Note("IceTopProbe t=" + Time.realtimeSinceStartup.ToString("F0") + (key ? " (F11)" : " (changed)") + ": " + agg + " || nearest chunk: " + detail);
                    _last = fp;
                }
            }
            catch (System.Exception e) { Plugin.NoteOnce("IceTopProbe error: " + e.Message); }
        }

        // counts over all top chunks
        private static string Aggregate(out MeshRenderer nearest)
        {
            nearest = null;
            Vector3 p = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            float best = float.MaxValue;
            int n = 0, noMat = 0, noShader = 0, noCtl = 0, noSplat = 0, off = 0, noMesh = 0;
            string shader = "";
            foreach (MeshRenderer mr in _root.GetComponentsInChildren<MeshRenderer>(true))
            {
                n++;
                if (!mr.enabled || !mr.gameObject.activeInHierarchy) off++;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) noMesh++;
                Material m = mr.sharedMaterials.Length > 0 ? mr.sharedMaterials[0] : null;
                if (m == null) { noMat++; continue; }
                if (m.shader == null) { noShader++; continue; }
                shader = m.shader.name;
                if (m.HasProperty("_Control") && m.GetTexture("_Control") == null) noCtl++;
                if (m.HasProperty("_Splat0") && m.GetTexture("_Splat0") == null) noSplat++;
                float d = (mr.bounds.center - p).sqrMagnitude;
                if (d < best) { best = d; nearest = mr; }
            }
            return "chunks " + n + ", disabled " + off + ", no mesh " + noMesh + ", no material " + noMat + ", no shader " + noShader
                 + ", no _Control " + noCtl + ", no _Splat0 " + noSplat + ", shader '" + shader + "'";
        }

        // everything we can read from one chunk's top material
        private static string Detail(MeshRenderer mr)
        {
            var sb = new StringBuilder();
            sb.Append(mr.name).Append(": layer ").Append(mr.gameObject.layer).Append(", enabled ").Append(mr.enabled)
              .Append(", materials ").Append(mr.sharedMaterials.Length);
            Material m = mr.sharedMaterials[0];
            if (m == null) return sb.Append(", material null").ToString();
            sb.Append(", mat '").Append(m.name).Append("', shader '").Append(m.shader != null ? m.shader.name : "null")
              .Append("', renderQueue ").Append(m.renderQueue).Append(", keywords [").Append(string.Join(" ", m.shaderKeywords)).Append("]");
            foreach (string t in new[] { "_Control", "_Splat0", "_Splat1", "_Splat2", "_Splat3", "_Normal0", "_Normal2" })
            {
                if (!m.HasProperty(t)) { sb.Append(", ").Append(t).Append(" n/a"); continue; }
                Texture tex = m.GetTexture(t);
                sb.Append(", ").Append(t).Append(tex == null ? " NULL" : " " + tex.width + "x" + tex.height + " id" + tex.GetInstanceID());
            }
            Texture ctl = m.HasProperty("_Control") ? m.GetTexture("_Control") : null;
            var c2 = ctl as Texture2D;
            if (c2 != null)
            {
                try { Color c = c2.GetPixel(c2.width / 2, c2.height / 2); sb.Append(", control centre ").Append(c.ToString("F2")); }
                catch (System.Exception) { sb.Append(", control unreadable"); }
            }
            if (m.HasProperty("_Color")) sb.Append(", _Color ").Append(m.GetColor("_Color").ToString("F2"));
            return sb.ToString();
        }
    }
}
