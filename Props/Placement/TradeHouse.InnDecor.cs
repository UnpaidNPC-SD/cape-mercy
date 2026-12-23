using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The inn's decoration (models: Props/Models/InnDecorModels.cs, offline picture: BuildingCheck "inndecor"), called from
    // InnFittings: whale-rib chandelier over the common table, the hearth corner, coat pegs beside the front door, the memorial wall.
    internal static partial class TradeHouse
    {
        private const float ChanY = 2.18f;     // the chandelier's hub (house y); its ribs end below the tie beam (2.656), its lanterns about 1.7 m over the floor, over the table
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
                    { "bear", Lighthouse.Plain("polar bear skin", new Color(0.80f, 0.77f, 0.69f), 0f, 0.02f) },
                    { "bearedge", Lighthouse.Plain("polar bear skin edge", new Color(0.70f, 0.65f, 0.54f), 0f, 0.02f) },
                    { "kelp", Lighthouse.Plain("kelp", new Color(0.17f, 0.20f, 0.09f), 0f, 0.35f) },
                    { "oar", Lighthouse.Plain("oar wood", new Color(0.52f, 0.40f, 0.27f), 0f, 0.1f) },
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

            // ---- the chandelier hangs on a rope under the tie beam of the first truss (x -2.25), over the common table
            var hub = new Vector3(-2.25f, ChanY, ComTZ);
            Decor("whale rib chandelier", InnDecorModels.Chandelier(2.656 - ChanY, 2.856 - ChanY, 0.10), hub, 0f);
            if (LampsOn)
                for (int i = 0; i < InnDecorModels.Lamps; i++)
                {
                    Vector3 at = U(InnDecorModels.LampTop(i));
                    // one real light in the middle for all three, the others only flame and glow
                    Lamp l = MakeLamp(_root, "chandelier " + i, hub + at, new Vector3(-at.z, 0f, at.x), 6f, "lantern m", i == 0);
                    if (l.light != null) l.light.transform.position = _root.TransformPoint(hub + new Vector3(0f, -0.3f, 0f));
                }

            // ---- the hearth corner: two chairs turned half to the fire, a bear's skin between them, kettle, firewood, crossed harpoons on the breast
            const float ChX = 1.36f, ChZ = -2.78f, ChTurn = 30f, ChHalf = 0.39f;     // ChHalf: half size of the turned chair's box
            foreach (int s in new[] { -1, 1 })
            {
                var c = new Vector3((float)InnPlan.FireX + s * ChX, 0f, ChZ);
                float yaw = -s * (90f + ChTurn);          // front = +z of the model; 180 = straight at the fire
                Decor("hearth chair", InnDecorModels.HearthChair(s < 0 ? 0 : 1), c, yaw);
                Matrix4x4 f = Matrix4x4.TRS(c, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
                float w = (float)InnDecorModels.ChairW, h = (float)InnDecorModels.ChairH;
                Solid(f, new Vector3(0f, 0.21f, 0f), new Vector3(w, 0.42f, (float)InnDecorModels.ChairD));
                Solid(f, new Vector3(0f, h * 0.5f, -0.24f), new Vector3(w, h, 0.08f));
                _inDone.Add(new Placed { name = "hearth chair", b = new Bounds(c + Vector3.up * h * 0.5f, new Vector3(2f * ChHalf, h, 2f * ChHalf)), inside = true, on = "" });
            }
            Decor("polar bear skin", InnDecorModels.BearSkin(), new Vector3((float)InnPlan.FireX, 0.002f, -2.15f), 0f);
            Put(InKind("kettle m"), none, new Vector3((float)InnPlan.FireX + 0.62f, 0.04f, -3.44f), false, "hearth", "kettle m");
            const float FwW = 0.78f, FwL = 0.36f;
            var fw = new Vector3(-2.44f, 0f, -4.3f);
            Decor("firewood", InnDecorModels.Firewood(FwW, 4, FwL), fw, 0f);
            var fb = new Bounds(fw + new Vector3(0f, 0.2f, FwL * 0.5f), new Vector3(FwW, 0.4f, FwL));
            Solid(Matrix4x4.identity, fb.center, fb.size);
            _inDone.Add(new Placed { name = "firewood", b = fb, inside = true, on = "" });
            Decor("harpoons", InnDecorModels.Harpoons(), new Vector3((float)InnPlan.FireX, 1.72f, -4.3f + (float)InnPlan.FireD), 0f);

            // ---- coat pegs on the front wall right of the door: two of our parkas, mukluks and a bucket under them
            const float PegsX = 1.95f;
            Decor("coat pegs", InnDecorModels.CoatPegs(InuitOutfitGeom.PegX, InuitOutfitGeom.PegOut), new Vector3(PegsX, InuitOutfitGeom.PegY, 4.3f), 180f);
            Transform cl = InuitOutfit.Still(_root, "parkas and mukluks", InuitOutfitGeom.BuildPegs()).transform;
            cl.localPosition = new Vector3(PegsX, 0f, 4.3f);
            cl.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _inDone.Add(new Placed { name = "coat pegs", b = new Bounds(new Vector3(PegsX, 1.32f, 4.13f), new Vector3(1.28f, 1.14f, 0.34f)), inside = true, on = "wall" });
            _inDone.Add(new Placed { name = "mukluks", b = new Bounds(new Vector3(PegsX + 0.17f, 0.2f, 4.1f), new Vector3(0.34f, 0.4f, 0.32f)), inside = true, on = "" });
            Put(InKind("bucket"), none, new Vector3(1.66f, 0f, 4.12f), false, "", "bucket");

            // ---- the memorial wall between the guest rooms' doors, round the clock (its middle at z -0.35)
            Decor("memorial wall", InnDecorModels.MemorialWall(), new Vector3(-4.4f, 0f, -0.35f), 90f);

            // ---- behind the bar, between the back bar and the beer barrel: a narwhal's tusk, two kegs on a stand under it
            Decor("narwhal tusk", InnDecorModels.NarwhalTusk(), new Vector3(4.65f, 2.0f, 2.68f), -90f);
            Decor("keg stand", InnDecorModels.KegStand(), new Vector3(4.65f, 0f, 2.38f), -90f);
            var kb = new Bounds(new Vector3(4.39f, 0.38f, 2.38f), new Vector3(0.50f, 0.76f, 1.12f));
            Solid(Matrix4x4.identity, kb.center, kb.size);
            _inDone.Add(new Placed { name = "keg stand", b = kb, inside = true, on = "" });

            // ---- the front wall between the corner table's window and the door: crossed oars, a coil of rope on the floor
            Decor("crossed oars", InnDecorModels.CrossedOars(), new Vector3(-1.72f, 1.30f, 4.3f), 180f);
            Decor("rope coil", InnDecorModels.RopeCoil(), new Vector3(-1.95f, 0f, 4.05f), 0f);
            _inDone.Add(new Placed { name = "rope coil", b = new Bounds(new Vector3(-1.95f, 0.08f, 4.05f), new Vector3(0.4f, 0.16f, 0.4f)), inside = true, on = "" });

            // ---- long oars on the trusses
            Decor("oars on the beams", InnDecorModels.OnTheBeams(), new Vector3(0f, 2.856f, 0f), 0f);
        }
    }
}
