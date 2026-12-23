using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // CAPE MERCY - the outer ice floe field.
    //
    //  - STATIC, FLOATING floes from the edge of the inner ice sheet out to about 5 km (a 10 km field):
    //    about 2.8 m thick (0.5 m above water), our own mesh: snow top + ice side walls (and bottoms).
    //  - Layout and shapes come from FloeLayout.cs (pure C#, the same code as the offline preview
    //    tools\FloePreview -> rajzok\jegtablak.png): the sea is cut into cells like real pack ice, packed fields and
    //    loose ice between them, lanes and leads of very different widths; three kinds (large smooth / broken /
    //    ridged), ridging on the west-north-west, large calm floes in the south.
    //  - Layout per save and per season (see 'seasonal state' below); FloeLayout seed 0 = the original fixed layout.
    //  - The floes are combined into 600 m chunks (fewer objects); a separate, simpler collider mesh per chunk.
    internal static class IceFloes
    {
        internal static ConfigEntry<bool> CfgOn;
        internal static ConfigEntry<float> CfgOuterR, CfgDensity, CfgThick;
        private static ConfigEntry<string> _cfgSnow, _cfgIce;
        private static ConfigEntry<float> _cfgMixLarge, _cfgMixBroken, _cfgMixRidged, _cfgRidgeSide, _cfgCalmSide,
            _cfgGapMin, _cfgGapMax, _cfgLeads, _cfgPack, _cfgSize;
        private static ConfigEntry<bool> _cfgBlocks, _cfgShadows;

        private const float SnowBright = 0.85f;

        /// <summary>Main menu: the floes' snow picture in the background (the sides use the ice sheet's material).</summary>
        internal static void PreparePictures(string dataDir)
        {
            if (!IslandIce.CfgOn.Value) return;
            IslandTerrain.PrepColor(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_Color.jpg"), SnowBright, late: true);
            IslandTerrain.PrepNormal(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_NormalGL.jpg"), late: true);
        }

        internal static void BindConfig(ConfigFile cfg)
        {
            CfgOn = cfg.Bind("IceFloes", "Enabled", true, "Whether there is an outer ice floe field.");
            CfgOuterR = cfg.Bind("IceFloes", "FieldRadius", 5000f, "Outer radius of the ice floe field in metres (5000 = a 10 km field).");
            CfgDensity = cfg.Bind("IceFloes", "Density", 0.6f, "Multiplier for the ice cover (0.5 = about half as many floes).");
            CfgThick = cfg.Bind("IceFloes", "Thickness", 5f, "Full thickness of the ice floes in metres (about 0.5 m stands out of the water).");
            _cfgSnow = cfg.Bind("IceFloes", "SnowTexture", "Snow007A", "Picture of the snow on top of the floes.");
            _cfgIce = cfg.Bind("IceFloes", "IceTexture", "Ice002", "Picture of the floes' sides (ice).");
            _cfgMixLarge = cfg.Bind("IceFloes", "MixLarge", 0.40f, "Share of the ice area: large, smooth, gently wavy floes.");
            _cfgMixBroken = cfg.Bind("IceFloes", "MixBroken", 0.35f, "Share of the ice area: broken floes (plates with cracks between them).");
            _cfgMixRidged = cfg.Bind("IceFloes", "MixRidged", 0.25f, "Share of the ice area: ridged / rafted floes (pressure ridges of ice blocks).");
            _cfgRidgeSide = cfg.Bind("IceFloes", "RidgeSideBearing", 295f, "The side where the ice is pressed and ridged (degrees from north, clockwise; 295 = west-north-west).");
            _cfgCalmSide = cfg.Bind("IceFloes", "CalmSideBearing", 180f, "The side with the large calm floes (180 = south).");
            _cfgGapMin = cfg.Bind("IceFloes", "LaneMin", 2.5f, "Narrowest water between floes in the packed fields (m).");
            _cfgGapMax = cfg.Bind("IceFloes", "LaneMax", 30f, "Widest water between floes in the loose ice (m).");
            _cfgLeads = cfg.Bind("IceFloes", "Leads", 1f, "Width of the long open leads through the field (0 = none).");
            _cfgPack = cfg.Bind("IceFloes", "PackLevel", 0.40f, "Lower = more of the field is packed ice, higher = more open water (0.3 .. 0.55).");
            _cfgSize = cfg.Bind("IceFloes", "SizeScale", 1f, "Multiplier for the floe sizes.");
            _cfgBlocks = cfg.Bind("IceFloes", "RidgeBlocks", false, "Tilted ice blocks on the pressure ridges (looks only; costs many vertices). Off = only the snowy ridge mound.");
            _cfgShadows = cfg.Bind("IceFloes", "CastShadows", false, "Whether the floes cast shadows (costly over a 10 km field; they still receive shadows).");
            BindSeasonConfig(cfg);
        }

        // the settings for FloeLayout (the Climate thread can later change Extent / Density / SizeScale for summer)
        internal static FloeParams Params(List<Vector2> others, float clearR)
        {
            var p = new FloeParams
            {
                OuterR = CfgOuterR.Value, Density = Mathf.Max(0f, CfgDensity.Value), Extent = 1f,
                MixLarge = Mathf.Max(0f, _cfgMixLarge.Value), MixBroken = Mathf.Max(0f, _cfgMixBroken.Value), MixRidged = Mathf.Max(0f, _cfgMixRidged.Value),
                RidgeBearing = _cfgRidgeSide.Value, CalmBearing = _cfgCalmSide.Value,
                GapMin = Mathf.Clamp(_cfgGapMin.Value, 1f, 20f), GapMax = Mathf.Clamp(_cfgGapMax.Value, 2f, 120f),
                Leads = Mathf.Max(0f, _cfgLeads.Value), PackLevel = Mathf.Clamp(_cfgPack.Value, 0.1f, 0.8f),
                SizeScale = Mathf.Clamp(_cfgSize.Value, 0.3f, 3f), ClearR = clearR,
                InnerEdgeR = IslandIce.InnerEdgeR, ChannelCenter = IslandIce.ChannelCenter,
            };
            foreach (Vector2 o in others) p.Others.Add(new FV2(o.x, o.y));
            return p;
        }

        private const float SnowTile = 8f;
        private static float IceTile { get { return Mathf.Max(1f, IslandIce.WallTile); } }   // the same as the ice sheet's wall

        private static long Key(int i, int j) { return ((long)i << 32) ^ (uint)j; }

        private static List<Vector3> V3(List<FV3> l) { var o = new List<Vector3>(l.Count); foreach (FV3 v in l) o.Add(new Vector3(v.x, v.y, v.z)); return o; }

        // ------------------------------------------------------------ material

        private static Material MakeMat(Texture2D tex, Texture2D nrm, float gloss, string name)
        {
            Material src = null;
            if (Refs.islands != null)
                foreach (Transform t in Refs.islands)
                {
                    if (t == null || src != null) continue;
                    foreach (MeshRenderer mr in t.GetComponentsInChildren<MeshRenderer>(true))
                        if (mr != null && mr.name.StartsWith("island_terrain_original") && mr.sharedMaterial != null
                            && mr.sharedMaterial.mainTexture != null) { src = mr.sharedMaterial; break; }
                }
            Shader std = Shader.Find("Standard");
            Material m = std != null ? new Material(std) : (src != null ? new Material(src) : null);
            if (m == null) return null;
            m.name = "cape mercy " + name;
            m.mainTexture = tex;
            m.mainTextureScale = Vector2.one;
            m.mainTextureOffset = Vector2.zero;
            m.color = Color.white;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_DetailAlbedoMap")) m.SetTexture("_DetailAlbedoMap", null);
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        // the floes' snow material for other builders (the wreck's pressure ridge)
        internal static Material SnowMaterial(string dataDir)
        {
            return MakeMat(IslandTerrain.LoadColor(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_Color.jpg"), 0.85f, new Color(0.8f, 0.82f, 0.86f), "floe snow"),
                           IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_NormalGL.jpg"), "floe snow"), 0.05f, "wreck ridge snow");
        }

        // ------------------------------------------------------------ seasonal state (per save)
        //
        //  - The save keeps the BUILT state in GameState.modData ("CapeMercy.Floes" = "1|seed|iceYear|step|steps|melting").
        //  - On load the saved state is rebuilt EXACTLY (a player standing on a floe stays safe); the field catches up
        //    with the date only while the player and the camera are RebuildDistance+ away (worker thread + a few chunks
        //    per frame, then the old field is swapped out).
        //  - No saved state (new game, older save): a new random seed, the date's state, boats kept clear.

        private struct FloeState
        {
            public uint Seed; public int Year, Step; public bool Melting;
            public bool Same(FloeState o) { return Seed == o.Seed && Year == o.Year && Step == o.Step && Melting == o.Melting; }
            public override string ToString() { return "seed " + Seed + ", ice year " + Year + ", step " + Step + "/" + (Steps - 1) + (Melting ? ", melting" : ", freezing"); }
        }

        private sealed class ChunkBuf { public long Key; public Vector3 Origin; public FloeMeshBuf B; }

        private sealed class Job
        {
            public FloeState State; public FloeParams P; public float Thick; public bool Blocks; public string Why;
            public volatile bool Done; public Exception Error;
            public List<FloeSpot> Floes; public string Layout; public long PlaceMs;
            public readonly List<ChunkBuf> Chunks = new List<ChunkBuf>();
            public GameObject Parent; public int Next, Verts, Tris, CVerts;
            public System.Diagnostics.Stopwatch Sw;
        }

        private const string SaveKey = "CapeMercy.Floes";
        private static ConfigEntry<bool> _cfgSeasonal, _cfgEachYear;
        private static ConfigEntry<float> _cfgSummerR, _cfgSummerDens, _cfgRebuildDist, _cfgKeepMargin;
        private static ConfigEntry<int> _cfgSteps, _cfgFixedSeed, _cfgChunksPerFrame;
        private static ConfigEntry<KeyCode> _cfgTestKey;

        private static Transform _root;
        private static List<Vector2> _others;
        private static float _clearR;
        private static Material _snowMat, _iceMat;
        private static string _texInfo = "";
        private static GameObject _field;
        private static FloeState _built;
        private static bool _haveBuilt;
        private static uint _saveSeed;
        private static Job _job;
        private static object _modDataRef;
        private static bool _wasLoading;
        private static float _nextCheck, _nextWrite, _retryAt;
        private static int _testStep = -1;
        private static string _waitNote = "";
        private static Transform _player;

        /// <summary>How far the built field reaches (m from the island centre, north); the sounds and the wave calm use it.</summary>
        internal static float CurrentReach { get; private set; } = 5000f;

        internal static void BindSeasonConfig(ConfigFile cfg)
        {
            _cfgSeasonal = cfg.Bind("IceFloes", "Seasonal", true, "The floe field follows the season (winter: full field, summer: smaller and sparser).");
            _cfgSummerR = cfg.Bind("IceFloes", "SummerRadius", 2700f, "Outer radius of the floe field in summer (m).");
            _cfgSummerDens = cfg.Bind("IceFloes", "SummerDensity", 0.5f, "Ice cover multiplier in summer (1 = like winter).");
            _cfgSteps = cfg.Bind("IceFloes", "SeasonSteps", 5, "Number of field sizes between summer and winter (2..9).");
            _cfgRebuildDist = cfg.Bind("IceFloes", "RebuildDistance", 8000f, "The field is rebuilt for a new season only while the player and the camera are this far from the island (m).");
            _cfgEachYear = cfg.Bind("IceFloes", "NewLayoutEachYear", true, "A new layout every ice year (the ice year starts in the middle of summer).");
            _cfgFixedSeed = cfg.Bind("IceFloes", "FixedSeed", -1, "-1 = a random seed per save (kept in the save); 0 = the original fixed layout; above 0 = this seed.");
            _cfgKeepMargin = cfg.Bind("IceFloes", "BoatClearance", 15f, "Water kept free round boats when a new field is built (m beyond the hull).");
            _cfgChunksPerFrame = cfg.Bind("IceFloes", "ChunksPerFrame", 2, "Field rebuild during the game: this many 600 m chunks are made per frame.");
            _cfgTestKey = cfg.Bind("IceFloes", "TestKey", KeyCode.F11, "For testing: steps the field size winter -> summer -> by the date, rebuilt at once (None = off).");
        }

        private static int Steps { get { return _cfgSteps == null ? 5 : Mathf.Clamp(_cfgSteps.Value, 2, 9); } }

        private static uint LayoutSeed(FloeState s)
        {
            if (s.Seed == 0) return 0;
            // every season step has its own layout (drift ice moves); the same step while melting differs too
            uint h = s.Seed ^ ((uint)s.Year * 0x27D4EB2Du) ^ ((uint)(s.Step + 1) * 0x9E3779B1u);
            if (s.Melting) h ^= 0x85EBCA6Bu;
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15;
            return h == 0 ? 1u : h;
        }

        private static FloeParams ParamsFor(FloeState s)
        {
            FloeParams p = Params(_others ?? new List<Vector2>(), _clearR);
            float t = (float)s.Step / (Steps - 1);
            float inner = IslandIce.CfgRadius.Value;
            float radius = Mathf.Lerp(Mathf.Clamp(_cfgSummerR.Value, inner + 300f, p.OuterR), p.OuterR, t);
            p.Extent = Mathf.Clamp01((radius - inner) / Mathf.Max(1f, p.OuterR - inner));
            p.Density *= Mathf.Lerp(Mathf.Clamp(_cfgSummerDens.Value, 0.05f, 1f), 1f, t);
            p.Seed = LayoutSeed(s);
            return p;
        }

        // the state the date asks for (with hysteresis round the step borders)
        private static FloeState Target()
        {
            float snow; int year; bool melting;
            CapeMercySeason.IceClock(out snow, out year, out melting);
            int n = Steps;
            var t = new FloeState { Seed = _saveSeed, Year = _cfgEachYear.Value ? year : 0 };
            if (_testStep >= 0 && Dev.Tools) t.Step = Mathf.Min(_testStep, n - 1);
            else if (!_cfgSeasonal.Value) t.Step = n - 1;
            else
            {
                float raw = Mathf.Clamp01(snow) * (n - 1);
                int cur = _haveBuilt ? _built.Step : -1;
                t.Step = cur >= 0 && Mathf.Abs(raw - cur) < 0.6f ? cur : Mathf.Clamp(Mathf.RoundToInt(raw), 0, n - 1);
            }
            // the half changes only together with the step: no rebuild at mid-winter while the size stays
            t.Melting = _haveBuilt && _built.Step == t.Step && _built.Year == t.Year ? _built.Melting : melting;
            return t;
        }

        private static uint NewSeed()
        {
            if (_cfgFixedSeed.Value >= 0) return (uint)_cfgFixedSeed.Value;
            uint s = (uint)Guid.NewGuid().GetHashCode();
            return s == 0 ? 1u : s;
        }

        // the state kept in the save; false if there is none (or it cannot be read)
        private static bool Restore(out FloeState s)
        {
            s = new FloeState();
            string v;
            if (GameState.modData == null || !GameState.modData.TryGetValue(SaveKey, out v) || string.IsNullOrEmpty(v)) return false;
            string[] a = v.Split('|');
            uint seed; int year, step, steps;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            const System.Globalization.NumberStyles I = System.Globalization.NumberStyles.Integer;
            if (a.Length < 5 || a[0] != "1" || !uint.TryParse(a[1], I, inv, out seed) || !int.TryParse(a[2], I, inv, out year)
                || !int.TryParse(a[3], I, inv, out step) || !int.TryParse(a[4], I, inv, out steps) || steps < 2 || step < 0 || step >= steps)
            {
                Plugin.Note("ice floes: the saved field '" + v + "' cannot be read, a new one is made.");
                return false;
            }
            int n = Steps;
            if (steps != n) step = Mathf.Clamp(Mathf.RoundToInt((float)step * (n - 1) / (steps - 1)), 0, n - 1);
            if (_cfgFixedSeed.Value >= 0) seed = (uint)_cfgFixedSeed.Value;
            s.Seed = seed; s.Year = year; s.Step = step;
            s.Melting = a.Length > 5 && a[5] == "1";
            return true;
        }

        private static void Write()
        {
            if (!_haveBuilt || GameState.modData == null) return;
            try
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                GameState.modData[SaveKey] = "1|" + _built.Seed.ToString(inv) + "|" + _built.Year.ToString(inv) + "|"
                    + _built.Step.ToString(inv) + "|" + Steps.ToString(inv) + "|" + (_built.Melting ? "1" : "0");
            }
            catch (Exception e) { Plugin.NoteOnce("ERROR: the ice floe field cannot be written to the save: " + e.Message); }
        }

        // boats' hulls (and the player, if asked) as circles in the island's own coordinates
        private static void KeepClear(FloeParams p, bool player)
        {
            float margin = Mathf.Max(0f, _cfgKeepMargin.Value);
            float far = p.OuterR + 300f;
            foreach (BoatRefs b in UnityEngine.Object.FindObjectsOfType<BoatRefs>())
            {
                if (b == null) continue;
                Bounds bb = new Bounds(b.transform.position, Vector3.zero);
                foreach (Collider c in b.GetComponentsInChildren<Collider>())
                    if (c != null && !c.isTrigger && c.enabled) bb.Encapsulate(c.bounds);
                Vector3 lp = _root.InverseTransformPoint(bb.center);
                if (new Vector2(lp.x, lp.z).magnitude > far) continue;
                float r = Mathf.Clamp(Mathf.Max(bb.extents.x, bb.extents.z), 4f, 60f) + margin;
                p.Keep.Add(new FV3(lp.x, r, lp.z));
            }
            Transform pl = Player();
            if (player && pl != null)
            {
                Vector3 lp = _root.InverseTransformPoint(pl.position);
                p.Keep.Add(new FV3(lp.x, 8f + margin, lp.z));
            }
        }

        private static Transform Player()
        {
            if (_player == null) { GameObject g = GameObject.FindWithTag("Player"); _player = g != null ? g.transform : null; }
            return _player;
        }

        // both the player and the camera are far from the island
        private static bool FarAway()
        {
            float lim = Mathf.Max(1000f, _cfgRebuildDist.Value);
            Transform pl = Player();
            Camera cam = Plugin.MainCam;
            foreach (Transform t in new[] { pl, cam != null ? cam.transform : null })
            {
                if (t == null) continue;
                Vector3 d = t.position - _root.position;
                if (new Vector2(d.x, d.z).magnitude < lim) return false;
            }
            return pl != null || cam != null;
        }

        // ------------------------------------------------------------ building

        // Called once by Island when the ice is built (after the save is loaded).
        internal static string Build(Transform root, List<Vector2> others, float clearR, string dataDir)
        {
            _root = root; _others = others; _clearR = clearR;
            _field = null; _job = null; _haveBuilt = false; _player = null; _testStep = -1;
            _modDataRef = GameState.modData; _wasLoading = false;

            string sf = IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_Color.jpg");
            string jf = IslandTerrain.FindFile(dataDir, _cfgIce.Value, "_Color.jpg");
            _snowMat = MakeMat(IslandTerrain.LoadColor(sf, SnowBright, new Color(0.8f, 0.82f, 0.86f), "floe snow"),
                                       IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgSnow.Value, "_NormalGL.jpg"), "floe snow"),
                                       0.05f, "floe snow");
            // the sides use the ice sheet's wall material (the same colour); our own only if there is no ice sheet
            _iceMat = IslandIce.WallMaterial != null ? IslandIce.WallMaterial : MakeMat(IslandTerrain.LoadColor(jf, 1f, new Color(0.45f, 0.55f, 0.62f), "floe ice",
                                                              new Color(0.70f, 0.86f, 1.0f), 0.85f),
                                      IslandTerrain.LoadNormal(IslandTerrain.FindFile(dataDir, _cfgIce.Value, "_NormalGL.jpg"), "floe ice"),
                                      0.45f, "floe ice");
            if (_snowMat == null || _iceMat == null) throw new Exception("no shader found for the ice floes");
            _texInfo = "snow: " + (sf != null ? System.IO.Path.GetFileName(sf) : "NONE") + ", ice: " + (jf != null ? System.IO.Path.GetFileName(jf) : "NONE")
                + "; shader: " + _snowMat.shader.name;
            return BuildLate();
        }

        // the first field of a game: computed on a worker thread, its objects made a few per frame (Pump)
        private static string BuildLate()
        {
            FloeState s;
            bool fresh = !Restore(out s);
            if (fresh) { _saveSeed = NewSeed(); _haveBuilt = false; s = Target(); }
            else _saveSeed = s.Seed;
            Job j = NewJob(s, fresh, fresh ? "new field (none in the save)" : "restored from the save");
            _job = j;
            var th = new System.Threading.Thread(() => Compute(j)) { IsBackground = true, Name = "Cape Mercy floes", Priority = System.Threading.ThreadPriority.BelowNormal };
            th.Start();
            return "ice floe field: " + j.Why + "; " + s + ", being made in the background (the report follows)";
        }

        // the saved state (or a new one) at once, on the main thread
        private static string BuildNow()
        {
            FloeState s;
            bool fresh = !Restore(out s);
            if (fresh) { _saveSeed = NewSeed(); _haveBuilt = false; s = Target(); }
            else _saveSeed = s.Seed;
            Job j = NewJob(s, fresh, fresh ? "new field (none in the save)" : "restored from the save");
            Compute(j);
            if (j.Error != null) throw j.Error;
            while (j.Next < j.Chunks.Count) MakeChunk(j);
            return Finish(j);
        }

        private static Job NewJob(FloeState s, bool keepPlayer, string why)
        {
            var j = new Job { State = s, P = ParamsFor(s), Thick = Mathf.Clamp(CfgThick.Value, 1f, 6f), Blocks = _cfgBlocks.Value, Why = why,
                              Sw = System.Diagnostics.Stopwatch.StartNew() };
            try { KeepClear(j.P, keepPlayer); }
            catch (Exception e) { Plugin.NoteOnce("ice floes: boats could not be listed (" + e.Message + "), no clearance round them"); }
            return j;
        }

        // layout + mesh buffers: pure C#, may run on a worker thread
        private static void Compute(Job j)
        {
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                j.Floes = FloeLayout.Place(j.P, out j.Layout);
                j.PlaceMs = sw.ElapsedMilliseconds;
                const float Chunk = 600f;
                var chunks = new Dictionary<long, List<FloeSpot>>();
                foreach (FloeSpot f in j.Floes)
                {
                    long key = Key((int)Math.Floor(f.x / Chunk), (int)Math.Floor(f.z / Chunk));
                    List<FloeSpot> l;
                    if (!chunks.TryGetValue(key, out l)) { l = new List<FloeSpot>(); chunks[key] = l; }
                    l.Add(f);
                }
                foreach (var kv in chunks)
                {
                    var b = new FloeMeshBuf { SnowTile = SnowTile, IceTile = IceTile, RidgeBlocks = j.Blocks };
                    var fo = new FV3(kv.Value[0].x, 0f, kv.Value[0].z);
                    foreach (FloeSpot f in kv.Value) FloeLayout.AddFloe(b, f, fo, j.Thick);
                    j.Chunks.Add(new ChunkBuf { Key = kv.Key, Origin = new Vector3(fo.x, 0f, fo.z), B = b });
                }
            }
            catch (Exception e) { j.Error = e; }
            finally { j.Done = true; }
        }

        // one chunk's Unity objects (main thread)
        private static void MakeChunk(Job j)
        {
            if (j.Parent == null)
            {
                j.Parent = new GameObject("Cape Mercy ice floes (building)");
                j.Parent.SetActive(false);
                j.Parent.transform.SetParent(_root, false);
                // the ice tide's current move is already in it (IceTide takes the height it finds as moved)
                j.Parent.transform.localPosition = new Vector3(0f, IceTide.Offset, 0f);
            }
            ChunkBuf c = j.Chunks[j.Next++];
            FloeMeshBuf b = c.B;
            var mesh = new Mesh { name = "cape mercy floes" };
            mesh.indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(V3(b.v));
            var uvs = new List<Vector2>(b.uv.Count);
            foreach (FV2 u in b.uv) uvs.Add(new Vector2(u.x, u.z));
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(b.top, 0);
            mesh.SetTriangles(b.side, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            j.Verts += b.v.Count; j.Tris += (b.top.Count + b.side.Count) / 3;

            var go = new GameObject("floes " + c.Key);
            go.layer = 14; go.tag = "Terrain";
            go.transform.SetParent(j.Parent.transform, false);
            go.transform.localPosition = c.Origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { _snowMat, _iceMat };
            mr.shadowCastingMode = _cfgShadows.Value ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            // collider: the plates, mounds and walls only (no blocks, no bottoms)
            var cmesh = new Mesh { name = "cape mercy floes collider" };
            cmesh.indexFormat = b.cv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            cmesh.SetVertices(V3(b.cv));
            cmesh.SetTriangles(b.ct, 0);
            cmesh.RecalculateBounds();
            j.CVerts += b.cv.Count;
            go.AddComponent<MeshCollider>().sharedMesh = cmesh;
            c.B = null;   // free the buffers
        }

        // swap the new field in, the old one (and its meshes) out
        private static string Finish(Job j)
        {
            if (j.Parent == null) MakeEmptyParent(j);
            GameObject old = _field;
            if (old != null) { old.name = "Cape Mercy ice floes (old)"; old.SetActive(false); DestroyField(old); }   // hidden at once: Destroy is late
            j.Parent.name = "Cape Mercy ice floes";
            j.Parent.SetActive(true);
            _field = j.Parent;
            _built = j.State; _haveBuilt = true;
            CurrentReach = FloeLayout.Reach(j.P);
            try { CapeMercyEnv.RefreshWaveShelter(_root); }
            catch (Exception e) { Plugin.Note("ERROR: the wave shelter was not renewed: " + e); }
            _nextWrite = 0f;
            Write();
            int small = 0, mid = 0, big = 0;
            foreach (FloeSpot f in j.Floes) { if (f.r >= 25f) big++; else if (f.r >= 13f) mid++; else small++; }
            return "ice floe field (" + j.Why + "; " + j.State + "): " + j.Layout + "; sizes: radius >= 25 m " + big + ", 13-25 m " + mid + ", < 13 m " + small
                + "; layout " + j.PlaceMs + " ms; " + j.Chunks.Count + " chunks, " + j.Verts + " vertices, " + j.Tris + " triangles, collider " + j.CVerts
                + " vertices; thickness " + j.Thick.ToString("F1") + " m; " + _texInfo + "; " + j.Sw.ElapsedMilliseconds + " ms";
        }

        private static void MakeEmptyParent(Job j)
        {
            j.Parent = new GameObject("Cape Mercy ice floes (building)");
            j.Parent.SetActive(false);
            j.Parent.transform.SetParent(_root, false);
            j.Parent.transform.localPosition = new Vector3(0f, IceTide.Offset, 0f);
        }

        // meshes are not freed with their objects: destroy them too
        private static void DestroyField(GameObject g)
        {
            foreach (MeshFilter mf in g.GetComponentsInChildren<MeshFilter>(true))
                if (mf != null && mf.sharedMesh != null) UnityEngine.Object.Destroy(mf.sharedMesh);
            foreach (MeshCollider mc in g.GetComponentsInChildren<MeshCollider>(true))
                if (mc != null && mc.sharedMesh != null) UnityEngine.Object.Destroy(mc.sharedMesh);
            UnityEngine.Object.Destroy(g);
        }

        private static void StartAsync(FloeState s, string why)
        {
            Job j = NewJob(s, false, why);
            _job = j;
            var th = new System.Threading.Thread(() => Compute(j)) { IsBackground = true, Name = "Cape Mercy floes", Priority = System.Threading.ThreadPriority.BelowNormal };
            th.Start();
            Plugin.Note("ice floes: rebuilding the field (" + why + "): " + _built + " -> " + s + ".");
        }

        // ------------------------------------------------------------ every frame (Island.Tick)

        internal static void Tick()
        {
            if (_root == null || CfgOn == null || !CfgOn.Value || _cfgSeasonal == null) return;
            if (GameState.currentlyLoading)
            {
                _wasLoading = true;
                if (_job != null) { if (_job.Parent != null) DestroyField(_job.Parent); _job = null; }   // the worker's result is dropped
                return;
            }
            if (!GameState.playing) return;
            if (_job != null) { Pump(); return; }

            // a save was loaded while the island stayed: rebuild what that save holds
            if (_wasLoading || !ReferenceEquals(_modDataRef, GameState.modData))
            {
                _wasLoading = false; _modDataRef = GameState.modData;
                FloeState s;
                bool have = Restore(out s);
                if (!have || !_haveBuilt || !s.Same(_built))
                {
                    try { Plugin.Note("Cape Mercy " + BuildNow() + " (save loaded)."); }
                    catch (Exception e) { Plugin.Note("ERROR: the floe field was not rebuilt after loading: " + e); _retryAt = Time.unscaledTime + 60f; }
                }
                return;
            }

            if (_cfgTestKey.Value != KeyCode.None && Dev.KeyDown(_cfgTestKey.Value))
            {
                int n = Steps;
                _testStep = _testStep < 0 ? n - 1 : _testStep - 1;   // winter .. summer, then back to the date (-1)
                FloeState t = Target();
                Plugin.Note("ice floes (test key): " + (_testStep >= 0 ? "step " + _testStep + "/" + (n - 1) : "by the date again") + ".");
                if (!_haveBuilt || !t.Same(_built)) StartAsync(t, "test key");
                return;
            }

            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 2f;
            if (Time.unscaledTime >= _nextWrite) { _nextWrite = Time.unscaledTime + 10f; Write(); }
            if (!_haveBuilt || Time.unscaledTime < _retryAt) return;
            FloeState want = Target();
            if (want.Same(_built)) { _waitNote = ""; return; }
            if (!FarAway())
            {
                string w = want.ToString();
                if (w != _waitNote) { _waitNote = w; Plugin.Note("ice floes: the season asks for " + w + " (built: " + _built + "); rebuilt when you are "
                    + _cfgRebuildDist.Value.ToString("F0") + " m+ away."); }
                return;
            }
            StartAsync(want, "season / year changed");
        }

        private static void Pump()
        {
            Job j = _job;
            if (!j.Done) return;
            if (j.Error != null)
            {
                _job = null; _retryAt = Time.unscaledTime + 60f;
                if (j.Parent != null) DestroyField(j.Parent);
                Plugin.Note("ERROR: the floe field could not be rebuilt (retry in 60 s): " + j.Error);
                return;
            }
            int per = Mathf.Clamp(_cfgChunksPerFrame.Value, 1, 50);
            for (int i = 0; i < per && j.Next < j.Chunks.Count; i++) MakeChunk(j);
            if (j.Next < j.Chunks.Count) return;
            _job = null;
            try { IslandRange.AtFullHeight(() => Plugin.Note("Cape Mercy " + Finish(j) + ".")); }   // the wave shelter reads the land
            catch (Exception e) { _retryAt = Time.unscaledTime + 60f; Plugin.Note("ERROR: the new floe field could not be swapped in: " + e); }
        }
    }
}
