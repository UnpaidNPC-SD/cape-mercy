using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The whale station's fittings (looks only; the big ones collide). The game has no whaling gear, so the capstan,
    // the hauling rope, the tryworks (brick furnace with two try-pots and a smoking stack), the flensing-spade rack,
    // the mincing block and the rope coils are built in code; barrels, firewood, buckets, axe, knives and the lantern
    // post are copies of the game's items (PROPS_list.md keys). "barrel water" has the same model as our lamp oil barrel,
    // so the row of barrels reads as the station's oil.
    // Frame = WhaleStationPlan's house frame: deck top y = 0, deck x -5..5, z -4.5..4.5; +x = the slipway (head at x 5,
    // centre line z 0), the jaw-bone arch at x 4.5 (bones' feet at z +-2.9), the back steps at x -5, z -1.5..1.5.
    // Kept free: the flensing floor in front of the arch (x 0..5, z -2.5..2.5), the capstan bars' sweep and the steps.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgWhaleProps, _cfgWhaleSmoke, _cfgWhaleLanternPost;

        private static void BindWhalePropsConfig(ConfigFile cfg)
        {
            _cfgWhaleProps = cfg.Bind("WhaleStation", "Props", true,
                "The whale station's fittings: capstan + hauling rope, tryworks, spade rack, mincing block, oil barrels, tools (independent of [Buildings] Furniture).");
            _cfgWhaleSmoke = cfg.Bind("WhaleStation", "TryworksSmoke", true, "Smoke from the tryworks' stack (uses the [Smoke] settings).");
            _cfgWhaleLanternPost = cfg.Bind("WhaleStation", "LanternPost", true, "The game's lantern post at the slipway's head (looks only, unlit).");
        }

        private const float CapX = -2.25f, CapBar = 1.5f;   // the capstan on the centre line, its bars' reach

        private static string WhaleStationFittings()
        {
            if (_cfgWhaleProps == null || !_cfgWhaleProps.Value) return "fittings: off";
            var done = new List<Placed>();
            int n = 0; string missing = "";
            Material rope = _mRope ?? Lighthouse.Plain("rope", new Color(0.42f, 0.36f, 0.26f), 0f, 0.05f);
            Material iron = _mIron ?? _mTimber, dark = _mDark ?? _mIron ?? _mTimber;

            // ---- the capstan: hauls the whale up the slipway through the jaw-bone arch
            var mt = _b.Get(_mTimber);
            mt.Cyl(Matrix4x4.identity, new Vector3(CapX, 0f, 0f), 0.56f, 0.56f, 0.12f, 16, 1f);            // foot ring
            mt.Cyl(Matrix4x4.identity, new Vector3(CapX, 0.12f, 0f), 0.46f, 0.36f, 0.78f, 16, 1f);         // drum (waisted)
            mt.Cyl(Matrix4x4.identity, new Vector3(CapX, 0.9f, 0f), 0.6f, 0.6f, 0.16f, 16, 1f);            // drum head
            Solid(Matrix4x4.identity, new Vector3(CapX, 0.53f, 0f), new Vector3(1.1f, 1.06f, 1.1f));
            for (int k = 0; k < 2; k++)
                Box(_mTimber, Matrix4x4.TRS(new Vector3(CapX, 0.98f, 0f), Quaternion.Euler(0f, 45f + k * 90f, 0f), Vector3.one), Vector3.zero,
                    new Vector3(2f * CapBar, 0.09f, 0.09f), false, 1f);
            done.Add(new Placed { name = "capstan", b = new Bounds(new Vector3(CapX, 0.53f, 0f), new Vector3(2f * CapBar, 1.06f, 2f * CapBar)), inside = true, on = "" });

            // ---- the hauling rope: off the drum, along the deck, through the arch and down the slipway on the cleats
            const float R = 0.035f;
            RopeSeg(rope, new Vector3(CapX + 0.4f, 0.45f, 0.08f), new Vector3(CapX + 1.1f, R, 0.08f));
            RopeSeg(rope, new Vector3(CapX + 1.1f, R, 0.08f), new Vector3((float)WhaleStationPlan.DL / 2f, R, 0.08f));
            float a = (float)(WhaleStationPlan.SlipDeg * Mathf.Deg2Rad);
            Vector3 head = new Vector3((float)WhaleStationPlan.DL / 2f, 0f, 0.08f), down = new Vector3(Mathf.Cos(a), -Mathf.Sin(a), 0f), up = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
            RopeSeg(rope, head + up * R, head + down * 0.45f + up * (0.08f + R));
            RopeSeg(rope, head + down * 0.45f + up * (0.08f + R), head + down * 14f + up * (0.08f + R));

            // ---- a snow shovel leaning on the tryworks' east end
            LeanSnowShovel(new Vector3(-2.3f + 0.25f, 0f, -3.9f), 90f);
            done.Add(new Placed { name = "snow shovel", b = new Bounds(new Vector3(-2.13f, 0.66f, -3.9f), new Vector3(0.34f, 1.32f, 0.44f)), inside = true, on = "" });

            // ---- spare rope: a coil on the north side behind the spade rack
            float ch = RopeCoil(rope, new Vector3(-0.6f, 0f, 3.8f), 0.42f, 0.15f, 4);
            done.Add(new Placed { name = "rope coils", b = new Bounds(new Vector3(-0.6f, ch * 0.5f, 3.8f), new Vector3(0.84f, ch, 0.84f)), inside = true, on = "" });

            // ---- the tryworks in the south-west corner: brick furnace, two iron try-pots, fire holes, a short stack
            const float TX = -3.5f, TZ = -3.75f, TL = 2.4f, TW = 1.3f, TH = 0.95f;
            Box(_mStone, new Vector3(TX, TH * 0.5f, TZ), new Vector3(TL, TH, TW), true, 2.4f);
            foreach (float px in new[] { TX - 0.6f, TX + 0.6f })
            {
                var mi = _b.Get(iron);
                mi.Cyl(Matrix4x4.identity, new Vector3(px, TH, TZ + 0.05f), 0.5f, 0.54f, 0.14f, 18, 1f);    // the pot's rim over the bricks
                Box(dark, new Vector3(px, 0.3f, TZ + TW * 0.5f + 0.01f), new Vector3(0.5f, 0.36f, 0.02f), false, 1f);   // fire hole
            }
            Box(_mStone, new Vector3(TX, TH + 0.7f, TZ - TW * 0.5f + 0.25f), new Vector3(0.5f, 1.4f, 0.5f), true, 2.4f);
            if (_cfgWhaleSmoke.Value) ChimneySmoke(_root, new Vector3(TX, TH + 1.4f, TZ - TW * 0.5f + 0.25f), 0.8f);
            done.Add(new Placed { name = "tryworks", b = new Bounds(new Vector3(TX, (TH + 1.4f) * 0.5f, TZ), new Vector3(TL, TH + 1.4f, TW)), inside = true, on = "" });

            // ---- the flensing-spade rack on the north edge: two posts, a rail, four long spades leaning on it
            const float RZ = 4.25f, RY = 1.5f;
            foreach (float px in new[] { 0.7f, 3.1f })
                Box(_mTimber, new Vector3(px, RY * 0.5f + 0.05f, RZ), new Vector3(0.12f, RY + 0.1f, 0.12f), true, 1f);
            Box(_mTimber, new Vector3(1.9f, RY, RZ), new Vector3(2.6f, 0.1f, 0.1f), false, 1f);
            const float Lean = 13f, Pole = 2.6f;
            float tn = Mathf.Tan(Lean * Mathf.Deg2Rad);
            for (int k = 0; k < 4; k++)
            {
                float sx = 1.05f + k * 0.55f, y0 = 0.32f;
                float z0 = RZ - 0.05f - 0.03f - (RY - y0) * tn;          // the pole touches the rail's inner face
                Quaternion lean = Quaternion.Euler(Lean, 0f, 0f);
                Vector3 ax = lean * Vector3.up, foot = new Vector3(sx, y0, z0);
                Box(_mTimber, Matrix4x4.TRS(foot + ax * (Pole * 0.5f), lean, Vector3.one), Vector3.zero, new Vector3(0.05f, Pole, 0.05f), false, 1f);
                Box(iron, Matrix4x4.TRS(foot - ax * 0.15f, lean, Vector3.one), Vector3.zero, new Vector3(0.22f, 0.3f, 0.02f), false, 1f);   // the blade
            }
            done.Add(new Placed { name = "spade rack", b = new Bounds(new Vector3(1.9f, 1.3f, 4.05f), new Vector3(2.6f, 2.6f, 0.7f)), inside = true, on = "" });

            // ---- the mincing block (a big log end) on the south side, out of the flensing floor
            const float MX0 = 1.3f, MZ0 = -3.7f, MR = 0.34f, MH = 0.72f;
            mt.Cyl(Matrix4x4.identity, new Vector3(MX0, 0f, MZ0), MR, MR * 0.95f, MH, 14, 1f);
            Solid(Matrix4x4.identity, new Vector3(MX0, MH * 0.5f, MZ0), new Vector3(2f * MR, MH, 2f * MR));
            done.Add(new Placed { name = "mincing block", b = new Bounds(new Vector3(MX0, MH * 0.5f, MZ0), new Vector3(2f * MR, MH, 2f * MR)), inside = true, on = "" });

            _b.Flush(_root);

            // ---- the game's items
            if (PrefabsDirectory.instance != null)
            {
                Kind barrel = ItemKind("barrel water"), fire = ItemKind("crate of firewood"), bucket = ItemKind("bucket"), axe = ItemKind("axe"),
                     knife = ItemKind("slicing knife M"), post = ItemKind("lantern post"), basket = ItemKind("basket A");
                Quaternion none = Quaternion.identity, turn = Quaternion.Euler(0f, 90f, 0f);
                // (turned only by right angles: the check uses axis-aligned boxes, and a barrel looks the same)
                // the station's oil: a row of barrels along the north edge, two more in front of them
                foreach (var b in new[] { new Vector3(-4.35f, 3.85f, 0f), new Vector3(-3.25f, 3.85f, 90f), new Vector3(-2.15f, 3.85f, 180f),
                                          new Vector3(-4.35f, 2.75f, 270f), new Vector3(-3.25f, 2.75f, 90f) })
                    PutItem(done, barrel, Quaternion.Euler(0f, b.z, 0f), new Vector3(b.x, 0f, b.y), true, true, "", ref n, ref missing, "barrel water");
                // firewood for the tryworks, buckets for the oil
                PutItem(done, fire, turn, new Vector3(-1.6f, 0f, -3.85f), true, true, "", ref n, ref missing, "crate of firewood");
                PutItem(done, bucket, none, new Vector3(-0.9f, 0f, -4.15f), false, true, "", ref n, ref missing, "bucket");
                PutItem(done, bucket, Quaternion.Euler(0f, 35f, 0f), new Vector3(-0.45f, 0f, -3.75f), false, true, "", ref n, ref missing, "bucket");
                // on the mincing block: the axe and two knives; a basket beside it for the cut blubber
                if (axe != null) PutItem(done, axe, Quaternion.Euler(0f, 30f, 0f) * LayFlat(axe.b), new Vector3(MX0 - 0.05f, MH, MZ0 + 0.05f), false, true, "block", ref n, ref missing, "axe");
                else missing += (missing.Length > 0 ? ", " : "") + "axe";
                if (knife != null)
                    for (int k = 0; k < 2; k++)
                        PutItem(done, knife, Quaternion.Euler(0f, 100f + k * 25f, 0f) * LayFlat(knife.b), new Vector3(MX0 + 0.1f - k * 0.18f, MH, MZ0 - 0.12f + k * 0.1f), false, true, "block", ref n, ref missing, "slicing knife M");
                else missing += (missing.Length > 0 ? ", " : "") + "slicing knife M";
                PutItem(done, basket, Quaternion.Euler(0f, 8f, 0f), new Vector3(2.6f, 0f, -3.85f), true, true, "", ref n, ref missing, "basket A");
                // the lantern post by the slipway's head (south corner), unlit
                if (_cfgWhaleLanternPost.Value)
                {
                    PutItem(done, post, none, new Vector3(4.3f, 0f, -4.1f), true, true, "", ref n, ref missing, "lantern post");
                    LampOnPost(post, none, new Vector3(4.3f, 0f, -4.1f), 9f);   // lit in the evening (Effects thread: TradeHouse.Lamps.cs)
                }
            }
            else missing = "the game's item list was not ready";

            return "fittings: capstan + hauling rope, tryworks" + (_cfgWhaleSmoke.Value ? " (smoke)" : "") + ", spade rack, mincing block, rope coils; "
                   + n + " game props" + (missing.Length > 0 ? "; NOT FOUND: " + missing : "") + "; fittings check: " + CheckWhaleFittings(done);
        }

        // a straight piece of rope (a thin square bar) from a to b
        private static void RopeSeg(Material m, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            if (d.magnitude < 0.01f) return;
            Box(m, Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(d, Vector3.up), Vector3.one), Vector3.zero, new Vector3(0.07f, 0.07f, d.magnitude + 0.04f), false, 1f);
        }

        // every fitting on the deck, clear of the others, the jaw bones' feet, the flensing floor and the back steps' landing
        private static string CheckWhaleFittings(List<Placed> done)
        {
            const float Tol = 0.02f;
            float hx = (float)WhaleStationPlan.DL / 2f, hz = (float)WhaleStationPlan.DW / 2f;
            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the flensing floor", new Bounds(new Vector3(2.5f, 1f, 0f), new Vector3(5f, 2f, 5f))),
                new KeyValuePair<string, Bounds>("the back steps' landing", new Bounds(new Vector3(-4.6f, 1f, 0f), new Vector3(0.8f, 2f, 3f))),
                new KeyValuePair<string, Bounds>("the north jaw bone", new Bounds(new Vector3(4.5f, 0.6f, 2.9f), new Vector3(0.3f, 1.2f, 0.5f))),
                new KeyValuePair<string, Bounds>("the south jaw bone", new Bounds(new Vector3(4.5f, 0.6f, -2.9f), new Vector3(0.3f, 1.2f, 0.5f))),
            };
            var faults = new List<string>();
            for (int i = 0; i < done.Count; i++)
            {
                Placed a = done[i];
                if (a.b.min.x < -hx - 0.001f || a.b.max.x > hx + 0.001f || a.b.min.z < -hz - 0.001f || a.b.max.z > hz + 0.001f)
                    faults.Add(a.name + " sticks out of the deck");
                if (a.name != "capstan")
                    foreach (var kf in keepFree)
                        if (Overlap(a.b, kf.Value, Tol)) faults.Add(a.name + " stands on " + kf.Key);
                for (int j = i + 1; j < done.Count; j++)
                {
                    Placed b = done[j];
                    if (a.on.Length > 0 || b.on.Length > 0) continue;
                    if (Overlap(a.b, b.b, Tol)) faults.Add(a.name + " overlaps " + b.name);
                }
            }
            return faults.Count == 0 ? "NO FAULTS" : faults.Count + " fault(s): " + string.Join("; ", faults.ToArray());
        }
    }
}
