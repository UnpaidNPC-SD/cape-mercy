using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The inn's decoration (models: Props/Models/InnDecorModels.cs, offline picture: BuildingCheck "inndecor"), called from
    // InnFittings: whale-rib chandelier over the common table, the hearth corner, coat pegs beside the front door, the memorial wall.
    internal static partial class TradeHouse
    {
        private const float ChanY = 2.78f;     // the chandelier's hub (house y); its lanterns end about 2.3 m over the floor
        private static Dictionary<string, Material> _decorMats;

        private static Material DecorMat(string m)
        {
            if (m == "bone" || m == "timber" || m == "iron") return ModelMat(m);
            if (_decorMats == null)
                _decorMats = new Dictionary<string, Material>
                {
                    { "hide", Lighthouse.Plain("reindeer hide", new Color(0.36f, 0.29f, 0.23f), 0f, 0.02f) },
                    { "hideedge", Lighthouse.Plain("reindeer hide edge", new Color(0.62f, 0.56f, 0.47f), 0f, 0.02f) },
                    { "seal", Lighthouse.Plain("seal skin", new Color(0.40f, 0.40f, 0.38f), 0f, 0.15f) },
                    { "sealedge", Lighthouse.Plain("seal skin edge", new Color(0.55f, 0.54f, 0.50f), 0f, 0.15f) },
                    { "log", Lighthouse.Plain("firewood bark", new Color(0.29f, 0.21f, 0.15f), 0f, 0.03f) },
                    { "logend", Lighthouse.Plain("firewood end", new Color(0.62f, 0.47f, 0.31f), 0f, 0.03f) },
                    { "oilskin", Lighthouse.Plain("oilskin coat", new Color(0.46f, 0.34f, 0.14f), 0f, 0.25f) },
                    { "oilskinedge", Lighthouse.Plain("oilskin coat edge", new Color(0.34f, 0.25f, 0.11f), 0f, 0.2f) },
                    { "wool", Lighthouse.Plain("wool coat", new Color(0.16f, 0.20f, 0.25f), 0f, 0.02f) },
                    { "wooledge", Lighthouse.Plain("wool coat edge", new Color(0.11f, 0.14f, 0.18f), 0f, 0.02f) },
                    { "capwool", Lighthouse.Plain("wool cap", new Color(0.42f, 0.16f, 0.13f), 0f, 0.02f) },
                    { "leather", Lighthouse.Plain("sea boots", new Color(0.17f, 0.11f, 0.07f), 0f, 0.3f) },
                    { "leatheredge", Lighthouse.Plain("sea boots edge", new Color(0.30f, 0.21f, 0.13f), 0f, 0.2f) },
                    { "cork", Lighthouse.Plain("cork", new Color(0.62f, 0.45f, 0.28f), 0f, 0.1f) },
                };
            Material r;
            return _decorMats.TryGetValue(m, out r) ? r : SmallMat(m);
        }

        private static float DecorTile(string m) { return m == "net" ? _netScale : SmallTile(m); }

        private static GameObject Decor(string name, List<BoatTri> tris, Vector3 pos, float yaw)
        {
            return TriModel(_root, name, tris, pos, Quaternion.Euler(0f, yaw, 0f), DecorMat, DecorTile, true);
        }

        private static void InnDecor(Quaternion none)
        {
            MakeVillageMaterials();     // the net
            SmallModelMaterials();

            // ---- the chandelier hangs from the ridge beam (z 0), between two trusses, over the common table
            var hub = new Vector3(ComTX, ChanY, 0f);
            Decor("whale rib chandelier", InnDecorModels.Chandelier(4.95 - ChanY), hub, 0f);
            if (LampsOn)
                for (int i = 0; i < InnDecorModels.Lamps; i++)
                {
                    Vector3 at = U(InnDecorModels.LampTop(i));
                    // one real light in the middle for all three (dimmer than a ceiling lamp), the others only flame and glow
                    Lamp l = MakeLamp(_root, "chandelier " + i, hub + at, new Vector3(-at.z, 0f, at.x), 5f, "lantern m", i == 0);
                    if (l.light == null) continue;
                    l.baseInt *= 0.7f;
                    l.light.transform.position = _root.TransformPoint(hub + new Vector3(0f, -0.3f, 0f));
                }

            // ---- the hearth corner: two chairs facing each other before the fire, kettle, firewood, crossed harpoons on the breast
            const float ChX = 1.36f, ChZ = -2.85f;
            foreach (int s in new[] { -1, 1 })
            {
                var c = new Vector3(ComTX + s * ChX, 0f, ChZ);
                Decor("hearth chair", InnDecorModels.HearthChair(s < 0 ? 0 : 1), c, s < 0 ? 90f : -90f);
                var b = new Bounds(c + Vector3.up * (float)InnDecorModels.ChairH * 0.5f, new Vector3((float)InnDecorModels.ChairD, (float)InnDecorModels.ChairH, (float)InnDecorModels.ChairW));
                Solid(Matrix4x4.identity, new Vector3(b.center.x, 0.21f, b.center.z), new Vector3(b.size.x, 0.42f, b.size.z));
                Solid(Matrix4x4.identity, new Vector3(c.x + s * 0.24f, 0.48f, c.z), new Vector3(0.08f, 0.96f, b.size.z));
                _inDone.Add(new Placed { name = "hearth chair", b = b, inside = true, on = "" });
            }
            Put(InKind("kettle m"), none, new Vector3((float)InnPlan.FireX + 0.62f, 0.04f, -3.44f), false, "hearth", "kettle m");
            const float FwW = 0.78f, FwL = 0.36f;
            var fw = new Vector3(-2.44f, 0f, -4.3f);
            Decor("firewood", InnDecorModels.Firewood(FwW, 4, FwL), fw, 0f);
            var fb = new Bounds(fw + new Vector3(0f, 0.2f, FwL * 0.5f), new Vector3(FwW, 0.4f, FwL));
            Solid(Matrix4x4.identity, fb.center, fb.size);
            _inDone.Add(new Placed { name = "firewood", b = fb, inside = true, on = "" });
            Decor("harpoons", InnDecorModels.Harpoons(), new Vector3((float)InnPlan.FireX, 1.72f, -4.3f + (float)InnPlan.FireD), 0f);

            // ---- coat pegs on the front wall right of the door, boots and a bucket under them
            Decor("coat pegs", InnDecorModels.CoatPegs(), new Vector3(2.03f, 1.72f, 4.3f), 180f);
            _inDone.Add(new Placed { name = "coat pegs", b = new Bounds(new Vector3(2.03f, 1.3f, 4.2f), new Vector3(0.74f, 1f, 0.18f)), inside = true, on = "wall" });
            Decor("sea boots", InnDecorModels.Boots(), new Vector3(1.86f, 0f, 4.13f), 180f);
            _inDone.Add(new Placed { name = "sea boots", b = new Bounds(new Vector3(1.86f, 0.19f, 4.13f), new Vector3(0.28f, 0.38f, 0.32f)), inside = true, on = "" });
            Put(InKind("bucket"), none, new Vector3(2.24f, 0f, 4.12f), false, "", "bucket");

            // ---- the memorial wall between the guest rooms' doors, round the clock (its middle at z -0.35)
            Decor("memorial wall", InnDecorModels.MemorialWall(), new Vector3(-4.4f, 0f, -0.35f), 90f);
        }
    }
}
