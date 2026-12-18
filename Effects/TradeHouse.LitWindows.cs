using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Lit windows (user's wish): the panes of the rooms that cannot be walked into ("dark" panes of the rule-based
    // houses) glow with the lighthouse lens's warm yellow-white, and a soft additive glow (the lighthouse's round glow
    // picture) lies just outside every such window. For now 0-24 h ([Buildings] LitWindowsAlways); later only in the
    // evening (LitWindowsOnHour .. LitWindowsOffHour, game time, half-hour fade). No real lights (too many would cost
    // too much). Every rule-based house gets it through ModelMat("dark") and Model.Glows (BuildingKit.WindowParts).
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgLitOn, _cfgLitAlways;
        private static ConfigEntry<float> _cfgLitOnHour, _cfgLitOffHour, _cfgLitBright, _cfgLitGlow, _cfgLitGlowSize;
        private static Material _mLitPane, _mWinGlow;
        private static float _litNow = -1f;

        // the lighthouse lens's lit colour (Lighthouse.Tick: emission 3 / 2.1 / 1)
        private static readonly Color LensColor = new Color(3f, 2.1f, 1f);

        private static void BindLitWindowsConfig(ConfigFile cfg)
        {
            _cfgLitOn = cfg.Bind("Buildings", "LitWindows", true, "The windows of the rooms you cannot enter glow with a soft, warm lamplight.");
            _cfgLitAlways = cfg.Bind("Buildings", "LitWindowsAlways", true, "true = lit day and night (0-24 h, for testing); false = only between LitWindowsOnHour and LitWindowsOffHour.");
            _cfgLitOnHour = cfg.Bind("Buildings", "LitWindowsOnHour", 18f, "The windows light up at this hour (game time).");
            _cfgLitOffHour = cfg.Bind("Buildings", "LitWindowsOffHour", 23f, "The windows go dark at this hour (game time; may be after midnight, e.g. 1).");
            _cfgLitBright = cfg.Bind("Buildings", "LitWindowsBrightness3", 0.35f, "Brightness of the lit panes, in the lighthouse lens's colour (1 = like the lens, softened; user round 3: 1 was blinding white -> 0.35, a soft amber).");
            _cfgLitGlow = cfg.Bind("Buildings", "LitWindowsGlow2", 0.35f, "Strength of the soft glow round the lit windows (0 = no glow; was 0.6).");
            _cfgLitGlowSize = cfg.Bind("Buildings", "LitWindowsGlowSize", 2.2f, "Size of the glow compared with the window (2.2 = a little over twice as big).");
        }

        // the material of the "dark" panes: a dark pane that can glow
        private static Material LitPane()
        {
            if (_cfgLitOn == null || !_cfgLitOn.Value) return _mDark;
            if (_mLitPane == null)
            {
                _mLitPane = Lighthouse.Plain("lit window", new Color(0.12f, 0.10f, 0.06f), 0f, 0.6f);
                _mLitPane.name = "cape mercy lit window";
                _mLitPane.EnableKeyword("_EMISSION");
                _mLitPane.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                _litNow = -1f;
            }
            return _mLitPane;
        }

        private static Material WindowGlowMaterial()
        {
            if (_mWinGlow != null) return _mWinGlow;
            Shader add = null;
            foreach (string n in new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive" })
                if ((add = Shader.Find(n)) != null) break;
            if (add == null) { Plugin.NoteOnce("Cape Mercy lit windows: no additive shader, no glow"); return null; }
            _mWinGlow = new Material(add) { name = "cape mercy window glow", mainTexture = Lighthouse.GlowTexture(), renderQueue = 3100 };
            _litNow = -1f;
            return _mWinGlow;
        }

        // one mesh with a glow quad in front of every lit window of the model (Begin() first: under _root)
        private static void AddWindowGlows(Model m)
        {
            if (_cfgLitOn == null || !_cfgLitOn.Value || _cfgLitGlow.Value <= 0f || m.Glows.Count == 0) return;
            Material mat = WindowGlowMaterial();
            if (mat == null) return;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var nr = new List<Vector3>();
            float k = _cfgLitGlowSize.Value;
            foreach (GlowSpec g in m.Glows)
            {
                Vector3 c = U(g.P), n = U(g.N).normalized, up = U(g.Up).normalized, side = Vector3.Cross(up, n).normalized;
                float hw = (float)g.W * 0.5f * k + 0.3f, hh = (float)g.H * 0.5f * k + 0.3f;
                int b = v.Count;
                v.Add(c - side * hw - up * hh); v.Add(c - side * hw + up * hh); v.Add(c + side * hw + up * hh); v.Add(c + side * hw - up * hh);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
                for (int i = 0; i < 4; i++) nr.Add(n);
                // both sides (seen only from outside anyway: the wall hides the back)
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3, b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            var mesh = new Mesh { name = "cape mercy window glow" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(nr); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("window glow");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _litNow = -1f;
            SetLit(LitFactor() * (1f - 0.8f * CapeMercyWeather.WhiteK));
        }

        // 0 = dark, 1 = lit (half-hour fade at both ends; the evening span may run past midnight)
        private static float LitFactor()
        {
            if (_cfgLitAlways.Value) return 1f;
            if (Sun.sun == null) return 0f;
            float h = Sun.sun.localTime, on = _cfgLitOnHour.Value, off = _cfgLitOffHour.Value;
            float since = Mathf.Repeat(h - on, 24f), span = Mathf.Repeat(off - on, 24f);
            if (since > span) return 0f;
            return Mathf.Min(Mathf.Clamp01(since / 0.5f), Mathf.Clamp01((span - since) / 0.5f));
        }

        private static void SetLit(float f)
        {
            if (Mathf.Abs(f - _litNow) < 0.005f) return;
            _litNow = f;
            if (_mLitPane != null)
                _mLitPane.SetColor("_EmissionColor", Color.Lerp(new Color(0.02f, 0.018f, 0.012f), LensColor * (0.6f * _cfgLitBright.Value), f));
            if (_mWinGlow != null && _mWinGlow.HasProperty("_TintColor"))
                _mWinGlow.SetColor("_TintColor", new Color(0.5f, 0.4f, 0.24f, Mathf.Clamp01(0.5f * _cfgLitGlow.Value * f)));
        }

        // every frame (Island.Tick)
        internal static void TickWindows()
        {
            if (_mLitPane != null || _mWinGlow != null) SetLit(LitFactor() * (1f - 0.8f * CapeMercyWeather.WhiteK));
        }
    }
}
