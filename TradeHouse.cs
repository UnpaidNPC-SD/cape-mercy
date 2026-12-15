using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The trading house and warehouse at the dock ("Kereskedőház és raktár", the user's 1:100 drawing):
    //   18 x 9 m, eaves 4.5 m and ridge 7.2 m above the ground, roof ~31-35 degrees, a 2.4 m porch along the
    //   long front side (facing the dock), on a 0.6 m stone plinth. Two rooms: the trading house (7.5 m, west)
    //   and the warehouse / goods receiving room (10.5 m, east), a door between them.
    // It can be walked into: the floor, walls, roof, steps and ramp have colliders, the doors stand open.
    // Inside: counter with the port's trade ledger, desk, stove, shelves; barrels and crates are static copies
    // of the game's own item models (only their looks, they are not items). The port's warehouse area
    // (bought goods appear there, goods are sold from there) is the warehouse room.
    // Local frame of the building: x along the long side (west -> east), +z = the front (dock side), y = 0 the floor.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgOn, _cfgFireplace;
        private static ConfigEntry<float> _cfgX, _cfgZ, _cfgBearing, _cfgFloor;

        // The trading house is built mirrored (x -> -x): seen from the dock the trading house is on the LEFT (east),
        // the warehouse on the right (west), as in the user's drawing. The layout code below is written unmirrored.
        private const bool TradeMirror = true;
        private static bool _mirror;
        private static Vector3 MX(Vector3 p, bool on) { return on ? new Vector3(-p.x, p.y, p.z) : p; }
        private static Quaternion MQ(Quaternion q) { return _mirror ? new Quaternion(q.x, -q.y, -q.z, q.w) : q; }

        // the building's measurements (local)
        private const float L = 18f, W = 9f, WallT = 0.2f, Eave = 3.9f, Ridge = 6.6f, PartX = -1.5f;
        private const float PorchD = 2.4f, PorchWallY = 3.4f, PorchSlope = 15f;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("TradeHouse", "Enabled", true, "The trading house and warehouse at the dock (the port's ledger and warehouse area move into it).");
            _cfgX = cfg.Bind("TradeHouse", "X3", -115f, "Middle of the building: metres east of the island's centre (the harbour master plan, rajzok\\kikoto_elrendezes.svg: the market square in the middle, the trading house on its west side, the market hall at its back, the inn on its east side; the waterfront houses gable to the water).");
            _cfgZ = cfg.Bind("TradeHouse", "Z2", 118f, "Middle of the building (without the porch): metres north of the island's centre.");
            _cfgBearing = cfg.Bind("TradeHouse", "FrontBearing2", 90f, "The long front side with the porch faces this direction (0 = north; 90 = east, onto the market square: the warehouse end is at the dock, the gable to the water).");
            _cfgFloor = cfg.Bind("TradeHouse", "FloorHeight", 2.0f, "Height of the floor above the sea (the dock's ice is at about 1.15 m).");
            BindDoorsConfig();
            BindTradePropsConfig(cfg);
            BindMarketConfig(cfg);
            BindDwellingConfig(cfg);
            _cfgFireplace = cfg.Bind("TradeHouse", "Fireplace", true, "A brick fireplace with a chimney (and smoke) in the trading room, against the partition right of its door (the user's F9); independent of [Buildings] Chimneys.");
            BindHarbourConfig(cfg);
        }

        internal static bool Active { get { return _cfgOn != null && _cfgOn.Value; } }
        internal static float FloorY { get { return _cfgFloor.Value; } }
        internal static Quaternion Rot { get { return Quaternion.Euler(0f, _cfgBearing.Value, 0f); } }
        internal static float Yaw { get { return _cfgBearing.Value; } }

        // building-local -> island-local
        internal static Vector3 ToIsland(Vector3 local)
        {
            return new Vector3(_cfgX.Value, FloorY, _cfgZ.Value) + Rot * local;
        }

        // the port's warehouse area: the warehouse room (island-local centre on the floor, size)
        internal static Vector3 WarehouseLocal { get { return new Vector3((float)((-TradeHousePlan.L / 2 + BuildingRules.WallT + TradeHousePlan.PartX - BuildingRules.WallT / 2) / 2), 0f, 0f); } }
        internal static Vector3 WarehouseSize { get { return new Vector3(L * 0.5f - PartX - 0.45f, 2.6f, W - 0.5f); } }
        private const float CounterH = 1.0f;

        // no stones here (IslandRocks asks this; the dock zone is already free of stones)
        internal static bool Blocks(float x, float z)
        {
            if (!Active) return false;
            Vector3 d = Quaternion.Inverse(Rot) * new Vector3(x - _cfgX.Value, 0f, z - _cfgZ.Value);
            return Mathf.Abs(d.x) < L * 0.5f + 5f && d.z > -W * 0.5f - 5f && d.z < W * 0.5f + PorchD + 6f;
        }

        // ------------------------------------------------------------ building

        private static Transform _root, _cols;
        private static Builder _b;
        private static Material _mWall, _mFloor, _mTimber, _mTrim, _mRoof, _mStone, _mGlass, _mIron, _mDark;
        private static string _notes;
        private static Material _pane;   // window pane material (null = glass)

        // The trading house is rule-based now (TradeHousePlan.cs, built in its final orientation, validated by BuildingCheck.cs);
        // the old hand-placed (mirrored) version is in ..\backup_2026-12-12_10_window_glow_before_trade_house. Its furniture,
        // shelves, stove, benches, hoist beam and cart ramp come back later, validated too.
        internal static string Build(Transform root)
        {
            if (!Active) return "trading house: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = root.GetComponentInChildren<Terrain>();
            float x = _cfgX.Value, z = _cfgZ.Value, yaw = _cfgBearing.Value, floor = FloorY;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float scx = (float)((TradeHousePlan.SiteX0 + TradeHousePlan.SiteX1) / 2), scz = (float)((TradeHousePlan.SiteZ0 + TradeHousePlan.SiteZ1) / 2);
            Vector3 sc = new Vector3(x, 0f, z) + rot * new Vector3(scx, 0f, scz);
            string low = ter != null ? LowerRect(ter, root, sc, rot, (float)((TradeHousePlan.SiteX1 - TradeHousePlan.SiteX0) / 2), (float)((TradeHousePlan.SiteZ1 - TradeHousePlan.SiteZ0) / 2),
                                                 floor - (float)BuildingRules.SiteDrop, (float)BuildingRules.SiteBlend) : "no terrain";
            Func<double, double, double> terrain = GroundSampler(ter, root);
            Func<double, double, double> ground = (gx, gz) => Math.Max(terrain(gx, gz), TradeHousePlan.IceY);   // the dock's ice in front
            Model m = TradeHousePlan.Build(x, z, yaw, floor, ground, Lamps, Chimneys, _cfgFireplace.Value);
            Begin(root, "Cape Mercy trading house", new Vector3(x, floor, z), yaw, false);
            int tris = BuildModel(m);
            string fit = TradeRoomFittings();
            string check = CheckModel(m, root);
            return "trading house (rule-based): at x " + x.ToString("F0") + ", z " + z.ToString("F0") + ", front bearing " + yaw.ToString("F0") + ", floor " + floor.ToString("F2")
                   + " m (" + low + "); " + m.Parts.Count + " parts, " + tris + " triangles; " + string.Join("; ", m.Notes.ToArray()) + "; " + check
                   + fit + "; wood pictures:" + _texNotes + "; " + sw.ElapsedMilliseconds + " ms";
        }
        // ------------------------------------------------------------ materials (drawn in code; real pictures can come later)

        // starts a building: its object under the island, a collider holder, a fresh mesh builder
        private static void Begin(Transform island, string name, Vector3 islandPos, float yaw, bool mirror)
        {
            _notes = "";
            _mirror = mirror;
            var go = new GameObject(name);
            go.transform.SetParent(island, false);
            go.transform.localPosition = islandPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            _root = go.transform;
            var cols = new GameObject("colliders");
            cols.transform.SetParent(_root, false);
            _cols = cols.transform;
            if (_mWall == null) MakeMaterials();
            _b = new Builder();
            _pane = null;
            _e = Eave; _r = Ridge;
        }

        private static void MakeMaterials()
        {
            Texture2D n;
            _mWall = Mat("walls", DrawPlanks(new Color(0.36f, 0.17f, 0.13f), 8, true, 0.10f, "red boards", out n), n);
            _mFloor = Mat("floor", DrawPlanks(new Color(0.42f, 0.32f, 0.22f), 10, false, 0.14f, "floor boards", out n), n);
            _mTimber = Mat("timber", DrawPlanks(new Color(0.40f, 0.29f, 0.19f), 6, false, 0.12f, "timber", out n), n);
            _mRoof = Mat("roof", DrawShingles(out n), n);
            Texture2D sn;
            _mStone = Mat("stone", Lighthouse.DrawBlocks(true, out sn), sn);
            _mTrim = Lighthouse.Plain("trading house trim", new Color(0.72f, 0.69f, 0.62f), 0f, 0.15f);
            string how;
            _mGlass = Lighthouse.GlassMaterial(out how);
            _mIron = Lighthouse.Plain("trading house iron", new Color(0.1f, 0.1f, 0.1f), 0.4f, 0.35f);
            _mDark = Lighthouse.Plain("trading house dark", new Color(0.06f, 0.05f, 0.045f), 0f, 0.05f);
            UseWoodPictures();
        }

        private static Material Mat(string name, Texture2D tex, Texture2D nrm)
        {
            Material m = Lighthouse.Plain("trading house " + name, Color.white, 0f, 0.08f);
            m.name = "cape mercy trading house " + name;
            m.mainTexture = tex;
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            return m;
        }

        // Boards side by side (one picture = 2 m; the boards run along the picture's v). battens: narrow strips over the seams.
        private static Texture2D DrawPlanks(Color baseC, int boards, bool battens, float vari, string name, out Texture2D normal)
        {
            const int N = 256, M = 512;
            var px = new Color32[N * M];
            var hgt = new float[N * M];
            float bw = N / (float)boards;
            for (int y = 0; y < M; y++)
                for (int x = 0; x < N; x++)
                {
                    int bi = (int)(x / bw);
                    float fx = x - bi * bw;
                    // a butt joint somewhere along each board
                    float joint = Hash(bi, 7) * M;
                    int part = y > joint ? 1 : 0;
                    float shade = 1f + (Hash(bi * 3 + part, 11) - 0.5f) * 2f * vari;
                    float grain = 0.9f + 0.2f * Noise(x / 3f, y / 60f, bi + 1) * (0.7f + 0.3f * Noise(x / 1.2f, y / 25f, 5));
                    float edge = Mathf.Min(fx, bw - fx);
                    float seam = Mathf.Clamp01((edge - 0.6f) / 1.5f);
                    float jd = Mathf.Abs(y - joint);
                    seam *= Mathf.Clamp01((jd - 0.5f) / 1.2f);
                    float h = seam * 0.6f;
                    Color c = baseC * shade * grain;
                    if (battens)
                    {
                        float bat = 3.5f;   // half-width in px (~2.7 cm)
                        if (edge < bat) { c = baseC * 1.06f * (0.95f + 0.1f * Noise(x / 2f, y / 40f, 3)); seam = 1f; h = 1f - Mathf.Clamp01((edge - bat + 1.2f) / 1.2f) * 0.5f; }
                    }
                    c = Color.Lerp(c * 0.35f, c, seam);
                    c.a = 1f;
                    px[y * N + x] = c;
                    hgt[y * N + x] = h;
                }
            var tex = new Texture2D(N, M, TextureFormat.RGBA32, true) { name = "cape mercy " + name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            tex.SetPixels32(px); tex.Apply(true, false);
            normal = NormalMap(hgt, N, M, 3f, name);
            return tex;
        }

        // Wooden shingles in courses (one picture = 2 m). u = down the slope, v = along the ridge.
        private static Texture2D DrawShingles(out Texture2D normal)
        {
            const int N = 512;
            var px = new Color32[N * N];
            var hgt = new float[N * N];
            Color baseC = new Color(0.30f, 0.27f, 0.24f);
            const float course = 64f;   // 0.25 m
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int ci = (int)(x / course);
                    float fu = x - ci * course;   // 0 = top of the course, course = its lower (exposed) edge
                    // shingle widths 0.15..0.3 m along v, offset per course
                    float off = Hash(ci, 3) * 200f;
                    float yy = y + off;
                    float sw = 52f;
                    int si = (int)(yy / sw);
                    float fv = yy - si * sw;
                    float shade = 0.85f + 0.3f * Hash(si * 17 + ci, 5);
                    float grain = 0.92f + 0.16f * Noise(x / 30f, yy / 2.5f, 9);
                    float gap = Mathf.Clamp01((Mathf.Min(fv, sw - fv) - 0.8f) / 1.2f);
                    float lower = Mathf.Clamp01((course - fu) / 5f);      // the shadow under the next course's edge
                    float h = (fu / course) * gap;
                    Color c = baseC * shade * grain;
                    c = Color.Lerp(c * 0.3f, c, Mathf.Min(gap, 0.4f + 0.6f * lower));
                    c *= 0.82f + 0.18f * (fu / course);
                    c.a = 1f;
                    px[y * N + x] = c;
                    hgt[y * N + x] = h;
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy shingles", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            tex.SetPixels32(px); tex.Apply(true, false);
            normal = NormalMap(hgt, N, N, 4f, "shingles");
            return tex;
        }

        private static Texture2D NormalMap(float[] hgt, int w, int h, float strength, string name)
        {
            var np = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (hgt[y * w + (x + 1) % w] - hgt[y * w + (x + w - 1) % w]) * strength;
                    float dy = (hgt[((y + 1) % h) * w + x] - hgt[((y + h - 1) % h) * w + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    byte nx = (byte)Mathf.Clamp((n.x * 0.5f + 0.5f) * 255f, 0f, 255f), ny = (byte)Mathf.Clamp((n.y * 0.5f + 0.5f) * 255f, 0f, 255f);
                    np[y * w + x] = new Color32(255, ny, ny, nx);
                }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "cape mercy " + name + " normal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            t.SetPixels32(np); t.Apply(true, false);
            return t;
        }

        private static float Hash(int i, int j)
        {
            unchecked
            {
                uint h = (uint)(i * 73856093) ^ (uint)(j * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65535f;
            }
        }

        private static float Noise(float x, float y, int salt)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int s = salt * 101;
            return Mathf.Lerp(Mathf.Lerp(Hash(xi + s, yi), Hash(xi + 1 + s, yi), fx), Mathf.Lerp(Hash(xi + s, yi + 1), Hash(xi + 1 + s, yi + 1), fx), fy);
        }

        // ------------------------------------------------------------ helpers: a box drawn and/or solid

        private static void Box(Material m, Vector3 c, Vector3 s, bool solid, float tile = 2f)
        {
            Box(m, Matrix4x4.identity, c, s, solid, tile);
        }

        private static void Box(Material m, Matrix4x4 f, Vector3 c, Vector3 s, bool solid, float tile = 2f)
        {
            if (m != null) _b.Get(m).Box(f, c, s, tile);
            if (solid) Solid(f, c, s);
        }

        private static void Solid(Matrix4x4 f, Vector3 c, Vector3 s)
        {
            var go = new GameObject("c");
            go.layer = 14;
            go.transform.SetParent(_cols, false);
            go.transform.localPosition = MX(f.MultiplyPoint3x4(c), _mirror);
            go.transform.localRotation = MQ(f.rotation);
            go.AddComponent<BoxCollider>().size = s;
        }

        private struct Hole
        {
            public float u, w, y0, y1;
            public Hole(float u, float w, float y0, float y1) { this.u = u; this.w = w; this.y0 = y0; this.y1 = y1; }
        }

        // A wall in its own frame f (x = along, y = up, z = outwards), from u0 to u1, 0..h high, with openings.
        private static void Wall(Matrix4x4 f, float u0, float u1, float h, List<Hole> holes)
        {
            holes.Sort((a, b) => a.u.CompareTo(b.u));
            float cur = u0;
            foreach (Hole o in holes)
            {
                float a = o.u - o.w * 0.5f, b = o.u + o.w * 0.5f;
                if (a > cur) Box(_mWall, f, new Vector3((cur + a) * 0.5f, h * 0.5f, 0f), new Vector3(a - cur, h, WallT), true);
                if (o.y0 > 0f) Box(_mWall, f, new Vector3(o.u, o.y0 * 0.5f, 0f), new Vector3(o.w, o.y0, WallT), true);
                if (o.y1 < h) Box(_mWall, f, new Vector3(o.u, (o.y1 + h) * 0.5f, 0f), new Vector3(o.w, h - o.y1, WallT), true);
                cur = b;
            }
            if (u1 > cur) Box(_mWall, f, new Vector3((cur + u1) * 0.5f, h * 0.5f, 0f), new Vector3(u1 - cur, h, WallT), true);
        }

        // window decoration in an opening (frame, glass, cross bars; shutters if asked)
        private static void Window(Matrix4x4 f, Hole o, bool shutters)
        {
            float t = WallT * 0.5f, fw = 0.09f;
            float yc = (o.y0 + o.y1) * 0.5f, hh = o.y1 - o.y0;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(_mTrim, f, new Vector3(o.u + s * (o.w * 0.5f + fw * 0.5f), yc, t + 0.02f), new Vector3(fw, hh + 2f * fw, 0.06f), false);
                Box(_mTrim, f, new Vector3(o.u, yc + s * (hh * 0.5f + fw * 0.5f), t + 0.02f), new Vector3(o.w + 2f * fw, fw, 0.06f), false);
            }
            Box(_mTrim, f, new Vector3(o.u, o.y0 - fw - 0.02f, t + 0.06f), new Vector3(o.w + 0.35f, 0.06f, 0.16f), false);   // sill
            Box(_pane ?? _mGlass, f, new Vector3(o.u, yc, 0f), new Vector3(o.w, hh, 0.02f), true);
            Box(_mTrim, f, new Vector3(o.u, yc, 0f), new Vector3(0.05f, hh, 0.06f), false);
            Box(_mTrim, f, new Vector3(o.u, yc, 0f), new Vector3(o.w, 0.05f, 0.06f), false);
            Box(_mTrim, f, new Vector3(o.u, yc + hh * 0.25f, 0f), new Vector3(o.w, 0.04f, 0.06f), false);
            Box(_mTrim, f, new Vector3(o.u, yc - hh * 0.25f, 0f), new Vector3(o.w, 0.04f, 0.06f), false);
            if (shutters)
                for (int s = -1; s <= 1; s += 2)
                    Box(_mTimber, f, new Vector3(o.u + s * (o.w * 0.5f + fw + 0.27f), yc, t + 0.04f), new Vector3(0.5f, hh + 0.1f, 0.05f), false, 1f);
        }

        // ------------------------------------------------------------ walls, floor, plinth

        private static readonly Hole[] FrontWin = { new Hole(-7.3f, 0.9f, 0.95f, 2.1f), new Hole(-2.4f, 0.9f, 0.95f, 2.1f), new Hole(0.6f, 0.9f, 0.95f, 2.1f), new Hole(8.0f, 0.9f, 0.95f, 2.1f) };
        private static readonly Hole BackWin1 = new Hole(-5.7f, 0.9f, 0.95f, 2.1f), BackWin2 = new Hole(-0.9f, 0.9f, 0.95f, 2.1f),
                                     BackWin3 = new Hole(3.4f, 0.9f, 0.95f, 2.1f), BackWin4 = new Hole(7.6f, 0.9f, 0.95f, 2.1f);
        private static readonly Hole FrontDoor = new Hole(-4.6f, 1.05f, 0f, 2.15f), BarnDoor = new Hole(4.2f, 3.0f, 0f, 2.6f),
                                     BackDoor = new Hole(5.5f, 1.0f, 0f, 2.1f), InnerDoor = new Hole(0.4f, 1.0f, 0f, 2.1f);

        private static Matrix4x4 FrontF { get { return Matrix4x4.TRS(new Vector3(0f, 0f, W * 0.5f - WallT * 0.5f), Quaternion.identity, Vector3.one); } }
        private static Matrix4x4 BackF { get { return Matrix4x4.TRS(new Vector3(0f, 0f, -W * 0.5f + WallT * 0.5f), Quaternion.Euler(0f, 180f, 0f), Vector3.one); } }
        private static Matrix4x4 EastF { get { return Matrix4x4.TRS(new Vector3(L * 0.5f - WallT * 0.5f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one); } }
        private static Matrix4x4 WestF { get { return Matrix4x4.TRS(new Vector3(-L * 0.5f + WallT * 0.5f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), Vector3.one); } }

        private static void BuildShell()
        {
            // plinth (stone, down into the ground/ice) and the floor
            Box(_mStone, new Vector3(0f, -2f, 0f), new Vector3(L + 0.2f, 4f, W + 0.2f), true, 2.4f);
            Box(_mFloor, new Vector3(0f, -0.04f, 0f), new Vector3(L - 0.1f, 0.1f, W - 0.1f), false);

            // front wall (+z): in the back wall's frame "u" runs the other way (rotated 180 degrees)
            var front = new List<Hole>(FrontWin) { FrontDoor, BarnDoor };
            Wall(FrontF, -L * 0.5f, L * 0.5f, Eave, front);
            foreach (Hole o in FrontWin) Window(FrontF, o, o.u < PartX);
            var back = new List<Hole> { Flip(BackWin1), Flip(BackWin2), Flip(BackWin3), Flip(BackWin4), Flip(BackDoor) };
            Wall(BackF, -L * 0.5f, L * 0.5f, Eave, back);
            foreach (Hole o in back) if (o.y0 > 0f) Window(BackF, o, false);
            // gable walls (between the long walls)
            float inner = W * 0.5f - WallT;
            var side = new List<Hole> { new Hole(-2.2f, 0.9f, 0.95f, 2.1f), new Hole(2.2f, 0.9f, 0.95f, 2.1f) };
            Wall(EastF, -inner, inner, Eave, new List<Hole>(side));
            Wall(WestF, -inner, inner, Eave, new List<Hole>(side));
            foreach (Hole o in side) { Window(EastF, o, false); Window(WestF, o, false); }
            Gable(1f); Gable(-1f);
            // a small window high up in the east gable (looks only)
            Matrix4x4 eg = Matrix4x4.TRS(new Vector3(L * 0.5f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            Box(_mDark, eg, new Vector3(0f, 4.95f, 0.01f), new Vector3(0.7f, 0.85f, 0.04f), false);
            Box(_mTrim, eg, new Vector3(0f, 4.95f, 0.03f), new Vector3(0.05f, 0.85f, 0.05f), false);
            Box(_mTrim, eg, new Vector3(0f, 4.95f, 0.03f), new Vector3(0.7f, 0.05f, 0.05f), false);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(_mTrim, eg, new Vector3(s * 0.4f, 4.95f, 0.03f), new Vector3(0.09f, 1.03f, 0.06f), false);
                Box(_mTrim, eg, new Vector3(0f, 4.95f + s * 0.47f, 0.03f), new Vector3(0.89f, 0.09f, 0.06f), false);
            }

            // corner boards
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(_mTimber, new Vector3(sx * (L * 0.5f + 0.01f), Eave * 0.5f, sz * (W * 0.5f + 0.01f)), new Vector3(0.22f, Eave, 0.22f), false, 1f);

            // partition between the two rooms (x = PartX), with a door
            Matrix4x4 pf = Matrix4x4.TRS(new Vector3(PartX, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            Wall(pf, -inner, inner, Eave, new List<Hole> { new Hole(-InnerDoor.u, InnerDoor.w, 0f, InnerDoor.y1) });
            DoorFrame(pf, new Hole(-InnerDoor.u, InnerDoor.w, 0f, InnerDoor.y1));
            Leaf(pf, new Hole(-InnerDoor.u, InnerDoor.w, 0f, InnerDoor.y1), -1, 100f);
        }

        private static Hole Flip(Hole o) { return new Hole(-o.u, o.w, o.y0, o.y1); }

        // the triangle above a side wall, up to the ridge (outside and inside face)
        private static void Gable(float side)
        {
            float x = side * (L * 0.5f), xi = side * (L * 0.5f - WallT);
            float hz = W * 0.5f;
            var mb = _b.Get(_mWall);
            Vector3 n = new Vector3(side, 0f, 0f);
            mb.Tri(new Vector3(x, Eave, -hz), new Vector3(x, Eave, hz), new Vector3(x, Ridge, 0f), n, 2f, true);
            mb.Tri(new Vector3(xi, Eave, -hz), new Vector3(xi, Eave, hz), new Vector3(xi, Ridge, 0f), -n, 2f, true);
            // a solid "step" of boxes so nothing passes the gable (simple)
            for (int k = 0; k < 4; k++)
            {
                float y0 = Eave + k * (Ridge - Eave) / 4f, y1 = y0 + (Ridge - Eave) / 4f;
                float half = hz * (1f - (k + 0.5f) / 4f);
                Solid(Matrix4x4.identity, new Vector3(side * (L * 0.5f - WallT * 0.5f), (y0 + y1) * 0.5f, 0f), new Vector3(WallT, y1 - y0, half * 2f));
            }
        }

        private static void DoorFrame(Matrix4x4 f, Hole o)
        {
            float t = WallT * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                Box(_mTrim, f, new Vector3(o.u + s * (o.w * 0.5f + 0.05f), o.y1 * 0.5f, t + 0.02f), new Vector3(0.1f, o.y1, 0.06f), false);
                Box(_mTrim, f, new Vector3(o.u + s * (o.w * 0.5f + 0.05f), o.y1 * 0.5f, -t - 0.02f), new Vector3(0.1f, o.y1, 0.06f), false);
            }
            Box(_mTrim, f, new Vector3(o.u, o.y1 + 0.06f, t + 0.02f), new Vector3(o.w + 0.2f, 0.12f, 0.06f), false);
            Box(_mTrim, f, new Vector3(o.u, o.y1 + 0.06f, -t - 0.02f), new Vector3(o.w + 0.2f, 0.12f, 0.06f), false);
        }

        // an open door leaf: hinged at one side of the opening, swung inwards (-z) by the angle
        private static void Leaf(Matrix4x4 f, Hole o, int hingeSide, float angle)
        {
            Vector3 hinge = new Vector3(o.u + hingeSide * o.w * 0.5f, 0f, -WallT * 0.5f);
            Matrix4x4 lf = f * Matrix4x4.TRS(hinge, Quaternion.Euler(0f, -hingeSide * angle, 0f), Vector3.one);
            float w = o.w - 0.04f;
            Box(_mTimber, lf, new Vector3(-hingeSide * w * 0.5f, o.y1 * 0.5f + 0.01f, -0.03f), new Vector3(w, o.y1 - 0.03f, 0.05f), false, 1f);
            Box(_mTimber, lf, new Vector3(-hingeSide * w * 0.5f, o.y1 * 0.5f, -0.07f), new Vector3(w * 0.8f, 0.12f, 0.03f), false, 1f);
            Box(_mIron, lf, new Vector3(-hingeSide * (w - 0.12f), 1.0f, 0.0f), new Vector3(0.05f, 0.12f, 0.08f), false);
        }

        // ------------------------------------------------------------ porch along the front

        private static readonly float[] PostX = { -9.1f, -6.1f, -3.1f, 0f, 2.2f, 6.3f, 9.1f };

        private static void BuildPorch()
        {
            float z0 = W * 0.5f, z1 = z0 + PorchD;
            float tan = Mathf.Tan(PorchSlope * Mathf.Deg2Rad);
            // deck boards and its frame down into the ground
            Box(_mDeck, new Vector3(0f, -0.06f, (z0 + z1) * 0.5f), new Vector3(L + 0.6f, 0.12f, PorchD), true);
            Box(_mTimber, new Vector3(0f, -0.3f, z1 - 0.06f), new Vector3(L + 0.6f, 0.36f, 0.12f), false, 1f);
            for (int k = 0; k < 7; k++)
                Box(_mTimber, new Vector3(-9f + k * 3f, -1.6f, z1 - 0.25f), new Vector3(0.2f, 3.1f, 0.2f), false, 1f);
            // posts, beam, knee braces
            float postZ = z1 - 0.15f;
            float beamY = PorchWallY - (postZ - z0) * tan;
            foreach (float x in PostX)
            {
                Box(_mTimber, new Vector3(x, beamY * 0.5f - 0.1f, postZ), new Vector3(0.18f, beamY - 0.2f, 0.18f), true, 1f);
                for (int s = -1; s <= 1; s += 2)
                {
                    if ((x <= -9f && s < 0) || (x >= 9f && s > 0)) continue;
                    Matrix4x4 kb = Matrix4x4.TRS(new Vector3(x + s * 0.35f, beamY - 0.55f, postZ), Quaternion.Euler(0f, 0f, -s * 45f), Vector3.one);
                    Box(_mTimber, kb, Vector3.zero, new Vector3(0.12f, 0.85f, 0.1f), false, 1f);
                }
            }
            Box(_mTimber, new Vector3(0f, beamY - 0.1f, postZ), new Vector3(L + 0.6f, 0.2f, 0.2f), false, 1f);
            // a ledger board on the wall the rafters rest on, and the rafters
            Box(_mTimber, new Vector3(0f, PorchWallY - 0.1f, z0 + 0.06f), new Vector3(L, 0.2f, 0.1f), false, 1f);
            float run = PorchD + 0.45f, rl = run / Mathf.Cos(PorchSlope * Mathf.Deg2Rad);
            Quaternion rr = Quaternion.Euler(PorchSlope, 0f, 0f);
            Vector3 rmid = new Vector3(0f, PorchWallY - run * 0.5f * tan, z0 + run * 0.5f);
            for (float x = -9f; x <= 9.01f; x += 1.0f)
                Box(_mTimber, Matrix4x4.TRS(rmid + new Vector3(x, -0.04f, 0f), rr, Vector3.one), Vector3.zero, new Vector3(0.08f, 0.14f, rl), false, 1f);
            // the porch roof (shingles)
            Box(_mRoof, Matrix4x4.TRS(rmid + new Vector3(0f, 0.1f, 0f), rr, Vector3.one), Vector3.zero, new Vector3(L + 0.8f, 0.08f, rl + 0.1f), true, 2f);

            // benches under the trading house windows (furniture), a hoist beam at the east end
            if (Furniture) foreach (float bx in new[] { -7.6f, -2.0f })
            {
                Box(_mTimber, new Vector3(bx, 0.45f, z0 + 0.4f), new Vector3(1.8f, 0.06f, 0.38f), true, 1f);
                Box(_mTimber, new Vector3(bx - 0.75f, 0.21f, z0 + 0.4f), new Vector3(0.06f, 0.42f, 0.34f), false, 1f);
                Box(_mTimber, new Vector3(bx + 0.75f, 0.21f, z0 + 0.4f), new Vector3(0.06f, 0.42f, 0.34f), false, 1f);
            }
            Box(_mTimber, new Vector3(L * 0.5f + 0.9f, beamY + 0.05f, postZ), new Vector3(1.6f, 0.16f, 0.16f), false, 1f);
            Box(_mIron, new Vector3(L * 0.5f + 1.55f, beamY - 0.35f, postZ), new Vector3(0.04f, 0.7f, 0.04f), false);
            Box(_mIron, new Vector3(L * 0.5f + 1.55f, beamY - 0.75f, postZ), new Vector3(0.18f, 0.22f, 0.08f), false);
        }

        // ------------------------------------------------------------ roof

        private static void BuildRoof()
        {
            float pitch = Mathf.Atan2(Ridge - Eave, W * 0.5f);
            float over = 0.6f, gableOver = 0.4f, th = 0.16f;
            float run = W * 0.5f + over, slopeL = run / Mathf.Cos(pitch) + 0.12f;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 d = new Vector3(0f, -Mathf.Sin(pitch), s * Mathf.Cos(pitch));
                Vector3 n = new Vector3(0f, Mathf.Cos(pitch), s * Mathf.Sin(pitch));
                Vector3 ridge = new Vector3(0f, Ridge, 0f);
                Vector3 c = ridge + d * (slopeL * 0.5f - 0.12f) + n * (th * 0.5f);
                Matrix4x4 f = Matrix4x4.TRS(c, Quaternion.LookRotation(d, n), Vector3.one);
                Box(_mRoof, f, Vector3.zero, new Vector3(L + 2f * gableOver, th, slopeL), true, 2f);
                // fascia boards at the eaves and along the gables
                Box(_mTimber, f, new Vector3(0f, -0.05f, slopeL * 0.5f + 0.03f), new Vector3(L + 2f * gableOver, 0.24f, 0.05f), false, 1f);
                for (int g = -1; g <= 1; g += 2)
                    Box(_mTimber, f, new Vector3(g * (L * 0.5f + gableOver + 0.02f), -0.05f, 0f), new Vector3(0.05f, 0.26f, slopeL), false, 1f);
            }
            Box(_mTimber, new Vector3(0f, Ridge + th + 0.04f, 0f), new Vector3(L + 2f * gableOver, 0.12f, 0.3f), false, 1f);

            // inside: tie beams with king posts, the ridge beam
            for (float x = -7.5f; x <= 7.51f; x += 3f)
            {
                if (Mathf.Abs(x - PartX) < 0.3f) continue;
                Box(_mTimber, new Vector3(x, 3.55f, 0f), new Vector3(0.18f, 0.22f, W - 0.3f), false, 1f);
                Box(_mTimber, new Vector3(x, (3.66f + Ridge) * 0.5f, 0f), new Vector3(0.16f, Ridge - 3.66f, 0.16f), false, 1f);
            }
            Box(_mTimber, new Vector3(0f, Ridge - 0.12f, 0f), new Vector3(L - 0.4f, 0.2f, 0.18f), false, 1f);

            // two chimneys (stone): above the stove in the trading house, and one in the warehouse
            if (Chimneys) foreach (Vector3 ch in new[] { new Vector3(-8.0f, 0f, 1.6f), new Vector3(4.4f, 0f, 1.2f) })
            {
                float bottom = ch.x < PartX ? Eave - 0.4f : 3.66f;
                Box(_mStone, new Vector3(ch.x, (bottom + Ridge + 0.85f) * 0.5f, ch.z), new Vector3(0.65f, Ridge + 0.85f - bottom, 0.65f), false, 1.2f);
                Box(_mStone, new Vector3(ch.x, Ridge + 0.9f, ch.z), new Vector3(0.78f, 0.14f, 0.78f), false, 1.2f);
            }
        }

        // ------------------------------------------------------------ inside: furniture made here

        private static void BuildInterior()
        {
            // trading house: counter (the ledger lies on it), desk with stools, stove, shelves on the back wall
            Box(_mTimber, new Vector3(-4.9f, CounterH * 0.5f - 0.03f, -1.2f), new Vector3(3.4f, CounterH - 0.06f, 0.6f), true, 1f);
            Box(_mTimber, new Vector3(-4.9f, CounterH - 0.03f, -1.2f), new Vector3(3.6f, 0.06f, 0.75f), true, 1f);
            Box(_mTimber, new Vector3(-6.0f, 0.39f, 2.3f), new Vector3(1.6f, 0.05f, 0.85f), false, 1f);
            Box(_mTimber, new Vector3(-6.0f, 0.75f, 2.3f), new Vector3(1.6f, 0.05f, 0.85f), true, 1f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(_mTimber, new Vector3(-6.0f + sx * 0.72f, 0.36f, 2.3f + sz * 0.35f), new Vector3(0.07f, 0.72f, 0.07f), false, 1f);
            Box(_mTrim, new Vector3(-6.2f, 0.785f, 2.25f), new Vector3(0.3f, 0.01f, 0.4f), false);   // papers
            Box(_mTrim, new Vector3(-5.7f, 0.785f, 2.4f), new Vector3(0.25f, 0.01f, 0.32f), false);
            foreach (Vector3 st in new[] { new Vector3(-6.4f, 0f, 1.5f), new Vector3(-5.5f, 0f, 3.05f) })
            {
                Box(_mTimber, st + new Vector3(0f, 0.45f, 0f), new Vector3(0.38f, 0.05f, 0.38f), true, 1f);
                Box(_mTimber, st + new Vector3(0f, 0.21f, 0f), new Vector3(0.3f, 0.42f, 0.3f), false, 1f);
            }
            // stove with its pipe up into the chimney
            Box(_mIron, new Vector3(-8.0f, 0.45f, 1.6f), new Vector3(0.6f, 0.8f, 0.6f), true);
            Box(_mIron, new Vector3(-8.0f, 0.9f, 1.6f), new Vector3(0.68f, 0.06f, 0.68f), false);
            Box(_mIron, new Vector3(-8.0f, (0.95f + Eave - 0.4f) * 0.5f, 1.6f), new Vector3(0.16f, Eave - 0.4f - 0.95f, 0.16f), false);
            Box(_mStone, new Vector3(-8.0f, 0.03f, 1.6f), new Vector3(1.0f, 0.06f, 1.0f), false, 1.2f);
            // shelves along the back wall of the trading house
            float zb = -W * 0.5f + WallT + 0.22f;
            for (int k = 0; k < 4; k++)
                Box(_mTimber, new Vector3(-6.2f, 0.4f + k * 0.55f, zb), new Vector3(3.6f, 0.04f, 0.42f), false, 1f);
            Box(_mTimber, new Vector3(-8.0f, 1.0f, zb), new Vector3(0.05f, 2.0f, 0.42f), true, 1f);
            Box(_mTimber, new Vector3(-4.4f, 1.0f, zb), new Vector3(0.05f, 2.0f, 0.42f), true, 1f);
            Solid(Matrix4x4.identity, new Vector3(-6.2f, 1.0f, zb), new Vector3(3.6f, 2.0f, 0.42f));
            // warehouse: a low loading platform by the back wall
            Box(_mTimber, new Vector3(2.5f, 0.12f, -W * 0.5f + WallT + 0.7f), new Vector3(3.0f, 0.24f, 1.2f), true, 1f);
        }

        // ------------------------------------------------------------ doors, steps and ramp

        private static void BuildEntrances(Terrain ter, Transform island)
        {
            // front door of the trading house (open, inwards) and the barn doors of the warehouse (open, against the wall)
            DoorFrame(FrontF, FrontDoor);
            Leaf(FrontF, FrontDoor, 1, 95f);
            float t = WallT * 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                float cx = BarnDoor.u + s * (BarnDoor.w * 0.5f + 0.78f);
                Matrix4x4 bf = FrontF * Matrix4x4.TRS(new Vector3(cx, BarnDoor.y1 * 0.5f, t + 0.06f), Quaternion.identity, Vector3.one);
                Box(_mTimber, bf, Vector3.zero, new Vector3(1.5f, BarnDoor.y1 - 0.05f, 0.06f), false, 1f);
                // frame and X brace
                Box(_mTimber, bf, new Vector3(0f, (BarnDoor.y1 - 0.15f) * 0.5f, 0.05f), new Vector3(1.5f, 0.14f, 0.05f), false, 1f);
                Box(_mTimber, bf, new Vector3(0f, -(BarnDoor.y1 - 0.15f) * 0.5f, 0.05f), new Vector3(1.5f, 0.14f, 0.05f), false, 1f);
                float dh = BarnDoor.y1 - 0.3f, diag = Mathf.Atan2(dh, 1.3f) * Mathf.Rad2Deg, dl = Mathf.Sqrt(1.3f * 1.3f + dh * dh) - 0.1f;
                Box(_mTimber, bf * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, diag)), new Vector3(0f, 0f, 0.05f), new Vector3(dl, 0.12f, 0.05f), false, 1f);
                Box(_mTimber, bf * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, -diag)), new Vector3(0f, 0f, 0.05f), new Vector3(dl, 0.12f, 0.05f), false, 1f);
            }
            Box(_mTimber, FrontF, new Vector3(BarnDoor.u, BarnDoor.y1 + 0.08f, t + 0.03f), new Vector3(BarnDoor.w + 0.3f, 0.16f, 0.08f), false, 1f);

            // the ground in front: the dock's ice (about 1.15 m), below the floor
            float front = Mathf.Min(-0.4f, GroundLocal(ter, island, new Vector3(-4.6f, 0f, W * 0.5f + PorchD + 1.5f), 1.15f));
            float z1 = W * 0.5f + PorchD;
            // steps in front of the trading house door (look: steps; solid: a slope)
            int n = Mathf.Max(2, Mathf.CeilToInt(-front / 0.19f));
            float rise = -front / n, tread = 0.3f;
            for (int k = 0; k < n - 1; k++)
            {
                float top = -rise * (k + 1);   // the top of step k (0 = right below the deck); the last "step" is the ground
                Box(_mTimber, new Vector3(-4.6f, top - 0.3f, z1 + tread * (k + 0.5f)), new Vector3(2.0f, 0.6f, tread), false, 1f);
            }
            Ramp(new Vector3(-4.6f, 0f, z1), 2.0f, n * tread, front);
            // the cart ramp in front of the barn doors
            float rl = Mathf.Max(1.5f, -front / Mathf.Tan(15f * Mathf.Deg2Rad));
            float ang = Mathf.Atan2(-front, rl) * Mathf.Rad2Deg;
            Matrix4x4 rf = Matrix4x4.TRS(new Vector3(BarnDoor.u, front * 0.5f - 0.06f, z1 + rl * 0.5f), Quaternion.Euler(ang, 0f, 0f), Vector3.one);
            Box(_mDeck, rf, Vector3.zero, new Vector3(3.2f, 0.12f, rl / Mathf.Cos(ang * Mathf.Deg2Rad) + 0.1f), true);
            Box(_mTimber, rf, new Vector3(-1.62f, -0.05f, 0f), new Vector3(0.1f, 0.22f, rl / Mathf.Cos(ang * Mathf.Deg2Rad)), false, 1f);
            Box(_mTimber, rf, new Vector3(1.62f, -0.05f, 0f), new Vector3(0.1f, 0.22f, rl / Mathf.Cos(ang * Mathf.Deg2Rad)), false, 1f);

            // the back door of the warehouse (open, inwards), with steps down to the ground behind
            Hole bd = Flip(BackDoor);
            DoorFrame(BackF, bd);
            Leaf(BackF, bd, -1, 95f);
            float back = GroundLocal(ter, island, new Vector3(BackDoor.u, 0f, -W * 0.5f - 1.2f), 1.5f);
            if (back < -0.12f)
            {
                int nb = Mathf.Max(1, Mathf.CeilToInt(-back / 0.19f));
                float rb = -back / nb;
                for (int k = 0; k < nb - 1; k++)
                {
                    float top = -rb * (k + 1);
                    Box(_mStone, new Vector3(BackDoor.u, top - 0.3f, -W * 0.5f - 0.1f - tread * (k + 0.5f)), new Vector3(1.6f, 0.6f, tread), false, 1.2f);
                }
                Ramp(new Vector3(BackDoor.u, 0f, -W * 0.5f - 0.1f), 1.6f, -nb * tread, back);
            }
            _notes += "; ground in front " + (front + FloorY).ToString("F2") + " m (" + n + " steps, ramp " + rl.ToString("F1") + " m), behind " + (back + FloorY).ToString("F2") + " m";
        }

        // ground height (building-local y) at a building-local point: the terrain or the dock ice, whichever is higher
        private static float GroundLocal(Terrain ter, Transform island, Vector3 local, float iceY)
        {
            Vector3 il = ToIsland(MX(local, _mirror));
            float y = iceY;
            if (ter != null)
            {
                Vector3 wp = island.TransformPoint(new Vector3(il.x, 0f, il.z));
                y = Mathf.Max(y, ter.SampleHeight(wp) + ter.transform.position.y - island.position.y);
            }
            return y - FloorY;
        }

        // an invisible slope from the floor's edge at "start" going len metres along z (negative = towards -z) down to y
        private static void Ramp(Vector3 start, float width, float len, float toY)
        {
            float al = Mathf.Abs(len);
            float ang = Mathf.Atan2(-toY, al) * Mathf.Rad2Deg * Mathf.Sign(len);
            Vector3 mid = start + new Vector3(0f, toY * 0.5f, len * 0.5f);
            float hyp = Mathf.Sqrt(al * al + toY * toY);
            Solid(Matrix4x4.TRS(mid + new Vector3(0f, -0.06f, 0f), Quaternion.Euler(ang, 0f, 0f), Vector3.one), Vector3.zero, new Vector3(width, 0.12f, hyp + 0.1f));
        }

        // ------------------------------------------------------------ lights (oil lamps)

        private static void BuildLights()
        {
            foreach (Vector3 p in new[] { new Vector3(-5.2f, 3.0f, 0.6f), new Vector3(1.5f, 3.2f, 0f), new Vector3(6.3f, 3.2f, 0f), new Vector3(-4.6f, 2.55f, W * 0.5f + 0.5f) })
            {
                var lg = new GameObject("lamp");
                lg.transform.SetParent(_root, false);
                lg.transform.localPosition = MX(p, _mirror);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.74f, 0.45f);
                l.range = p.z > W * 0.5f ? 5f : 7.5f;
                l.intensity = 0.9f;
                l.shadows = LightShadows.None;
                if (_lantern != null) CopyVisual(_lantern, _root, p + new Vector3(0f, -0.25f, 0f), 0f, false);
            }
        }

        // ------------------------------------------------------------ the game's barrels and crates (looks only)

        private static GameObject _lantern;

        private sealed class Kind
        {
            public GameObject src; public Bounds b; public string name;
            public bool plain;   // PropAt leaves the paper label ("box_label" material) off
        }

        private static string PlaceProps()
        {
            var barrels = new List<Kind>(); var crates = new List<Kind>();
            string seen = "";
            _lantern = null;
            try
            {
                GameObject[] dir = PrefabsDirectory.instance != null ? PrefabsDirectory.instance.directory : null;
                if (dir == null) return "props: the game's item list is not ready; ";
                var names = new HashSet<string>();
                for (int i = 0; i < dir.Length; i++)
                {
                    GameObject g = dir[i];
                    if (g == null) continue;
                    string n = g.name.ToLowerInvariant();
                    bool isBarrel = n.Contains("barrel") || n.Contains("cask") || n.Contains("keg");
                    bool isCrate = n.Contains("crate") || (n.Contains("box") && !n.Contains("tinder") && !n.Contains("match"));
                    bool isLantern = n.Contains("lantern") && !n.Contains("fuel");
                    if (!isBarrel && !isCrate && !isLantern) continue;
                    Bounds b;
                    if (!VisualBounds(g, out b)) continue;
                    var k = new Kind { src = g, b = b, name = g.name };
                    if (isLantern) { if (_lantern == null && b.size.y < 0.8f) _lantern = g; continue; }
                    if (isBarrel && b.size.y > 0.35f && b.size.y < 1.6f && b.size.x < 1.4f && barrels.Count < 6 && names.Add(n)) barrels.Add(k);
                    else if (isCrate && b.size.y > 0.2f && b.size.y < 1.4f && b.size.x < 1.6f && b.size.z < 1.6f && crates.Count < 6 && names.Add(n)) crates.Add(k);
                }
                foreach (Kind k in barrels) seen += (seen.Length > 0 ? ", " : "") + k.name;
                foreach (Kind k in crates) seen += (seen.Length > 0 ? ", " : "") + k.name;
            }
            catch (Exception e) { return "props: error while looking for the game's models: " + e.Message + "; "; }
            if (barrels.Count == 0 && crates.Count == 0) return "props: no barrel or crate model found; ";

            int placed = 0;
            Func<List<Kind>, int, Kind> pick = (l, i) => l.Count > 0 ? l[i % l.Count] : null;
            // warehouse: barrels along the back wall and the east wall, crate stacks in the corners; the middle stays free
            float zb = -W * 0.5f + WallT;
            for (int i = 0; i < 9; i++)
            {
                Kind k = pick(barrels, i % 3 == 2 ? 1 : 0);
                if (k == null) break;
                float r = Mathf.Max(k.b.size.x, k.b.size.z) * 0.5f + 0.04f;
                float x = -0.9f + 0.3f + r + i * (2f * r);
                if (x > 0.7f && x < 6.4f) continue;               // the loading platform and the back door are there
                if (x > L * 0.5f - WallT - r) break;
                if (Prop(k, new Vector3(x, 0f, zb + r + 0.05f), i * 37f, true)) placed++;
            }
            for (int i = 0; i < 6; i++)
            {
                Kind k = pick(crates, i);
                if (k == null) break;
                float hx = k.b.size.x * 0.5f, hz = k.b.size.z * 0.5f;
                float x = L * 0.5f - WallT - hz - 0.05f;
                float z = -2.6f + i * (2f * hx + 0.1f);
                if (z > 1.4f) break;
                if (Prop(k, new Vector3(x, 0f, z), 90f, true)) placed++;
                if (i % 2 == 0 && Prop(k, new Vector3(x, k.b.size.y + 0.005f, z), 90f + (i * 7f), true)) placed++;
            }
            // stacks by the partition (warehouse side)
            for (int i = 0; i < 3; i++)
            {
                Kind k = pick(crates, i + 1);
                if (k == null) break;
                float x = PartX + WallT * 0.5f + k.b.size.x * 0.5f + 0.05f;
                float z = -3.6f + i * (k.b.size.z + 0.08f);
                if (Prop(k, new Vector3(x, 0f, z), 0f, true)) placed++;
                if (i != 1 && Prop(k, new Vector3(x, k.b.size.y + 0.005f, z), 4f, true)) placed++;
            }
            // trading house: crates on the shelves' floor and by the west wall, a barrel by the stove
            for (int i = 0; i < 2; i++)
            {
                Kind k = pick(crates, i + 2);
                if (k != null && Prop(k, new Vector3(-L * 0.5f + WallT + k.b.size.x * 0.5f + 0.05f, 0f, -1.2f - i * (k.b.size.z + 0.1f)), 0f, true)) placed++;
            }
            Kind kb = pick(barrels, 1);
            if (kb != null && Prop(kb, new Vector3(-8.3f, 0f, 3.6f), 20f, true)) placed++;
            // porch: barrels at the ends, a few crates by the barn doors
            float zp = W * 0.5f + 0.5f;
            foreach (float px in new[] { -8.65f, 8.7f })
            {
                Kind k = pick(barrels, (int)(px * 3f + 30f));
                if (k != null && Prop(k, new Vector3(px, 0f, zp), px * 13f, true)) placed++;
            }
            for (int i = 0; i < 3; i++)
            {
                Kind k = pick(crates, i);
                if (k == null) break;
                float x = 6.4f + i * (k.b.size.x + 0.12f);
                if (x > 8.2f) break;
                if (Prop(k, new Vector3(x, 0f, zp + 0.1f), 8f * i, true)) placed++;
            }
            return "props: " + placed + " copies of the game's models (" + seen + ")" + (_lantern != null ? ", lanterns from '" + _lantern.name + "'" : ", no lantern model") + "; ";
        }

        // the renderers that make up an item's look (the first level of detail only)
        private static List<MeshRenderer> Looks(GameObject g)
        {
            var list = new List<MeshRenderer>();
            LODGroup lg = g.GetComponentInChildren<LODGroup>(true);
            HashSet<Renderer> lod0 = null;
            if (lg != null)
            {
                LOD[] lods = lg.GetLODs();
                if (lods != null && lods.Length > 0) lod0 = new HashSet<Renderer>(lods[0].renderers);
            }
            foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r == null || !r.enabled || !r.gameObject.activeSelf) continue;
                if (lod0 != null && lg != null && r.transform.IsChildOf(lg.transform) && !lod0.Contains(r)) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string n = r.name.ToLowerInvariant();
                if (n.Contains("shadow") || n.Contains("outline") || n.Contains("collider")) continue;
                list.Add(r);
            }
            return list;
        }

        // the looks' bounds in the item's own frame
        private static bool VisualBounds(GameObject g, out Bounds b)
        {
            b = new Bounds();
            bool any = false;
            Matrix4x4 inv = g.transform.worldToLocalMatrix;
            foreach (MeshRenderer r in Looks(g))
            {
                Bounds mb = r.GetComponent<MeshFilter>().sharedMesh.bounds;
                Matrix4x4 m = inv * r.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    p = m.MultiplyPoint3x4(p);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return any && b.size.y > 0.01f;
        }

        // a static copy of the item's look standing on y (building-local), solid if asked
        private static bool Prop(Kind k, Vector3 pos, float yaw, bool solid)
        {
            try
            {
                GameObject go = CopyVisual(k.src, _root, pos + new Vector3(0f, -k.b.min.y, 0f), yaw, solid);
                if (go == null) return false;
                if (solid)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = k.b.center; bc.size = k.b.size;
                    go.layer = 14;
                }
                return true;
            }
            catch (Exception e) { _notes += "; a prop failed: " + e.Message; return false; }
        }

        private static GameObject CopyVisual(GameObject src, Transform parent, Vector3 pos, float yaw, bool solid)
        {
            var go = new GameObject("prop " + src.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = MX(pos, _mirror);
            go.transform.localRotation = Quaternion.Euler(0f, _mirror ? -yaw : yaw, 0f);
            Matrix4x4 inv = src.transform.worldToLocalMatrix;
            foreach (MeshRenderer r in Looks(src))
            {
                Matrix4x4 m = inv * r.transform.localToWorldMatrix;
                var part = new GameObject(r.name);
                part.transform.SetParent(go.transform, false);
                part.transform.localPosition = m.MultiplyPoint3x4(Vector3.zero);
                part.transform.localRotation = m.rotation;
                part.transform.localScale = m.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterials = r.sharedMaterials;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
            return go;
        }

        // ------------------------------------------------------------ mesh builder (one mesh per material)

        private sealed class Builder
        {
            private readonly Dictionary<Material, MB> _m = new Dictionary<Material, MB>();
            internal MB Get(Material m)
            {
                MB b;
                if (!_m.TryGetValue(m, out b)) { b = new MB { Grain = m == _mTimber && _timberStrips }; _m[m] = b; }
                return b;
            }
            internal int Flush(Transform parent)
            {
                int tris = 0;
                foreach (var kv in _m)
                {
                    if (kv.Value.Empty) continue;
                    var go = new GameObject(kv.Key.name);
                    go.transform.SetParent(parent, false);
                    Mesh mesh = kv.Value.ToMesh(kv.Key.name);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = kv.Key;
                    bool glass = kv.Key == _mGlass;
                    mr.shadowCastingMode = glass ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    tris += mesh.triangles.Length / 3;
                }
                return tris;
            }
        }

        private sealed class MB
        {
            private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> t = new List<int>();

            internal bool Empty { get { return t.Count == 0; } }
            // timber cut from board strips: the picture's u (the grain) is laid along the longer side of every face
            internal bool Grain;

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nn, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                if (Grain)
                {
                    Vector3 e1 = b - a, e2 = d - a;
                    Vector2 g = e1.sqrMagnitude >= e2.sqrMagnitude ? ub - ua : ud - ua;   // uv change along the long edge
                    if (Mathf.Abs(g.y) > Mathf.Abs(g.x))
                    {
                        ua = new Vector2(ua.y, ua.x); ub = new Vector2(ub.y, ub.x); uc = new Vector2(uc.y, uc.x); ud = new Vector2(ud.y, ud.x);
                    }
                }
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(nn); n.Add(nn); n.Add(nn); n.Add(nn);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            // a triangle facing "nrm"; uv from (z, y) for walls facing x, else (x, y)
            internal void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 nrm, float tile, bool sideWall)
            {
                a = MX(a, _mirror); b = MX(b, _mirror); c = MX(c, _mirror); nrm = MX(nrm, _mirror);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) < 0f) { Vector3 tmp = b; b = c; c = tmp; }
                int i = v.Count;
                foreach (Vector3 p in new[] { a, b, c })
                {
                    v.Add(p); n.Add(nrm.normalized);
                    uv.Add(sideWall ? new Vector2(p.z / tile, p.y / tile) : new Vector2(p.x / tile, p.y / tile));
                }
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            internal void Box(Matrix4x4 m, Vector3 c, Vector3 s, float tile)
            {
                Vector3 h = s * 0.5f;
                float x0 = c.x - h.x, x1 = c.x + h.x, y0 = c.y - h.y, y1 = c.y + h.y, z0 = c.z - h.z, z1 = c.z + h.z;
                Func<float, float, Vector2> U = (p, q) => new Vector2(p / tile, q / tile);
                F(m, new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up, U(z0, x0), U(z1, x0), U(z1, x1), U(z0, x1));
                F(m, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.down, U(z0, x0), U(z0, x1), U(z1, x1), U(z1, x0));
                F(m, new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.right, U(z0, y0), U(z0, y1), U(z1, y1), U(z1, y0));
                F(m, new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.left, U(z1, y0), U(z1, y1), U(z0, y1), U(z0, y0));
                F(m, new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.forward, U(x1, y0), U(x1, y1), U(x0, y1), U(x0, y0));
                F(m, new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.back, U(x0, y0), U(x0, y1), U(x1, y1), U(x1, y0));
            }

            private void F(Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 nn = m.MultiplyVector(nrm).normalized;
                Vector3 pa = m.MultiplyPoint3x4(a), pb = m.MultiplyPoint3x4(b), pc = m.MultiplyPoint3x4(c), pd = m.MultiplyPoint3x4(d);
                if (_mirror)   // mirrored: x -> -x, and the winding turns round
                {
                    nn = MX(nn, true);
                    Quad(MX(pa, true), MX(pd, true), MX(pc, true), MX(pb, true), nn, ua, ud, uc, ub);
                }
                else Quad(pa, pb, pc, pd, nn, ua, ub, uc, ud);
            }

            // a ring of rope (a torus lying flat) with smooth normals: centre c, ring radius R, rope radius r;
            // u runs along the rope, v round it (one picture per "tile" metres of rope)
            internal void Ring(Vector3 c, float R, float r, int seg, int sides, float tile)
            {
                int i0 = v.Count;
                float len = 2f * Mathf.PI * R;
                for (int i = 0; i <= seg; i++)
                {
                    float th = i * 2f * Mathf.PI / seg;
                    Vector3 dir = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
                    for (int j = 0; j <= sides; j++)
                    {
                        float ph = j * 2f * Mathf.PI / sides;
                        Vector3 nn = dir * Mathf.Cos(ph) + Vector3.up * Mathf.Sin(ph);
                        v.Add(c + dir * R + nn * r);
                        n.Add(nn);
                        uv.Add(new Vector2(i * len / seg / tile, j / (float)sides * 0.25f));
                    }
                }
                for (int i = 0; i < seg; i++)
                    for (int j = 0; j < sides; j++)
                    {
                        int a = i0 + i * (sides + 1) + j, b = a + sides + 1, cc = b + 1, d = a + 1;
                        // the side Cross(b - a, c - a) points to is drawn: make it the outward side
                        if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[cc] - v[a]), n[a] + n[cc]) < 0f) { int tmp = b; b = d; d = tmp; }
                        t.Add(a); t.Add(b); t.Add(cc); t.Add(a); t.Add(cc); t.Add(d);
                    }
            }

            // an upright cylinder (or a tapering one, r1 at the top) in the frame m: centre of the bottom c, height h
            internal void Cyl(Matrix4x4 m, Vector3 c, float r0, float r1, float h, int sides, float tile)
            {
                for (int k = 0; k < sides; k++)
                {
                    float a0 = k * 2f * Mathf.PI / sides, a1 = (k + 1) * 2f * Mathf.PI / sides;
                    Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    Vector3 nm = (d0 + d1).normalized;
                    float u0 = k * 2f * Mathf.PI * r0 / sides / tile, u1 = (k + 1) * 2f * Mathf.PI * r0 / sides / tile;
                    F(m, c + d0 * r0, c + d0 * r1 + Vector3.up * h, c + d1 * r1 + Vector3.up * h, c + d1 * r0, nm,
                      new Vector2(u0, 0f), new Vector2(u0, h / tile), new Vector2(u1, h / tile), new Vector2(u1, 0f));
                    Vector3 top = c + Vector3.up * h;
                    F(m, top, top + d1 * r1, top + d0 * r1, top, Vector3.up,
                      new Vector2(0f, 0f), new Vector2(d1.x * r1 / tile, d1.z * r1 / tile), new Vector2(d0.x * r1 / tile, d0.z * r1 / tile), new Vector2(0f, 0f));
                }
            }

            // a face of a rule-based part (convex polygon, counter-clockwise seen from outside) with planar uvs:
            // walls u = along the face, v = up; floors u = z, v = x; roofs u = up the slope, v = along it (like MB.Box)
            internal void Poly(V3[] f, Vector3 nrm, float tile, bool roof)
            {
                Vector3 th = Mathf.Abs(nrm.y) < 0.999f ? Vector3.Cross(Vector3.up, nrm).normalized : Vector3.right;
                Vector3 ts = Vector3.Cross(nrm, th).normalized;
                bool flat = Mathf.Abs(nrm.y) > 0.7f && !roof;
                V3[] order = Part.DrawOrder(f);
                int k = order.Length;
                var p = new Vector3[k];
                var u = new Vector2[k];
                for (int i = 0; i < k; i++)
                {
                    V3 q = order[i];   // Part.DrawOrder: the outward side is the drawn side
                    p[i] = new Vector3((float)q.x, (float)q.y, (float)q.z);
                    float a = Vector3.Dot(p[i], th), b = Vector3.Dot(p[i], ts);
                    u[i] = roof ? new Vector2(b / tile, a / tile) : flat ? new Vector2(p[i].z / tile, p[i].x / tile) : new Vector2(a / tile, b / tile);
                }
                if (k == 4) { Quad(p[0], p[1], p[2], p[3], nrm, u[0], u[1], u[2], u[3]); return; }
                int i0 = v.Count;
                for (int i = 0; i < k; i++) { v.Add(p[i]); n.Add(nrm); uv.Add(u[i]); }
                for (int i = 1; i + 1 < k; i++) { t.Add(i0); t.Add(i0 + i); t.Add(i0 + i + 1); }
            }

            // a planar quad with its own uvs, turned to face "nrm"
            internal void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) < 0f) { Vector3 tp = b; b = d; d = tp; Vector2 tu = ub; ub = ud; ud = tu; }
                F(Matrix4x4.identity, a, b, c, d, nrm, ua, ub, uc, ud);
            }

            internal Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }
        }
    }
}
