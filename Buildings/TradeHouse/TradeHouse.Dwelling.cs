using System;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The two dwellings ("Lakóépület") across the back street (harbour master plan, rajzok\kikoto_elrendezes.svg): DwellingPlan
    // (rule-based, validated) placed at [Dwelling1] / [Dwelling2]. NOT walkable: shut door, dark panes (they glow: lit windows),
    // chimney with smoke over the living-room fireplace. The ground under each is lowered to the floor - SiteDrop.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgDw1On, _cfgDw2On;
        private static ConfigEntry<float> _cfgDw1X, _cfgDw1Z, _cfgDw1Bearing, _cfgDw1Floor, _cfgDw2X, _cfgDw2Z, _cfgDw2Bearing, _cfgDw2Floor;

        private static void BindDwellingConfig(ConfigFile cfg)
        {
            _cfgDw1On = cfg.Bind("Dwelling1", "Enabled", true, "The first dwelling (west), across the back street from the market hall; not walkable.");
            _cfgDw1X = cfg.Bind("Dwelling1", "X", -117f, "Middle of the dwelling: metres east of the island's centre.");
            _cfgDw1Z = cfg.Bind("Dwelling1", "Z", 91f, "Middle of the dwelling (without the porch): metres north of the island's centre.");
            _cfgDw1Bearing = cfg.Bind("Dwelling1", "FrontBearing", 0f, "The front with the porch faces this direction (0 = north, onto the back street).");
            _cfgDw1Floor = cfg.Bind("Dwelling1", "FloorHeight", 0f, "Height of the floor above the sea; 0 = automatic (the ground in the middle + 0.45 m).");
            _cfgDw2On = cfg.Bind("Dwelling2", "Enabled", true, "The second dwelling (east, mirror image of the first); not walkable.");
            _cfgDw2X = cfg.Bind("Dwelling2", "X", -75f, "Middle of the dwelling: metres east of the island's centre.");
            _cfgDw2Z = cfg.Bind("Dwelling2", "Z", 91f, "Middle of the dwelling (without the porch): metres north of the island's centre.");
            _cfgDw2Bearing = cfg.Bind("Dwelling2", "FrontBearing", 0f, "The front with the porch faces this direction (0 = north, onto the back street).");
            _cfgDw2Floor = cfg.Bind("Dwelling2", "FloorHeight", 0f, "Height of the floor above the sea; 0 = automatic (the ground in the middle + 0.45 m).");
        }

        private static bool DwellingBlocks(float x, float z)
        {
            double hl = DwellingPlan.L / 2 + 5, b = -DwellingPlan.Wd / 2 - 5, f = DwellingPlan.Wd / 2 + DwellingPlan.PorchD + 5;
            return (_cfgDw1On != null && _cfgDw1On.Value && InRect(x, z, _cfgDw1X.Value, _cfgDw1Z.Value, _cfgDw1Bearing.Value, (float)hl, (float)b, (float)f))
                   || (_cfgDw2On != null && _cfgDw2On.Value && InRect(x, z, _cfgDw2X.Value, _cfgDw2Z.Value, _cfgDw2Bearing.Value, (float)hl, (float)b, (float)f));
        }

        internal static string BuildDwellings(Transform island)
        {
            string a = BuildDwelling(island, 1, _cfgDw1On, _cfgDw1X, _cfgDw1Z, _cfgDw1Bearing, _cfgDw1Floor);
            string b = BuildDwelling(island, 2, _cfgDw2On, _cfgDw2X, _cfgDw2Z, _cfgDw2Bearing, _cfgDw2Floor);
            return a + "; " + b;
        }

        private static string BuildDwelling(Transform island, int variant, ConfigEntry<bool> on, ConfigEntry<float> cx, ConfigEntry<float> cz,
                                            ConfigEntry<float> cb, ConfigEntry<float> cf)
        {
            string name = "dwelling " + variant;
            if (on == null || !on.Value) return name + ": switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = island.GetComponentInChildren<Terrain>();
            float x = cx.Value, z = cz.Value, yaw = cb.Value;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float ground = 1.5f;
            if (ter != null)
                ground = ter.SampleHeight(island.TransformPoint(new Vector3(x, 0f, z))) + ter.transform.position.y - island.position.y;
            float floor = cf.Value > 0f ? cf.Value : ground + 0.45f;
            float scx = (float)((DwellingPlan.SiteX0 + DwellingPlan.SiteX1) / 2), scz = (float)((DwellingPlan.SiteZ0 + DwellingPlan.SiteZ1) / 2);
            Vector3 sc = new Vector3(x, 0f, z) + rot * new Vector3(scx, 0f, scz);
            string low = ter != null ? LowerRect(ter, island, sc, rot, (float)((DwellingPlan.SiteX1 - DwellingPlan.SiteX0) / 2), (float)((DwellingPlan.SiteZ1 - DwellingPlan.SiteZ0) / 2),
                                                 floor - (float)BuildingRules.SiteDrop, (float)BuildingRules.SiteBlend) : "no terrain";
            Model m = DwellingPlan.Build(variant, x, z, yaw, floor, GroundSampler(ter, island), Lamps);
            Begin(island, "Cape Mercy " + name, new Vector3(x, floor, z), yaw, false);
            int tris = BuildModel(m);
            string check = CheckModel(m, island);
            return name + " (rule-based): at x " + x.ToString("F1") + ", z " + z.ToString("F1") + ", front bearing " + yaw.ToString("F0") + ", floor " + floor.ToString("F2")
                   + " m (ground in the middle " + ground.ToString("F2") + " m; " + low + "); " + m.Parts.Count + " parts, " + tris + " triangles; "
                   + string.Join("; ", m.Notes.ToArray()) + "; " + check + "; " + sw.ElapsedMilliseconds + " ms";
        }
    }
}
