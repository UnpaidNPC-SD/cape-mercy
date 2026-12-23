using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The inn's guest hall, furnished (user: "plan the inn's furnishing; the bar is at F9; the game's stove for the grill; only
    // mug metal; room on the bar for goods to buy: bread, crab cake, beer ..."). InnPlan's house frame: floor top y = 0,
    // +x = kitchen end, +z = the front (porch). The hall is x -4.4..4.65, z -4.3..4.3; the kitchen corner (x 2.9..4.65,
    // z < -0.4) juts into it and is a closed room.
    //
    //   - THE BAR at the user's F9 (house 3.4, 1.85): ONE straight counter (1.0 m high) along z, x 2.6..3.25, z 0.6..4.3
    //     (front wall to a 1 m gap beside the kitchen corner wall; top overhangs 0.12 to the guests). The innkeeper's side is
    //     the pocket east of it (x 3.25..4.65), entered through the gap z -0.4..0.6.
    //   - THE BAR TOP has two serving boards = the slots of goods for sale (InnShop.cs puts the real items there): FOOD board
    //     (3 slots along z, guest side), DRINK board (5 slots, behind it). Mugs
    //     (mug metal only) stand at the drink board's east end and on the leg, with an unlit lantern.
    //   - back bar: a cabinet + two shelves on the east wall behind the bar: mugs, wine, water and empty bottles.
    //   - a beer barrel (barrel beer) with mugs on it, against the east wall on the guests' side.
    //   - the dining room: a 3 m common table with two benches at right angles to the guest wall between its doors (a feast tray
    //     with food for sale), a small table at the back window and one in the front corner with a wall bench (one plate each), a clock between the guest doors.
    // Kept free: the front door's way in, the guest rooms' doors, the kitchen door, the innkeeper's passage, the kitchen corner.
    // The chairs' fronts are a GUESS (the model's front side is unknown): [Inn] ChairTurn.
    // For the Economy thread (house frame, InnToIsland turns them into island-local points): InnFoodSlotLocal(0..4),
    // InnDrinkSlotLocal(0..3) (a point on the board where the item's bottom goes), InnKeeperLocal (where the innkeeper stands).
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgInnProps, _cfgInnFireplace, _cfgInnChairFlip;
        private static ConfigEntry<float> _cfgInnChairTurn, _cfgInnClockTurn;
        private static Quaternion _chairQ = Quaternion.identity;
        private static float _innFloorY;

        private static void BindInnPropsConfig(ConfigFile cfg)
        {
            _cfgInnProps = cfg.Bind("Inn", "Props", true,
                "The guest hall's fittings: the bar at the user's F9 with room on it for goods to buy, shelves, tables and chairs (independent of [Buildings] Furniture).");
            _cfgInnFireplace = cfg.Bind("Inn", "Fireplace", true,
                "A brick fireplace with a chimney on the guest hall's back wall (the user's second F9); the firebox is empty (the fire effect belongs to the Effects thread).");
            _cfgInnChairFlip = cfg.Bind("Inn", "ChairFlip", false,
                "Only if the chairs stand upside down: the chair model is stood up from its mesh; true turns it over the other way.");
            _cfgInnClockTurn = cfg.Bind("Inn", "ClockTurn", 180f,
                "Extra turn of the wall clock in degrees (multiples of 90) on top of 'its depth axis towards the room'. 180 = after the first look in the game (it showed its back); try 0 if the dial is hidden now.");
            _cfgInnChairTurn = cfg.Bind("Inn", "ChairTurn", 90f,
                "Extra turn of the chairs in degrees (multiples of 90), added to the turn that faces them to their table. Try 180 if they sit with their backs to the table.");
        }

        // ---- the bar (house frame)
        // a straight counter along z (user: not an L; between the entrance (front) wall and the kitchen's corner wall, with a gap
        // next to the kitchen for the innkeeper): x BarX0..BarX1 (guests west, innkeeper east), z BarZ0..BarZ1
        private const float BarX0 = 2.6f, BarX1 = 3.25f, BarZ0 = 0.6f, BarZ1 = 4.3f, BarTop = 1.0f;
        private const float BoardY = BarTop + 0.02f;
        private const float FoodX0 = 2.52f, FoodX1 = 2.88f, FoodZ0 = 1.8f, FoodZ1 = 2.75f;                  // food board (guest side): 3 slots along z
        private const float DrinkX0 = 2.905f, DrinkX1 = 3.205f, DrinkZ0 = 1.8f, DrinkZ1 = 3.5f;           // drink board (behind it): 5 slots along z
        private const int FoodSlots = 3, DrinkSlots = 5;

        // suggested goods for the slots (the Economy thread decides; keys of the game's items).
        // The bar keeps the buns and a goat cheese; the other food is sold from plates on the tables (PlateOn).
        // No smoked fish exists in the game (checked in CapeMercy_shop_survey.txt): the user chose the game's sausage instead.
        internal static readonly string[] InnFoodGoods = { "bun", "bun", "goat cheese" };
        internal static readonly string[] InnDrinkGoods = { "honey beer", "honey beer", "wine", "water bottle", "coco wine" };

        internal static Vector3 InnFoodSlotLocal(int i)
        {
            i = Mathf.Clamp(i, 0, FoodSlots - 1);
            return new Vector3((FoodX0 + FoodX1) * 0.5f, BoardY, FoodZ0 + (i + 0.5f) * (FoodZ1 - FoodZ0) / FoodSlots);
        }

        internal static Vector3 InnDrinkSlotLocal(int i)
        {
            i = Mathf.Clamp(i, 0, DrinkSlots - 1);
            return new Vector3((DrinkX0 + DrinkX1) * 0.5f, BoardY, DrinkZ0 + (i + 0.5f) * (DrinkZ1 - DrinkZ0) / DrinkSlots);
        }

        // the middle of the empty firebox (house frame, bottom of the opening): the Effects thread puts the fire here
        internal static Vector3 InnFireLocal { get { return new Vector3((float)InnPlan.FireX, (float)InnPlan.FireBoxFloor, (float)(-(InnPlan.Wd / 2 - LampOilIsland.BuildingRules.WallT) + InnPlan.FireD * 0.5)); } }

        internal static Vector3 InnKeeperLocal { get { return new Vector3(3.7f, 0f, 1.6f); } }

        internal static Vector3 InnToIsland(Vector3 local)
        {
            return new Vector3(_cfgInnX.Value, _innFloorY, _cfgInnZ.Value) + Quaternion.Euler(0f, _cfgInnBearing.Value, 0f) * local;
        }

        // ---- state of one build
        private static List<Placed> _inDone;
        private static int _inN;
        private static string _inMissing;
        private static Dictionary<string, Kind> _inKinds;

        private static Kind InKind(string key)
        {
            Kind k;
            if (!_inKinds.TryGetValue(key, out k)) { k = ItemKind(key); _inKinds[key] = k; }
            return k;
        }

        private static Bounds Put(Kind k, Quaternion rot, Vector3 pos, bool solid, string on, string key)
        {
            return PutItem(_inDone, k, rot, pos, solid, true, on, ref _inN, ref _inMissing, key);
        }

        // a code-built box: drawn in timber (or m), optionally solid, recorded for the overlap check when it stands on the floor
        private static void InBox(Material m, Vector3 c, Vector3 s, bool solid)
        {
            Box(m, c, s, solid, 1f);
        }

        private static string InnFittings()
        {
            if (_cfgInnProps == null || !_cfgInnProps.Value) return "; fittings: off";
            if (PrefabsDirectory.instance == null) return "; fittings: the game's item list was not ready";
            _inDone = new List<Placed>(); _inN = 0; _inMissing = ""; _inKinds = new Dictionary<string, Kind>();
            string note = "";
            _chairQ = Quaternion.identity;
            Quaternion none = Quaternion.identity;
            Kind mug = InKind("mug metal"), lantern = InKind("lantern m big"), beer = InKind("barrel beer"),
                 wine = InKind("wine"), water = InKind("water bottle"), empty = InKind("empty bottle"), chair = InKind("chair m large 2"),
                 tableS = InKind("table m small"), clock = InKind("clock m");

            string chairHow = "";
            if (chair != null) { _chairQ = ChairUpright(chair, _cfgInnChairFlip.Value, out chairHow); note += "; chair " + chairHow; }

            // ---------------------------------------------------------------- the bar: one straight run of panelled counter along z
            float cx = (BarX0 + BarX1) * 0.5f, cl = BarZ1 - BarZ0, cw = BarX1 - BarX0, mz = (BarZ0 + BarZ1) * 0.5f;
            InBox(_mTimber, new Vector3(cx, 0.525f, mz), new Vector3(cw, 0.85f, cl), false);                               // body
            InBox(_mTimber, new Vector3(cx - 0.06f, BarTop - 0.025f, mz), new Vector3(cw + 0.12f, 0.05f, cl), false);      // top, overhangs the guests' side
            InBox(_mTimber, new Vector3(BarX0 - 0.01f, 0.05f, mz), new Vector3(0.06f, 0.1f, cl), false);                   // kick board
            InBox(_mTimber, new Vector3(BarX0 - 0.015f, BarTop - 0.12f, mz), new Vector3(0.03f, 0.08f, cl), false);        // rail + posts: the front reads as panelling
            for (int k = 0; k <= 7; k++)
                InBox(_mTimber, new Vector3(BarX0 - 0.015f, 0.46f, BarZ0 + 0.05f + k * (cl - 0.1f) / 7f), new Vector3(0.03f, 0.7f, 0.07f), false);
            InBox(_mTimber, new Vector3(cx, BarTop - 0.12f, BarZ0 - 0.0f), new Vector3(cw + 0.12f, 0.08f, 0.03f), false);  // the end cap rail at the gap
            Solid(Matrix4x4.identity, new Vector3(cx - 0.06f, BarTop * 0.5f, mz), new Vector3(cw + 0.12f, BarTop, cl));
            _inDone.Add(new Placed { name = "bar counter", b = new Bounds(new Vector3(cx - 0.06f, BarTop * 0.5f, mz), new Vector3(cw + 0.12f, BarTop, cl)), inside = true, on = "" });

            // the two serving boards: where the goods for sale stand (lighter boards, 2 cm; the Economy thread fills them)
            InBox(_mFloor, new Vector3((FoodX0 + FoodX1) * 0.5f, BarTop + 0.01f, (FoodZ0 + FoodZ1) * 0.5f), new Vector3(FoodX1 - FoodX0, 0.02f, FoodZ1 - FoodZ0), false);
            InBox(_mFloor, new Vector3((DrinkX0 + DrinkX1) * 0.5f, BarTop + 0.01f, (DrinkZ0 + DrinkZ1) * 0.5f), new Vector3(DrinkX1 - DrinkX0, 0.02f, DrinkZ1 - DrinkZ0), false);

            // on the bar: mugs at the drink board's far end, an unlit lantern at the gap end
            float mugX = (DrinkX0 + DrinkX1) * 0.5f;
            Put(mug, Quaternion.Euler(0f, 20f, 0f), new Vector3(mugX, BarTop, 3.75f), false, "bar", "mug metal");
            Put(mug, Quaternion.Euler(0f, -35f, 0f), new Vector3(mugX + 0.02f, BarTop, 4.1f), false, "bar", "mug metal");
            Put(mug, Quaternion.Euler(0f, 60f, 0f), new Vector3(mugX, BarTop, 1.2f), false, "bar", "mug metal");
            Put(lantern, none, new Vector3(mugX, BarTop, 0.95f), false, "bar", "lantern m big");

            // the goods' sizes against the slots (a note only: the real items come from the Economy thread)
            string tooBig = "";
            for (int i = 0; i < InnFoodGoods.Length + InnDrinkGoods.Length; i++)
            {
                bool food = i < InnFoodGoods.Length;
                string key = food ? InnFoodGoods[i] : InnDrinkGoods[i - InnFoodGoods.Length];
                Kind g = InKind(key);
                if (g == null) { tooBig += (tooBig.Length > 0 ? "; " : "") + key + " NOT FOUND in the game"; continue; }
                Bounds gb = RotBounds(g, none);
                float sw = food ? (FoodZ1 - FoodZ0) / FoodSlots : (DrinkZ1 - DrinkZ0) / DrinkSlots, sd = food ? FoodX1 - FoodX0 : DrinkX1 - DrinkX0;
                if (gb.size.x > sw - 0.02f || gb.size.z > sd - 0.02f)
                    tooBig += (tooBig.Length > 0 ? "; " : "") + key + " " + gb.size.x.ToString("F2") + "x" + gb.size.z.ToString("F2") + " > slot " + sw.ToString("F2") + "x" + sd.ToString("F2");
            }
            note += "; goods vs slots: " + (tooBig.Length > 0 ? tooBig : "all fit");

            // ---------------------------------------------------------------- the back bar on the east wall: cabinet + two shelves
            const float WallX = 4.65f, ShZ0 = 0.55f, ShZ1 = 1.5f, ShD = 0.3f, Side = 0.04f;
            float shz = (ShZ0 + ShZ1) * 0.5f, shl = ShZ1 - ShZ0, cabTop = 0.95f;
            InBox(_mTimber, new Vector3(WallX - 0.25f, 0.45f, shz), new Vector3(0.5f, 0.9f, shl), false);
            InBox(_mTimber, new Vector3(WallX - 0.25f, 0.925f, shz), new Vector3(0.5f, 0.05f, shl), false);
            Solid(Matrix4x4.identity, new Vector3(WallX - 0.25f, cabTop * 0.5f, shz), new Vector3(0.5f, cabTop, shl));
            _inDone.Add(new Placed { name = "back-bar cabinet", b = new Bounds(new Vector3(WallX - 0.25f, cabTop * 0.5f, shz), new Vector3(0.5f, cabTop, shl)), inside = true, on = "" });
            const float Sh1 = 1.45f, Sh2 = 2.1f, BoardT = 0.03f;
            foreach (float y in new[] { Sh1, Sh2 })
                InBox(_mTimber, new Vector3(WallX - ShD * 0.5f, y, shz), new Vector3(ShD, BoardT, shl), false);
            foreach (float z in new[] { ShZ0 + Side * 0.5f, ShZ1 - Side * 0.5f })
                InBox(_mTimber, new Vector3(WallX - ShD * 0.5f, (Sh1 + Sh2) * 0.5f, z), new Vector3(ShD, Sh2 - Sh1 + 0.03f, Side), false);
            Solid(Matrix4x4.identity, new Vector3(WallX - ShD * 0.5f, (Sh1 + Sh2) * 0.5f, shz), new Vector3(ShD, Sh2 - Sh1 + 0.03f, shl));
            _inDone.Add(new Placed { name = "back-bar shelves", b = new Bounds(new Vector3(WallX - ShD * 0.5f, (Sh1 + Sh2) * 0.5f, shz), new Vector3(ShD, Sh2 - Sh1 + 0.03f, shl)), inside = true, on = "shelf frame" });
            var bays = new List<Bounds>();
            float bz0 = ShZ0 + Side, bz1 = ShZ1 - Side;
            Bounds bay1 = new Bounds(new Vector3(WallX - ShD * 0.5f, (Sh1 + BoardT * 0.5f + Sh2 - BoardT * 0.5f) * 0.5f, (bz0 + bz1) * 0.5f), new Vector3(ShD, Sh2 - Sh1 - BoardT, bz1 - bz0));
            Bounds bay2 = new Bounds(new Vector3(WallX - ShD * 0.5f, Sh2 + BoardT * 0.5f + 0.2f, (bz0 + bz1) * 0.5f), new Vector3(ShD, 0.4f, bz1 - bz0));
            bays.Add(bay1); bays.Add(bay2);
            // cabinet top: three mugs
            for (int i = 0; i < 3; i++)
                Put(mug, Quaternion.Euler(0f, 30f * i, 0f), new Vector3(WallX - 0.25f, cabTop, ShZ0 + 0.2f + i * 0.28f), false, "cabinet", "mug metal");
            // shelf 1: wine, water and empty bottles; shelf 2: mugs
            AlongZ(new[] { wine, water, wine, empty }, new[] { "wine", "water bottle", "wine", "empty bottle" }, WallX - ShD * 0.5f, Sh1 + BoardT * 0.5f, bz0, bz1, "shelf");
            AlongZ(new[] { mug, mug, mug, mug }, new[] { "mug metal", "mug metal", "mug metal", "mug metal" }, WallX - ShD * 0.5f, Sh2 + BoardT * 0.5f, bz0, bz1, "shelf");

            // ---------------------------------------------------------------- the beer barrel against the east wall, innkeeper's side behind the bar, with mugs on it
            if (beer != null)
            {
                Bounds bb = RotBounds(beer, none);
                Bounds bar = Put(beer, none, new Vector3(WallX - bb.size.x * 0.5f - 0.03f, 0f, 3.7f), true, "", "barrel beer");
                for (int i = 0; i < 3; i++)
                    Put(mug, Quaternion.Euler(0f, 70f * i, 0f), new Vector3(bar.center.x - 0.2f + i * 0.2f, bar.max.y, bar.center.z + (i == 1 ? 0.18f : -0.12f)), false, "barrel", "mug metal");
            }
            else _inMissing += (_inMissing.Length > 0 ? ", " : "") + "barrel beer";

            // ---------------------------------------------------------------- the dining room: the common table, two small tables, a clock
            _innPlates.Clear();
            // the common table at right angles to the guest wall, between the two doors, a gap to the wall; benches on both long sides,
            // one chair at the room end; the feast tray along its middle
            Bounds t1 = CommonTable();
            LongBench(t1.center.x, t1.max.z + 0.26f); LongBench(t1.center.x, t1.min.z - 0.26f);
            ChairAt(chair, t1, 2, 0f);
            note += Feast(t1);
            var mugs = new[] { new Vector3(-1.22f, 15f, 0.22f), new Vector3(-1.18f, 80f, -0.30f), new Vector3(-0.55f, -40f, 0.40f), new Vector3(-0.20f, 120f, -0.40f),
                               new Vector3(0.50f, 200f, 0.40f), new Vector3(0.75f, 60f, -0.40f), new Vector3(1.24f, 150f, 0.12f) };      // x, turn, z from the table's middle
            foreach (Vector3 g in mugs)
                Put(mug, Quaternion.Euler(0f, g.y, 0f), new Vector3(t1.center.x + g.x, t1.max.y, t1.center.z + g.z), false, "table", "mug metal");
            Put(wine, none, new Vector3(t1.center.x - 1.25f, t1.max.y, t1.center.z - 0.03f), false, "table", "wine");
            Put(wine, none, new Vector3(t1.center.x + 1.22f, t1.max.y, t1.center.z - 0.22f), false, "table", "wine");
            if (tableS != null)
            {
                string how;
                Quaternion sq = TableUpright(tableS, _cfgFishTableFlip != null && _cfgFishTableFlip.Value, out how);
                // by the back window, beside the kitchen corner
                Bounds t2 = Put(tableS, sq, new Vector3(1.7f, 0f, -3.86f), true, "", "table m small");
                ChairAt(chair, t2, 0, -0.3f); ChairAt(chair, t2, 3, 0f);
                note += PlateOn(t2, "crab cakes", new Vector2(-0.25f, 0.05f), 0f, "trencher");
                Put(mug, Quaternion.Euler(0f, 0f, 0f), new Vector3(t2.center.x + 0.2f, t2.max.y, t2.center.z + 0.1f), false, "table", "mug metal");
                // the corner under the front window: a bench on the wall, two chairs
                Bounds t3 = Put(tableS, sq, new Vector3(-3.25f, 0f, 3.3f), true, "", "table m small");
                PlaceBench(_root, new Vector3(-3.25f, 0f, 4.03f), 180f);
                _inDone.Add(new Placed { name = "corner bench", b = new Bounds(new Vector3(-3.25f, 0.47f, 4.03f), new Vector3(1.6f, 0.94f, 0.54f)), inside = true, on = "" });
                ChairAt(chair, t3, 1, 0f); ChairAt(chair, t3, 2, 0f);
                note += PlateOn(t3, "sausage", new Vector2(-0.18f, 0f), 0f, "trencher");
                Put(mug, Quaternion.Euler(0f, 25f, 0f), new Vector3(t3.center.x + 0.35f, t3.max.y, t3.center.z + 0.12f), false, "table", "mug metal");
            }
            else _inMissing += (_inMissing.Length > 0 ? ", " : "") + "table m small";
            // the clock on the guest wall between the two doors (its depth axis turned to x; its front side is a guess)
            if (clock != null)
            {
                Quaternion cq = Quaternion.Euler(0f, 90f + _cfgInnClockTurn.Value, 0f);
                Bounds cb = RotBounds(clock, cq);
                Put(clock, cq, new Vector3(-4.4f + cb.size.x * 0.5f + 0.01f, 1.55f, -0.35f), false, "wall", "clock m");
            }
            else _inMissing += (_inMissing.Length > 0 ? ", " : "") + "clock m";

            InnDecor(none);   // chandelier, hearth corner, coat pegs, memorial wall (TradeHouse.InnDecor.cs)

            // the user's charcoal whale on the kitchen wall, between the kitchen door and the bar, at eye height
            note += FramedPicture(_inDone, "Painting_Whale.jpg", "whale painting", new Vector3(2.9f, 1.62f, -1.02f), -1, 0.75f, 1.0f, 0.06f);

            _b.Flush(_root);
            note += InnShop();

            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the front door's way in", new Bounds(new Vector3(0f, 1f, 3.4f), new Vector3(3.2f, 2f, 1.8f))),
                new KeyValuePair<string, Bounds>("guest room door 1", new Bounds(new Vector3(-3.9f, 1f, -2.25f), new Vector3(1.0f, 2f, 1.4f))),
                new KeyValuePair<string, Bounds>("guest room door 2", new Bounds(new Vector3(-3.9f, 1f, 1.5f), new Vector3(1.0f, 2f, 1.2f))),
                new KeyValuePair<string, Bounds>("the fireplace and its hearth", new Bounds(new Vector3((float)InnPlan.FireX, 1f, -3.75f), new Vector3(2.0f, 2f, 1.1f))),
                new KeyValuePair<string, Bounds>("the kitchen door", new Bounds(new Vector3(2.4f, 1f, -2.25f), new Vector3(1.0f, 2f, 1.4f))),
                new KeyValuePair<string, Bounds>("the kitchen corner", new Bounds(new Vector3(3.775f, 1f, -2.35f), new Vector3(1.75f, 2f, 3.9f))),
                new KeyValuePair<string, Bounds>("the gap beside the kitchen", new Bounds(new Vector3(3.0f, 1f, 0.1f), new Vector3(1.6f, 2f, 1.0f))),
            };
            return "; fittings: bar at F9 (" + FoodSlots + " food + " + DrinkSlots + " drink slots), back bar, beer barrel, common table + 2 small tables, " + _innPlates.Count + " foods on the tables, " + _inN
                   + " game props" + (_inMissing.Length > 0 ? "; NOT FOUND: " + _inMissing : "") + note
                   + "; fittings check: " + CheckRoomFittings(_inDone, -4.4f, 4.65f, 4.3f, keepFree, bays);
        }

        // ---- the common table and the food on it
        private const float ComTX = -2.65f, ComTZ = -0.375f, ComTW = 1.0f, ComTL = 3.0f, ComTTop = 0.76f;   // middle, width (z), length (x), height; 0.25 m off the guest wall

        // a heavy plank table built from boards: four planks on three bearers, two trestles, a long stretcher
        private static Bounds CommonTable()
        {
            const float Th = 0.06f, Gap = 0.008f;
            float pw = (ComTW - 3f * Gap) / 4f, under = ComTTop - Th;
            for (int i = 0; i < 4; i++)
                InBox(_mTimber, new Vector3(ComTX, ComTTop - Th * 0.5f, ComTZ - ComTW * 0.5f + pw * 0.5f + i * (pw + Gap)), new Vector3(ComTL, Th, pw), false);
            foreach (float dx in new[] { -1.1f, 0f, 1.1f })
                InBox(_mTimber, new Vector3(ComTX + dx, under - 0.035f, ComTZ), new Vector3(0.1f, 0.07f, ComTW - 0.16f), false);
            foreach (float dx in new[] { -1.1f, 1.1f })
            {
                foreach (float dz in new[] { -0.28f, 0.28f })
                    InBox(_mTimber, new Vector3(ComTX + dx, (under + 0.01f) * 0.5f, ComTZ + dz), new Vector3(0.09f, under - 0.13f, 0.1f), false);
                InBox(_mTimber, new Vector3(ComTX + dx, 0.035f, ComTZ), new Vector3(0.12f, 0.07f, ComTW - 0.2f), false);
                InBox(_mTimber, new Vector3(ComTX + dx, 0.3f, ComTZ), new Vector3(0.05f, 0.1f, 0.6f), false);
            }
            InBox(_mTimber, new Vector3(ComTX, 0.3f, ComTZ), new Vector3(2.2f, 0.12f, 0.05f), false);
            var b = new Bounds(new Vector3(ComTX, ComTTop * 0.5f, ComTZ), new Vector3(ComTL, ComTTop, ComTW));
            Solid(Matrix4x4.identity, b.center, b.size);
            _inDone.Add(new Placed { name = "common table", b = b, inside = true, on = "" });
            return b;
        }

        // a backless plank bench along x
        private static void LongBench(float x, float z)
        {
            const float H = 0.45f, W = 0.32f, L = 2.7f;
            foreach (float dz in new[] { -0.082f, 0.082f })
                InBox(_mTimber, new Vector3(x, H - 0.0225f, z + dz), new Vector3(L, 0.045f, 0.156f), false);
            foreach (float dx in new[] { -1.05f, 1.05f })
                InBox(_mTimber, new Vector3(x + dx, (H - 0.045f) * 0.5f, z), new Vector3(0.06f, H - 0.045f, W - 0.05f), false);
            InBox(_mTimber, new Vector3(x, 0.2f, z), new Vector3(2.1f, 0.1f, 0.04f), false);
            var b = new Bounds(new Vector3(x, H * 0.5f, z), new Vector3(L, H, W));
            Solid(Matrix4x4.identity, b.center, b.size);
            _inDone.Add(new Placed { name = "long bench", b = b, inside = true, on = "" });
        }

        // The feast: one long tray in the table's middle, a cooked king crab on kelp in its centre (decoration), the food for sale on both
        // sides of it (user: one big dish instead of plates). Each side: a sausage in one row, cheese + crab cakes in the other.
        private static string Feast(Bounds table)
        {
            const float X0 = 0.23f, X1 = 0.90f, Z = 0.25f, Gap = 0.015f;    // the room for food on one side of the crab (from the tray's middle)
            var mid = new Vector3(table.center.x, table.max.y, table.center.z);
            SmallModelMaterials();
            Decor("feast tray", InnDecorModels.Tray(), mid, 0f);
            Decor("feast king crab", KingCrabModel.Build(0.55), mid + new Vector3(0f, (float)InnDecorModels.TrayFloor + 0.012f, 0f), 0f);
            string fault = "";
            foreach (int s in new[] { -1, 1 })
            {
                float used = 0f;                                         // depth used by the two rows
                foreach (string[] row in new[] { new[] { "sausage" }, new[] { "cheese", "crab cakes" } })
                {
                    float len = 0f, deep = 0f;
                    var size = new List<Vector3>(); var turn = new List<float>(); var keys = new List<string>();
                    foreach (string key in row)
                    {
                        Kind k = InKind(key);
                        if (k == null) { if (!_inMissing.Contains(key)) _inMissing += (_inMissing.Length > 0 ? ", " : "") + key; continue; }
                        Vector3 v = RotBounds(k, Quaternion.identity).size;
                        bool t = v.z > v.x + 0.05f;                      // the long side along the tray
                        if (t) v = new Vector3(v.z, v.y, v.x);
                        size.Add(v); turn.Add(t ? 90f : 0f); keys.Add(key);
                        len += v.x; deep = Mathf.Max(deep, v.z);
                    }
                    float gap = (X1 - X0 - len) / (keys.Count + 1), x = X0 + gap, side = row.Length == 1 ? -s : s;
                    if (gap < 0f) fault += "; FAULT: the feast's " + string.Join(" + ", row) + " (" + len.ToString("F2") + " m) is longer than its place";
                    for (int i = 0; i < keys.Count; i++)
                    {
                        var pos = mid + new Vector3(s * (x + size[i].x * 0.5f), (float)InnDecorModels.TrayFloor, side * (Z - deep * 0.5f));
                        _innPlates.Add(new PlateGood { key = keys[i], pos = pos, yaw = turn[i] });
                        x += size[i].x + gap;
                    }
                    used += deep;
                }
                if (used + Gap > 2f * Z) fault += "; FAULT: the feast's two rows need " + used.ToString("F2") + " m of " + (2f * Z).ToString("F2");
            }
            return fault;
        }

        private struct PlateGood { public string key; public Vector3 pos; public float yaw; }
        private static readonly List<PlateGood> _innPlates = new List<PlateGood>();   // the food on the tables (InnShop makes the sale slots)

        // a plate on a table, at = from the table's middle (x, z); food = the item sold from it (null = an empty plate). The plate is
        // sized to its food (a sausage gets a long one). Returns a fault for the build log when it reaches over the table's edge.
        private static string PlateOn(Bounds table, string food, Vector2 at, float yaw, string mat)
        {
            float rx = 0.14f, rz = 0.14f;
            Kind k = food != null ? InKind(food) : null;
            if (food != null && k == null) { if (!_inMissing.Contains(food)) _inMissing += (_inMissing.Length > 0 ? ", " : "") + food; return ""; }
            if (k != null)
            {
                Vector3 s = RotBounds(k, Quaternion.identity).size;
                rx = Mathf.Max(rx, s.x * 0.5f + 0.05f); rz = Mathf.Max(s.x > 0.4f ? 0.11f : rz, s.z * 0.5f + 0.05f);
            }
            SmallModelMaterials();
            var pos = new Vector3(table.center.x + at.x, table.max.y, table.center.z + at.y);
            TriModel(_root, "plate", PlateModel.Build(mat, rx, rz), pos, Quaternion.Euler(0f, yaw, 0f), SmallMat, SmallTile, true);
            if (k != null) _innPlates.Add(new PlateGood { key = food, pos = pos + new Vector3(0f, (float)PlateModel.Floor, 0f), yaw = yaw });
            bool turned = Mathf.Abs(yaw) == 90f;
            float hx = turned ? rz : rx, hz = turned ? rx : rz;
            bool over = pos.x - hx < table.min.x || pos.x + hx > table.max.x || pos.z - hz < table.min.z || pos.z + hz > table.max.z;
            return over ? "; FAULT: the plate of " + (food ?? "nothing") + " (" + (2f * hx).ToString("F2") + "x" + (2f * hz).ToString("F2") + ") reaches over its table" : "";
        }

        // items in a row along z (on the wall side): spread evenly between z0 and z1, standing upright at x, bottom at y
        private static void AlongZ(Kind[] kinds, string[] keys, float x, float y, float z0, float z1, string on)
        {
            float used = 0f;
            var sizes = new List<float>();
            for (int i = 0; i < kinds.Length; i++)
            {
                float s = kinds[i] != null ? RotBounds(kinds[i], Quaternion.identity).size.z : 0f;
                sizes.Add(s); used += s;
            }
            float gap = (z1 - z0 - used) / (kinds.Length + 1);
            float z = z0 + gap;
            for (int i = 0; i < kinds.Length; i++)
            {
                Put(kinds[i], Quaternion.identity, new Vector3(x, y, z + sizes[i] * 0.5f), false, on, keys[i]);
                z += sizes[i] + gap;
            }
        }

        // The chair item lies on its back in the item list (its long axis, the height, is horizontal). This finds that axis, which end
        // is the top (the legs' end has the wide footprint, the backrest's end only a thin bar) and which way the seat faces (away from
        // the backrest), and returns the turn that stands it up with its front on +z. Unreadable mesh: guessed (ChairFlip / ChairTurn).
        private static Quaternion ChairUpright(Kind k, bool flip, out string how)
        {
            Vector3 s = k.b.size;
            int ax = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
            int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
            float hi = k.b.max[ax], lo = k.b.min[ax], band = (hi - lo) * 0.2f;
            float[] tMin = { 1e9f, 1e9f }, tMax = { -1e9f, -1e9f }, bMin = { 1e9f, 1e9f }, bMax = { -1e9f, -1e9f };
            Vector2 tSum = Vector2.zero, bSum = Vector2.zero; int tN = 0, bN = 0; bool read = false;
            try
            {
                Matrix4x4 inv = k.src.transform.worldToLocalMatrix;
                foreach (MeshRenderer r in Looks(k.src))
                {
                    Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                    if (!mesh.isReadable) continue;
                    read = true;
                    Matrix4x4 mm = inv * r.transform.localToWorldMatrix;
                    foreach (Vector3 v0 in mesh.vertices)
                    {
                        Vector3 v = mm.MultiplyPoint3x4(v0);
                        float h = v[ax], p = v[a1], pq = v[a2];
                        if (h > hi - band) { tMin[0] = Mathf.Min(tMin[0], p); tMax[0] = Mathf.Max(tMax[0], p); tMin[1] = Mathf.Min(tMin[1], pq); tMax[1] = Mathf.Max(tMax[1], pq); tSum += new Vector2(p, pq); tN++; }
                        else if (h < lo + band) { bMin[0] = Mathf.Min(bMin[0], p); bMax[0] = Mathf.Max(bMax[0], p); bMin[1] = Mathf.Min(bMin[1], pq); bMax[1] = Mathf.Max(bMax[1], pq); bSum += new Vector2(p, pq); bN++; }
                    }
                }
            }
            catch { read = false; }
            bool hiIsTop = true; Vector3 back = Vector3.zero; string front = "front guessed";
            if (read && tN > 0 && bN > 0)
            {
                float areaHi = (tMax[0] - tMin[0]) * (tMax[1] - tMin[1]), areaLo = (bMax[0] - bMin[0]) * (bMax[1] - bMin[1]);
                hiIsTop = areaHi <= areaLo;                       // the wide end (legs) is the bottom
                Vector2 topC = hiIsTop ? tSum / tN : bSum / bN, botC = hiIsTop ? bSum / bN : tSum / tN, d = topC - botC;   // towards the backrest
                if (Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)) > 0.03f)
                {
                    if (Mathf.Abs(d.x) >= Mathf.Abs(d.y)) back[a1] = Mathf.Sign(d.x); else back[a2] = Mathf.Sign(d.y);
                    front = "seat faces away from the backrest";
                }
            }
            if (back == Vector3.zero) back[a1] = 1f;
            Vector3 up = Vector3.zero; up[ax] = hiIsTop ? 1f : -1f;
            if (flip) up = -up;
            Vector3 fwd = -back;
            Quaternion q = Quaternion.Inverse(Quaternion.LookRotation(fwd, up));
            how = "axis " + "xyz"[ax] + (hiIsTop ? "+" : "-") + (read ? " from the mesh, " + front : " (mesh not readable: guessed, " + front + ")") + (flip ? ", flipped" : "");
            return q;
        }

        // a chair beside a table, facing it: side 0 = the +z side, 1 = -z, 2 = +x, 3 = -x; 'along' = offset from the table's middle
        private static void ChairAt(Kind chair, Bounds tb, int side, float along)
        {
            if (chair == null) { if (!_inMissing.Contains("chair m large 2")) _inMissing += (_inMissing.Length > 0 ? ", " : "") + "chair m large 2"; return; }
            const float Gap = 0.04f;
            float yaw = side == 0 ? 180f : side == 1 ? 0f : side == 2 ? 270f : 90f;   // the sitter looks at the table (the front is +z after ChairUpright)
            Quaternion q = Quaternion.Euler(0f, yaw + _cfgInnChairTurn.Value, 0f) * _chairQ;
            Bounds rb = RotBounds(chair, q);
            float x, z;
            if (side < 2)
            {
                z = side == 0 ? tb.max.z + rb.size.z * 0.5f + Gap : tb.min.z - rb.size.z * 0.5f - Gap;
                x = tb.center.x + along;
            }
            else
            {
                x = side == 2 ? tb.max.x + rb.size.x * 0.5f + Gap : tb.min.x - rb.size.x * 0.5f - Gap;
                z = tb.center.z + along;
            }
            Put(chair, q, new Vector3(x, 0f, z), false, "", "chair m large 2");
        }
    }
}
