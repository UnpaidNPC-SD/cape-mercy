using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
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
        internal static ConfigEntry<bool> CfgArctic, CfgCalm, CfgSeasonLook;
        internal static ConfigEntry<float> CfgDesSummer, CfgCoolSummer, CfgFogSummer, CfgDimSummer;
        private static float _lookSnow = -1f;   // snow cover the current look was made for
        internal static ConfigEntry<float> CfgCalmDepth;
        internal static ConfigEntry<float> CfgDesaturate, CfgCool, CfgFog, CfgDim, CfgWaterDark;
        internal static ConfigEntry<string> CfgWaterColor;

        private static GameObject _regionGo;
        private static Region _region;
        private static Region _srcRegion;   // the region we copied (fallback when leaving)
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
            BetterStormQuarantine.BindConfig(Dev.File);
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
            // deep petrol turquoise (was slate blue #4A5E76); internal, the old ArcticWaterColor (#030A1F, near black) is retired
            CfgWaterColor = Dev.File.Bind("Environment", "ArcticSeaSlate", "#0F5E68",
                "The deep water colour the sea is pulled towards near the island (#RRGGBB).");
            CfgWaterDark = Dev.User.Bind("Environment", "ArcticWaterAmount", 0.75f,
                "How strongly the water is pulled towards that colour (0 = the region's own water, 1 = exactly that colour).");
            CfgSeasonLook = Dev.User.Bind("Environment", "ArcticFollowsSeason", true,
                "The island's look follows the season: in summer the lighter 'Summer' values below, in winter the values above.");
            CfgDesSummer = Dev.User.Bind("Environment", "ArcticDesaturationSummer", 0.25f,
                "Colour taken out in summer (see ArcticDesaturation for winter).");
            CfgCoolSummer = Dev.User.Bind("Environment", "ArcticCoolnessSummer", 0.35f,
                "Coldness in summer (see ArcticCoolness for winter).");
            CfgFogSummer = Dev.User.Bind("Environment", "ArcticFogMultiplierSummer", 1.2f,
                "Fog density multiplier in summer (see ArcticFogMultiplier for winter).");
            CfgDimSummer = Dev.User.Bind("Environment", "ArcticSunlightSummer", 1f,
                "Sunlight in summer (see ArcticSunlight for winter).");
        }

        // ------------------------------------------------------------ waves

        private static GameObject _cacheGo;

        // The capture is a picture of the floes too (shore foam round them): take a new one after the field has changed.
        // Nothing to do before the first capture (at the island's build the floes exist before it).
        internal static void RefreshWaveShelter(Transform root)
        {
            if (_cacheGo == null || root == null) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            UnityEngine.Object.DestroyImmediate(_cacheGo);
            _cacheGo = null;
            string s = BuildWaveShelter(root);
            Plugin.Note("Cape Mercy " + s + " (new floe field, " + sw.ElapsedMilliseconds + " ms).");
        }

        internal static string BuildWaveShelter(Transform root)
        {
            if (!CfgWaves.Value) return "wave shelter switched off";
            Type cacheT = Type.GetType("Crest.OceanDepthCache, Crest");
            if (cacheT == null) return "wave shelter: Crest.OceanDepthCache not found";
            if (Shader.Find("Crest/Inputs/Depth/Ocean Depth From Geometry") == null || Shader.Find("Crest/Inputs/Depth/Cached Depths") == null)
                return "wave shelter: Crest's depth shaders are not in the game";

            float size = Mathf.Clamp(CfgWaveArea.Value, 500f, 8000f);
            var go = new GameObject("Cape Mercy depth cache");
            _cacheGo = go;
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

        /// <summary>Centre (world position) and radius of the island's region, false before it exists.</summary>
        internal static bool RegionCircle(out Vector3 centre, out float radius)
        {
            centre = Vector3.zero; radius = 0f;
            if (_regionGo == null || CfgRegionRadius == null) return false;
            centre = _regionGo.transform.position; radius = CfgRegionRadius.Value;
            return true;
        }

        /// <summary>True once the island's own region exists (it is made after a load, when the island is built).</summary>
        internal static bool RegionStands { get { return _regionGo != null; } }

        /// <summary>Like PlayerInside, but also before the region exists: by the island's place on the map. False if no region will come.</summary>
        internal static bool PlayerExpectedInside()
        {
            if (_regionGo != null) return PlayerInside();
            if (_regionFailed || CfgRegion == null || !CfgRegion.Value || !Island.WillStand) return false;
            if (FloatingOriginManager.instance == null || !FindPlayer()) return false;
            Vector3 d = FloatingOriginManager.instance.ShiftingPosToRealPos(_player.position) - Island.RealCenter();
            d.y = 0f;
            return d.magnitude < CfgRegionRadius.Value;
        }

        private static bool FindPlayer()
        {
            if (_player != null) return true;
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) _player = p.transform;
            return _player != null;
        }

        /// <summary>True while the player is inside the island's region radius.</summary>
        internal static bool PlayerInside()
        {
            if (_regionGo == null || !FindPlayer()) return false;
            Vector3 d = _player.position - _regionGo.transform.position;
            d.y = 0f;
            return d.magnitude < CfgRegionRadius.Value;
        }

        internal static void Tick(Transform root)
        {
            if (root == null || CfgRegion == null || !CfgRegion.Value) return;
            if (!GameState.playing || GameState.currentlyLoading || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 2f;
            if (_regionGo == null && !_regionFailed) MakeRegion(root);
            if (_region == null) return;
            BetterStormQuarantine.TryPatch();
            UpdateDawnVariant();
            // season look: re-tint our own copies when the snow cover moved (about 2 % of the year is one step)
            float snowNow = CfgSeasonLook.Value ? Mathf.Clamp01(CapeMercySeason.Snow) : 1f;
            if (_dawnSets.Count > 0 && Mathf.Abs(snowNow - _lookSnow) >= 0.05f)
            {
                _lookSnow = snowNow;
                float lookDes, lookCool, lookFog, lookDim;
                SeasonLook(out lookDes, out lookCool, out lookFog, out lookDim);
                ApplyArcticLook(lookDes, lookCool, lookFog, lookDim);
                Plugin.Note("Cape Mercy: season look, snow " + snowNow.ToString("0.00") + " -> desaturation " + lookDes.ToString("0.00")
                            + ", coolness " + lookCool.ToString("0.00") + ", fog x" + lookFog.ToString("0.00") + ", sunlight x" + lookDim.ToString("0.00"));
            }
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
            if (_fCurrent == null)
                _fCurrent = typeof(RegionBlender).GetField("currentTargetRegion", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Region cur = _fCurrent != null ? _fCurrent.GetValue(rb) as Region : null;
            // the look itself (and handing it back further out): OwnBlend, every frame after the game's blend.
            // Switching starts at the outer edge of the fade (less a margin: no flapping).
            if (d.magnitude > CfgRegionRadius.Value + FadeM - 100f || cur == _region) return;
            rb.SwitchRegion(_region);
            Plugin.Note("Cape Mercy: switching to the island's region (" + d.magnitude.ToString("F0") + " m from the centre; before: "
                        + (cur != null ? cur.gameObject.name : "none") + ").");
        }

        // ------------------------------------------------------------ leaving the region

        // SwitchRegion alone is not enough: the game blends only within 45 km of the TARGET's centre, and the
        // BorderExpander mod (replaces UpdateBlend; performance mode) writes nothing when a blend is already complete,
        // e.g. after a teleport to the middle of a region. So around our island we write the look ourselves, every
        // frame: ours inside the radius, fading to the original over FadeM metres beyond it.
        private const float FadeM = 2000f;
        private static bool _ourLook;          // the blended region may still hold our values
        private static Region[] _originals;    // the game's own regions
        private static FieldInfo _fBlended;

        [HarmonyPatch(typeof(RegionBlender), "UpdateBlend")]
        private static class BlendPatch
        {
            private static void Postfix(RegionBlender __instance) 
            {
                try { OwnBlend(__instance); }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the region look: " + e); }
            }
        }

        private static void OwnBlend(RegionBlender rb)
        {
            if (_region == null || _regionGo == null) { _ourLook = false; _originals = null; return; }
            if (_fCurrent == null || _player == null) return;   // set by Tick
            Region cur = _fCurrent.GetValue(rb) as Region;
            if (cur == _region) _ourLook = true;
            if (!_ourLook) return;
            Vector3 d = _player.position - _regionGo.transform.position;
            d.y = 0f;
            float t = Mathf.InverseLerp(CfgRegionRadius.Value, CfgRegionRadius.Value + FadeM, d.magnitude);
            if (cur != _region && t < 1f) return;   // another region's trigger inside our fade: Tick takes it back
            if (_fBlended == null)
                _fBlended = typeof(RegionBlender).GetField("blendedRegion", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Region blended = _fBlended != null ? _fBlended.GetValue(rb) as Region : null;
            // another region's trigger may have been crossed meanwhile: then that one is the goal
            Region back = cur != _region ? cur : NearestOriginal(blended);
            if (blended == null || back == null) return;
            BlendRegion(blended, _region, back, t);
            if (t < 1f) return;
            _ourLook = false;
            if (cur == _region) rb.SwitchRegion(back);
            Plugin.Note("Cape Mercy: left the island's region (" + d.magnitude.ToString("F0") + " m), look back to '" + back.gameObject.name + "'.");
        }

        // Around the island the warm dawn / dusk palette only comes in before 8 h and after 16 h (the game, stretched by
        // BorderExpander at our latitude: 9.8 h / 14.2 h). Fades back to the game's own hours like the look does.
        private const float DayBorderHour = 8f;

        [HarmonyPatch(typeof(Sun), "Update")]
        private static class DayHoursPatch
        {
            private static void Postfix(Sun __instance, ref float ___dawnLerp)
            {
                try { Apply(__instance, ref ___dawnLerp); }
                catch (Exception e) { Plugin.NoteOnce("ERROR in the day hours: " + e); }
            }

            private static void Apply(Sun __instance, ref float ___dawnLerp)
            {
                if (_region == null || _regionGo == null || _player == null) return;
                Vector3 d = _player.position - _regionGo.transform.position;
                d.y = 0f;
                float away = Mathf.InverseLerp(CfgRegionRadius.Value, CfgRegionRadius.Value + FadeM, d.magnitude);
                if (away >= 1f) return;
                float border = Mathf.Lerp(DayBorderHour, __instance.dayBorder, away);
                float time = __instance.localTime;
                ___dawnLerp = time <= 12f ? Mathf.InverseLerp(border, __instance.dawnBorder, time)
                                          : Mathf.InverseLerp(24f - border, 24f - __instance.dawnBorder, time);
            }
        }

        private static Region NearestOriginal(Region blended)
        {
            if (_originals == null) _originals = UnityEngine.Object.FindObjectsOfType<Region>();
            Region best = null;
            float bestSq = float.MaxValue;
            foreach (Region r in _originals)
            {
                if (r == null || r == _region || r == blended || r.clearWeather == null) continue;
                Vector3 d = r.transform.position - _player.position;
                d.y = 0f;
                if (d.sqrMagnitude < bestSq) { bestSq = d.sqrMagnitude; best = r; }
            }
            return best != null ? best : _srcRegion;
        }

        // the same values RegionBlender.UpdateBlend mixes, but with our own weight
        private static void BlendRegion(Region into, Region a, Region b, float t)
        {
            WeatherSet.BlendSets(ref into.clearWeather, a.clearWeather, b.clearWeather, t);
            WeatherSet.BlendSets(ref into.cloudyWeather, a.cloudyWeather, b.cloudyWeather, t);
            WeatherSet.BlendSets(ref into.rainWeather, a.rainWeather, b.rainWeather, t);
            WeatherSet.BlendSets(ref into.stormWeather, a.stormWeather, b.stormWeather, t);
            VolufogSet.LerpSets(ref into.clearVolufog, a.clearVolufog, b.clearVolufog, t);
            VolufogSet.LerpSets(ref into.cloudyVolufog, a.cloudyVolufog, b.cloudyVolufog, t);
            VolufogSet.LerpSets(ref into.rainVolufog, a.rainVolufog, b.rainVolufog, t);
            VolufogSet.LerpSets(ref into.stormVolufog, a.stormVolufog, b.stormVolufog, t);
            into.stormRange = Mathf.Lerp(a.stormRange, b.stormRange, t);
            into.windChaos = Mathf.Lerp(a.windChaos, b.windChaos, t);
            into.windDirChaos = Mathf.Lerp(a.windDirChaos, b.windDirChaos, t);
            into.stormCount = Mathf.RoundToInt(Mathf.Lerp(a.stormCount, b.stormCount, t));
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
                _srcRegion = src;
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

            _dawnSets.Clear();
            _fogSets.Clear();
            _dawnVariant = -1;
            foreach (WeatherSet w in new[] { r.clearWeather, r.cloudyWeather, r.rainWeather, r.stormWeather })
            {
                if (w == null) continue;
                // snapshot of the game's own values BEFORE any tint: every later tint starts from these (so they never stack)
                var set = new DawnSet { W = w, Day0 = w.dayPalette, Dawn0 = w.dawnPalette, Particles0 = w.particles };
                set.DayMat = w.dayPalette.skyMaterial;
                set.DawnMat = w.dawnPalette.skyMaterial;
                // the game has ONE dawn palette for both sunrise and sunset; we keep two (morning / evening) and
                // swap them at noon / midnight (UpdateDawnVariant), when the day or the night palette fully rules
                set.EveMat = set.DawnMat != null ? UnityEngine.Object.Instantiate(set.DawnMat) : null;
                set.DayBase = SkyBase(set.DayMat);
                set.DawnBase = SkyBase(set.DawnMat);
                set.EveBase = SkyBase(set.EveMat);
                _dawnSets.Add(set);
            }
            foreach (VolufogSet v in new[] { r.clearVolufog, r.cloudyVolufog, r.rainVolufog, r.stormVolufog })
            {
                if (v == null) continue;
                _fogSets.Add(new FogBase { V = v, B = new[] { v.dayDensity, v.dawnDensity, v.nightDensity, v.daySaturation, v.dawnSaturation, v.nightSaturation } });
            }
            _lookSnow = CfgSeasonLook.Value ? Mathf.Clamp01(CapeMercySeason.Snow) : 1f;
            float des, cool, fog, dim;
            SeasonLook(out des, out cool, out fog, out dim);
            ApplyArcticLook(des, cool, fog, dim);
            return "arctic region look (desaturation " + des.ToString("0.##") + ", coolness " + cool.ToString("0.##")
                + ", fog x" + fog.ToString("0.##") + ", sunlight x" + dim.ToString("0.##") + "); clear weather before: " + before
                + " | after: " + Describe(r.clearWeather);
        }

        // The look for the current season: the summer values at snow 0, the winter values at snow 1.
        // With ArcticFollowsSeason off, or the season system off (snow 1), it is always the winter look.
        private static void SeasonLook(out float des, out float cool, out float fog, out float dim)
        {
            float snow = CfgSeasonLook.Value ? Mathf.Clamp01(CapeMercySeason.Snow) : 1f;
            des = Mathf.Lerp(Mathf.Clamp01(CfgDesSummer.Value), Mathf.Clamp01(CfgDesaturate.Value), snow);
            cool = Mathf.Lerp(Mathf.Clamp01(CfgCoolSummer.Value), Mathf.Clamp01(CfgCool.Value), snow);
            fog = Mathf.Lerp(Mathf.Clamp(CfgFogSummer.Value, 0.2f, 5f), Mathf.Clamp(CfgFog.Value, 0.2f, 5f), snow);
            dim = Mathf.Lerp(Mathf.Clamp(CfgDimSummer.Value, 0.2f, 1.5f), Mathf.Clamp(CfgDim.Value, 0.2f, 1.5f), snow);
        }

        // Re-tints OUR copies from the snapshot. Tinted() multiplies some values in place (exposure, fog density), so the
        // sky materials and volufog values are first put back to their snapshot values.
        private static void ApplyArcticLook(float des, float cool, float fog, float dim)
        {
            foreach (DawnSet s in _dawnSets)
            {
                WeatherSet w = s.W;
                if (w == null) continue;
                RestoreSky(s.DayMat, s.DayBase);
                RestoreSky(s.DawnMat, s.DawnBase);
                RestoreSky(s.EveMat, s.EveBase);
                w.dayPalette = Tinted(s.Day0, DayTone, des, cool, fog, dim);
                s.Morning = Tinted(s.Dawn0, MorningTone, des, cool, fog, dim);
                OceanColorPalette eve = s.Dawn0;
                eve.skyMaterial = s.EveMat;
                s.Evening = Tinted(eve, EveningTone, des, cool, fog, dim);
                w.dawnPalette = _dawnVariant == 1 ? s.Evening : s.Morning;
                if (s.Particles0 != null)
                    w.particles = new WeatherParticlesSettings
                    {
                        rainDensity = s.Particles0.rainDensity,
                        cloudDensity = s.Particles0.cloudDensity * Mathf.Lerp(1f, 1.25f, des),
                        cloudColor = Cold(s.Particles0.cloudColor, des, cool)
                    };
            }
            _seasonFog = fog;
            foreach (FogBase f in _fogSets)
            {
                VolufogSet v = f.V;
                float[] b = f.B;
                float k = fog * _weatherFog;
                v.dayDensity = b[0] * k; v.dawnDensity = b[1] * k; v.nightDensity = b[2] * k;
                // day / dawn saturation MUST stay 1: VolufogManager.SetSaturation keeps the strongest channel of the sun colour and
                // dims the other two, so our bluish day sun turning amber flipped the haze from cold to warm in one frame
                v.daySaturation = 1f; v.dawnSaturation = 1f; v.nightSaturation = b[5] * (1f - des);
            }
        }

        private static float _seasonFog = 1f, _weatherFog = 1f;

        /// <summary>Extra fog of the local weather (snowfall haze, later sea smoke / thaw fog) on OUR volufog copies only
        /// (1 = none). Cheap: only the densities are rewritten, and only when the value moved by 3 %.</summary>
        internal static void SetWeatherFog(float mult)
        {
            mult = Mathf.Clamp(mult, 0.1f, 6f);
            if (Mathf.Abs(mult - _weatherFog) < 0.03f && !(mult == 1f && _weatherFog != 1f)) return;
            _weatherFog = mult;
            foreach (FogBase f in _fogSets)
            {
                VolufogSet v = f.V;
                float[] b = f.B;
                if (v == null) continue;
                float k = _seasonFog * _weatherFog;
                v.dayDensity = b[0] * k; v.dawnDensity = b[1] * k; v.nightDensity = b[2] * k;
            }
        }

        internal static float WeatherFog { get { return _weatherFog; } }

        private static float[] SkyBase(Material m)
        {
            if (m == null) return null;
            return new[] { m.HasProperty("_Exposure") ? m.GetFloat("_Exposure") : 0f,
                           m.HasProperty("_AtmosphereThickness") ? m.GetFloat("_AtmosphereThickness") : 0f };
        }

        private static void RestoreSky(Material m, float[] b)
        {
            if (m == null || b == null) return;
            if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", b[0]);
            if (m.HasProperty("_AtmosphereThickness")) m.SetFloat("_AtmosphereThickness", b[1]);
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

        // One colour "mood" of the day (concept: docs/terrain-ice.md). Colours give the HUE only; the brightness
        // comes from the game's own palette (so rain / storm stay darker than clear weather), times the factor.
        private struct Tone
        {
            public Color fog, ambient, sun, sky;
            public float fogB, ambB, sunB, seaB, temp, thick, kMin, lightB, exposure;
            public Color skyTint;   // Skybox/Procedural _SkyTint, set directly (see Tinted)
        }

        private sealed class DawnSet
        {
            public WeatherSet W;
            public OceanColorPalette Morning, Evening, Day0, Dawn0;   // Day0 / Dawn0: the game's values (snapshot)
            public WeatherParticlesSettings Particles0;
            public Material DayMat, DawnMat, EveMat;
            public float[] DayBase, DawnBase, EveBase;                 // exposure, atmosphere thickness
        }
        private sealed class FogBase { public VolufogSet V; public float[] B; }
        private static readonly List<FogBase> _fogSets = new List<FogBase>();

        // morning/afternoon: cold, diffused steel-blue and grey-white light, pale grey-blue sky
        private static readonly Tone DayTone = new Tone
        {
            fog = new Color(0.60f, 0.70f, 0.80f), ambient = new Color(0.40f, 0.52f, 0.66f),
            sun = new Color(0.82f, 0.86f, 0.92f), sky = new Color(0.50f, 0.60f, 0.72f), skyTint = new Color(0.56f, 0.56f, 0.58f),
            fogB = 1f, ambB = 0.95f, sunB = 1f, seaB = 1f, temp = -10f, thick = 0.65f, kMin = 0f, lightB = 1f, exposure = 1f
        };
        // dawn: pale pink and blue
        private static readonly Tone MorningTone = new Tone
        {
            fog = new Color(0.68f, 0.70f, 0.84f), ambient = new Color(0.46f, 0.52f, 0.68f),
            sun = new Color(0.96f, 0.80f, 0.84f), sky = new Color(0.70f, 0.64f, 0.80f), skyTint = new Color(0.67f, 0.50f, 0.42f),
            fogB = 0.95f, ambB = 0.9f, sunB = 0.9f, seaB = 1.1f, temp = -5f, thick = 0.75f, kMin = 0f, lightB = 1f, exposure = 1f
        };
        // dusk: deep blue and amber (low amber sun)
        private static readonly Tone EveningTone = new Tone
        {
            fog = new Color(0.18f, 0.28f, 0.46f), ambient = new Color(0.20f, 0.29f, 0.46f),
            sun = new Color(1.00f, 0.60f, 0.24f), sky = new Color(0.20f, 0.30f, 0.52f), skyTint = new Color(0.40f, 0.48f, 0.64f),
            fogB = 0.7f, ambB = 1.0f, sunB = 0.8f, seaB = 0.7f, temp = -2f, thick = 0.9f, kMin = 0.92f, lightB = 1.3f, exposure = 0.9f
        };

        private static readonly List<DawnSet> _dawnSets = new List<DawnSet>();
        private static int _dawnVariant = -1;   // 0 morning, 1 evening
        private static bool _skyNoted;

        private static float Lum(Color c) { return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b; }

        // shifts c towards the target's hue (strength k), keeping its own brightness times 'bright'
        private static Color Hue(Color c, Color target, float k, float bright)
        {
            float l = Lum(c), tl = Mathf.Max(Lum(target), 0.01f);
            float m = l * bright / tl;
            return new Color(Mathf.Lerp(c.r, target.r * m, k), Mathf.Lerp(c.g, target.g * m, k), Mathf.Lerp(c.b, target.b * m, k), c.a);
        }

        private static OceanColorPalette Tinted(OceanColorPalette p, Tone t, float des, float cool, float fog, float dim)
        {
            float k = Mathf.Max(Mathf.Clamp01(0.55f + 0.4f * des), t.kMin);
            p.fog = Hue(p.fog, t.fog, k, t.fogB);
            p.ambientColor = Hue(p.ambientColor, t.ambient, k, t.ambB);
            Color sun = Hue(p.sunColor, t.sun, k, t.sunB);
            p.sunColor = new Color(sun.r * dim, sun.g * dim, sun.b * dim, sun.a);
            p.temperature = Mathf.Lerp(p.temperature, t.temp, Mathf.Clamp01(cool));
            // the water: pulled towards a dark slate blue (not greyed, so it stays blue)
            float wd = Mathf.Clamp01(CfgWaterDark.Value);
            Color deep = ParseColor(CfgWaterColor.Value, new Color(0.12f, 0.18f, 0.26f)) * t.seaB;
            p.waterColor = ToWater(p.waterColor, deep, wd);
            p.surfaceColor = ToWater(p.surfaceColor, deep * 1.6f, wd * 0.8f);
            p.scatteringColor = ToWater(p.scatteringColor, deep * 1.3f, wd);
            p.fogDensity *= fog;
            p.skyLightIntensity *= dim * t.lightB;
            Material m = p.skyMaterial;
            if (m != null)
            {
                string prop = m.HasProperty("_SkyTint") ? "_SkyTint" : (m.HasProperty("_Tint") ? "_Tint" : null);
                // the procedural sky turns _SkyTint into scattering wavelengths: neutral grey = the default BLUE sky, so a
                // "blue" tint makes the sky bluer, not greyer. The tint values are FIRST GUESSES (not calculated): tune them by the screenshots.
                if (prop != null) m.SetColor(prop, t.skyTint);
                if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", m.GetFloat("_Exposure") * t.exposure);
                // a thinner atmosphere makes a procedural sky paler (greyer), not deep blue
                if (m.HasProperty("_AtmosphereThickness"))
                    m.SetFloat("_AtmosphereThickness", Mathf.Lerp(m.GetFloat("_AtmosphereThickness"), t.thick, k));
                if (!_skyNoted)
                {
                    _skyNoted = true;
                    Plugin.Note("Cape Mercy: sky shader '" + m.shader.name + "', tint property: " + (prop ?? "NONE")
                                + ", _AtmosphereThickness: " + m.HasProperty("_AtmosphereThickness"));
                }
            }
            return p;
        }

        // sunrise and sunset share the game's single dawn palette: morning version before noon, evening after.
        // Swapped when the day palette (noon) or the night palette (midnight) fully rules, so no visible jump.
        private static void UpdateDawnVariant()
        {
            if (_dawnSets.Count == 0 || Sun.sun == null) return;
            int v = Sun.sun.localTime < 12f ? 0 : 1;
            if (v == _dawnVariant) return;
            _dawnVariant = v;
            foreach (DawnSet d in _dawnSets)
                if (d.W != null) d.W.dawnPalette = v == 0 ? d.Morning : d.Evening;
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
