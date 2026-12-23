using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // Chimney smoke, default look: one thin ANGULAR line like the chimney smoke in The Long Dark's menu scene.
    // A corner leaves the chimney every Step seconds, rises slowly and moves away from the middle as it ages; straight
    // pieces join the corners. So the line is thin with small zigzags at the chimney, and wide, thicker, crossing itself
    // and fading out at the top. Each corner keeps the wind it has met, so a change of wind bends the column from below.
    // Own camera-facing mesh, not a LineRenderer: that one pinches and twists at sharp corners.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<float> _cfgZigHeight, _cfgZigLife, _cfgZigStep, _cfgZigSpread, _cfgZigFold,
            _cfgZigWidth, _cfgZigWidthEnd, _cfgZigAlpha, _cfgZigWind, _cfgZigMinPixels;
        private static Material _mZigzag;

        private static void BindZigzagConfig()
        {
            _cfgZigHeight = Dev.File.Bind("Smoke", "ZigzagHeight", 11f, "Height of the column in metres.");
            _cfgZigLife = Dev.File.Bind("Smoke", "ZigzagLifetime", 22f, "Seconds a corner needs from the chimney to the top.");
            _cfgZigStep = Dev.File.Bind("Smoke", "ZigzagStep", 0.58f, "Seconds between two corners (smaller = denser zigzag).");
            _cfgZigSpread = Dev.File.Bind("Smoke", "ZigzagSpread", 1.3f, "How far the corners get from the middle at the top, in metres.");
            _cfgZigFold = Dev.File.Bind("Smoke", "ZigzagFold", 1.6f, "How far the corners move up or down at the top, in metres (more = the line crosses itself more).");
            _cfgZigWidth = Dev.File.Bind("Smoke", "ZigzagWidth", 0.0775f,
                new ConfigDescription("Thickness of the smoke line at the chimney in metres.", new AcceptableValueRange<float>(0.01f, 0.5f)));
            _cfgZigWidthEnd = Dev.File.Bind("Smoke", "ZigzagWidthEnd", 0.52f,
                new ConfigDescription("Thickness of the smoke line at its top end in metres.", new AcceptableValueRange<float>(0.01f, 1.0f)));
            _cfgZigAlpha = Dev.File.Bind("Smoke", "ZigzagOpacity", 0.5f, "Opacity of the line (0..1).");
            _cfgZigWind = Dev.File.Bind("Smoke", "ZigzagWindSpeed", 1.3f, "Sideways speed of the smoke in strong wind, m/s.");
            _cfgZigMinPixels = Dev.File.Bind("Smoke", "ZigzagMinPixels", 1.6f, "The line is never thinner than this on the screen, so it does not flicker from far away.");
        }

        private static GameObject ZigzagSmoke(Transform parent, Vector3 localPos, float size)
        {
            Material mat = ZigzagMaterial();
            if (mat == null) return null;
            var go = new GameObject("chimney smoke zigzag");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.AddComponent<SmokeZigzag>().scale = Mathf.Clamp(size / 0.6f, 0.8f, 1.4f);   // 0.6 = the usual chimney
            return go;
        }

        private static Material ZigzagMaterial()
        {
            if (_mZigzag != null) return _mZigzag;
            Material ribbon = RibbonMaterial();   // same shader and soft-edged line texture
            if (ribbon == null) return null;
            _mZigzag = new Material(ribbon) { name = "cape mercy chimney smoke zigzag" };
            // SetVector: no colour space conversion, so the shader's "2 * tint" is exactly 1
            if (_mZigzag.HasProperty("_TintColor")) _mZigzag.SetVector("_TintColor", new Vector4(0.5f, 0.5f, 0.5f, 0.5f));
            return _mZigzag;
        }

        private sealed class SmokeZigzag : MonoBehaviour
        {
            private struct Corner { public Vector3 Drift, Off; }   // the drift when it left the chimney; its way out (at the top)

            private static readonly Color Slate = new Color(0.50f, 0.57f, 0.70f);   // measured in the reference video

            public float scale = 1f;
            private float _height, _life, _step, _seed, _since, _angle;
            private Corner[] _c;                                   // 0 = the newest
            private Vector3 _drift, _w;
            private Mesh _mesh;
            private MeshRenderer _mr;
            private Vector3[] _world, _v;
            private Color[] _col;

            private void Awake()
            {
                _mr = GetComponent<MeshRenderer>();
                _life = Mathf.Max(2f, _cfgZigLife.Value);
                _step = Mathf.Clamp(_cfgZigStep.Value, 0.1f, _life * 0.25f);
                _seed = Random.value * 100f;
                _angle = Random.value * Mathf.PI * 2f;
                int n = Mathf.CeilToInt(_life / _step) + 1;
                _c = new Corner[n];
                _world = new Vector3[n + 1];                        // + the chimney itself
                _v = new Vector3[n * 4];
                _col = new Color[n * 4];
                var uv = new Vector2[n * 4];
                var tri = new int[n * 6];
                for (int i = 0; i < n; i++)
                {
                    int a = i * 4, t = i * 6;
                    uv[a] = new Vector2(0.5f, 0f); uv[a + 1] = new Vector2(0.5f, 1f);
                    uv[a + 2] = new Vector2(0.5f, 0f); uv[a + 3] = new Vector2(0.5f, 1f);
                    tri[t] = a; tri[t + 1] = a + 1; tri[t + 2] = a + 2;
                    tri[t + 3] = a + 2; tri[t + 4] = a + 1; tri[t + 5] = a + 3;
                }
                _mesh = new Mesh { name = "chimney smoke zigzag" };
                _mesh.MarkDynamic();
                _mesh.vertices = _v; _mesh.uv = uv; _mesh.triangles = tri;
                _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100f);   // generous: covers the column in any wind
                GetComponent<MeshFilter>().sharedMesh = _mesh;
            }

            private void Start()
            {
                // already smoking when you arrive: as if the present wind had been blowing all along
                _height = Mathf.Max(1f, _cfgZigHeight.Value) * scale;
                _w = SmokeWind.Current();
                Vector3 speed = WindSpeed();
                for (int i = _c.Length - 1; i >= 0; i--) _c[i] = NewCorner(-speed * (i * _step));
            }

            private void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

            private Corner NewCorner(Vector3 drift)
            {
                // mostly across to the other side, so it zigzags from wherever you look
                _angle += Mathf.PI + Random.Range(-2.1f, 2.1f);
                float r = _cfgZigSpread.Value * scale * Random.Range(0.45f, 1f);
                float up = _cfgZigFold.Value * scale * Random.Range(-1f, 1f);
                return new Corner { Drift = drift, Off = new Vector3(Mathf.Cos(_angle) * r, up, Mathf.Sin(_angle) * r) };
            }

            private Vector3 WindSpeed() { return Vector3.ClampMagnitude(_w / 12f, 1f) * _cfgZigWind.Value; }

            private void LateUpdate()
            {
                float dt = Mathf.Min(Time.deltaTime, 1f);
                if (dt <= 0f) return;
                _w = Vector3.Lerp(_w, SmokeWind.Current(), 1f - Mathf.Exp(-dt * 0.4f));
                // a slow wandering of the air, so the column is never quite straight
                float t = Time.time * 0.08f;
                var sway = new Vector3(Mathf.PerlinNoise(_seed, t) - 0.5f, 0f, Mathf.PerlinNoise(_seed + 40f, t) - 0.5f) * 0.25f;
                _drift += (WindSpeed() + sway) * dt;
                _since += dt;
                while (_since >= _step)
                {
                    _since -= _step;
                    System.Array.Copy(_c, 0, _c, 1, _c.Length - 1);
                    _c[0] = NewCorner(_drift);
                }
                if (_mr.isVisible) Draw();
            }

            private void Draw()
            {
                Camera cam = Plugin.MainCam;
                if (cam == null) return;
                Vector3 eye = cam.transform.position, origin = transform.position;
                float pixel = 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, cam.pixelHeight);   // one pixel at 1 m
                float minHalf = 0.5f * _cfgZigMinPixels.Value * pixel;

                int n = _c.Length;
                _world[0] = origin;
                for (int i = 0; i < n; i++)
                {
                    float s = Age(i + 1);
                    Vector3 o = _c[i].Off;
                    _world[i + 1] = origin + (_drift - _c[i].Drift)
                        + new Vector3(o.x * s, _height * s + o.y * Mathf.Pow(s, 1.3f), o.z * s);
                }

                Color tone = Slate * Brightness();
                float range = SmokeFade(origin);                       // thins out before the SmokeRange cut
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) tone = tone.linear;   // mesh colours are not converted
                for (int i = 0; i < n; i++)
                {
                    int a = i * 4;
                    End(i, i, eye, minHalf, out _v[a], out _v[a + 1]);
                    End(i, i + 1, eye, minHalf, out _v[a + 2], out _v[a + 3]);
                    tone.a = range * Alpha(Age(i)); _col[a] = _col[a + 1] = tone;
                    tone.a = range * Alpha(Age(i + 1)); _col[a + 2] = _col[a + 3] = tone;
                }
                _mesh.vertices = _v;
                _mesh.colors = _col;
            }

            // 0 at the chimney .. 1 at the top, for a point of the line (0 = the chimney, 1 = the newest corner)
            private float Age(int point) { return point == 0 ? 0f : Mathf.Clamp01((_since + (point - 1) * _step) / _life); }

            private static float Alpha(float s)
            {
                float fade = Mathf.Clamp01((1f - s) / 0.45f);
                return Mathf.Clamp01(_cfgZigAlpha.Value) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(s / 0.25f)) * fade;
            }

            // the two mesh corners of piece `seg` (point seg -> seg + 1) at its end `p`, facing the eye
            private void End(int seg, int p, Vector3 eye, float minHalf, out Vector3 left, out Vector3 right)
            {
                Vector3 at = _world[p], view = at - eye;
                float half = Mathf.Max(0.5f * scale * Mathf.Lerp(_cfgZigWidth.Value, _cfgZigWidthEnd.Value, Age(p)), minHalf * view.magnitude);
                Vector3 n = Side(seg, view), off = n * half;
                int other = p == seg ? seg - 1 : seg + 1;           // the piece that meets this one here
                if (other >= 0 && other < _c.Length)
                {
                    Vector3 m = (n + Side(other, view)).normalized;
                    float c = Vector3.Dot(m, n);
                    if (c > 0.5f) off = m * (half / c);             // a blunt corner: both pieces share one clean edge
                    else                                            // a sharp corner: run on a little, like a pen stroke
                        at += Vector3.Cross(view, n).normalized * (p == seg ? -half : half);
                }
                left = transform.InverseTransformPoint(at - off);
                right = transform.InverseTransformPoint(at + off);
            }

            private Vector3 Side(int seg, Vector3 view) { return Vector3.Cross(_world[seg + 1] - _world[seg], view).normalized; }
        }
    }
}
