using System;
using System.Collections.Generic;

namespace LampOilIsland
{
    // The fish stall of the market hall, laid out by hand like the other two (InuitStallGeom.cs, LampStallGeom.cs; same building blocks
    // and hall frame). On the counter: broken ice, a loose heap of king crabs, the nine fish for sale. Behind it (decoration), from the
    // partition outwards (-x): salting corner, gutting table (cut fish, fillets, balance), a short rod of hanging fish with a bundle of
    // stockfish (user 2026-12-22: the hanging fish had been taken out by a misunderstanding), crates + basket, an old crab pot.
    // Fish meshes of the game: length along x, tail at -x, belly at -z. tools\OutfitPreview "fish" draws it.
    internal static partial class InuitOutfitGeom
    {
        internal const float FtX0 = -7.5f, FtX1 = -4.3f, FtZ = -4.45f, FtD = 0.6f, FtH = 0.86f;       // the gutting table
        internal const float RodX0 = -7.68f, RodX1 = -5.90f, RodY = 2.27f, RodZ = -4.42f;
        internal const float TubX = -3.56f, TubZ = -3.86f, TubR = 0.33f, TubH = 0.40f;
        internal const float PotX = -8.49f, PotZ = -2.76f;                                              // the crab pot, turned 90
        internal const float TrayMidZ = -1.165f, TrayIce = 1.08f, CrabMidX = -6.6f, FishMidX = -4.2f;   // = the trays in TradeHouse.MarketProps.cs
        internal const float TrayTilt = 20f, CrabFit = 1.0f;                                             // the crabs' size = [MarketHall] KingCrabScale x this

        internal struct Crab { internal float x, y, z, yaw, tilt, size; internal Crab(float x, float y, float z, float yaw, float tilt, float size) { this.x = x; this.y = y; this.z = z; this.yaw = yaw; this.tilt = tilt; this.size = size; } }

        // over the ice, from the tray's middle; tilt = nose down. One sits on two others; the rest lie on the ice (one over the edge looked floating)
        internal static readonly Crab[] Crabs =
        {
            new Crab(-0.70f, 0f, -0.03f, -104f, 0f, 0.96f), new Crab(-0.38f, 0f, 0.05f, -58f, 0f, 0.82f), new Crab(-0.05f, 0f, -0.05f, -125f, 0f, 1.04f),
            new Crab(0.27f, 0f, 0.04f, -80f, 0f, 0.88f), new Crab(0.68f, 0f, -0.05f, -48f, 0f, 0.98f),
            new Crab(-0.21f, 0.095f, 0.01f, -96f, 12f, 0.80f), new Crab(0.47f, 0f, 0.12f, -92f, 0f, 0.80f)
        };

        internal static List<Board> FishBoards()
        {
            var b = new List<Board>();
            float tx = (FtX0 + FtX1) * 0.5f, tl = FtX1 - FtX0;
            b.Add(new Board(tx, FtH - 0.04f, FtZ, tl, 0.08f, FtD));
            foreach (float lx in new[] { -tl * 0.5f + 0.12f, 0f, tl * 0.5f - 0.12f })
                foreach (int s in new[] { -1, 1 })
                    b.Add(new Board(tx + lx, (FtH - 0.08f) * 0.5f, FtZ + s * (FtD * 0.5f - 0.08f), 0.1f, FtH - 0.08f, 0.1f));
            b.Add(new Board(tx, 0.22f, FtZ, tl - 0.2f, 0.04f, FtD - 0.1f));
            b.Add(new Board(tx, FtH + 0.03f, FtZ - FtD * 0.5f + 0.02f, tl, 0.06f, 0.04f));
            // an empty box on the low shelf
            const float X = -6.72f, L = 0.62f, D = 0.36f, T = 0.02f;
            b.Add(new Board(X, 0.255f, FtZ, L, 0.025f, D));
            foreach (int s in new[] { -1, 1 })
                foreach (float y in new[] { 0.32f, 0.44f })
                {
                    b.Add(new Board(X, y, FtZ + s * (D * 0.5f - T * 0.5f), L, 0.10f, T));
                    b.Add(new Board(X + s * (L * 0.5f - T * 0.5f), y, FtZ, T, 0.10f, D - 2f * T));
                }
            // the rod of the hanging fish on two wall brackets
            b.Add(new Board((RodX0 + RodX1) * 0.5f, RodY, RodZ, RodX1 - RodX0, 0.045f, 0.045f));
            foreach (float x in new[] { RodX0 + 0.10f, RodX1 - 0.06f })
            {
                b.Add(new Board(x, RodY - 0.045f, WallZ + 0.22f, 0.05f, 0.05f, 0.44f));
                b.Add(new Board(x, RodY - 0.12f, WallZ + 0.02f, 0.07f, 0.26f, 0.04f));
            }
            return b;
        }

        // the game's own props; on "sale" = the real fish on the ice
        internal static List<StallProp> FishStallProps()
        {
            const string North = "north fish (m)", Trout = "trout (m)", Salmon = "salmon (e)";
            float ice = TrayIce - 0.03f, z = TrayMidZ;                    // the fish is rounder than its box, so it sinks in a little
            return new List<StallProp>
            {
                // three kinds, three deep, each a little askew
                new StallProp(North, -5.000f, ice, z - 0.175f, -7f, "sale", Pose.Tray), new StallProp(North, -4.985f, ice, z + 0.000f, 4f, "sale", Pose.Tray), new StallProp(North, -5.010f, ice, z + 0.165f, -4f, "sale", Pose.Tray),
                new StallProp(Salmon, -4.300f, ice, z - 0.165f, 3f, "sale", Pose.Tray), new StallProp(Salmon, -4.320f, ice, z + 0.005f, -3f, "sale", Pose.Tray), new StallProp(Salmon, -4.295f, ice, z + 0.170f, 1f, "sale", Pose.Tray),
                new StallProp(Trout, -3.515f, ice, z - 0.170f, -4f, "sale", Pose.Tray), new StallProp(Trout, -3.500f, ice, z + 0.000f, 2f, "sale", Pose.Tray), new StallProp(Trout, -3.520f, ice, z + 0.175f, 6f, "sale", Pose.Tray),

                // the salting corner: two closed barrels, fish on the salt of the open tub
                new StallProp("salt barrel", -3.36f, 0f, -4.53f, 0f, ""), new StallProp("salt barrel", -3.83f, 0f, -4.55f, 90f, ""),
                new StallProp(North, TubX - 0.02f, TubH - 0.075f, TubZ - 0.09f, 12f, "tub", Pose.Flat), new StallProp(North, TubX + 0.03f, TubH - 0.045f, TubZ + 0.07f, 196f, "tub", Pose.Flat),

                // the gutting table
                new StallProp("slicing knife m", -4.76f, FtH + 0.025f, -4.30f, 5f, "table", Pose.Flat),
                new StallProp("bucket", -5.05f, 0.24f, -4.45f, 90f, "table"),

                // on the rod, by the tail: two close together, an empty hook, then three
                new StallProp(Trout, -6.06f, RodY - 0.13f, RodZ, 66f, "hang", Pose.Tail), new StallProp(North, -6.29f, RodY - 0.20f, RodZ, 60f, "hang", Pose.Tail),
                new StallProp(Salmon, -6.74f, RodY - 0.10f, RodZ, 104f, "hang", Pose.Tail), new StallProp(North, -7.03f, RodY - 0.24f, RodZ, 72f, "hang", Pose.Tail),
                new StallProp(Trout, -7.29f, RodY - 0.15f, RodZ, 112f, "hang", Pose.Tail),

                // the outer corner: salmon, on it the eel pushed askew, on that the basket of fish
                new StallProp("crate salmon (e)", -8.245f, 0f, -4.125f, 90f, ""), new StallProp("crate eel (e)", -8.22f, 0.71f, -4.06f, 97f, "crate"),
                new StallProp("basket a", -8.24f, 1.173f, -4.14f, -6f, "crate")
            };
        }

        // the broken ice of both trays (its own shiny material)
        internal static List<OTri> BuildFishIce()
        {
            _out = new List<OTri>(); _t = new List<OTri>(); _seed = 63; _part = OPart.Coat;
            foreach (float mid in new[] { CrabMidX, FishMidX })
            {
                for (int i = 0; i < 15; i++)
                    for (int j = 0; j < 6; j++)
                    {
                        float s = 0.030f + 0.030f * Rnd();
                        Chunk(new O3(mid - 0.94f + i * 0.134f + (Rnd() - 0.5f) * 0.09f, TrayIce - 0.012f + 0.022f * Rnd(), TrayMidZ - 0.245f + j * 0.098f + (Rnd() - 0.5f) * 0.05f), s);
                    }
                // a few bits have slid off onto the counter
                foreach (float x in mid < -5f ? new[] { -0.62f, 0.18f, 0.23f, 0.88f } : new[] { -0.81f, -0.33f, -0.27f, 0.52f }) Chunk(new O3(mid + x, 1.008f, TrayMidZ + 0.36f), 0.016f + 0.008f * Rnd());
            }
            List<OTri> r = _out; _t = null; _out = null;
            return r;
        }

        private static void Chunk(O3 at, float s)
        {
            float sx = s * (0.7f + 0.6f * Rnd()), sy = s * (0.4f + 0.4f * Rnd()), sz = s * (0.7f + 0.6f * Rnd()), top = 0.55f + 0.35f * Rnd();
            var rings = new List<Ring>();
            foreach (float q in new[] { -1f, 1f })
            {
                float k = q > 0f ? top : 1f;
                Ring g = Make(new O3(0f, q * sy, 0f), X, Z, sx * k, sz * k, sz * k, 5, None);
                for (int i = 0; i < 5; i++) g.p[i] += new O3((Rnd() - 0.5f) * sx * 0.5f, (Rnd() - 0.5f) * sy * 0.6f, (Rnd() - 0.5f) * sz * 0.5f);
                rings.Add(g);
            }
            int c = Rnd() < 0.5f ? IceA : IceB;
            Loft(rings, (k, i) => c, true, true);
            float yaw = 360f * Rnd(), tip = (Rnd() - 0.5f) * 50f;
            Drop(p => TurnY(TurnZ(p, tip), yaw) + at);
        }

        internal static List<OTri> BuildFishStall()
        {
            _out = new List<OTri>(); _t = new List<OTri>(); _seed = 29; _part = OPart.Coat;
            Tub();

            // ---- the gutting table, from the partition's end
            Block(new O3(-4.72f, FtH + 0.0125f, -4.45f), new O3(0.72f, 0.025f, 0.40f), Split);                       // the cutting board
            CutFish(); Drop(p => TurnY(p, 183f) + new O3(-4.70f, FtH + 0.025f, -4.52f));
            Fillet(0.40f); Drop(p => TurnY(p, 172f) + new O3(-5.36f, FtH, -4.50f));
            Fillet(0.38f); Drop(p => TurnY(TurnX(p, 3f), 188f) + new O3(-5.38f, FtH + 0.028f, -4.47f));
            Fillet(0.36f); Drop(p => TurnY(p, 150f) + new O3(-5.33f, FtH, -4.28f));
            Rag(new O3(-5.78f, FtH, -4.33f));
            Balance(); Drop(p => TurnY(p, -9f) + new O3(-6.22f, FtH, -4.42f));
            Bowl(); Drop(p => p + new O3(-6.92f, FtH, -4.43f));

            // ---- the cords of the hanging fish, an empty hook, the stockfish
            foreach (StallProp p in FishStallProps())
            {
                if (p.pose != Pose.Tail) continue;
                // the thin part before the tail: how far under the top, and off the box's middle
                bool north = p.key[0] == 'n', trout = p.key[0] == 't';
                float down = north ? 0.10f : trout ? 0.13f : 0.155f, off = north ? -0.022f : trout ? 0.011f : -0.004f;
                O3 root = TurnY(new O3(0f, 0f, off), p.yaw) + new O3(p.at.x, p.at.y - down, p.at.z);
                Ring g = Make(new O3(0f, 0f, 0f), X, Z, 0.022f, 0.046f, 0.046f, 10, None);
                var loop = new List<O3>(g.p); loop.Add(g.p[0]);
                foreach (float dy in new[] { 0f, 0.011f }) Thong(loop.ConvertAll(q => TurnY(q + new O3(0f, dy, 0f), p.yaw) + root), 0.006f, Rope, None);
                O3 side = TurnY(new O3(0.020f, 0f, 0f), p.yaw);
                Thong(new List<O3> { root + side, new O3(root.x + side.x, p.at.y + 0.005f, root.z + side.z), new O3(p.at.x, RodY - 0.02f, RodZ) }, 0.006f, Rope, None);
                RodLoop(p.at.x);
            }
            RodLoop(-6.51f);
            Thong(new List<O3> { new O3(-6.51f, RodY - 0.02f, RodZ), new O3(-6.51f, RodY - 0.10f, RodZ), new O3(-6.51f, RodY - 0.135f, RodZ + 0.018f), new O3(-6.51f, RodY - 0.125f, RodZ + 0.040f), new O3(-6.51f, RodY - 0.10f, RodZ + 0.045f) }, 0.006f, Dark, None);
            Drop(p => p);
            Stockfish(new O3(-7.53f, RodY - 0.10f, RodZ));

            List<OTri> r = _out; _t = null; _out = null;
            return r;
        }

        private static void RodLoop(float x)
        {
            Ring g = Make(new O3(x, RodY, RodZ), Y, Z, 0.034f, 0.034f, 0.034f, 8, None);
            var l = new List<O3>(g.p); l.Add(g.p[0]);
            Thong(l, 0.006f, Rope, None);
        }

        private static void Block(O3 at, O3 size, int color)
        {
            O3 h = size * 0.5f;
            Func<float, Ring> r = s => new Ring { mid = at + new O3(s * h.x, 0f, 0f), w = None, p = new[] { at + new O3(s * h.x, -h.y, -h.z), at + new O3(s * h.x, -h.y, h.z), at + new O3(s * h.x, h.y, h.z), at + new O3(s * h.x, h.y, -h.z) } };
            Loft(new List<Ring> { r(-1f), r(1f) }, (k, i) => color, true, true);
            Drop(p => p);
        }

        // an open tub of staves, full of salt, with a wooden scoop stuck in it
        private static void Tub()
        {
            const int N = 18;
            Func<float, float, Ring> at = (y, r) => Make(new O3(0f, y, 0f), X, Z, r, r, r, N, None);
            float r0 = TubR * 0.90f;
            Loft(new List<Ring> { at(0f, r0), at(0.07f, TubR * 0.92f), at(0.10f, TubR * 0.93f), at(0.29f, TubR * 0.975f), at(0.32f, TubR * 0.98f), at(TubH, TubR) }, (k, i) => k == 1 || k == 3 ? Bark : i % 2 == 0 ? Wood : Hide, true, false);
            Ring o = at(TubH, TubR), inn = at(TubH, TubR - 0.025f), low = at(TubH - 0.10f, TubR - 0.03f);
            for (int i = 0; i < N; i++)      // the rim
            {
                int j = (i + 1) % N; O3 under = new O3(0f, 0f, 0f);
                Tri(o.p[i], o.p[j], inn.p[j], None, None, None, under, Split, i & 3); Tri(o.p[i], inn.p[j], inn.p[i], None, None, None, under, Split, i & 3);
            }
            Loft(new List<Ring> { inn, low }, (k, i) => Wood, false, false, true);
            Ring edge = at(TubH - 0.075f, TubR - 0.026f), hill = at(TubH - 0.055f, 0.17f);
            for (int i = 0; i < N; i++) hill.p[i] += new O3(0f, 0.022f * (Rnd() - 0.5f), 0f);
            hill.mid = new O3(0.02f, TubH - 0.045f, 0f);
            Loft(new List<Ring> { edge, hill }, (k, i) => Salt, false, false);
            Cap(hill, new O3(0f, 0f, 0f), Salt);
            Drop(p => p + new O3(TubX, 0f, TubZ));
            // the scoop
            Loft(new List<Ring> { Make(new O3(0f, 0f, 0f), X, Z, 0.045f, 0.010f, 0.010f, 6, None), Make(new O3(0f, 0.14f, 0f), X, Z, 0.050f, 0.010f, 0.010f, 6, None), Make(new O3(0f, 0.17f, 0f), X, Z, 0.013f, 0.011f, 0.011f, 6, None), Make(new O3(0f, 0.40f, 0f), X, Z, 0.012f, 0.012f, 0.012f, 6, None) }, (k, i) => Split, true, true);
            Drop(p => TurnY(TurnZ(p, 24f), 50f) + new O3(TubX - 0.13f, TubH - 0.10f, TubZ + 0.19f));
        }

        // half height (across) and half thickness of a salmon at u = 0 (nose) .. 1 (tail root)
        private static Ring Slice(float x, float u, float fat)
        {
            float[] w = { 0.012f, 0.042f, 0.062f, 0.070f, 0.066f, 0.052f, 0.034f, 0.022f };
            float q = Math.Max(0f, Math.Min(0.999f, u)) * (w.Length - 1); int k = (int)q;
            float r = (w[k] + (w[k + 1] - w[k]) * (q - k)) * fat;
            return Make(new O3(x, r * 0.62f, 0f), Z, Y, r, r * 0.62f, r * 0.62f, 10, None);
        }

        // back dark, belly pale (the fish lies on its side, its back at +z)
        private static int Skin(int i) { return i <= 1 || i >= 8 ? SkinDark : SkinPale; }

        // a salmon on its side half cut into steaks: the front part whole, three steaks fallen over, the tail part
        private static void CutFish()
        {
            Func<float, float> xu = u => -0.31f + 0.50f * u;
            var front = new List<Ring>();
            foreach (float u in new[] { 0f, 0.05f, 0.14f, 0.26f, 0.38f, 0.46f }) front.Add(Slice(xu(u), u, 1f));
            Loft(front, (k, i) => k < 2 ? SkinDark : Skin(i), true, false);
            Cap(front[5], front[4].mid, Flesh);
            Drop3(p => p);
            for (int s = 0; s < 3; s++)
            {
                float u = 0.52f + 0.07f * s, x = -0.03f + 0.065f * s, tip = 34f + 9f * s;
                Ring a = Slice(0f, u, 1f), b = Slice(0.026f, u + 0.04f, 1f);
                Loft(new List<Ring> { a, b }, (k, i) => Skin(i), false, false);
                Cap(a, b.mid, Flesh); Cap(b, a.mid, Flesh);
                Drop3(p => TurnZ(p, tip) + new O3(x, 0f, 0f));
            }
            var tail = new List<Ring>();
            foreach (float u in new[] { 0.76f, 0.86f, 0.95f, 1f }) tail.Add(Slice(0.17f + 0.40f * (u - 0.76f), u, 1f));
            float yf = tail[3].mid.y, xf = tail[3].mid.x;
            tail.Add(new Ring { mid = new O3(xf + 0.075f, yf, 0f), w = None, p = Make(new O3(xf + 0.075f, yf, 0f), Z, Y, 0.072f, 0.003f, 0.003f, 10, None).p });
            Loft(tail, (k, i) => k == 3 ? SkinDark : Skin(i), false, true);
            Cap(tail[0], tail[1].mid, Flesh);
            Drop3(p => p);
            _t.AddRange(_held); _held.Clear();
        }

        // pieces of one thing, each moved on its own, kept for the thing's own Drop
        private static readonly List<OTri> _held = new List<OTri>();
        private static void Drop3(Func<O3, O3> f) { foreach (OTri t in _t) _held.Add(Moved(t, f, null)); _t.Clear(); }

        // a side of salmon, the flesh up
        private static void Fillet(float len)
        {
            float[] w = { 0.030f, 0.062f, 0.072f, 0.068f, 0.054f, 0.034f, 0.014f };
            var r = new List<Ring>();
            for (int k = 0; k < w.Length; k++)
            {
                float x = (k / (float)(w.Length - 1) - 0.5f) * len, h = 0.010f + w[k] * 0.22f;
                O3 m = new O3(x, h * 0.45f, 0f);
                r.Add(new Ring { mid = m, w = None, p = new[] { new O3(x, 0f, -w[k]), new O3(x, h * 0.6f, -w[k]), new O3(x, h, -w[k] * 0.45f), new O3(x, h * 1.02f, w[k] * 0.1f), new O3(x, h * 0.9f, w[k] * 0.6f), new O3(x, h * 0.3f, w[k]), new O3(x, 0f, w[k] * 0.95f) } });
            }
            Loft(r, (k, i) => i == 2 ? FleshPale : i >= 1 && i <= 4 ? Flesh : SkinPale, true, true);
        }

        private static void Rag(O3 at)
        {
            const int N = 11;
            var r = new List<Ring>();
            float[] rad = { 0.115f, 0.10f, 0.065f, 0.028f }, hgt = { 0.002f, 0.022f, 0.040f, 0.046f };
            for (int k = 0; k < 4; k++)
            {
                Ring g = Make(new O3(0f, hgt[k], 0f), X, Z, rad[k], rad[k] * 0.75f, rad[k] * 0.75f, N, None);
                for (int i = 0; i < N; i++) { float q = 0.72f + 0.5f * Rnd(); g.p[i] = new O3(g.p[i].x * q, k == 0 ? 0.002f : g.p[i].y * (0.6f + 0.8f * Rnd()), g.p[i].z * q); }
                r.Add(g);
            }
            Loft(r, (k, i) => Cream, false, true);
            Drop(p => TurnY(p, 25f) + at);
        }

        private static void Bowl()
        {
            Func<float, float, Ring> at = (y, r) => Make(new O3(0f, y, 0f), X, Z, r, r, r, 16, None);
            Ring rim = at(0.085f, 0.165f);
            Loft(new List<Ring> { at(0f, 0.085f), at(0.035f, 0.13f), rim }, (k, i) => Wood, true, false);
            Loft(new List<Ring> { rim, at(0.082f, 0.152f), at(0.035f, 0.115f) }, (k, i) => k == 0 ? Split : Wood, false, false, true);
            Ring water = at(0.035f, 0.115f);
            Cap(water, new O3(0f, 0f, 0f), SkinDark);
        }

        // a merchant's balance: board, post, a beam a little out of level, two pans on cords; weights left, a piece of fish right
        private static void Balance()
        {
            const float Arm = 0.20f, Top = 0.43f, Dip = 5f;
            Func<float, float, float, Ring> post = (y, rad, z) => Make(new O3(0f, y, z), X, Z, rad, rad, rad, 8, None);
            Func<float, Ring> foot = y => new Ring { mid = new O3(0f, y, 0f), w = None, p = new[] { new O3(-0.12f, y, -0.075f), new O3(0.12f, y, -0.075f), new O3(0.12f, y, 0.075f), new O3(-0.12f, y, 0.075f) } };
            Loft(new List<Ring> { foot(0f), foot(0.028f) }, (k, i) => Wood, true, true);
            Loft(new List<Ring> { post(0.028f, 0.024f, 0f), post(0.05f, 0.012f, 0f), post(Top - 0.02f, 0.010f, 0f), post(Top + 0.01f, 0.018f, 0f), post(Top + 0.035f, 0.006f, 0f) }, (k, i) => Brass, true, true);
            O3 l = TurnZ(new O3(-Arm, 0f, 0f), Dip) + new O3(0f, Top, 0.022f), r = TurnZ(new O3(Arm, 0f, 0f), Dip) + new O3(0f, Top, 0.022f);
            Thong(new List<O3> { l, (l + r) * 0.5f + new O3(0f, 0.012f, 0f), r }, 0.008f, Brass, None);
            foreach (O3 end in new[] { l, r })
            {
                float y = end.y - 0.27f;
                Func<float, float, Ring> pan = (dy, pr) => Make(new O3(end.x, y + dy, end.z), X, Z, pr, pr, pr, 14, None);
                Ring lip = pan(0.018f, 0.088f);
                Loft(new List<Ring> { pan(0f, 0.045f), pan(0.006f, 0.070f), lip }, (k, i) => Brass, true, false);
                Loft(new List<Ring> { lip, pan(0.009f, 0.070f) }, (k, i) => Brass, false, false, true);
                Cap(pan(0.009f, 0.070f), new O3(end.x, y - 1f, end.z), Brass);
                for (int i = 0; i < 3; i++)
                {
                    double a = Math.PI * 2.0 * i / 3.0 + 0.5;
                    Thong(new List<O3> { end, new O3(end.x + 0.085f * (float)Math.Cos(a), y + 0.019f, end.z + 0.085f * (float)Math.Sin(a)) }, 0.0028f, Dark, None);
                }
            }
            float[,] ws = { { -0.022f, -0.018f, 0.021f, 0.050f }, { 0.026f, 0.010f, 0.015f, 0.034f } };
            for (int i = 0; i < 2; i++)
            {
                O3 m = new O3(l.x + ws[i, 0], l.y - 0.261f, l.z + ws[i, 1]); float rr = ws[i, 2], h = ws[i, 3];
                Loft(new List<Ring> { Make(m, X, Z, rr, rr, rr, 10, None), Make(m + new O3(0f, h, 0f), X, Z, rr, rr, rr, 10, None), Make(m + new O3(0f, h + 0.012f, 0f), X, Z, rr * 0.4f, rr * 0.4f, rr * 0.4f, 10, None) }, (k, q) => Tin, true, true);
            }
            // a cut of fish in the other pan
            O3 c = new O3(r.x, r.y - 0.261f + 0.016f, r.z);
            Loft(new List<Ring> { Make(c - X * 0.045f, Z, Y, 0.038f, 0.016f, 0.016f, 8, None), Make(c + X * 0.045f, Z, Y, 0.032f, 0.016f, 0.016f, 8, None) }, (k, i) => i < 4 ? Flesh : SkinPale, true, true);
        }

        // split dried fish tied together by the tails, fanned out below
        private static void Stockfish(O3 at)
        {
            for (int n = 0; n < 6; n++)
            {
                double a = Math.PI * 2.0 * n / 6.0 + 0.3; float len = 0.46f + 0.10f * Rnd(), curl = 0.02f + 0.03f * Rnd();
                float[] w = { 0.020f, 0.016f, 0.036f, 0.052f, 0.054f, 0.042f, 0.022f };
                var r = new List<Ring>();
                for (int k = 0; k < w.Length; k++)
                {
                    float q = k / (float)(w.Length - 1);
                    r.Add(Make(new O3(0f, 0.05f - q * len, 0.014f + 0.055f * q + curl * (float)Math.Sin(q * 5.0)), X, Z, w[k], 0.006f, 0.006f, 6, None));
                }
                int c = n % 3 == 0 ? Rope : Dried;
                Loft(r, (k, i) => c, true, true);
                float yaw = (float)(a * 180.0 / Math.PI);
                Drop(p => TurnY(p, yaw) + at);
            }
            foreach (float y in new[] { -0.012f, 0f, 0.012f })
            {
                Ring g = Make(new O3(0f, y, 0f), X, Z, 0.036f, 0.036f, 0.036f, 10, None);
                var l = new List<O3>(g.p); l.Add(g.p[0]);
                Thong(l, 0.007f, Rope, None);
            }
            Thong(new List<O3> { new O3(0f, 0f, 0f), new O3(0f, RodY - at.y - 0.02f, 0f) }, 0.007f, Rope, None);
            Drop(p => p + at);
            RodLoop(at.x);
            Drop(p => p);
        }
    }
}
