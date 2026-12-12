using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The boathouse (our own multi-view drawing rajzok\csonakhaz_terv.svg, approved by the user): 12 x 7 m, eaves 3.2,
    // ridge 6.1 m, ~40 deg roof, no chimney. Building-local: +z = the gate (water side), the long axis runs along z.
    // The front 5.2 m stands on piles over the water: open boat bay between two walkways; then the slipway (4.4 m)
    // up to the workshop at the back (land, stone plinth). Walkable: walkways, slipway, workshop (side and back doors
    // open). The loft over the back half is looks only (the ladder is scenery). A simple rowing boat built in code lies
    // half drawn up on the slipway; capstan, workbench, oars, rope coils, barrels/crates (the game's item looks).
    // Place: the user's F9 on the bay's east side, right next to the ice: [Boathouse] X / Z / GateBearing.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgBoatOn, _cfgBoatBoat;
        private static ConfigEntry<float> _cfgBoatX, _cfgBoatZ, _cfgBoatBearing, _cfgBoatFloor;

        private const float BHL = 12f, BHW = 7f, BE = 3.2f, BR = 6.14f;
        private const float GateW = 4.4f, GateH = 3.0f, SlipHW = 1.6f, WetZ = 0.8f, ShopZ = -3.6f, SlipDeg = 13.4f;

        private static void BindBoathouseConfig(ConfigFile cfg)
        {
            _cfgBoatOn = cfg.Bind("Boathouse", "Enabled", true, "The boathouse on the bay's east side (walkways, slipway and workshop can be walked).");
            _cfgBoatX = cfg.Bind("Boathouse", "X", -44f, "Middle of the boathouse: metres east of the island's centre.");
            _cfgBoatZ = cfg.Bind("Boathouse", "Z", 179.5f, "Middle of the boathouse: metres north of the island's centre.");
            _cfgBoatBearing = cfg.Bind("Boathouse", "GateBearing", 300f, "The gate (water side) faces this direction (degrees, 0 = north, 270 = west).");
            _cfgBoatFloor = cfg.Bind("Boathouse", "FloorHeight", 2.0f, "Height of the walkways' floor above the sea (the bay's ice is at about 1.15 m).");
            BindBoatPropsConfig(cfg);
            _cfgBoatBoat = cfg.Bind("Boathouse", "RowingBoat", false, "The rowing boat on the slipway (also needs [Buildings] Furniture). Off for now (user's wish).");
        }

        private static bool BoatBlocks(float x, float z)
        {
            return _cfgBoatOn != null && _cfgBoatOn.Value
                   && InRect(x, z, _cfgBoatX.Value, _cfgBoatZ.Value, _cfgBoatBearing.Value, BHW * 0.5f + 6f, -BHL * 0.5f - 6f, BHL * 0.5f + 4f);
        }

        // height of the slipway's surface (building-local) at z
        private static float SlipY(float z) { return -0.12f - (z - ShopZ) * Mathf.Tan(SlipDeg * Mathf.Deg2Rad); }

        // The boathouse is rule-based now (BoathousePlan.cs, validated by BuildingCheck.cs); house frame x = towards the gate,
        // so yaw = GateBearing - 90. The old hand-placed version is in ..\backup_2026-12-12_11_trade_house_before_boathouse.
        // Its loft, gate leaves, hoist beam, fittings and the rowing boat ([Boathouse] RowingBoat) come back later, validated.
        internal static string BuildBoathouse(Transform island)
        {
            if (_cfgBoatOn == null || !_cfgBoatOn.Value) return "boathouse: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = island.GetComponentInChildren<Terrain>();
            float x = _cfgBoatX.Value, z = _cfgBoatZ.Value, yaw = _cfgBoatBearing.Value - 90f, floor = _cfgBoatFloor.Value;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float scx = (float)((BoathousePlan.SiteX0 + BoathousePlan.SiteX1) / 2), scz = (float)((BoathousePlan.SiteZ0 + BoathousePlan.SiteZ1) / 2);
            Vector3 sc = new Vector3(x, 0f, z) + rot * new Vector3(scx, 0f, scz);
            string low = ter != null ? LowerRect(ter, island, sc, rot, (float)((BoathousePlan.SiteX1 - BoathousePlan.SiteX0) / 2), (float)((BoathousePlan.SiteZ1 - BoathousePlan.SiteZ0) / 2),
                                                 floor - (float)BuildingRules.SiteDrop, (float)BuildingRules.SiteBlend) : "no terrain";
            Model m = BoathousePlan.Build(x, z, yaw, floor, GroundSampler(ter, island), Lamps);
            Begin(island, "Cape Mercy boathouse", new Vector3(x, floor, z), yaw, false);
            int tris = BuildModel(m);
            string boat = BoathouseWhaleBoat() + BoathouseFittings();
            string check = CheckModel(m, island);
            // is the gate on open water?
            string water = "";
            if (IslandIce.OpenAt != null)
            {
                Vector3 g = new Vector3(x, 0f, z) + rot * new Vector3((float)BoathousePlan.SlipEnd, 0f, 0f);
                water = "; at the slipway's end: " + (IslandIce.OpenAt(g.x, g.z) > 0.5f ? "open water" : "ice");
            }
            return "boathouse (rule-based): at x " + x.ToString("F0") + ", z " + z.ToString("F1") + ", gate bearing " + _cfgBoatBearing.Value.ToString("F0") + ", floor " + floor.ToString("F2")
                   + " m (" + low + "); " + m.Parts.Count + " parts, " + tris + " triangles; " + string.Join("; ", m.Notes.ToArray()) + boat + water + "; " + check + "; " + sw.ElapsedMilliseconds + " ms";
        }
        // A simple clinker-less rowing boat, 5 m, built of sections (frame m: z = towards the bow, y = up, keel at y 0).
        private static void RowingBoat(Matrix4x4 m)
        {
            Material paint = Lighthouse.Plain("boat paint", new Color(0.30f, 0.36f, 0.40f), 0f, 0.25f);
            var outer = _b.Get(paint);
            var inner = _b.Get(_mFloor);
            const int N = 12;
            const float Len = 5f;
            var gun = new Vector3[N + 1, 2]; var chi = new Vector3[N + 1, 2]; var keel = new Vector3[N + 1];
            for (int k = 0; k <= N; k++)
            {
                float t = k / (float)N;
                float w = 0.72f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.2f, 1f, t)), 0.7f);
                float zz = -Len * 0.5f + t * Len;
                float kl = 0.12f * Mathf.Pow(t, 4f) + 0.05f * Mathf.Pow(1f - t, 3f);
                float g = 0.62f + 0.16f * Mathf.Pow(t, 3f) + 0.06f * Mathf.Pow(1f - t, 2f);
                keel[k] = new Vector3(0f, kl, zz);
                for (int s = 0; s < 2; s++)
                {
                    float sg = s == 0 ? -1f : 1f;
                    gun[k, s] = new Vector3(sg * w, g, zz);
                    chi[k, s] = new Vector3(sg * w * 0.78f, kl + 0.2f, zz);
                }
            }
            for (int k = 0; k < N; k++)
                for (int s = 0; s < 2; s++)
                {
                    float sg = s == 0 ? -1f : 1f;
                    Vector3 ns = m.MultiplyVector(new Vector3(sg, 0.15f, 0f)).normalized, nb = m.MultiplyVector(new Vector3(sg * 0.6f, -1f, 0f)).normalized;
                    Vector3 a = m.MultiplyPoint3x4(gun[k, s]), b = m.MultiplyPoint3x4(gun[k + 1, s]), c = m.MultiplyPoint3x4(chi[k + 1, s]), d = m.MultiplyPoint3x4(chi[k, s]);
                    Vector3 e = m.MultiplyPoint3x4(keel[k + 1]), f = m.MultiplyPoint3x4(keel[k]);
                    Vector2 u0 = new Vector2(k * 0.4f, 0f), u1 = new Vector2((k + 1) * 0.4f, 0f), v0 = new Vector2(k * 0.4f, 0.5f), v1 = new Vector2((k + 1) * 0.4f, 0.5f);
                    outer.Face(a, b, c, d, ns, v0, v1, u1, u0);
                    inner.Face(a, b, c, d, -ns, v0, v1, u1, u0);
                    outer.Face(d, c, e, f, nb, v0, v1, u1, u0);
                    inner.Face(d, c, e, f, -nb, v0, v1, u1, u0);
                }
            // transom
            Vector3 tn = m.MultiplyVector(Vector3.back);
            Vector3 g0 = m.MultiplyPoint3x4(gun[0, 0]), g1 = m.MultiplyPoint3x4(gun[0, 1]), c0 = m.MultiplyPoint3x4(chi[0, 0]), c1 = m.MultiplyPoint3x4(chi[0, 1]), k0 = m.MultiplyPoint3x4(keel[0]);
            foreach (int sgn in new[] { 1, -1 })
            {
                var mb = sgn > 0 ? outer : inner;
                mb.Face(g0, g1, c1, c0, tn * sgn, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                mb.Face(c0, c1, k0, k0, tn * sgn, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            // gunwale rails, thwarts, oars inside
            for (int k = 0; k < N; k++)
                for (int s = 0; s < 2; s++)
                {
                    Vector3 a = gun[k, s], b = gun[k + 1, s];
                    Box(_mTimber, m * Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(b - a, Vector3.up), Vector3.one), Vector3.zero, new Vector3(0.06f, 0.05f, (b - a).magnitude + 0.02f), false, 1f);
                }
            foreach (float tz in new[] { -1.4f, -0.1f, 1.0f })
            {
                float t = (tz + Len * 0.5f) / Len;
                float w = 0.72f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.2f, 1f, t)), 0.7f);
                Box(_mTimber, m, new Vector3(0f, 0.47f, tz), new Vector3(2f * w * 0.92f, 0.04f, 0.24f), false, 1f);
            }
            for (int s = -1; s <= 1; s += 2)
                Box(_mTimber, m, new Vector3(s * 0.22f, 0.36f, 0.1f), new Vector3(0.05f, 0.04f, 2.5f), false, 1f);
        }
    }
}
