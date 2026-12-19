using System;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The picture of the northern lights (the model is Environment\CapeMercyAurora.cs, which calls Render every frame).
    // Curtains = ribbon meshes on arcs in the northern sky, built in code, rebuilt every frame (a few hundred vertices each):
    // radial folds that wander, rays (a streaked texture scrolling along the ribbon), green body, purple lower fringe and red tops
    // when active, two high "corona" ribbons overhead at the peak. They follow the camera (sky-like, no parallax).
    // Shader Sprites/Default: NO FOG (the fogged particle shaders faded the far curtains to nothing, as the game's own sky objects
    // use a no-fog shader too); premultiplied alpha, so the texture carries the shape in ALPHA and the vertex colour the colour.
    // Drawn after the star sky (queue 2800) and before the clouds (3000),
    // drawn before the clouds (render queue 2600) so clouds cover them. Glow (experimental): one faint green directional light.
    internal static class CapeMercyAuroraFx
    {
        private const int Cols = 97;
        private static readonly float[] RowV = { 0f, 0.09f, 0.55f, 0.72f, 0.84f, 1f };   // short steps: purple fringe and red tops stay narrow, no wide muddy blend

        // per curtain: azimuth centre, span (deg), radius factor, base elevation add (deg), height factor, phase, activity gate
        private struct Curtain { internal float Az, Span, Rf, Elev, Height, Phase, GateLo, GateHi, Corona; }
        private static readonly Curtain[] Plan =
        {
            new Curtain { Az =   0f, Span = 110f, Rf = 1.00f, Elev = 0f,  Height = 1.00f, Phase = 0.0f, GateLo = -1f,  GateHi = 0f },
            new Curtain { Az = -28f, Span =  80f, Rf = 0.85f, Elev = 3f,  Height = 0.85f, Phase = 1.7f, GateLo = 0.25f, GateHi = 0.45f },
            new Curtain { Az =  30f, Span =  90f, Rf = 1.15f, Elev = -1f, Height = 1.10f, Phase = 3.1f, GateLo = 0.45f, GateHi = 0.65f },
            new Curtain { Az = -55f, Span =  70f, Rf = 1.30f, Elev = 1f,  Height = 0.90f, Phase = 4.4f, GateLo = 0.60f, GateHi = 0.80f },
            new Curtain { Az =  60f, Span =  75f, Rf = 0.95f, Elev = 5f,  Height = 0.75f, Phase = 5.9f, GateLo = 0.70f, GateHi = 0.90f },
            new Curtain { Az = -10f, Span = 150f, Rf = 0.30f, Elev = 0f,  Height = 1.00f, Phase = 2.3f, GateLo = 0.75f, GateHi = 1.00f, Corona = 1f },
            new Curtain { Az =  20f, Span = 130f, Rf = 0.38f, Elev = 0f,  Height = 1.00f, Phase = 6.8f, GateLo = 0.80f, GateHi = 1.00f, Corona = 1f },
        };

        private static readonly Color Green = new Color(0.05f, 0.80f, 0.32f);
        private static readonly Color Teal = new Color(0.00f, 0.68f, 0.66f);
        private static readonly Color Purple = new Color(0.60f, 0.08f, 0.72f);
        private static readonly Color Red = new Color(0.75f, 0.04f, 0.16f);
        private static readonly Color GlowColor = new Color(0.15f, 1.00f, 0.65f);

        private static ConfigEntry<float> CfgBrightness, CfgWidth, CfgRadius, CfgGlowStrength, CfgTeal, CfgAccent;
        private static GameObject _root;
        private static Mesh[] _meshes;
        private static Vector3[] _v;
        private static Color[] _c;
        private static Vector2[] _uv;
        private static Light _glow;
        private static float _t;
        private static bool _failed;

        internal static void BindConfig(ConfigFile f)
        {
            CfgBrightness = f.Bind("Aurora", "Brightness", 0.6f, "Opacity of the curtains (1 = first design; lowered to 0.6 after game tests: too light).");
            CfgWidth = f.Bind("Aurora", "WidthFactor", 1.2f, "Horizontal width of the curtains (1 = first design; 1.2 after the first game test).");
            CfgRadius = f.Bind("Aurora", "SkyRadiusM", 1500f, "Distance of the main curtain (capped to 40% of the camera's far plane).");
            // player sliders (ConfigurationManager), re-read every frame
            CfgGlowStrength = Dev.User.Bind("Aurora", "GlowIntensity", 0.55f, new ConfigDescription(
                "Strength of the aurora glow on the snow, ice and water (0 = none).", new AcceptableValueRange<float>(0f, 2f)));
            CfgTeal = Dev.User.Bind("Aurora", "ColorTeal", 0.5f, new ConfigDescription(
                "Main colour of the aurora: 0 = green, 1 = teal (blue-green), 0.5 = drifting patches of both.", new AcceptableValueRange<float>(0f, 1f)));
            CfgAccent = Dev.User.Bind("Aurora", "ColorAccents", 1f, new ConfigDescription(
                "Strength of the purple lower fringe and the red tops (0 = none).", new AcceptableValueRange<float>(0f, 1.4f)));
        }

        /// <summary>Draws the aurora: intensity 0..1, activity 0..1, glow on/off. Intensity 0 hides everything.</summary>
        internal static void Render(float intensity, float activity, bool glow)
        {
            if (_failed) return;
            try { RenderInner(intensity, activity, glow); }
            catch (Exception e) { _failed = true; Plugin.Note("ERROR in the aurora picture (switched off): " + e); Hide(); }
        }

        private static void Hide()
        {
            if (_root != null && _root.activeSelf) _root.SetActive(false);
            if (_glow != null && _glow.enabled) _glow.enabled = false;
        }

        private static void RenderInner(float intensity, float activity, bool glow)
        {
            Camera cam = Plugin.MainCam;
            if (intensity < 0.002f || cam == null) { Hide(); return; }
            if (_root == null && !Build()) { _failed = true; return; }
            if (!_root.activeSelf) _root.SetActive(true);
            _root.transform.position = cam.transform.position;
            _root.transform.rotation = Quaternion.identity;

            _t += Time.deltaTime * (0.4f + 1.6f * activity);
            float R = Mathf.Min(CfgRadius.Value, cam.farClipPlane * 0.35f);   // farthest point (top of the outer curtain) ~2.3 R
            float bright = intensity * Mathf.Max(0f, CfgBrightness.Value);
            for (int k = 0; k < Plan.Length; k++) UpdateCurtain(k, R, bright, activity);

            if (_glow != null)
            {
                bool on = glow && intensity > 0.01f;
                _glow.enabled = on;
                if (on) _glow.color = Color.Lerp(Green, Teal, Mathf.Clamp01(CfgTeal.Value)) + new Color(0.1f, 0.2f, 0.2f, 0f);
                if (on) _glow.intensity = intensity * CfgGlowStrength.Value * (0.85f + 0.15f * Mathf.Sin(_t * 0.7f));
            }
        }

        private static void UpdateCurtain(int k, float R, float bright, float act)
        {
            Curtain p = Plan[k];
            float w = p.GateLo < 0f ? 1f : Smooth(p.GateLo, p.GateHi, act);
            Mesh m = _meshes[k];
            MeshRenderer mr = m != null ? _root.transform.GetChild(k).GetComponent<MeshRenderer>() : null;
            if (mr == null) return;
            if (w * bright < 0.003f) { mr.enabled = false; return; }
            mr.enabled = true;

            float t = _t, ph = p.Phase;
            float accent = Mathf.Max(0f, CfgAccent.Value), teal = Mathf.Clamp01(CfgTeal.Value), drift = 0.5f - Mathf.Abs(teal - 0.5f);
                float fringe = Smooth(0.6f, 1f, act) * accent, redTop = Smooth(0.4f, 1f, act) * accent;
            float e0Base = p.Corona > 0f ? 55f : 4f + 10f * act + p.Elev;
            float eSpan = p.Corona > 0f ? 25f : (12f + 22f * act) * p.Height;
            float uRep = 3f + k * 0.7f, uDrift = t * (0.03f + 0.02f * k);
            for (int i = 0; i < Cols; i++)
            {
                float s = i / (float)(Cols - 1);
                float az = p.Az + (s - 0.5f) * p.Span * Mathf.Max(0.2f, CfgWidth.Value) + 4f * Mathf.Sin(2f * Mathf.PI * (2.9f * s + 0.09f * t) + ph);
                float r = R * p.Rf * (1f + 0.07f * Mathf.Sin(2f * Mathf.PI * (1.7f * s + 0.05f * t) + ph)
                                         + 0.03f * Mathf.Sin(2f * Mathf.PI * (4.3f * s - 0.13f * t) + 2f * ph));
                float ar = az * Mathf.Deg2Rad;
                float hx = Mathf.Sin(ar) * r, hz = Mathf.Cos(ar) * r;
                float e0 = e0Base * (1f + 0.08f * Mathf.Sin(2f * Mathf.PI * (1.3f * s - 0.07f * t) + 3f * ph));
                float e1 = Mathf.Min(p.Corona > 0f ? 82f : 50f, e0 +eSpan * (1f + 0.15f * Mathf.Sin(2f * Mathf.PI * (2.1f * s + 0.11f * t) + ph)));
                // ends fade, rays brighten / dim along the ribbon
                float ends = Smooth(0f, 0.15f, s) * Smooth(1f, 0.85f, s);
                float rays = 0.78f + 0.22f * Mathf.Sin(2f * Mathf.PI * (5.3f * s - 0.21f * t) + ph) * Mathf.Sin(2f * Mathf.PI * (2.2f * s + 0.08f * t));
                float a = Mathf.Clamp01(bright * w * ends * rays);
                for (int j = 0; j < RowV.Length; j++)
                {
                    float v = RowV[j];
                    float e = Mathf.Lerp(e0, e1, v) * Mathf.Deg2Rad;
                    int n = i * RowV.Length + j;
                    _v[n] = new Vector3(hx, r * Mathf.Tan(e), hz);
                    _uv[n] = new Vector2(s * uRep + uDrift, v);
                    // green and teal dominate (slowly drifting patches); purple and red stay only as accents
                    Color body = Color.Lerp(Green, Teal, teal + drift * Mathf.Sin(2f * Mathf.PI * (1.1f * s + 0.04f * t) + ph));
                    Color c;
                    if (j == 0) c = Color.Lerp(body, Purple, fringe * 0.7f);
                    else if (j == 1) c = body;
                    else if (j == 2) c = body * 0.85f;
                    else if (j == 3) c = body * 0.65f;
                    else c = Color.Lerp(body * 0.5f, Red, redTop * 0.85f);
                    c.a = a;
                    _c[n] = c;
                }
            }
            m.vertices = _v; m.uv = _uv; m.colors = _c;
        }

        // ------------------------------------------------------------ building

        private static bool Build()
        {
            Shader add = null;
            add = Shader.Find("Sprites/Default");
            if (add == null) { Plugin.Note("Aurora: shader Sprites/Default not found; the aurora is not drawn."); return false; }
            // a sky mesh drawn later than we are would paint over the curtains: go after every huge renderer (like the whiteout veil does)
            int queue = 2850; string sky = "";
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || r.sharedMaterial == null || r is ParticleSystemRenderer || r.bounds.extents.magnitude < 500f) continue;
                int rq = r.sharedMaterial.renderQueue;
                if (rq < 2501 || rq >= 3500) continue;
                if (rq >= queue && rq < 2990) queue = rq + 1;              // sky meshes yes; rainbow (2999), water/labels/clouds (3000+) no
                sky += "; " + r.name + " q" + rq + " " + r.sharedMaterial.shader.name + " size " + r.bounds.extents.magnitude.ToString("0");
            }
            Camera cm = Plugin.MainCam;
            Plugin.Note("Aurora: queue " + queue + ", camera far " + (cm != null ? cm.farClipPlane.ToString("0") : "?") + ", mask " + (cm != null ? cm.cullingMask.ToString() : "?") + sky);
            var mat = new Material(add) { name = "cape mercy aurora", mainTexture = CurtainTexture(), renderQueue = queue };

            _root = new GameObject("CapeMercyAurora");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            int nv = Cols * RowV.Length;
            _v = new Vector3[nv]; _c = new Color[nv]; _uv = new Vector2[nv];
            var tris = new int[(Cols - 1) * (RowV.Length - 1) * 6];
            int q = 0;
            for (int i = 0; i < Cols - 1; i++)
                for (int j = 0; j < RowV.Length - 1; j++)
                {
                    int a = i * RowV.Length + j, b = a + RowV.Length;
                    tris[q++] = a; tris[q++] = a + 1; tris[q++] = b;
                    tris[q++] = b; tris[q++] = a + 1; tris[q++] = b + 1;
                }
            _meshes = new Mesh[Plan.Length];
            for (int k = 0; k < Plan.Length; k++)
            {
                var m = new Mesh { name = "cape mercy aurora " + k };
                m.MarkDynamic();
                m.vertices = _v; m.uv = _uv; m.colors = _c;
                m.triangles = tris;
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
                _meshes[k] = m;
                var go = new GameObject("curtain " + k);
                go.transform.SetParent(_root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            // experimental glow: light from the northern sky, steep so the snow facing any way catches it
            var lg = new GameObject("aurora glow");
            lg.transform.SetParent(_root.transform, false);
            lg.transform.rotation = Quaternion.Euler(65f, 180f, 0f);
            _glow = lg.AddComponent<Light>();
            _glow.type = LightType.Directional;
            _glow.color = GlowColor;
            _glow.shadows = LightShadows.None;
            _glow.intensity = 0f;
            _glow.enabled = false;
            Diagnose(cm);
            Plugin.Note("Aurora: curtains built (" + Plan.Length + " ribbons, shader " + add.name + ").");
            return true;
        }

        // Why can the curtains look washed out? One log block: colour space, camera effects, the other aurora in the sky (Better Storm).
        private static void Diagnose(Camera cm)
        {
            string fx = "";
            if (cm != null)
                foreach (MonoBehaviour b in cm.GetComponents<MonoBehaviour>())
                    if (b != null && b.enabled) fx += " " + b.GetType().Name;
            Plugin.Note("Aurora diag: colour space " + QualitySettings.activeColorSpace + ", HDR " + (cm != null && cm.allowHDR) + ", camera scripts:" + fx);
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || r.sharedMaterial == null || r.name.IndexOf("aurora", StringComparison.OrdinalIgnoreCase) < 0 || r.name.StartsWith("curtain")) continue;
                Material m = r.sharedMaterial;
                string col = m.HasProperty("_TintColor") ? m.GetColor("_TintColor").ToString() : m.HasProperty("_Color") ? m.color.ToString() : "?";
                Plugin.Note("Aurora diag: other renderer '" + r.name + "' enabled " + r.enabled + ", colour " + col);
            }
        }

        // Streaked curtain texture: u = along the ribbon (rays, repeats), v = height (sharp lower edge, soft top). White, shape in alpha: colour is per vertex.
        private static Texture2D CurtainTexture()
        {
            const int W = 256, H = 128;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "cape mercy aurora", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            var rnd = new System.Random(7351);
            int[] fr = { 5, 9, 15, 24, 38 };
            float[] amp = { 1f, 0.55f, 0.3f, 0.14f, 0.06f }, phs = new float[fr.Length];
            for (int k = 0; k < fr.Length; k++) phs[k] = (float)rnd.NextDouble() * 6.2832f;
            var ray = new float[W];
            float lo = float.MaxValue, hi = float.MinValue;
            for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, sum = 0f;
                for (int k = 0; k < fr.Length; k++) sum += amp[k] * Mathf.Sin(6.2832f * fr[k] * u + phs[k]);
                ray[x] = sum; lo = Mathf.Min(lo, sum); hi = Mathf.Max(hi, sum);
            }
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1);
                float prof = Smooth(0f, 0.05f, v) * (0.25f + 0.75f * Mathf.Exp(-3f * v)) * (1f - Smooth(0.7f, 1f, v));
                for (int x = 0; x < W; x++)
                {
                    float r = (ray[x] - lo) / (hi - lo);                     // 0..1
                    float rs = r * r * (3f - 2f * r);                                 // smoothed ray level: soft stripe edges
                    float val = prof * Mathf.Lerp(1f, 0.55f + 0.45f * rs, 0.2f + 0.4f * v);
                    px[y * W + x] = new Color(1f, 1f, 1f, val);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
