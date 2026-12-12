using System;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The market hall in the game: MarketHallPlan (rule-based, validated) placed at [MarketHall] X / Z / FrontBearing,
    // between the trading house and the inn, turned 15 deg towards the market square (the user's approved layout:
    // rajzok\kikoto_elrendezes.svg). The ground under it is lowered to the floor - SiteDrop; it is never lower than the dock's
    // ice in front. The stalls' counters, shelves and goods come later as fittings (each stall: a counter with room behind
    // it for the NPC seller).
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgMarketOn, _cfgMarketStove;
        private static ConfigEntry<float> _cfgMarketX, _cfgMarketZ, _cfgMarketBearing, _cfgMarketFloor;

        private static void BindMarketConfig(ConfigFile cfg)
        {
            _cfgMarketOn = cfg.Bind("MarketHall", "Enabled", true, "The market hall between the trading house and the inn (three stalls: fish market, tools & gear, firewood & oil).");
            _cfgMarketX = cfg.Bind("MarketHall", "X", -80.5f, "Middle of the market hall: metres east of the island's centre.");
            _cfgMarketZ = cfg.Bind("MarketHall", "Z", 118.5f, "Middle of the market hall (without the porch): metres north of the island's centre.");
            _cfgMarketBearing = cfg.Bind("MarketHall", "FrontBearing", 15f, "The front with the porch and the double door faces this direction (0 = north; 15 = towards the market square and the bay).");
            _cfgMarketFloor = cfg.Bind("MarketHall", "FloorHeight", 2.0f, "Height of the floor above the sea (the dock's ice is at about 1.15 m).");
            _cfgMarketStove = cfg.Bind("MarketHall", "Stove", true, "An iron stove in the aisle with a chimney (and smoke); independent of [Buildings] Chimneys.");
        }

        // stones keep off the hall, its porch and steps (IslandRocks asks this through BlocksAny)
        private static bool MarketBlocks(float x, float z)
        {
            return _cfgMarketOn != null && _cfgMarketOn.Value
                   && InRect(x, z, _cfgMarketX.Value, _cfgMarketZ.Value, _cfgMarketBearing.Value, (float)MarketHallPlan.L * 0.5f + 5f,
                             (float)-MarketHallPlan.Wd * 0.5f - 5f, (float)(MarketHallPlan.Wd * 0.5f + MarketHallPlan.PorchD) + 5f);
        }

        internal static string BuildMarketHall(Transform island)
        {
            if (_cfgMarketOn == null || !_cfgMarketOn.Value) return "market hall: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = island.GetComponentInChildren<Terrain>();
            if (_mWall == null) MakeMaterials();
            float x = _cfgMarketX.Value, z = _cfgMarketZ.Value, yaw = _cfgMarketBearing.Value, floor = _cfgMarketFloor.Value;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float scx = (float)((MarketHallPlan.SiteX0 + MarketHallPlan.SiteX1) / 2), scz = (float)((MarketHallPlan.SiteZ0 + MarketHallPlan.SiteZ1) / 2);
            Vector3 sc = new Vector3(x, 0f, z) + rot * new Vector3(scx, 0f, scz);
            string low = ter != null ? LowerRect(ter, island, sc, rot, (float)((MarketHallPlan.SiteX1 - MarketHallPlan.SiteX0) / 2), (float)((MarketHallPlan.SiteZ1 - MarketHallPlan.SiteZ0) / 2),
                                                 floor - (float)BuildingRules.SiteDrop, (float)BuildingRules.SiteBlend) : "no terrain";
            Func<double, double, double> terrain = GroundSampler(ter, island);
            Func<double, double, double> ground = (gx, gz) => Math.Max(terrain(gx, gz), MarketHallPlan.IceY);
            Model m = MarketHallPlan.Build(x, z, yaw, floor, ground, Lamps, _cfgMarketStove.Value);
            Begin(island, "Cape Mercy market hall", new Vector3(x, floor, z), yaw, false);
            int tris = BuildModel(m);
            string check = CheckModel(m, island);
            return "market hall (rule-based): at x " + x.ToString("F1") + ", z " + z.ToString("F1") + ", front bearing " + yaw.ToString("F0") + ", floor " + floor.ToString("F2")
                   + " m (" + low + "); " + m.Parts.Count + " parts, " + tris + " triangles; " + string.Join("; ", m.Notes.ToArray()) + "; " + check + "; "
                   + sw.ElapsedMilliseconds + " ms";
        }
    }
}
