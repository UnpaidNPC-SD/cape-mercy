using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // The boathouse's fittings (looks only; the big ones collide). BoathousePlan's house frame: floor top y = 0, +x = the
    // gate (water), walls' inner faces x = -5.8 (back) / +5.8 (gate), z = +-3.3. The workshop is x -5.8..-3.5; from x -3.5 the
    // slipway with the whaleboat runs out through the gate between the walkways (z 1.75..3.3 north, -3.3..-1.75 south).
    // Kept free: the boat bay (z -1.75..1.75 beyond x -3.5), the back door (z 0.75..1.75) and the side door (north wall,
    // x -4.75..-3.75), so you can walk in and along both walkways.
    // Built in code: the workbench, a pair of sawhorses with a plank, rope coils. Game items (PROPS_list.md keys): oars,
    // hammer, axe, oakum, buckets, a crate of fishing hooks, a basket.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<bool> _cfgBoatProps;

        private static void BindBoatPropsConfig(ConfigFile cfg)
        {
            _cfgBoatProps = cfg.Bind("Boathouse", "Props", true,
                "The boathouse's fittings: workbench with tools, sawhorses, oars, rope coils, buckets, oakum (independent of [Buildings] Furniture).");
        }

        private const float BIn = 5.8f, BZin = 3.3f, BBay = 1.75f, BShop = -3.5f;

        private static string BoathouseFittings()
        {
            if (_cfgBoatProps == null || !_cfgBoatProps.Value) return "";
            var done = new List<Placed>();
            int n = 0; string missing = "";
            Material rope = _mRope ?? Lighthouse.Plain("rope", new Color(0.42f, 0.36f, 0.26f), 0f, 0.05f);

            // ---- the workbench along the south wall, under the window (sill 1.0)
            const float WX = -4.7f, WL = 2.0f, WD = 0.7f, WTop = 0.9f;
            float wz = -BZin + WD * 0.5f;
            Box(_mTimber, new Vector3(WX, WTop - 0.03f, wz), new Vector3(WL, 0.06f, WD), false, 1f);                      // top
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    Box(_mTimber, new Vector3(WX + sx * (WL * 0.5f - 0.08f), (WTop - 0.06f) * 0.5f, wz + sz * (WD * 0.5f - 0.08f)), new Vector3(0.08f, WTop - 0.06f, 0.08f), false, 1f);
            Box(_mTimber, new Vector3(WX, 0.2f, wz), new Vector3(WL - 0.08f, 0.03f, WD - 0.08f), false, 1f);              // shelf
            Box(_mTimber, new Vector3(WX, WTop + 0.05f, -BZin + 0.02f), new Vector3(WL, 0.1f, 0.04f), false, 1f);          // back board
            Solid(Matrix4x4.identity, new Vector3(WX, WTop * 0.5f, wz), new Vector3(WL, WTop, WD));
            done.Add(new Placed { name = "workbench", b = new Bounds(new Vector3(WX, (WTop + 0.1f) * 0.5f, wz), new Vector3(WL, WTop + 0.1f, WD)), inside = true, on = "" });

            // ---- two sawhorses with a plank, in the workshop's south half (the way from the back door stays free)
            const float SH = 0.62f, SZ = -1.75f;
            foreach (float sx in new[] { -5.1f, -4.1f })
            {
                Box(_mTimber, new Vector3(sx, SH - 0.05f, SZ), new Vector3(0.1f, 0.1f, 0.85f), false, 1f);                  // the beam (across)
                foreach (int ez in new[] { -1, 1 })
                    foreach (int ex in new[] { -1, 1 })
                        Box(_mTimber, Matrix4x4.TRS(new Vector3(sx + ex * 0.09f, (SH - 0.1f) * 0.5f, SZ + ez * 0.32f), Quaternion.Euler(0f, 0f, ex * 12f), Vector3.one),
                            Vector3.zero, new Vector3(0.06f, SH - 0.07f, 0.06f), false, 1f);
            }
            Box(_mTimber, new Vector3(-4.6f, SH + 0.02f, SZ), new Vector3(2.0f, 0.04f, 0.3f), false, 1f);                  // a strake plank
            Solid(Matrix4x4.identity, new Vector3(-4.6f, SH * 0.5f, SZ), new Vector3(1.4f, SH, 0.85f));
            done.Add(new Placed { name = "sawhorses", b = new Bounds(new Vector3(-4.6f, (SH + 0.04f) * 0.5f, SZ), new Vector3(2.0f, SH + 0.04f, 0.85f)), inside = true, on = "" });

            // ---- rope coils against the walls of both walkways
            foreach (var c in new[] { new Vector2(-2.6f, BZin - 0.42f), new Vector2(-2.6f, -BZin + 0.42f) })
            {
                float ch = RopeCoil(rope, new Vector3(c.x, 0f, c.y), 0.38f, 0.14f, 3);
                done.Add(new Placed { name = "rope coil", b = new Bounds(new Vector3(c.x, ch * 0.5f, c.y), new Vector3(0.76f, ch, 0.76f)), inside = true, on = "" });
            }
            _b.Flush(_root);

            // ---- a snow shovel leaning on the north walkway's wall, near the gate
            const float SsX = 4.6f;
            LeanSnowShovel(new Vector3(SsX, 0f, BZin - ShovelFoot), 180f);
            done.Add(new Placed { name = "snow shovel", b = new Bounds(new Vector3(SsX, 0.66f, BZin - 0.19f), new Vector3(0.44f, 1.32f, 0.38f)), inside = true, on = "" });

            // ---- the game's items
            if (PrefabsDirectory.instance != null)
            {
                Kind oar = ItemKind("oar"), hammer = ItemKind("hammer"), axe = ItemKind("axe"), oakum = ItemKind("oakum"), bucket = ItemKind("bucket"),
                     hooks = ItemKind("crate of fishing hooks"), basket = ItemKind("basket A");
                Quaternion none = Quaternion.identity;
                // on the bench: hammer, axe, a tub of oakum (caulking for the seams)
                if (hammer != null) PutItem(done, hammer, Quaternion.Euler(0f, 15f, 0f) * LayFlat(hammer.b), new Vector3(WX - 0.55f, WTop, wz + 0.05f), false, true, "bench", ref n, ref missing, "hammer");
                else missing += (missing.Length > 0 ? ", " : "") + "hammer";
                if (axe != null) PutItem(done, axe, Quaternion.Euler(0f, -20f, 0f) * LayFlat(axe.b), new Vector3(WX + 0.1f, WTop, wz + 0.1f), false, true, "bench", ref n, ref missing, "axe");
                else missing += (missing.Length > 0 ? ", " : "") + "axe";
                PutItem(done, oakum, none, new Vector3(WX + 0.7f, WTop, wz), false, true, "bench", ref n, ref missing, "oakum");
                // oars leaning on the back wall between its window and the back door
                if (oar != null)
                {
                    Quaternion lean = Quaternion.Euler(0f, 0f, 9f);        // the top towards the back wall (-x)
                    Bounds ob = RotBounds(oar, lean);
                    for (int k = 0; k < 3; k++)
                        PutItem(done, oar, lean, new Vector3(-BIn + ob.size.x * 0.5f + 0.02f, 0f, -0.85f + k * (ob.size.z + 0.06f)), false, true, "", ref n, ref missing, "oar");
                    // two more lying along the south walkway's wall
                    Quaternion flat = LayFlat(oar.b);
                    if (RotBounds(oar, flat).size.z > RotBounds(oar, flat).size.x) flat = Quaternion.Euler(0f, 90f, 0f) * flat;   // its length along the wall
                    Bounds fb = RotBounds(oar, flat);
                    for (int k = 0; k < 2; k++)
                        PutItem(done, oar, flat, new Vector3(1.2f, k * fb.size.y, -BZin + fb.size.z * 0.5f + 0.02f), false, true, k > 0 ? "oar" : "", ref n, ref missing, "oar");
                }
                else missing += (missing.Length > 0 ? ", " : "") + "oar";
                // the north-west corner by the back door: oakum and a bucket (the side door stays free)
                PutItem(done, oakum, Quaternion.Euler(0f, 30f, 0f), new Vector3(-5.5f, 0f, 2.95f), true, true, "", ref n, ref missing, "oakum");
                PutItem(done, bucket, none, new Vector3(-5.45f, 0f, 2.35f), false, true, "", ref n, ref missing, "bucket");
                // north walkway: a crate of fishing hooks against the wall, a bailing bucket
                PutItem(done, hooks, none, new Vector3(2.0f, 0f, BZin - 0.33f), true, true, "", ref n, ref missing, "crate of fishing hooks");
                PutItem(done, bucket, Quaternion.Euler(0f, 40f, 0f), new Vector3(0.6f, 0f, BZin - 0.26f), false, true, "", ref n, ref missing, "bucket");
                // south walkway, by the gate: a basket for the gear
                PutItem(done, basket, none, new Vector3(4.6f, 0f, -BZin + 0.37f), true, true, "", ref n, ref missing, "basket A");
            }
            else missing = "the game's item list was not ready";

            return "; fittings: workbench, sawhorses, rope coils, " + n + " game props" + (missing.Length > 0 ? "; NOT FOUND: " + missing : "")
                   + "; fittings check: " + CheckBoatFittings(done);
        }

        // A coil of rope lying on the floor (user: the old coils were plain drums): rope rings (smooth tori) laid side by side
        // from the outside in, in layers; every layer a little narrower, so the coil is domed. Returns its height.
        internal static float RopeCoil(Material m, Vector3 c, float rOut, float rIn, int layers)
        {
            const float Rope = 0.028f;
            var mb = _b.Get(m);
            float y = Rope;
            for (int l = 0; l < layers; l++)
            {
                float outer = rOut - Rope - l * Rope * 1.2f, inner = rIn + Rope + l * Rope * 0.6f;
                for (float R = outer; R >= inner - 0.001f; R -= Rope * 1.9f)
                    mb.Ring(c + new Vector3(0f, y, 0f), R, Rope, Mathf.Clamp((int)(R * 80f), 12, 36), 7, 0.5f);
                y += Rope * 1.75f;
            }
            return y - Rope * 0.75f;
        }

        // inside the walls, clear of each other, the boat bay and the two doors
        private static string CheckBoatFittings(List<Placed> done)
        {
            const float Tol = 0.02f;
            var keepFree = new[]
            {
                new KeyValuePair<string, Bounds>("the boat bay", new Bounds(new Vector3((BShop + BIn) * 0.5f, 1.5f, 0f), new Vector3(BIn - BShop, 3f, 2f * BBay))),
                new KeyValuePair<string, Bounds>("the back door", new Bounds(new Vector3(-BIn + 0.5f, 1f, 1.25f), new Vector3(1.0f, 2f, 1.2f))),
                new KeyValuePair<string, Bounds>("the side door", new Bounds(new Vector3(-4.25f, 1f, BZin - 0.5f), new Vector3(1.2f, 2f, 1.0f))),
            };
            var faults = new List<string>();
            for (int i = 0; i < done.Count; i++)
            {
                Placed a = done[i];
                if (a.b.min.x < -BIn - 0.001f || a.b.max.x > BIn + 0.001f || a.b.min.z < -BZin - 0.001f || a.b.max.z > BZin + 0.001f)
                    faults.Add(a.name + " sticks into a wall");
                foreach (var kf in keepFree)
                    if (Overlap(a.b, kf.Value, Tol)) faults.Add(a.name + " stands in " + kf.Key);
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
