using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The inn ("Fogadó"): the FIRST rule-based house. Its design is InnPlan.cs (pure C#, built from BuildingKit modules on
    // the 0.25 m grid, the roof computed from the walls); here it is placed on the island, turned into meshes and colliders
    // (TradeHouse.Rules.cs), and checked by the building validator (BuildingCheck.cs) on the real ground.
    // The old hand-placed inn (with its drawn-in-code porch roof) is in the backup: backup_2026-12-12_01_before_validator.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgInnOn;
        private static ConfigEntry<float> _cfgInnX, _cfgInnZ, _cfgInnBearing, _cfgInnFloor;

        // eave/ridge used by the older shared helpers (GableAt, OpenTruss, Post, RoofOver); Begin() resets them
        private static float _e = Eave, _r = Ridge;

        // a window hole of the older houses (the boathouse uses it)
        private static Hole Win(float u) { return new Hole(u, 0.9f, 0.95f, 2.1f); }

        private static void BindInnConfig(ConfigFile cfg)
        {
            _cfgInnOn = cfg.Bind("Inn", "Enabled", true, "The inn on the bay's east shore, facing the bay (only its guest hall can be walked into).");
            _cfgInnX = cfg.Bind("Inn", "X4", -77.75f, "Middle of the inn: metres east of the island's centre (the harbour master plan, rajzok\\kikoto_elrendezes.svg: the market square in the middle, the trading house on its west side, the market hall at its back, the inn on its east side; the waterfront houses gable to the water).");
            _cfgInnZ = cfg.Bind("Inn", "Z4", 115f, "Middle of the inn (without the porch): metres north of the island's centre.");
            _cfgInnBearing = cfg.Bind("Inn", "FrontBearing4", 270f, "The front with the entrance porch faces this direction (0 = north, 270 = west: onto the market square; the kitchen end is at the water).");
            _cfgInnFloor = cfg.Bind("Inn", "FloorHeight", 0f, "Height of the floor above the sea; 0 = automatic (the ground in the middle + 0.45 m).");
            BindInnPropsConfig(cfg);
        }

        private static bool InnBlocks(float x, float z)
        {
            return _cfgInnOn != null && _cfgInnOn.Value
                   && InRect(x, z, _cfgInnX.Value, _cfgInnZ.Value, _cfgInnBearing.Value, (float)(InnPlan.L / 2 + 6), (float)(-InnPlan.Wd / 2 - 6), (float)(InnPlan.Wd / 2 + InnPlan.PorchD + 6));
        }

        internal static string BuildInn(Transform island)
        {
            if (_cfgInnOn == null || !_cfgInnOn.Value) return "inn: switched off";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Terrain ter = island.GetComponentInChildren<Terrain>();
            float x = _cfgInnX.Value, z = _cfgInnZ.Value, yaw = _cfgInnBearing.Value;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float ground = 1.5f;
            if (ter != null)
                ground = ter.SampleHeight(island.TransformPoint(new Vector3(x, 0f, z))) + ter.transform.position.y - island.position.y;
            float floor = _cfgInnFloor.Value > 0f ? _cfgInnFloor.Value : ground + 0.45f;

            // the site: the ground under the house, porch and plinth is lowered to the floor - SiteDrop (never raised)
            float scx = (float)((InnPlan.SiteX0 + InnPlan.SiteX1) / 2), scz = (float)((InnPlan.SiteZ0 + InnPlan.SiteZ1) / 2);
            Vector3 sc = new Vector3(x, 0f, z) + rot * new Vector3(scx, 0f, scz);
            string low = ter != null ? LowerRect(ter, island, sc, rot, (float)((InnPlan.SiteX1 - InnPlan.SiteX0) / 2), (float)((InnPlan.SiteZ1 - InnPlan.SiteZ0) / 2),
                                                 floor - (float)BuildingRules.SiteDrop, (float)BuildingRules.SiteBlend) : "no terrain";

            Model m = InnPlan.Build(x, z, yaw, floor, GroundSampler(ter, island), Lamps, _cfgInnFireplace.Value);
            Begin(island, "Cape Mercy inn", new Vector3(x, floor, z), yaw, false);
            int tris = BuildModel(m);
            _innFloorY = floor;
            string fit = InnFittings();
            string check = CheckModel(m, island);
            string sign = InnTavern(island, x, z, rot, floor);
            return "inn (rule-based): at x " + x.ToString("F0") + ", z " + z.ToString("F0") + ", front bearing " + yaw.ToString("F0") + ", floor " + floor.ToString("F2")
                   + " m (ground in the middle " + ground.ToString("F2") + " m; " + low + "); " + m.Parts.Count + " parts, " + tris + " triangles; "
                   + string.Join("; ", m.Notes.ToArray()) + "; " + check + fit + "; " + sign + "; " + sw.ElapsedMilliseconds + " ms";
        }
    }
}
