using System;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The market hall in the game: MarketHallPlan (rule-based, validated) placed at [MarketHall] X2 / Z2 / FrontBearing2:
    // at the back (south) of the market square, facing the bay across it (the harbour master plan:
    // rajzok\kikoto_elrendezes.svg). The ground under it is lowered to the floor - SiteDrop; it is never lower than the dock's
    // ice in front. The stalls' counters, shelves and goods are the fittings in TradeHouse.MarketProps.cs (each stall: a counter
    // with room behind it for the NPC seller; the fish stall shows king crabs on ice).
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgMarketOn, _cfgMarketFire;
        private static ConfigEntry<float> _cfgMarketX, _cfgMarketZ, _cfgMarketBearing, _cfgMarketFloor;

        private static void BindMarketConfig(ConfigFile cfg)
        {
            _cfgMarketOn = cfg.Bind("MarketHall", "Enabled", true, "The market hall between the trading house and the inn (three stalls: fish market, tools & gear, firewood & oil).");
            _cfgMarketX = cfg.Bind("MarketHall", "X2", -96f, "Middle of the market hall: metres east of the island's centre (the harbour master plan, rajzok\\kikoto_elrendezes.svg: the market square in the middle, the trading house on its west side, the market hall at its back, the inn on its east side; the waterfront houses gable to the water).");
            _cfgMarketZ = cfg.Bind("MarketHall", "Z2", 106f, "Middle of the market hall (without the porch): metres north of the island's centre.");
            _cfgMarketBearing = cfg.Bind("MarketHall", "FrontBearing2", 0f, "The front with the porch and the double door faces this direction (0 = north: across the market square to the bay).");
            _cfgMarketFloor = cfg.Bind("MarketHall", "FloorHeight2", 2.8f, "Height of the floor above the sea (the dock's ice is at about 1.15 m).");
            _cfgMarketFire = cfg.Bind("MarketHall", "Fireplace", true, "A brick fireplace with a chimney (and smoke) on the front wall between the two east windows (the user's F9); independent of [Buildings] Chimneys.");
            BindMarketPropsConfig(cfg);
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
            Model m = MarketHallPlan.Build(x, z, yaw, floor, ground, Lamps, _cfgMarketFire.Value);
            Begin(island, "Cape Mercy market hall", new Vector3(x, floor, z), yaw, false);
            int tris = BuildModel(m);
            string fit = MarketFittings();
            string check = CheckModel(m, island);
            return "market hall (rule-based): at x " + x.ToString("F1") + ", z " + z.ToString("F1") + ", front bearing " + yaw.ToString("F0") + ", floor " + floor.ToString("F2")
                   + " m (" + low + "); " + m.Parts.Count + " parts, " + tris + " triangles; " + string.Join("; ", m.Notes.ToArray()) + "; " + check + fit + "; "
                   + sw.ElapsedMilliseconds + " ms";
        }
    }
}
