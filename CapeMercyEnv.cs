using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Cape Mercy's surroundings:
    //  1) Wave shelter: the game's water (Crest) damps the waves over shallow water, based on the
    //     "sea floor depth". Like for the game's islands, we make a top-down depth capture
    //     (Crest.OceanDepthCache) of the island and the ice sheet: the top of the ice is above the
    //     water, so the water sees it as "land", and the waves die out on the ice and on the shallower
    //     parts round the bay. (Crest is reached by reflection, no reference is needed.)
    //  2) Own region: the game switches the region (lights, fog, weather colours) only when a border
    //     is crossed; after a teleport or loading the old one stays (e.g. Al'Ankh). With the Tamarack
    //     Island mod's (MIT) method we copy the Aestrin region ("Region Medi") round the island, and
    //     switch to it when the player is nearby.
    internal static class CapeMercyEnv
    {
        internal static ConfigEntry<bool> CfgWaves, CfgRegion;
        internal static ConfigEntry<float> CfgWaveArea, CfgRegionRadius;
        internal static ConfigEntry<string> CfgRegionName;
        internal static ConfigEntry<bool> CfgArctic, CfgCalm;
        internal static ConfigEntry<float> CfgCalmDepth;
        internal static ConfigEntry<float> CfgDesaturate, CfgCool, CfgFog, CfgDim, CfgWaterDark;
        internal static ConfigEntry<string> CfgWaterColor;

        private static GameObject _regionGo;
        private static Region _region;
        private static bool _regionFailed;
        private static float _nextCheck;
        private static Transform _player;
        private static FieldInfo _fCurrent;

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgWaves = cfg.Bind("Environment", "WaveShelter", true,
                "The waves die out round the island and the ice sheet (based on the depth data of the game's water).");
            CfgWaveArea = cfg.Bind("Environment", "WaveAreaM", 3200f,
                "Size of the wave shelter area (side of a square, metres), centred on the island.");
            CfgCalm = cfg.Bind("Environment", "CalmInsideIce", true,
                "Extra wave damping in the bay, the channel and inside the ice ring (Crest is told the water there is shallow).");
            CfgCalmDepth = cfg.Bind("Environment", "CalmDepthM", 2f,
                "The 'false' water depth Crest sees inside the ice ring (smaller = calmer; 0.5-8 m).");
            CfgRegion = cfg.Bind("Environment", "OwnRegion", true,
                "Near the island the game uses the colours, lights and weather of the region given below.");
            CfgRegionName = cfg.Bind("Environment", "RegionTemplate", "Region Medi",
                "Which game region is copied (Region Medi = Aestrin).");
            CfgRegionRadius = cfg.Bind("Environment", "RegionRadiusM", 8000f,
                "Within this radius the game switches to the island's region (metres).");
            CfgArctic = Dev.User.Bind("Environment", "ArcticLook", true,
                "The island's region gets a cold, grey, misty look (otherwise it looks exactly like the copied region).");
            CfgDesaturate = Dev.User.Bind("Environment", "ArcticDesaturation", 0.45f,
                "How much colour is taken out of the sky, fog, light and water (0 = none, 1 = fully grey).");
            CfgCool = Dev.User.Bind("Environment", "ArcticCoolness", 0.6f,
                "How much colder (bluer) the light and colours are (0 = unchanged, 1 = strongly cold).");
            CfgFog = Dev.User.Bind("Environment", "ArcticFogMultiplier", 1.6f,
                "Fog density multiplier (1 = unchanged, 2 = twice as dense).");
            CfgDim = Dev.User.Bind("Environment", "ArcticSunlight", 0.85f,
                "Strength of sunlight and sky light (1 = unchanged, smaller = duller, overcast light).");
            CfgWaterColor = cfg.Bind("Environment", "ArcticWaterColor", "#030A1F",
                "The deep water colour the sea is pulled towards near the island (#RRGGBB).");
            CfgWaterDark = Dev.User.Bind("Environment", "ArcticWaterAmount", 0.75f,
                "How strongly the water is pulled towards that colour (0 = the region's own water, 1 = exactly that colour).");
        }

        // ------------------------------------------------------------ waves

        internal static string BuildWaveShelter(Transform root)
        {
            if (!CfgWaves.Value) return "wave shelter switched off";
            Type cacheT = Type.GetType("Crest.OceanDepthCache, Crest");
            if (cacheT == null) return "wave shelter: Crest.OceanDepthCache not found";
            if (Shader.Find("Crest/Inputs/Depth/Ocean Depth From Geometry") == null || Shader.Find("Crest/Inputs/Depth/Cached Depths") == null)
                return "wave shelter: Crest's depth shaders are not in the game";

            float size = Mathf.Clamp(CfgWaveArea.Value, 500f, 8000f);
            var go = new GameObject("Cape Mercy depth cache");
            go.SetActive(false);   // Start must not run before the fields are set
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(size, 1f, size);
            Component cache = go.AddComponent(cacheT);
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Action<string, object> set = (n, v) =>
            {
                FieldInfo f = cacheT.GetField(n, F);
                if (f != null) f.SetValue(cache, f.FieldType.IsEnum ? Enum.ToObject(f.FieldType, v) : v);
            };
            set("_type", 0);          // Realtime
            set("_refreshMode", 1);   // OnDemand: we call it
            set("_layerNames", new[] { LayerMask.LayerToName(14) });
            set("_resolution", 1024);
            set("_cameraMaxTerrainHeight", 120f);
            set("_checkTerrainDrawInstancedOption", false);
            set("_runValidationOnStart", false);
            go.SetActive(true);
            // Crest damps waves only where the water is shallow compared with the wave length; the 9 m deep
            // bay is not shallow enough for storm waves. So, ONLY for the moment of the capture, we put a
            // hidden "false sea floor" into the picture inside the ice ring: Crest then believes the water
            // there is only a few metres deep and damps the waves strongly. The real sea floor, the ships
            // and the water's look are untouched; the false floor is removed right after the capture.
            GameObject floor = null;
            string fl = "";
            if (CfgCalm.Value)
            {
                float ring = (IslandIce.CfgOn != null && IslandIce.CfgOn.Value) ? IslandIce.CfgRadius.Value : 600f;
                float depth = Mathf.Clamp(CfgCalmDepth.Value, 0.5f, 8f);
                floor = MakeFalseFloor(root, ring + 60f, 450f, depth);
                fl = "; calm water inside the ice: false depth " + depth.ToString("0.#") + " m out to " + (ring + 60f).ToString("F0")
                    + " m, fading out over 450 m";
            }
            try { cacheT.GetMethod("PopulateCache", F).Invoke(cache, null); }
            finally { if (floor != null) UnityEngine.Object.DestroyImmediate(floor); }
            return "wave shelter: depth capture over a " + size.ToString("F0") + " m area (layer: " + LayerMask.LayerToName(14) + ")" + fl;
        }

        // a flat disc at -depth out to radius r, then sloping down to -45 m over 'fade' metres (so the calm
        // water does not end at a sharp line); only seen by the depth capture camera
        private static GameObject MakeFalseFloor(Transform root, float r, float fade, float depth)
        {
            const int N = 128;
            var v = new List<Vector3> { new Vector3(0f, -depth, 0f) };
            var idx = new List<int>();
            float[] radii = { r, r + fade * 0.5f, r + fade };
            float[] ys = { -depth, -depth - 12f, -45f };
            for (int k = 0; k < radii.Length; k++)
                for (int i = 0; i < N; i++)
                {
                    float a = i * Mathf.PI * 2f / N;
                    v.Add(new Vector3(Mathf.Sin(a) * radii[k], ys[k], Mathf.Cos(a) * radii[k]));
                }
            for (int i = 0; i < N; i++)   // centre fan (facing up)
            {
                int a = 1 + i, b = 1 + (i + 1) % N;
                idx.Add(0); idx.Add(a); idx.Add(b);
            }
            for (int k = 0; k < radii.Length - 1; k++)
                for (int i = 0; i < N; i++)
                {
                    int a = 1 + k * N + i, b = 1 + k * N + (i + 1) % N, c = a + N, d = b + N;
                    idx.Add(a); idx.Add(c); idx.Add(d);
                    idx.Add(a); idx.Add(d); idx.Add(b);
                }
            var mesh = new Mesh { name = "cape mercy false sea floor" };
            mesh.SetVertices(v);
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Cape Mercy false sea floor (depth capture only)");
            go.layer = 14;
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(Shader.Find("Standard"));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------------------------------ region

        internal static void Tick(Transform root)
        {
            if (root == null || CfgRegion == null || !CfgRegion.Value) return;
            if (!GameState.playing || GameState.currentlyLoading || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 2f;
            if (_regionGo == null && !_regionFailed) MakeRegion(root);
            if (_region == null) return;
            RegionBlender rb = RegionBlender.instance;
            if (rb == null) return;
            if (_player == null)
            {
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) _player = p.transform;
            }
            if (_player == null) return;
            Vector3 d = _player.position - _regionGo.transform.position;
            d.y = 0f;
            if (d.magnitude > CfgRegionRadius.Value) return;
            if (_fCurrent == null)
                _fCurrent = typeof(RegionBlender).GetField("currentTargetRegion", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Region cur = _fCurrent != null ? _fCurrent.GetValue(rb) as Region : null;
            if (cur == _region) return;
            rb.SwitchRegion(_region);
            Plugin.Note("Cape Mercy: switching to the island's region (" + d.magnitude.ToString("F0") + " m from the centre; before: "
                        + (cur != null ? cur.gameObject.name : "none") + ").");
        }

        private static void MakeRegion(Transform root)
        {
            Transform sw = Refs.shiftingWorld;
            if (sw == null) return;
            Region src = null;
            foreach (Transform t in sw)
            {
                if (t == null || t.name != CfgRegionName.Value || t.gameObject == _regionGo) continue;
                src = t.GetComponent<Region>();
                if (src != null) break;
            }
            if (src == null)
            {
                _regionFailed = true;
                Plugin.Note("Cape Mercy: region '" + CfgRegionName.Value + "' not found, the island has no region of its own.");
                return;
            }
            try
            {
                GameObject go = UnityEngine.Object.Instantiate(src.gameObject, sw);
                go.name = src.gameObject.name;   // other mods look it up by name
                Vector3 pos = root.position;
                pos.y = src.transform.position.y;
                go.transform.position = pos;
                go.transform.rotation = src.transform.rotation;
                go.transform.localScale = Vector3.one;
                int spheres = 0;
                foreach (Collider c in go.GetComponents<Collider>())
                {
                    var sc = c as SphereCollider;
                    if (sc != null) { sc.center = Vector3.zero; sc.radius = CfgRegionRadius.Value; sc.isTrigger = true; spheres++; }
                    else c.enabled = false;
                }
                if (spheres == 0)
                {
                    var sc = go.AddComponent<SphereCollider>();
                    sc.isTrigger = true;
                    sc.radius = CfgRegionRadius.Value;
                }
                _regionGo = go;
                _region = go.GetComponent<Region>();
                Plugin.Note("Cape Mercy: own region created (a copy of '" + src.gameObject.name + "', radius " + CfgRegionRadius.Value.ToString("F0") + " m).");
                try { Plugin.Note("Cape Mercy: " + MakeArctic(go, _region) + "."); }
                catch (Exception ae) { Plugin.Note("ERROR: the arctic look of the region failed (the copied look stays): " + ae.Message); }
            }
            catch (Exception e)
            {
                _regionFailed = true;
                Plugin.Note("ERROR: the island's region was not created: " + e.Message);
            }
        }

        // ------------------------------------------------------------ arctic look

        // The copied region may point to the SAME WeatherSet / VolufogSet objects as the original
        // (Aestrin). We first give our region its own copies, so changing them does not touch Aestrin,
        // then make every palette colder, greyer and mistier.
        private static string MakeArctic(GameObject go, Region r)
        {
            if (CfgArctic == null || !CfgArctic.Value) return "arctic look switched off (the region looks like '" + CfgRegionName.Value + "')";
            string before = Describe(r.clearWeather);
            r.clearWeather = OwnWeather(go, r.clearWeather, "clear");
            r.cloudyWeather = OwnWeather(go, r.cloudyWeather, "cloudy");
            r.rainWeather = OwnWeather(go, r.rainWeather, "rain");
            r.stormWeather = OwnWeather(go, r.stormWeather, "storm");
            r.clearVolufog = OwnFog(go, r.clearVolufog, "clear");
            r.cloudyVolufog = OwnFog(go, r.cloudyVolufog, "cloudy");
            r.rainVolufog = OwnFog(go, r.rainVolufog, "rain");
            r.stormVolufog = OwnFog(go, r.stormVolufog, "storm");

            float des = Mathf.Clamp01(CfgDesaturate.Value), cool = Mathf.Clamp01(CfgCool.Value);
            float fog = Mathf.Clamp(CfgFog.Value, 0.2f, 5f), dim = Mathf.Clamp(CfgDim.Value, 0.2f, 1.5f);
            foreach (WeatherSet w in new[] { r.clearWeather, r.cloudyWeather, r.rainWeather, r.stormWeather })
            {
                if (w == null) continue;
                w.dayPalette = Arctic(w.dayPalette, des, cool, fog, dim);
                w.dawnPalette = Arctic(w.dawnPalette, des, cool, fog, dim);
                if (w.particles != null)
                    w.particles = new WeatherParticlesSettings
                    {
                        rainDensity = w.particles.rainDensity,
                        cloudDensity = w.particles.cloudDensity * Mathf.Lerp(1f, 1.25f, des),
                        cloudColor = Cold(w.particles.cloudColor, des, cool)
                    };
            }
            foreach (VolufogSet v in new[] { r.clearVolufog, r.cloudyVolufog, r.rainVolufog, r.stormVolufog })
            {
                if (v == null) continue;
                v.dayDensity *= fog; v.dawnDensity *= fog; v.nightDensity *= fog;
                v.daySaturation *= 1f - des; v.dawnSaturation *= 1f - des; v.nightSaturation *= 1f - des;
            }
            return "arctic region look (desaturation " + des.ToString("0.##") + ", coolness " + cool.ToString("0.##")
                + ", fog x" + fog.ToString("0.##") + ", sunlight x" + dim.ToString("0.##") + "); clear weather before: " + before
                + " | after: " + Describe(r.clearWeather);
        }

        private static WeatherSet OwnWeather(GameObject go, WeatherSet src, string name)
        {
            if (src == null) return null;
            WeatherSet w;
            if (src.transform.IsChildOf(go.transform)) w = src;   // the component is already our own copy
            else
            {
                var holder = new GameObject("weather " + name);
                holder.transform.SetParent(go.transform, false);
                w = holder.AddComponent<WeatherSet>();
                w.dayPalette = src.dayPalette;
                w.dawnPalette = src.dawnPalette;
                w.particles = src.particles;
            }
            // the sky materials are shared even in a cloned object: we always make our own
            if (w.dayPalette.skyMaterial != null) w.dayPalette.skyMaterial = UnityEngine.Object.Instantiate(w.dayPalette.skyMaterial);
            if (w.dawnPalette.skyMaterial != null) w.dawnPalette.skyMaterial = UnityEngine.Object.Instantiate(w.dawnPalette.skyMaterial);
            return w;
        }

        private static VolufogSet OwnFog(GameObject go, VolufogSet src, string name)
        {
            if (src == null) return null;
            if (src.transform.IsChildOf(go.transform)) return src;
            var holder = new GameObject("volufog " + name);
            holder.transform.SetParent(go.transform, false);
            VolufogSet v = holder.AddComponent<VolufogSet>();
            VolufogSet.LerpSets(ref v, src, src, 0f);   // copies every value
            return v;
        }

        private static OceanColorPalette Arctic(OceanColorPalette p, float des, float cool, float fog, float dim)
        {
            p.fog = Cold(p.fog, des, cool);
            p.ambientColor = Cold(p.ambientColor, des, cool);
            p.sunColor = Cold(p.sunColor, des * 0.7f, cool) * dim;
            // the water: pulled towards a deep, dark blue (not greyed, so it stays blue)
            float wd = Mathf.Clamp01(CfgWaterDark.Value);
            Color deep = ParseColor(CfgWaterColor.Value, new Color(0.01f, 0.04f, 0.12f));
            p.waterColor = ToWater(p.waterColor, deep, wd);
            p.surfaceColor = ToWater(p.surfaceColor, deep * 1.6f, wd * 0.8f);
            p.scatteringColor = ToWater(p.scatteringColor, deep * 1.3f, wd);
            p.fogDensity *= fog;
            p.skyLightIntensity *= dim;
            if (p.skyMaterial != null && p.skyMaterial.HasProperty("_SkyTint"))
                p.skyMaterial.SetColor("_SkyTint", Cold(p.skyMaterial.GetColor("_SkyTint"), des, cool));
            return p;
        }

        private static Color ToWater(Color c, Color deep, float t)
        {
            Color o = Color.Lerp(c, deep, t);
            o.a = c.a;
            return o;
        }

        // "#RRGGBB" or "r,g,b" (0-1); on error the fallback
        private static Color ParseColor(string s, Color fallback)
        {
            if (string.IsNullOrEmpty(s)) return fallback;
            Color c;
            if (ColorUtility.TryParseHtmlString(s.Trim(), out c)) return c;
            string[] a = s.Split(',');
            float r, g, b;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var ns = System.Globalization.NumberStyles.Float;
            if (a.Length == 3 && float.TryParse(a[0].Trim(), ns, inv, out r) && float.TryParse(a[1].Trim(), ns, inv, out g)
                && float.TryParse(a[2].Trim(), ns, inv, out b)) return new Color(r, g, b);
            return fallback;
        }

        // takes colour out (towards its own grey) and pushes it a little towards cold blue
        private static Color Cold(Color c, float des, float cool)
        {
            float l = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            Color g = new Color(l, l, l, c.a);
            Color o = Color.Lerp(c, g, des);
            Color tint = Color.Lerp(Color.white, new Color(0.90f, 0.97f, 1.10f), cool);
            return new Color(o.r * tint.r, o.g * tint.g, o.b * tint.b, c.a);
        }

        private static string Describe(WeatherSet w)
        {
            if (w == null) return "-";
            OceanColorPalette p = w.dayPalette;
            return "water " + p.waterColor + ", surface " + p.surfaceColor + ", scattering " + p.scatteringColor + "; fog " + p.fog + " density " + p.fogDensity.ToString("0.####") + ", sun " + p.sunColor
                + ", ambient " + p.ambientColor + ", temperature " + p.temperature.ToString("0.##") + ", tint " + p.tint.ToString("0.##");
        }
    }
}
