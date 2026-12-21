using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace LampOilIsland
{
    // The Cape Mercy lighthouse, built in code from the user's drawing ("Világítótorony - 3 nézeti rajz", 1:100):
    //   total height 22.5 m, tower shaft 16.5 m (incl. the gallery deck), gallery 2 m, lantern room 4 m,
    //   base diameter 8 m, gallery deck (cornice) 6 m, lantern 4.5 m.
    // Outside only, the inside is solid. Parts: stone plinth, tapering whitewashed shaft with 3 rows of windows
    // on 4 sides, door with pediment and steps, corbels under the gallery deck, iron railing, lantern room
    // (iron base, glazing with bars, lens), copper roof with ball and weather vane.
    // At night the lens glows, a point light shines and two beams turn round.
    // Local frame of the tower: y = 0 at the ground, +z = the door's direction.
    // Placed by default on the highest flat point of the island's western side (-167, -68; ground ~18.5 m),
    // so the lamp is ~37 m above the sea (the first place, the NW headland at 10.5 m, was hidden behind the island).
    internal static class Lighthouse
    {
        private static ConfigEntry<bool> _cfgOn, _cfgLight, _cfgGlareGame, _cfgAlways;
        private static ConfigEntry<float> _cfgX, _cfgZ, _cfgDoor, _cfgRange, _cfgRpm, _cfgBeamLen, _cfgOnHour, _cfgOffHour;
        private static ConfigEntry<string> _cfgWallTex, _cfgBaseTex;
        private static ConfigEntry<int> _cfgStripes;
        private static ConfigEntry<Color> _cfgStripeColor;
        private static ConfigEntry<float> _cfgWallTile, _cfgBaseTile, _cfgBeamBright, _cfgGlare, _cfgGlareBright;
        private static Transform _glare, _lamp;
        private static ConfigEntry<float> _cfgGlareMax;
        private static Material _glareMat;

        // the shaft: radius 4.0 m at the ground, 2.55 m under the cornice at 16 m
        private const float R0 = 4.0f, RT = 2.55f, YT = 16f;
        private static float Rs(float y) { return Mathf.Lerp(R0, RT, y / YT); }

        private static Transform _beamPivot;
        private static Light _light;
        private static Material _lensMat, _beamMat;
        private static float _night = -1f;
        private static bool _timeLogged;

        internal static void BindConfig(ConfigFile cfg)
        {
            _cfgOn = cfg.Bind("Lighthouse", "Enabled", true, "The lighthouse on the highest point of the island's western side.");
            // config keys renamed (X2/Z2/...) so the old values of the first test (the low NW headland) are not used any more
            _cfgX = cfg.Bind("Lighthouse", "X2", -167f, "Place of the lighthouse: metres east of the island's centre.");
            _cfgZ = cfg.Bind("Lighthouse", "Z2", -68f, "Place of the lighthouse: metres north of the island's centre.");
            _cfgDoor = cfg.Bind("Lighthouse", "DoorBearing2", 15f, "The door faces this direction (degrees: 0 = north, 90 = east).");
            _cfgLight = cfg.Bind("Lighthouse", "LightAtNight", true, "At night the lamp glows and two beams turn round.");
            // keys renamed (…3, …2) when their defaults changed, so the old test values are dropped
            _cfgRange = cfg.Bind("Lighthouse", "LightRange3", 14f, "Range of the oil lamp's light round the lantern (metres; small: there is no electricity).");
            _cfgRpm = cfg.Bind("Lighthouse", "BeamTurnsPerMinute", 3f, "How many times the beams turn round in a minute.");
            _cfgBeamLen = cfg.Bind("Lighthouse", "BeamLength3", 600f, "Length of the faint visible beams (metres).");
            _cfgBeamBright = cfg.Bind("Lighthouse", "BeamBrightness2", 1f, "Brightness of the beams (1 = default, faint; 2 = twice as bright).");
            _cfgGlare = cfg.Bind("Lighthouse", "GlareSize3", 0.6f,
                "The far glow of the lamp: it is always at least this big (degrees of the view), so it can be seen from far away. 0 = no glow.");
            _cfgGlareMax = cfg.Bind("Lighthouse", "GlareMaxDistance", 4285f,
                "The far glow/flash is seen up to this distance (game units), fading out by 1.4x of it.");
            _cfgGlareBright = cfg.Bind("Lighthouse", "GlareBrightness2", 1f, "Brightness of the far glow (1 = default).");
            _cfgGlareGame = cfg.Bind("Lighthouse", "GlareUseGameHalo2", true,
                "true = the beams and the far glow use a copy of the game's own lighthouse halo material (fog does not hide it); false = our own additive one.");
            _cfgAlways = cfg.Bind("Lighthouse", "LightAlwaysOn", true, "true = the lamp burns day and night (0-24 h); false = only between LightOnHour and LightOffHour.");
            _cfgOnHour = cfg.Bind("Lighthouse", "LightOnHour", 19f, "The lamp is lit at this hour (game time).");
            _cfgOffHour = cfg.Bind("Lighthouse", "LightOffHour", 6f, "The lamp is put out at this hour (game time).");
            _cfgWallTex = cfg.Bind("Lighthouse", "WallTexture2", "PaintedPlaster017",
                "Picture of the whitewashed wall: the ..._Color.jpg (and ..._NormalGL.jpg) containing this name in CapeMercy\\textures. Empty = built-in drawn stone blocks.");
            _cfgStripes = cfg.Bind("Lighthouse", "RedStripes", 3, "How many red bands round the white shaft (0 = all white).");
            _cfgStripeColor = cfg.Bind("Lighthouse", "StripeColor", new Color(0.62f, 0.13f, 0.11f, 1f), "Colour of the red bands (multiplies the wall picture).");
            _cfgWallTile = cfg.Bind("Lighthouse", "WallTextureSize", 2.4f, "The wall picture repeats every this many metres.");
            _cfgBaseTex = cfg.Bind("Lighthouse", "BaseTexture2", "Bricks102",
                "Picture of the grey stone plinth, door and window frames (like WallTexture). Empty = built-in drawn granite blocks.");
            _cfgBaseTile = cfg.Bind("Lighthouse", "BaseTextureSize", 2.4f, "The plinth picture repeats every this many metres.");
        }

        // no stones round the tower (IslandRocks asks this)
        internal static bool Blocks(float x, float z)
        {
            if (_cfgOn == null || !_cfgOn.Value) return false;
            float dx = x - _cfgX.Value, dz = z - _cfgZ.Value;
            return dx * dx + dz * dz < 11f * 11f;
        }

        // ------------------------------------------------------------ building

        /// <summary>Main menu: the pictures of the walls and the plinth in the background (arguments as in StoneMaterial).</summary>
        internal static void Prepare(string dataDir)
        {
            if (_cfgOn == null || !_cfgOn.Value) return;
            string dir = Path.Combine(dataDir, "textures");
            IslandTerrain.PrepColor(IslandTerrain.FindFile(dir, _cfgWallTex.Value, "_Color.jpg"), 1f, null, 0f, true);
            IslandTerrain.PrepNormal(IslandTerrain.FindFile(dir, _cfgWallTex.Value, "_NormalGL.jpg"), true);
            IslandTerrain.PrepColor(IslandTerrain.FindFile(dir, _cfgBaseTex.Value, "_Color.jpg"), 0.9f, IslandTerrain.StoneHue, IslandTerrain.StoneCold, true);
            IslandTerrain.PrepNormal(IslandTerrain.FindFile(dir, _cfgBaseTex.Value, "_NormalGL.jpg"), true);
        }

        internal static string Build(Transform root, string dataDir)
        {
            if (_cfgOn == null || !_cfgOn.Value) return "lighthouse: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = root.GetComponentInChildren<Terrain>();
            if (ter == null) return "lighthouse: no terrain, skipped";

            float x = _cfgX.Value, z = _cfgZ.Value;
            // ground: average height round the foot, then the terrain is levelled there (a small pad)
            float sum = 0f, mn = float.MaxValue, mx = float.MinValue; int cnt = 0;
            for (int k = 0; k <= 16; k++)
            {
                float a = k * Mathf.PI / 8f, r = k == 16 ? 0f : 5f;
                float y = GroundY(ter, root, x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r);
                sum += y; cnt++; mn = Mathf.Min(mn, y); mx = Mathf.Max(mx, y);
            }
            float baseY = sum / cnt;
            string flat = Flatten(ter, root, x, z, baseY, 7f, 15f);

            var go = new GameObject("Cape Mercy lighthouse");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(x, baseY, z);
            go.transform.localRotation = Quaternion.Euler(0f, _cfgDoor.Value, 0f);

            // materials
            string texDir = Path.Combine(dataDir, "textures");
            string wallFrom, baseFrom;
            Material wall = StoneMaterial("wall", texDir, _cfgWallTex.Value, false, out wallFrom);
            Material stone = StoneMaterial("granite", texDir, _cfgBaseTex.Value, true, out baseFrom);
            Material iron = TradeHouse.Pack(TradeHouse.IronTexture, false, "lighthouse iron", new Color(0.55f, 0.52f, 0.5f), 0.45f, 0.3f) ?? Plain("iron", new Color(0.11f, 0.11f, 0.115f), 0.35f, 0.4f);
            Material copper = TradeHouse.Pack(TradeHouse.CopperTexture, false, "lighthouse copper", Color.white, 0.6f, 0.35f) ?? Plain("copper roof", new Color(0.42f, 0.2f, 0.13f), 0.35f, 0.4f);
            Material wood = TradeHouse.Pack(TradeHouse.TimberTexture, false, "lighthouse door wood", new Color(0.85f, 0.8f, 0.75f), 0f, 0.1f) ?? Plain("door wood", new Color(0.24f, 0.17f, 0.11f), 0f, 0.12f);
            Material winGlass = Plain("window glass", new Color(0.05f, 0.06f, 0.07f), 0.1f, 0.85f);
            string glassHow;
            Material glass = GlassMaterial(out glassHow);
            _lensMat = Plain("lens", new Color(0.85f, 0.8f, 0.6f), 0.1f, 0.9f);
            _lensMat.EnableKeyword("_EMISSION");
            _lensMat.SetColor("_EmissionColor", new Color(0.05f, 0.045f, 0.03f));
            _lensMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            var bWall = new MB(); var bRed = new MB(); var bStone = new MB(); var bIron = new MB(); var bCopper = new MB();
            var bWood = new MB(); var bWin = new MB(); var bGlass = new MB(); var bLens = new MB();
            float wt = Mathf.Max(0.3f, _cfgWallTile.Value), st = Mathf.Max(0.3f, _cfgBaseTile.Value);
            Matrix4x4 I = Matrix4x4.identity;

            // --- plinth (grey stone) and shaft (whitewash)
            // the plinth's top closes onto the shaft (a flat ring inside the slope: no gap to look into)
            bStone.Lathe(I, P(4.3f, -3f, 4.3f, 1.0f, 3.95f, 1.28f, Rs(1.28f) - 0.12f, 1.28f), 64, st);
            // the shaft in bands: white and red stripes (a white tower is lost in the snow) up to the string course
            int stripes = Mathf.Clamp(_cfgStripes.Value, 0, 8);
            int bands = stripes * 2 + 1;
            for (int k = 0; k < bands; k++)
            {
                float ya = Mathf.Lerp(1.1f, 14.55f, k / (float)bands), yb = Mathf.Lerp(1.1f, 14.55f, (k + 1) / (float)bands);
                ((k & 1) == 1 ? bRed : bWall).Lathe(I, P(Rs(ya), ya, Rs(yb), yb), 64, wt);
            }
            bWall.Lathe(I, P(Rs(14.55f), 14.55f, RT, YT), 64, wt);
            // a string course under the cornice
            float y0 = 14.55f;
            bWall.Lathe(I, P(Rs(y0), y0, Rs(y0) + 0.1f, y0 + 0.06f, Rs(y0 + 0.3f) + 0.1f, y0 + 0.3f, Rs(y0 + 0.36f), y0 + 0.36f), 64, wt);
            // cornice and gallery deck (6.2 m)
            bWall.Lathe(I, P(Rs(15.55f), 15.55f, 2.75f, 15.82f, 2.75f, 16.0f, 3.1f, 16.0f, 3.1f, 16.5f, 0f, 16.5f), 64, wt);
            // corbels under the deck
            for (int k = 0; k < 16; k++)
            {
                Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, (k + 0.5f) * 22.5f, 0f), Vector3.one);
                bWall.Box(m, new Vector3(0f, 15.72f, 2.78f), new Vector3(0.26f, 0.56f, 0.6f), wt);
                bWall.Box(m, new Vector3(0f, 15.25f, 2.62f), new Vector3(0.22f, 0.4f, 0.32f), wt);
            }

            // --- door (+z) with pediment and steps
            bWall.Box(I, new Vector3(0f, 1.55f, 3.875f), new Vector3(2.0f, 3.7f, 1.15f), wt);
            bWood.Box(I, new Vector3(0f, 1.565f, 4.47f), new Vector3(1.1f, 2.45f, 0.06f), 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                bStone.Box(I, new Vector3(0.78f * s, 1.79f, 4.51f), new Vector3(0.28f, 2.9f, 0.14f), st);
                bStone.Box(Matrix4x4.TRS(new Vector3(0.54f * s, 3.75f, 4.52f), Quaternion.Euler(0f, 0f, -20f * s), Vector3.one),
                           Vector3.zero, new Vector3(1.15f, 0.16f, 0.16f), st);
            }
            bStone.Box(I, new Vector3(0f, 3.38f, 4.52f), new Vector3(1.9f, 0.28f, 0.16f), st);
            bWall.Box(I, new Vector3(0f, 3.66f, 4.47f), new Vector3(1.1f, 0.3f, 0.1f), wt);
            bStone.Box(I, new Vector3(0f, -0.08f, 4.65f), new Vector3(2.3f, 0.5f, 1.1f), st);
            bStone.Box(I, new Vector3(0f, 0.09f, 4.475f), new Vector3(2.1f, 0.5f, 0.75f), st);

            // --- windows: 3 rows on 4 sides
            float tilt = Mathf.Atan((R0 - RT) / YT) * Mathf.Rad2Deg;
            int nWin = 0;
            foreach (float ang in new[] { 0f, 90f, 180f, 270f })
                foreach (float wy in new[] { 6.0f, 9.6f, 13.2f })
                {
                    Quaternion q = Quaternion.Euler(0f, ang, 0f);
                    Vector3 c = q * new Vector3(0f, 0f, Rs(wy)) + Vector3.up * wy;
                    Matrix4x4 m = Matrix4x4.TRS(c, q * Quaternion.Euler(-tilt, 0f, 0f), Vector3.one);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        bStone.Box(m, new Vector3(0.405f * s, 0f, 0.06f), new Vector3(0.19f, 1.5f, 0.3f), st);
                        bStone.Box(m, new Vector3(0f, 0.65f * s, 0.06f), new Vector3(0.62f, 0.2f, 0.3f), st);
                        bIron.Box(m, new Vector3(0f, 0.18f * s, 0.07f), new Vector3(0.62f, 0.045f, 0.03f), 1f);
                    }
                    bStone.Box(m, new Vector3(0f, -0.8f, 0.13f), new Vector3(1.15f, 0.12f, 0.42f), st);
                    bWin.Box(m, Vector3.zero, new Vector3(0.62f, 1.1f, 0.1f), 1f);
                    bIron.Box(m, new Vector3(0f, 0f, 0.07f), new Vector3(0.045f, 1.1f, 0.03f), 1f);
                    nWin++;
                }

            // --- gallery railing (iron)
            for (int k = 0; k < 40; k++)
                bIron.Box(Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, k * 9f, 0f), Vector3.one),
                          new Vector3(0f, 17.05f, 2.98f), new Vector3(0.05f, 1.1f, 0.05f), 1f);
            bIron.Lathe(I, Ring(2.95f, 3.01f, 16.6f, 16.66f), 64, 1f);
            bIron.Lathe(I, Ring(2.95f, 3.01f, 17.08f, 17.13f), 64, 1f);
            bIron.Lathe(I, Ring(2.94f, 3.03f, 17.58f, 17.65f), 64, 1f);

            // --- lantern room: iron base, floor, glazing with bars, lens
            bIron.Lathe(I, P(2.25f, 16.5f, 2.25f, 17.62f, 2.32f, 17.62f, 2.32f, 17.75f, 0f, 17.75f), 48, 1f);
            bGlass.Lathe(I, P(2.2f, 17.75f, 2.2f, 20.3f), 12, 4f);
            for (int k = 0; k < 12; k++)
            {
                float a = k * 30f * Mathf.Deg2Rad;
                bIron.Box(Matrix4x4.TRS(new Vector3(2.2f * Mathf.Cos(a), 19.025f, 2.2f * Mathf.Sin(a)), Quaternion.Euler(0f, -k * 30f, 0f), Vector3.one),
                          Vector3.zero, new Vector3(0.08f, 2.55f, 0.08f), 1f);
            }
            bIron.Lathe(I, Ring(2.17f, 2.24f, 18.6f, 18.65f), 12, 1f);
            bIron.Lathe(I, Ring(2.17f, 2.24f, 19.45f, 19.5f), 12, 1f);
            bIron.Lathe(I, P(0.3f, 17.75f, 0.3f, 18.0f, 0.2f, 18.15f, 0f, 18.15f), 16, 1f);
            bLens.Lathe(I, P(0f, 18.15f, 0.32f, 18.18f, 0.48f, 18.45f, 0.55f, 18.85f, 0.5f, 19.3f, 0.32f, 19.6f, 0f, 19.68f), 24, 1f);

            // --- copper roof, ball, spike and weather vane
            bCopper.Lathe(I, P(2.2f, 20.3f, 2.55f, 20.3f, 2.55f, 20.42f, 2.4f, 20.5f, 2.0f, 20.78f, 1.5f, 21.08f,
                               1.0f, 21.33f, 0.5f, 21.52f, 0.15f, 21.6f, 0f, 21.61f), 48, 1f);
            bIron.Lathe(I, P(0.12f, 21.55f, 0.12f, 21.75f, 0f, 21.75f), 12, 1f);
            var ball = new List<Vector2>();
            for (int k = 0; k <= 10; k++) { float t = -Mathf.PI / 2f + k * Mathf.PI / 10f; ball.Add(new Vector2(0.25f * Mathf.Cos(t), 21.95f + 0.25f * Mathf.Sin(t))); }
            bCopper.Lathe(I, ball, 20, 1f);
            bIron.Lathe(I, P(0.035f, 22.15f, 0.01f, 22.5f, 0f, 22.5f), 8, 1f);
            bIron.Box(I, new Vector3(0f, 22.22f, 0f), new Vector3(0.7f, 0.025f, 0.025f), 1f);
            bIron.Box(I, new Vector3(0f, 22.22f, 0f), new Vector3(0.025f, 0.025f, 0.7f), 1f);
            bIron.Box(I, new Vector3(0.18f, 22.36f, 0f), new Vector3(0.75f, 0.05f, 0.02f), 1f);
            bIron.Box(I, new Vector3(0.48f, 22.36f, 0f), new Vector3(0.22f, 0.26f, 0.02f), 1f);

            int tris = 0;
            tris += Make(go.transform, "wall", bWall, wall, true);
            Material red = new Material(wall) { name = "cape mercy lighthouse red stripes" };
            red.color = _cfgStripeColor.Value;
            tris += Make(go.transform, "red stripes", bRed, red, true);
            tris += Make(go.transform, "stone", bStone, stone, true);
            tris += Make(go.transform, "iron", bIron, iron, true);
            tris += Make(go.transform, "copper", bCopper, copper, true);
            tris += Make(go.transform, "door", bWood, wood, false);
            tris += Make(go.transform, "windows", bWin, winGlass, false);
            tris += Make(go.transform, "lantern glass", bGlass, glass, false);
            tris += Make(go.transform, "lens", bLens, _lensMat, false);

            // collision: a simple outline of the tower, plus the steps
            var col = new MB();
            col.Lathe(I, P(4.3f, -3f, 4.3f, 1.0f, 3.95f, 1.28f, RT, YT, 3.1f, YT, 3.1f, 16.5f, 2.25f, 16.5f, 2.25f, 20.3f, 2.55f, 20.4f, 0f, 21.7f), 24, 1f);
            col.Box(I, new Vector3(0f, 1.55f, 3.875f), new Vector3(2.0f, 3.7f, 1.15f), 1f);
            col.Box(I, new Vector3(0f, -0.08f, 4.65f), new Vector3(2.3f, 0.5f, 1.1f), 1f);
            col.Box(I, new Vector3(0f, 0.09f, 4.475f), new Vector3(2.1f, 0.5f, 0.75f), 1f);
            var cgo = new GameObject("collider");
            cgo.layer = 14;
            cgo.transform.SetParent(go.transform, false);
            cgo.AddComponent<MeshCollider>().sharedMesh = col.ToMesh("cape mercy lighthouse collider");

            // a bench on the levelled pad towards the user's F9 spot, its back 0.5 m from the plinth, looking straight out (bearing 258)
            TradeHouse.PlaceBench(root, new Vector3(-172.0f, baseY, -69.1f), 258f);
            SnowGlobeSpots.Set("lighthouse", root, new Vector3(-172.0f, baseY, -69.1f)
                + Quaternion.Euler(0f, 258f, 0f) * new Vector3(0.45f, (float)BenchModel.SeatH, 0.05f), 258f);

            string light = _cfgLight.Value ? BuildLight(go.transform) : "light switched off";

            return "lighthouse: at x " + x.ToString("F0") + ", z " + z.ToString("F0") + " m, ground " + baseY.ToString("F2") + " m (round the foot "
                   + mn.ToString("F2") + ".." + mx.ToString("F2") + "; " + flat + "), door bearing " + _cfgDoor.Value.ToString("F0") + " deg, "
                   + nWin + " windows, " + tris + " triangles; wall: " + wallFrom + ", plinth: " + baseFrom + ", lantern glass: " + glassHow
                   + "; " + light + "; the game's lighthouse halos: " + GameHalos() + "; " + sw.ElapsedMilliseconds + " ms";
        }

        private static float GroundY(Terrain ter, Transform root, float x, float z)
        {
            Vector3 wp = root.TransformPoint(new Vector3(x, 0f, z));
            return ter.SampleHeight(wp) + ter.transform.position.y - root.position.y;
        }

        // Levels the terrain to the tower's ground height within rIn, blending back to the original until rOut.
        private static string Flatten(Terrain ter, Transform root, float x, float z, float targetLocalY, float rIn, float rOut)
        {
            try
            {
                TerrainData td = ter.terrainData;
                int res = td.heightmapResolution;
                Vector3 tpos = ter.transform.position;
                Vector3 c = root.TransformPoint(new Vector3(x, targetLocalY, z));
                float cellX = td.size.x / (res - 1), cellZ = td.size.z / (res - 1);
                int i0 = Mathf.Clamp(Mathf.FloorToInt((c.x - rOut - tpos.x) / cellX), 0, res - 1);
                int i1 = Mathf.Clamp(Mathf.CeilToInt((c.x + rOut - tpos.x) / cellX), 0, res - 1);
                int j0 = Mathf.Clamp(Mathf.FloorToInt((c.z - rOut - tpos.z) / cellZ), 0, res - 1);
                int j1 = Mathf.Clamp(Mathf.CeilToInt((c.z + rOut - tpos.z) / cellZ), 0, res - 1);
                int w = i1 - i0 + 1, d = j1 - j0 + 1;
                if (w < 2 || d < 2) return "not levelled";
                float[,] hs = td.GetHeights(i0, j0, w, d);
                float target = (c.y - tpos.y) / td.size.y;
                int changed = 0;
                for (int j = 0; j < d; j++)
                    for (int i = 0; i < w; i++)
                    {
                        float wx = tpos.x + (i0 + i) * cellX, wz = tpos.z + (j0 + j) * cellZ;
                        float dist = new Vector2(wx - c.x, wz - c.z).magnitude;
                        if (dist >= rOut) continue;
                        float t = Mathf.Clamp01((dist - rIn) / (rOut - rIn));
                        t = t * t * (3f - 2f * t);
                        hs[j, i] = Mathf.Lerp(target, hs[j, i], t);
                        changed++;
                    }
                td.SetHeights(i0, j0, hs);
                return "ground levelled at " + changed + " terrain points";
            }
            catch (Exception e) { return "levelling failed: " + e.Message; }
        }

        private static int Make(Transform parent, string name, MB b, Material mat, bool shadows)
        {
            if (b.Empty) return 0;
            var go = new GameObject(name);
            go.layer = 14;
            go.transform.SetParent(parent, false);
            Mesh m = b.ToMesh("cape mercy lighthouse " + name);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return m.triangles.Length / 3;
        }

        // profile helper: P(r0, y0, r1, y1, ...)
        private static List<Vector2> P(params float[] ry)
        {
            var l = new List<Vector2>();
            for (int i = 0; i + 1 < ry.Length; i += 2) l.Add(new Vector2(ry[i], ry[i + 1]));
            return l;
        }

        // a closed rectangular ring (for rails and bands)
        private static List<Vector2> Ring(float r0, float r1, float y0, float y1)
        {
            return P(r0, y0, r1, y0, r1, y1, r0, y1, r0, y0);
        }

        // ------------------------------------------------------------ materials

        internal static Material Plain(string name, Color c, float metallic, float gloss)
        {
            var m = new Material(Shader.Find("Standard")) { name = "cape mercy lighthouse " + name, color = c };
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            return m;
        }

        private static Material StoneMaterial(string name, string texDir, string pack, bool granite, out string from)
        {
            var m = Plain(name, Color.white, 0f, 0.1f);
            string file = IslandTerrain.FindFile(texDir, pack, "_Color.jpg");
            if (file != null)
            {
                m.mainTexture = granite ? IslandTerrain.LoadColor(file, 0.9f, Color.grey, "lighthouse " + name, IslandTerrain.StoneHue, IslandTerrain.StoneCold, true)
                                       : IslandTerrain.LoadColor(file, 1f, Color.grey, "lighthouse " + name, null, 0f, true);
                Texture2D nrm = IslandTerrain.LoadNormal(IslandTerrain.FindFile(texDir, pack, "_NormalGL.jpg"), "lighthouse " + name, true);
                if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
                from = Path.GetFileName(file);
            }
            else
            {
                Texture2D nrm;
                m.mainTexture = DrawBlocks(granite, out nrm);
                m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP");
                from = granite ? "drawn granite blocks" : "drawn whitewashed blocks";
            }
            return m;
        }

        // Stone blocks drawn in code (one picture = 2.4 x 2.4 m): whitewash 6 courses x 3 blocks,
        // granite 4 courses x 2 blocks; mortar lines, block-to-block shade, grain, streaks. Normal map: the mortar is recessed.
        internal static Texture2D DrawBlocks(bool granite, out Texture2D normal)
        {
            const int N = 512;
            int rows = granite ? 4 : 6, per = granite ? 2 : 3;
            Color baseC = granite ? new Color(0.40f, 0.39f, 0.38f) : new Color(0.80f, 0.79f, 0.75f);
            Color mortar = granite ? new Color(0.24f, 0.24f, 0.23f) : new Color(0.60f, 0.59f, 0.56f);
            float vari = granite ? 0.16f : 0.07f;
            var px = new Color32[N * N];
            var hgt = new float[N * N];
            float rowH = N / (float)rows, colW = N / (float)per;
            for (int y = 0; y < N; y++)
            {
                int row = (int)(y / rowH);
                float fy = y - row * rowH;
                float off = (row % 2) * colW * 0.5f;
                for (int x = 0; x < N; x++)
                {
                    float xx = (x + off) % N;
                    int col = (int)(xx / colW);
                    float fx = xx - col * colW;
                    float edge = Mathf.Min(Mathf.Min(fy, rowH - fy), Mathf.Min(fx, colW - fx));
                    float m = Mathf.Clamp01((edge - 2.5f) / 2f);              // 0 = mortar, 1 = stone
                    int blockId = row * 7 + ((col + per) % per);
                    float shade = 1f + (H(blockId, 3) - 0.5f) * 2f * vari;
                    float grain = 0.93f + 0.14f * H(x, y * 3 + 11);
                    float big = 0.92f + 0.16f * Noise(x / 40f, y / 40f, 5);
                    float streak = 0.94f + 0.08f * Noise(x / 9f, y / 120f, 9);   // weathering running down
                    Color sc = baseC * shade * grain * big * streak;
                    if (granite && H(x * 7, y * 5) > 0.97f) sc *= 1.35f;          // light grains
                    Color c = Color.Lerp(mortar * (0.95f + 0.1f * H(x, y)), sc, m);
                    c.a = 1f;
                    px[y * N + x] = c;
                    hgt[y * N + x] = m * (0.9f + 0.1f * big);
                }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy lighthouse " + (granite ? "granite" : "wall"), wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            tex.SetPixels32(px); tex.Apply(true, false);

            // normal map in the game's format (1, y, y, x), like IslandTerrain.LoadNormal
            var np = new Color32[N * N];
            const float Strength = 2.5f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (hgt[y * N + (x + 1) % N] - hgt[y * N + (x + N - 1) % N]) * Strength;
                    float dy = (hgt[((y + 1) % N) * N + x] - hgt[((y + N - 1) % N) * N + x]) * Strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    byte nx = (byte)Mathf.Clamp((n.x * 0.5f + 0.5f) * 255f, 0f, 255f), ny = (byte)Mathf.Clamp((n.y * 0.5f + 0.5f) * 255f, 0f, 255f);
                    np[y * N + x] = new Color32(255, ny, ny, nx);
                }
            normal = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = tex.name + " normal", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            normal.SetPixels32(np); normal.Apply(true, false);
            return tex;
        }

        private static float H(int i, int j)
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
            // wraps every 512 px / scale is not needed: the picture is small and the seam is hidden by the mortar
            float a = H(xi + salt * 101, yi), b = H(xi + 1 + salt * 101, yi), c = H(xi + salt * 101, yi + 1), d = H(xi + 1 + salt * 101, yi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        // see-through glass (Standard shader, "Transparent" mode)
        internal static Material GlassMaterial(out string how)
        {
            var m = Plain("lantern glass", new Color(0.55f, 0.65f, 0.7f, 0.22f), 0f, 0.95f);
            // Fade, not Transparent: premultiplied glass adds the whole fog colour and sky reflection on top of the
            // already fogged background, so far windows glow at dusk. Plain alpha blend weighs both by the alpha.
            m.SetFloat("_Mode", 2f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = 3000;
            how = "Standard fade";
            return m;
        }

        // ------------------------------------------------------------ the light (an oil lamp with a lens, no electricity)
        //  - a small warm light only round the lantern (no floodlight on the ground)
        //  - two faint, soft beams (3 crossed planes each, soft-edged picture), seen mostly up close and in haze
        //  - the far glow: the lamp as seen from the sea, flashing when a beam sweeps past. It uses a copy of the
        //    game's own lighthouse halo material ("Standard (No fog)": fog does not hide it), it is always drawn
        //    at most 300 m from the viewer (scaled to keep its apparent size), so the camera's distance limits do
        //    not cut it, and a ray towards the lamp hides it behind the island's hills.

        private static float _occl = 1f, _nextRay;

        private static string BuildLight(Transform tower)
        {
            var lgo = new GameObject("lamp light");
            lgo.transform.SetParent(tower, false);
            lgo.transform.localPosition = new Vector3(0f, 18.9f, 0f);
            _lamp = lgo.transform;
            _light = lgo.AddComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color(1f, 0.72f, 0.4f);
            _light.range = Mathf.Max(2f, _cfgRange.Value);
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
            _light.enabled = false;

            Material halo = GameHaloMaterial();
            if (halo != null)
                Plugin.Note("Cape Mercy lighthouse: the game's halo material: '" + halo.name + "' " + halo.shader.name + ", texture "
                            + (halo.mainTexture != null ? halo.mainTexture.name : "none") + ", colour " + halo.color + ", queue " + halo.renderQueue
                            + ", keywords " + string.Join(" ", halo.shaderKeywords));
            Shader add = null; string addName = null;
            foreach (string n in new[] { "Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive", "Sprites/Default" })
            {
                add = Shader.Find(n);
                if (add != null) { addName = n; break; }
            }
            bool useHalo = halo != null && _cfgGlareGame.Value;
            if (add == null) return "lamp light only (no shader for the beams and the glow)";

            // beams: always our own additive material (the game's halo material drew them as solid white bands)
            _beamMat = new Material(add) { name = "cape mercy lighthouse beam", mainTexture = BeamTexture() };
            _beamMat.renderQueue = 3100;
            var pivot = new GameObject("beams");
            pivot.transform.SetParent(tower, false);
            pivot.transform.localPosition = new Vector3(0f, 18.9f, 0f);
            Mesh beam = BeamMesh(Mathf.Max(10f, _cfgBeamLen.Value));
            for (int k = 0; k < 2; k++)
            {
                var b = new GameObject("beam " + k);
                b.transform.SetParent(pivot.transform, false);
                b.transform.localRotation = Quaternion.Euler(1.2f, k * 180f, 0f);   // tilted a little downwards
                b.AddComponent<MeshFilter>().sharedMesh = beam;
                var r = b.AddComponent<MeshRenderer>();
                r.sharedMaterial = _beamMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            pivot.SetActive(false);
            _beamPivot = pivot.transform;

            // far glow
            string glare = "switched off";
            if (_cfgGlare.Value > 0f)
            {
                _glareMat = useHalo ? HaloCopy(halo, "glow", null) : new Material(add) { name = "cape mercy lighthouse glow" };
                if (_glareMat.mainTexture == null) _glareMat.mainTexture = GlowTexture();
                _glareMat.renderQueue = 3200;
                var go = new GameObject("far glow");
                go.transform.SetParent(tower, false);
                go.AddComponent<MeshFilter>().sharedMesh = QuadMesh();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _glareMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                _glare = go.transform;
                glare = useHalo ? "copy of the game's halo material (no fog)" : "own (" + addName + ", fog can hide it)";
            }
            _night = -1f;
            return "oil lamp light (range " + _light.range.ToString("F0") + " m), 2 soft beams " + _cfgBeamLen.Value.ToString("F0") + " m ("
                   + addName + "), far glow: " + glare + (_cfgAlways.Value ? "; lit day and night" : "");
        }

        // A copy of the game's halo material: alpha blended, emissive, not fogged. Its brightness comes from the emission,
        // its strength from the colour's alpha (set every frame).
        private static Material HaloCopy(Material halo, string name, Texture tex)
        {
            var m = new Material(halo) { name = "cape mercy lighthouse " + name + " (copy of " + halo.name + ")" };
            if (tex != null) m.mainTexture = tex;
            m.mainTextureScale = Vector2.one; m.mainTextureOffset = Vector2.zero;
            m.color = new Color(1f, 0.85f, 0.6f, 0f);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        // sets the strength of a beam/glow material (works for the halo copy and the additive one)
        private static void SetStrength(Material m, float a)
        {
            a = Mathf.Clamp01(a);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.4f, 0.26f, 0.5f * a));
            else
            {
                // halo copy: both the alpha and the emission follow the strength, so it fades even if the shader ignores one of them
                if (m.HasProperty("_Color")) m.color = new Color(1f, 0.85f, 0.6f, a);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1f, 0.78f, 0.48f) * (1.5f * a));
            }
        }

        internal static Mesh QuadMesh()
        {
            var mesh = new Mesh { name = "cape mercy lighthouse glow" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetNormals(new List<Vector3> { Vector3.back, Vector3.back, Vector3.back, Vector3.back });
            mesh.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return mesh;
        }

        // white, soft round spot (alpha falls off from the middle)
        internal static Texture2D GlowTexture()
        {
            const int N = 128;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(Mathf.Exp(-d * d * 9f) * 0.85f + Mathf.Exp(-d * d * 60f) * 0.6f) * Mathf.Clamp01((1f - d) * 4f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "cape mercy lighthouse glow", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        // the beam's picture: u = across (soft edges), v = along (fades out, no hard start at the lens)
        private static Texture2D BeamTexture()
        {
            const int W = 64, L = 256;
            var px = new Color32[W * L];
            for (int y = 0; y < L; y++)
            {
                float v = (y + 0.5f) / L;
                float along = Mathf.Pow(1f - v, 1.6f) * Mathf.Clamp01(v * 60f);
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2f - 1f;
                    float across = Mathf.Exp(-u * u * 5f) * Mathf.Clamp01((1f - Mathf.Abs(u)) * 6f);
                    px[y * W + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(along * across) * 255f));
                }
            }
            var t = new Texture2D(W, L, TextureFormat.RGBA32, true) { name = "cape mercy lighthouse beam", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(true, false);
            return t;
        }

        // a beam along +z: 3 planes crossed round its axis (each seen from both sides), widening outwards
        private static Mesh BeamMesh(float len)
        {
            float w0 = 0.5f, w1 = len * Mathf.Tan(2f * Mathf.Deg2Rad);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            for (int p = 0; p < 3; p++)
            {
                Quaternion q = Quaternion.Euler(0f, 0f, p * 60f);
                Vector3 side = q * Vector3.right;
                int i = v.Count;
                v.Add(-side * w0); v.Add(-side * w1 + Vector3.forward * len); v.Add(side * w1 + Vector3.forward * len); v.Add(side * w0);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
                for (int k = 0; k < 4; k++) c.Add(Color.white);
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
                t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
            var m = new Mesh { name = "cape mercy lighthouse beam" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(c); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // 0 = day, 1 = night (by the game's local time), with a half-hour fade
        private static float NightFactor()
        {
            if (_cfgAlways.Value) return 1f;
            if (Sun.sun == null) return 0f;
            float h = Sun.sun.localTime;
            if (!_timeLogged) { _timeLogged = true; Plugin.Note("Cape Mercy lighthouse: the game's local time now: " + h.ToString("F2")); }
            float on = _cfgOnHour.Value, off = _cfgOffHour.Value;
            return Mathf.Max(Mathf.Clamp01((h - on) / 0.5f + 1f), Mathf.Clamp01((off - h) / 0.5f));
        }

        // called every frame (Island.Tick)
        internal static void Tick()
        {
            if (_light == null) return;
            float n = NightFactor();
            if (_beamPivot != null) _beamPivot.localRotation = Quaternion.Euler(0f, (Time.time * _cfgRpm.Value * 6f) % 360f, 0f);
            UpdateGlare(n);
            if (Mathf.Abs(n - _night) < 0.005f) return;
            _night = n;
            bool on = n > 0.01f;
            _light.enabled = on;
            _light.intensity = 1.6f * n;
            if (_beamPivot != null)
            {
                _beamPivot.gameObject.SetActive(on);
                SetStrength(_beamMat, 0.3f * Mathf.Max(0f, _cfgBeamBright.Value) * n * (1f - CapeMercyWeather.WhiteK));
            }
            _lensMat.SetColor("_EmissionColor", Color.Lerp(new Color(0.05f, 0.045f, 0.03f), new Color(3f, 2.1f, 1f), n));
        }

        private static void UpdateGlare(float night)
        {
            if (_glare == null || _lamp == null) return;
            Camera cam = Plugin.MainCam;
            if (night <= 0.01f || cam == null) { if (_glare.gameObject.activeSelf) _glare.gameObject.SetActive(false); return; }
            Vector3 lamp = _lamp.position, eye = cam.transform.position;
            Vector3 toLamp = lamp - eye;
            float dist = toLamp.magnitude;
            if (dist < 1f) return;
            Vector3 dir = toLamp / dist;

            // hidden behind the island's hills? (a ray towards the lamp, a few times a second, fading in/out)
            if (Time.time >= _nextRay)
            {
                _nextRay = Time.time + 0.25f;
                bool hit = dist > 15f && Physics.Raycast(eye, dir, dist - 12f, 1 << 14, QueryTriggerInteraction.Ignore);
                _occlTarget = hit ? 0f : 1f;
            }
            _occl = Mathf.MoveTowards(_occl, _occlTarget, Time.deltaTime * 3f);

            // flash: how close a beam (either one) points at the viewer, horizontally
            float flash = 0f;
            if (_beamPivot != null)
            {
                Vector3 f = _beamPivot.forward; f.y = 0f; f.Normalize();
                Vector3 h = -dir; h.y = 0f; h.Normalize();
                float d = Mathf.Abs(Vector3.Dot(f, h));
                flash = Mathf.Clamp01((d - 0.985f) / 0.015f);   // about +-10 degrees: a flash of ~1 s
                flash = flash * flash * (3f - 2f * flash);
                flash *= 0.5f;                                    // half strength (the user)
            }
            float near = Mathf.Clamp01((dist - 40f) / 80f);   // close up the lamp itself is seen, not a glow
            // far limit: fully visible up to GlareMaxDistance, fading to nothing at 1.4x that (so not seen from other islands)
            float maxD = Mathf.Max(500f, _cfgGlareMax.Value);
            float far = 1f - Mathf.Clamp01((dist - maxD) / (0.4f * maxD));
            float vis = night * near * _occl * far * CapeMercyWeather.GlowLeft(dist);
            if (vis <= 0.005f) { if (_glare.gameObject.activeSelf) _glare.gameObject.SetActive(false); return; }
            if (!_glare.gameObject.activeSelf) _glare.gameObject.SetActive(true);

            // apparent size: at least GlareSize degrees; drawn at most 300 m away, scaled to look the same
            float size = Mathf.Max(4f, 2f * dist * Mathf.Tan(_cfgGlare.Value * Mathf.Deg2Rad * 0.5f)) * (1f + 1.5f * flash);
            float place = Mathf.Min(dist - Mathf.Min(dist * 0.5f, 3f + size * 0.5f), 300f);
            _glare.position = eye + dir * place;
            _glare.rotation = Quaternion.LookRotation(dir, cam.transform.up);
            _glare.localScale = Vector3.one * (size * place / dist);

            // brightness: a steady warm light, much stronger in the flash
            float b = Mathf.Max(0f, _cfgGlareBright.Value);
            if (_glareMat.HasProperty("_TintColor"))
                _glareMat.SetColor("_TintColor", new Color(0.5f, 0.42f, 0.3f, Mathf.Clamp01(0.5f * vis * b * (0.6f + 0.4f * flash))));
            else
            {
                // the game's halo material (alpha blended + emission): the emission gives the brightness (above 1 = glare)
                if (_glareMat.HasProperty("_Color")) _glareMat.color = new Color(1f, 0.85f, 0.6f, Mathf.Clamp01(vis * (0.55f + 0.45f * flash)));
                if (_glareMat.HasProperty("_EmissionColor"))
                    _glareMat.SetColor("_EmissionColor", new Color(1f, 0.8f, 0.5f) * (b * vis * (3f + 9f * flash)));
            }
        }
        private static float _occlTarget = 1f;

        // the material of the game's own lighthouse halo (the first one found)
        private static Material GameHaloMaterial()
        {
            try
            {
                foreach (LighthouseHalo h in Resources.FindObjectsOfTypeAll<LighthouseHalo>())
                {
                    if (h == null || !h.gameObject.scene.IsValid()) continue;
                    Renderer r = h.GetComponent<Renderer>();
                    if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
                }
            }
            catch (Exception) { }
            return null;
        }

        // The game's own lighthouses (for later: maybe their glow can be copied)
        private static string GameHalos()
        {
            try
            {
                var seen = new HashSet<string>();
                string s = "";
                foreach (LighthouseHalo h in Resources.FindObjectsOfTypeAll<LighthouseHalo>())
                {
                    if (h == null || !h.gameObject.scene.IsValid()) continue;
                    Renderer r = h.GetComponent<Renderer>();
                    string d = h.name + " [" + (r != null && r.sharedMaterial != null ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "no renderer") + "]";
                    if (seen.Add(d)) s += (s.Length > 0 ? "; " : "") + d;
                    if (seen.Count >= 5) break;
                }
                return s.Length > 0 ? s : "none found";
            }
            catch (Exception e) { return "error: " + e.Message; }
        }

        // ------------------------------------------------------------ mesh builder

        private sealed class MB
        {
            private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> t = new List<int>();

            internal bool Empty { get { return t.Count == 0; } }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd,
                              Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(na); n.Add(nb); n.Add(nc); n.Add(nd);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                // a, b, c, d clockwise, seen from the front
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            // A surface of revolution round the y axis. The profile (r, y) goes from the bottom upwards / inwards on top,
            // the outside is on its right. The texture repeats a whole number of times round (no seam).
            internal void Lathe(Matrix4x4 m, IList<Vector2> prof, int sides, float tile)
            {
                float acc = 0f;
                for (int s = 0; s + 1 < prof.Count; s++)
                {
                    Vector2 p0 = prof[s], p1 = prof[s + 1];
                    float len = (p1 - p0).magnitude;
                    if (len < 1e-5f) continue;
                    float v0 = acc / tile, v1 = (acc + len) / tile;
                    acc += len;
                    if (p0.x <= 0f && p1.x <= 0f) continue;
                    float rRef = Mathf.Max(0.01f, (p0.x + p1.x) * 0.5f);
                    float reps = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * rRef / tile));
                    Vector2 pn = new Vector2(p1.y - p0.y, -(p1.x - p0.x)).normalized;   // (radial, up)
                    for (int k = 0; k < sides; k++)
                    {
                        float a0 = k * 2f * Mathf.PI / sides, a1 = (k + 1) * 2f * Mathf.PI / sides;
                        float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                        Vector3 b0 = m.MultiplyPoint3x4(new Vector3(p0.x * c0, p0.y, p0.x * s0));
                        Vector3 t0 = m.MultiplyPoint3x4(new Vector3(p1.x * c0, p1.y, p1.x * s0));
                        Vector3 t1 = m.MultiplyPoint3x4(new Vector3(p1.x * c1, p1.y, p1.x * s1));
                        Vector3 b1 = m.MultiplyPoint3x4(new Vector3(p0.x * c1, p0.y, p0.x * s1));
                        Vector3 n0 = m.MultiplyVector(new Vector3(pn.x * c0, pn.y, pn.x * s0)).normalized;
                        Vector3 n1 = m.MultiplyVector(new Vector3(pn.x * c1, pn.y, pn.x * s1)).normalized;
                        float u0 = reps * k / sides, u1 = reps * (k + 1) / sides;
                        Quad(b0, t0, t1, b1, n0, n0, n1, n1, new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0));
                    }
                }
            }

            // a box (centre and size in the matrix's frame)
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
                Quad(m.MultiplyPoint3x4(a), m.MultiplyPoint3x4(b), m.MultiplyPoint3x4(c), m.MultiplyPoint3x4(d), nn, nn, nn, nn, ua, ub, uc, ud);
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
