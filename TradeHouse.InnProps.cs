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
    //   - THE BAR at the user's F9 (house 3.4, 1.85): an L of counters (1.0 m high) against the east wall: the main run
    //     x 2.2..4.65, z 1.575..2.225 (top overhangs 0.12 to the guests) and a return leg x 2.2..2.85 back to z 0.6. The innkeeper's
    //     side is the pocket x 2.85..4.65, z -0.4..1.575, entered through a 1 m gap between the leg's end and the corner wall.
    //   - THE BAR TOP has two serving boards = the spaces for goods the player can buy (the Economy thread puts the real items
    //     there; nothing is placed on them here): FOOD board (5 slots, guest side), DRINK board (4 slots, behind it). Mugs
    //     (mug metal only) stand at the drink board's east end and on the leg, with an unlit lantern.
    //   - THE STOVE (the game's stove_small_m) in the corner behind the bar, back to the corner wall, side to the east wall.
    //   - back bar: a cabinet + two shelves on the east wall behind the bar: mugs, wine, water and empty bottles.
    //   - a beer barrel (barrel beer) with mugs on it, against the east wall on the guests' side.
    //   - the dining room: two long tables with chairs (one under each hanging lamp's line: x -2.25 and the back wall), a small
    //     corner table with two chairs, a clock between the guest doors.
    // Kept free: the front door's way in, the guest rooms' doors, the kitchen door, the innkeeper's passage, the kitchen corner.
    // The stove's door and the chairs' fronts are GUESSES (the models' front side is unknown): [Inn] StoveTurn / ChairTurn.
    // For the Economy thread (house frame, InnToIsland turns them into island-local points): InnFoodSlotLocal(0..4),
    // InnDrinkSlotLocal(0..3) (a point on the board where the item's bottom goes), InnKeeperLocal (where the innkeeper stands).
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgInnProps, _cfgInnFireplace, _cfgInnChairFlip;
        private static ConfigEntry<float> _cfgInnStoveTurn, _cfgInnChairTurn, _cfgInnClockTurn;
        private static Quaternion _chairQ = Quaternion.identity;
        private static float _innFloorY;

        private static void BindInnPropsConfig(ConfigFile cfg)
        {
            _cfgInnProps = cfg.Bind("Inn", "Props", true,
                "The guest hall's fittings: the bar at the user's F9 with room on it for goods to buy, the stove behind it, shelves, tables and chairs (independent of [Buildings] Furniture).");
            _cfgInnStoveTurn = cfg.Bind("Inn", "StoveTurn", 0f,
                "Turn of the game's stove in degrees (multiples of 90). 0 = its door faces the front (+z, the guests). Try 180 / 90 / 270 if the door is on the wrong side.");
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
        private const float BarX0 = 2.2f, BarX1 = 4.65f, BarZ0 = 1.575f, BarZ1 = 2.225f, BarTop = 1.0f;    // main run
        private const float LegX1 = 2.85f, LegZ0 = 0.6f;                                                   // the return leg (x BarX0..LegX1, z LegZ0..BarZ0)
        private const float BoardY = BarTop + 0.02f;
        private const float FoodX0 = 2.35f, FoodX1 = 4.55f, FoodZ0 = 1.945f, FoodZ1 = 2.305f;               // food board: 5 slots
        private const float DrinkX0 = 2.35f, DrinkX1 = 4.05f, DrinkZ0 = 1.62f, DrinkZ1 = 1.92f;            // drink board: 4 slots
        private const int FoodSlots = 5, DrinkSlots = 4;

        // suggested goods for the slots (the Economy thread decides; keys of the game's items)
        internal static readonly string[] InnFoodGoods = { "bread", "bun", "crab cakes", "north fish (m)", "cheese" };
        internal static readonly string[] InnDrinkGoods = { "honey beer", "honey beer", "wine", "water bottle" };

        internal static Vector3 InnFoodSlotLocal(int i)
        {
            i = Mathf.Clamp(i, 0, FoodSlots - 1);
            return new Vector3(FoodX0 + (i + 0.5f) * (FoodX1 - FoodX0) / FoodSlots, BoardY, (FoodZ0 + FoodZ1) * 0.5f);
        }

        internal static Vector3 InnDrinkSlotLocal(int i)
        {
            i = Mathf.Clamp(i, 0, DrinkSlots - 1);
            return new Vector3(DrinkX0 + (i + 0.5f) * (DrinkX1 - DrinkX0) / DrinkSlots, BoardY, (DrinkZ0 + DrinkZ1) * 0.5f);
        }

        // the middle of the empty firebox (house frame, bottom of the opening): the Effects thread puts the fire here
        internal static Vector3 InnFireLocal { get { return new Vector3((float)InnPlan.FireX, (float)InnPlan.FireBoxFloor, (float)(-(InnPlan.Wd / 2 - LampOilIsland.BuildingRules.WallT) + InnPlan.FireD * 0.5)); } }

        internal static Vector3 InnKeeperLocal { get { return new Vector3(3.3f, 0f, 0.85f); } }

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
            Kind mug = InKind("mug metal"), lantern = InKind("lantern m big"), stove = InKind("stove_small_m"), beer = InKind("barrel beer"),
                 wine = InKind("wine"), water = InKind("water bottle"), empty = InKind("empty bottle"), chair = InKind("chair m large 2"),
                 table = InKind("table m large"), tableS = InKind("table m small"), clock = InKind("clock m");

            string chairHow = "";
            if (chair != null) { _chairQ = ChairUpright(chair, _cfgInnChairFlip.Value, out chairHow); note += "; chair " + chairHow; }

            // ---------------------------------------------------------------- the bar: an L of panelled counters
            float cx = (BarX0 + BarX1) * 0.5f, cl = BarX1 - BarX0, mz = (BarZ0 + BarZ1) * 0.5f, md = BarZ1 - BarZ0;
            float lz = (LegZ0 + BarZ0) * 0.5f, lx = (BarX0 + LegX1) * 0.5f, ld = BarZ0 - LegZ0, lw = LegX1 - BarX0;
            InBox(_mTimber, new Vector3(cx, 0.525f, mz), new Vector3(cl, 0.85f, md), false);                               // body, main run
            InBox(_mTimber, new Vector3(lx, 0.525f, lz), new Vector3(lw, 0.85f, ld), false);                               // body, leg
            InBox(_mTimber, new Vector3(cx - 0.03f, BarTop - 0.025f, mz + 0.06f), new Vector3(cl + 0.06f, 0.05f, md + 0.12f), false);   // top, overhangs the guests' side
            InBox(_mTimber, new Vector3(lx - 0.03f, BarTop - 0.025f, lz), new Vector3(lw + 0.06f, 0.05f, ld + 0.02f), false);            // leg top
            InBox(_mTimber, new Vector3(cx, 0.05f, BarZ1 + 0.01f), new Vector3(cl, 0.1f, 0.06f), false);                   // kick boards
            InBox(_mTimber, new Vector3(BarX0 - 0.01f, 0.05f, lz), new Vector3(0.06f, 0.1f, ld), false);
            InBox(_mTimber, new Vector3(cx, BarTop - 0.12f, BarZ1 + 0.015f), new Vector3(cl, 0.08f, 0.03f), false);        // rail + posts: the front reads as panelling
            for (int k = 0; k <= 6; k++)
                InBox(_mTimber, new Vector3(BarX0 + 0.05f + k * (cl - 0.1f) / 6f, 0.46f, BarZ1 + 0.015f), new Vector3(0.07f, 0.7f, 0.03f), false);
            for (int k = 0; k <= 2; k++)
                InBox(_mTimber, new Vector3(BarX0 - 0.015f, 0.46f, LegZ0 + 0.1f + k * (ld - 0.2f) / 2f), new Vector3(0.03f, 0.7f, 0.07f), false);
            InBox(_mTimber, new Vector3(lx - 0.03f, BarTop - 0.12f, LegZ0 - 0.0f), new Vector3(lw + 0.06f, 0.08f, 0.03f), false);   // the leg's end cap rail
            Solid(Matrix4x4.identity, new Vector3(cx - 0.03f, BarTop * 0.5f, mz + 0.06f), new Vector3(cl + 0.06f, BarTop, md + 0.12f));
            Solid(Matrix4x4.identity, new Vector3(lx - 0.03f, BarTop * 0.5f, lz), new Vector3(lw + 0.06f, BarTop, ld + 0.02f));
            _inDone.Add(new Placed { name = "bar counter", b = new Bounds(new Vector3(cx, BarTop * 0.5f, mz + 0.06f), new Vector3(cl, BarTop, md + 0.12f)), inside = true, on = "" });
            _inDone.Add(new Placed { name = "bar leg", b = new Bounds(new Vector3(lx, BarTop * 0.5f, lz), new Vector3(lw, BarTop, ld)), inside = true, on = "" });

            // the two serving boards: where the goods for sale stand (lighter boards, 2 cm; the Economy thread fills them)
            InBox(_mFloor, new Vector3((FoodX0 + FoodX1) * 0.5f, BarTop + 0.01f, (FoodZ0 + FoodZ1) * 0.5f), new Vector3(FoodX1 - FoodX0, 0.02f, FoodZ1 - FoodZ0), false);
            InBox(_mFloor, new Vector3((DrinkX0 + DrinkX1) * 0.5f, BarTop + 0.01f, (DrinkZ0 + DrinkZ1) * 0.5f), new Vector3(DrinkX1 - DrinkX0, 0.02f, DrinkZ1 - DrinkZ0), false);

            // on the bar: mugs at the drink board's east end and on the leg, an unlit lantern on the leg
            float mugZ = (DrinkZ0 + DrinkZ1) * 0.5f;
            Put(mug, Quaternion.Euler(0f, 20f, 0f), new Vector3(4.22f, BarTop, mugZ), false, "bar", "mug metal");
            Put(mug, Quaternion.Euler(0f, -35f, 0f), new Vector3(4.47f, BarTop, mugZ + 0.02f), false, "bar", "mug metal");
            Put(mug, Quaternion.Euler(0f, 60f, 0f), new Vector3(2.4f, BarTop, 0.85f), false, "bar", "mug metal");
            Put(mug, Quaternion.Euler(0f, 0f, 0f), new Vector3(2.66f, BarTop, 0.8f), false, "bar", "mug metal");
            Put(lantern, none, new Vector3(2.52f, BarTop, 1.2f), false, "bar", "lantern m big");

            // the goods' sizes against the slots (a note only: the real items come from the Economy thread)
            string tooBig = "";
            for (int i = 0; i < InnFoodGoods.Length + InnDrinkGoods.Length; i++)
            {
                bool food = i < InnFoodGoods.Length;
                string key = food ? InnFoodGoods[i] : InnDrinkGoods[i - InnFoodGoods.Length];
                Kind g = InKind(key);
                if (g == null) { tooBig += (tooBig.Length > 0 ? "; " : "") + key + " NOT FOUND in the game"; continue; }
                Bounds gb = RotBounds(g, none);
                float sw = food ? (FoodX1 - FoodX0) / FoodSlots : (DrinkX1 - DrinkX0) / DrinkSlots, sd = food ? FoodZ1 - FoodZ0 : DrinkZ1 - DrinkZ0;
                if (gb.size.x > sw - 0.02f || gb.size.z > sd - 0.02f)
                    tooBig += (tooBig.Length > 0 ? "; " : "") + key + " " + gb.size.x.ToString("F2") + "x" + gb.size.z.ToString("F2") + " > slot " + sw.ToString("F2") + "x" + sd.ToString("F2");
            }
            note += "; goods vs slots: " + (tooBig.Length > 0 ? tooBig : "all fit");

            // ---------------------------------------------------------------- the stove behind the bar (back to the corner wall, side to the east wall)
            string stoveNote = "stove not found";
            if (stove != null)
            {
                Quaternion sq = Quaternion.Euler(0f, _cfgInnStoveTurn.Value, 0f);
                Bounds sb = RotBounds(stove, sq);
                Bounds placed = Put(stove, sq, new Vector3(4.65f - 0.005f - sb.size.x * 0.5f, 0f, -0.4f + 0.02f + sb.size.z * 0.5f), true, "", "stove_small_m");
                stoveNote = "stove " + sb.size.x.ToString("F2") + "x" + sb.size.z.ToString("F2") + "x" + sb.size.y.ToString("F2") + " m at x " + placed.center.x.ToString("F2") + ", z " + placed.center.z.ToString("F2");
            }
            else _inMissing += (_inMissing.Length > 0 ? ", " : "") + "stove_small_m";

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

            // ---------------------------------------------------------------- the beer barrel against the east wall, guests' side, with mugs on it
            if (beer != null)
            {
                Bounds bb = RotBounds(beer, none);
                Bounds bar = Put(beer, none, new Vector3(WallX - bb.size.x * 0.5f - 0.03f, 0f, 3.05f), true, "", "barrel beer");
                for (int i = 0; i < 3; i++)
                    Put(mug, Quaternion.Euler(0f, 70f * i, 0f), new Vector3(bar.center.x - 0.2f + i * 0.2f, bar.max.y, bar.center.z + (i == 1 ? 0.18f : -0.12f)), false, "barrel", "mug metal");
            }
            else _inMissing += (_inMissing.Length > 0 ? ", " : "") + "barrel beer";

            // ---------------------------------------------------------------- the dining room: two long tables, a corner table, a clock
            string how;
            bool flip = _cfgFishTableFlip != null && _cfgFishTableFlip.Value;
            if (table != null)
            {
                Quaternion tq = TableUpright(table, flip, out how);
                // west table under the west hanging lamp, long side along x: chairs on both long sides
                Bounds t1 = Put(table, tq, new Vector3(-2.25f, 0f, 0f), true, "", "table m large");
                ChairAt(chair, t1, 0, -0.45f); ChairAt(chair, t1, 0, 0.45f); ChairAt(chair, t1, 1, -0.45f); ChairAt(chair, t1, 1, 0.45f);
                Put(mug, Quaternion.Euler(0f, 15f, 0f), new Vector3(-2.7f, t1.max.y, -0.18f), false, "table", "mug metal");
                Put(mug, Quaternion.Euler(0f, -40f, 0f), new Vector3(-1.85f, t1.max.y, 0.2f), false, "table", "mug metal");
                // back table by the back wall, east of the fireplace
                Bounds t2 = Put(table, tq, new Vector3(0.9f, 0f, -2.9f), true, "", "table m large");
                ChairAt(chair, t2, 0, -0.45f); ChairAt(chair, t2, 0, 0.45f); ChairAt(chair, t2, 1, -0.45f); ChairAt(chair, t2, 1, 0.45f);
                Put(mug, Quaternion.Euler(0f, 80f, 0f), new Vector3(0.5f, t2.max.y, -2.75f), false, "table", "mug metal");
                Put(mug, Quaternion.Euler(0f, 0f, 0f), new Vector3(1.4f, t2.max.y, -3.05f), false, "table", "mug metal");
            }
            else _inMissing += (_inMissing.Length > 0 ? ", " : "") + "table m large";
            if (tableS != null)
            {
                Quaternion sq = TableUpright(tableS, flip, out how);
                Bounds t3 = Put(tableS, sq, new Vector3(-3.55f, 0f, 3.4f), true, "", "table m small");
                ChairAt(chair, t3, 1, 0f); ChairAt(chair, t3, 2, 0f);
                Put(mug, Quaternion.Euler(0f, 25f, 0f), new Vector3(t3.center.x, t3.max.y, t3.center.z), false, "table", "mug metal");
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

            _b.Flush(_root);

            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the front door's way in", new Bounds(new Vector3(0f, 1f, 3.4f), new Vector3(3.2f, 2f, 1.8f))),
                new KeyValuePair<string, Bounds>("guest room door 1", new Bounds(new Vector3(-3.9f, 1f, -2.25f), new Vector3(1.0f, 2f, 1.4f))),
                new KeyValuePair<string, Bounds>("guest room door 2", new Bounds(new Vector3(-3.9f, 1f, 1.5f), new Vector3(1.0f, 2f, 1.2f))),
                new KeyValuePair<string, Bounds>("the fireplace and its hearth", new Bounds(new Vector3((float)InnPlan.FireX, 1f, -3.75f), new Vector3(2.0f, 2f, 1.1f))),
                new KeyValuePair<string, Bounds>("the kitchen door", new Bounds(new Vector3(2.4f, 1f, -2.25f), new Vector3(1.0f, 2f, 1.4f))),
                new KeyValuePair<string, Bounds>("the kitchen corner", new Bounds(new Vector3(3.775f, 1f, -2.35f), new Vector3(1.75f, 2f, 3.9f))),
                new KeyValuePair<string, Bounds>("the innkeeper's passage", new Bounds(new Vector3(3.275f, 1f, 0.58f), new Vector3(0.85f, 2f, 1.975f))),
                new KeyValuePair<string, Bounds>("the passage's mouth", new Bounds(new Vector3(2.375f, 1f, 0.1f), new Vector3(0.95f, 2f, 1.0f))),
            };
            return "; fittings: bar at F9 (" + FoodSlots + " food + " + DrinkSlots + " drink slots, free for the Economy thread), " + stoveNote + ", back bar, beer barrel, 2 long tables + 1 small, " + _inN
                   + " game props" + (_inMissing.Length > 0 ? "; NOT FOUND: " + _inMissing : "") + note
                   + "; fittings check: " + CheckRoomFittings(_inDone, -4.4f, 4.65f, 4.3f, keepFree, bays);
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
