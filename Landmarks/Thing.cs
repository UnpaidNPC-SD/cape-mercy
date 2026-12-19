using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Easter egg "The Thing": a spider-like head frozen in a chopped block of ice, lying beside the pit it was cut from,
    // with digging tools and a lantern left behind and a looping sound. Own design; nothing moves. Notes: docs/thing.md.
    // Site frame: origin = pit centre on the ice top, +x = the side where the block lies (turned by Bearing).
    internal static class Thing
    {
        private static ConfigEntry<bool> _enabled;
        private static ConfigEntry<float> _x, _z, _bearing, _range, _volume, _iceAlpha;
        private static AudioSource _src;

        // the pit (inner hole, rim, outer slope foot: half sizes along x / z) and the block
        private const float PitHX = 0.8f, PitHZ = 0.6f, RimW = 0.25f, RimH = 0.22f, SlopeW = 0.25f;
        private const float BlockHX = 0.6f, BlockHZ = 0.4f, BlockH = 0.9f;
        private static readonly Vector3 BlockAt = new Vector3(2.3f, 0f, 0.2f);
        private const float BlockYaw = 8f;
        private const float IceTileM = 2.5f;   // the ice picture repeats every this many metres here (small objects)

        internal static void BindConfig(ConfigFile cfg)
        {
            _enabled = cfg.Bind("Thing", "Enabled", true, "Build 'The Thing' easter egg (frozen creature in an ice block).");
            _x = cfg.Bind("Thing", "X", 700f, "Island-local position of the pit centre (F9 report).");
            _z = cfg.Bind("Thing", "Z", 700f, "Island-local position of the pit centre (F9 report).");
            _bearing = cfg.Bind("Thing", "Bearing", 0f, "Turn of the whole site (0 = the block lies east of the pit).");
            _range = cfg.Bind("Thing", "SoundRange", 60f, "The loop is silent beyond this many metres (full volume within 6 m).");
            _volume = cfg.Bind("Thing", "SoundVolume", 0.8f, "Loop volume (0..1).");
            _iceAlpha = cfg.Bind("Thing", "IceAlpha", 0.97f, "Opacity of the ice block (0 = clear, 1 = solid).");
        }

        // after the ice is built: everything stands on the ice top (layer-14 raycast)
        internal static string Build(Transform island)
        {
            if (_enabled == null || !_enabled.Value) return "the Thing: switched off";
            float ice = IceTop(island, _x.Value, _z.Value);

            var site = new GameObject("Cape Mercy thing site");
            site.transform.SetParent(island, false);
            site.transform.localPosition = new Vector3(_x.Value, ice, _z.Value);
            site.transform.localRotation = Quaternion.Euler(0f, _bearing.Value, 0f);
            Transform t = site.transform;

            int pitTris = Pit(t);
            Transform block = Block(t);
            int creatureTris = Creature(block);
            string props = Props(t);
            SnowGlobeSpots.Set("thing", t, new Vector3(2.0f, 0f, -0.85f), 180f);   // in front of the block, by the lantern

            _src = CapeMercySfx.EasterEggLoop(block, new Vector3(0f, BlockH * 0.5f, 0f), "The_thing_sfx.ogg", 6f, Mathf.Max(20f, _range.Value));

            return string.Format("the Thing: at x {0:F1}, z {1:F1}, ice top {2:F2} m, bearing {3:F0}; pit {4} tris, ice block {5:F1} x {6:F1} x {7:F1} m (alpha {8:F2}), creature {9} tris; {10}; sound: loading",
                _x.Value, _z.Value, ice, _bearing.Value, pitTris, BlockHX * 2f, BlockHZ * 2f, BlockH, _iceAlpha.Value, creatureTris, props);
        }

        internal static void Tick()
        {
            if (_src != null) CapeMercySfx.PlayNear(_src, Mathf.Max(20f, _range.Value), _volume.Value);
        }

        // ------------------------------------------------------------ the pit: a rim of chopped ice round a dark floor
        // The ice sheet is not cut: the hole is a raised rim (inner walls down to a dark floor just over the ice top).
        private static int Pit(Transform site)
        {
            var mb = new MeshBuilder(3);   // 0 rim/slope, 1 inner walls, 2 floor
            var rnd = new System.Random(11);
            float ix = PitHX, iz = PitHZ, ox = PitHX + RimW, oz = PitHZ + RimW, fx = ox + SlopeW, fz = oz + SlopeW;
            Vector3[] inBot = Rect(ix, iz, 0.012f), inTop = Rect(ix, iz, RimH), outTop = Rect(ox, oz, RimH), foot = Rect(fx, fz, -0.03f);
            for (int i = 0; i < 4; i++)
            {
                inTop[i] += Jit(rnd, 0.03f, 0.03f); outTop[i] += Jit(rnd, 0.06f, 0.04f); foot[i] += Jit(rnd, 0.08f, 0f);
            }
            Vector3 below = new Vector3(0f, -5f, 0f);
            mb.Face(2, below, inBot[0], inBot[1], inBot[2], inBot[3]);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Vector3 mid = (inBot[i] + inBot[j]) * 0.5f;
                mb.Face(1, new Vector3(mid.x * 3f, RimH * 0.5f, mid.z * 3f), inBot[i], inBot[j], inTop[j], inTop[i]);
                mb.Face(0, below, inTop[i], inTop[j], outTop[j], outTop[i]);
                mb.Face(0, below, outTop[i], outTop[j], foot[j], foot[i]);
            }
            var go = new GameObject("thing pit");
            go.transform.SetParent(site, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.Make("thing pit");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[]
            {
                Ice("thing pit rim", new Color(1f, 1f, 1f), 0.45f),
                Ice("thing pit wall", new Color(0.68f, 0.76f, 0.84f), 0.6f),
                Ice("thing pit floor", new Color(0.24f, 0.32f, 0.40f), 0.5f),
            };
            return mb.Tris;
        }

        // ------------------------------------------------------------ the ice block: a chopped, slightly uneven box
        private static Transform Block(Transform site)
        {
            var rnd = new System.Random(23);
            Vector3[] c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float x = (i & 1) == 0 ? -BlockHX : BlockHX, y = (i & 2) == 0 ? -0.05f : BlockH, z = (i & 4) == 0 ? -BlockHZ : BlockHZ;
                c[i] = new Vector3(x, y, z) + Jit(rnd, 0.05f, y > 0f ? 0.06f : 0f);
            }
            var mb = new MeshBuilder(1);
            Vector3 mid = new Vector3(0f, BlockH * 0.5f, 0f);
            int[][] faces = { new[] { 0, 1, 3, 2 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 3, 7, 6 }, new[] { 0, 2, 6, 4 }, new[] { 1, 3, 7, 5 } };
            foreach (int[] f in faces) mb.Face(0, mid, c[f[0]], c[f[1]], c[f[2]], c[f[3]]);

            var go = new GameObject("thing ice block");
            go.transform.SetParent(site, false);
            go.transform.localPosition = BlockAt;
            go.transform.localRotation = Quaternion.Euler(0f, BlockYaw, 0f);
            go.layer = 14;
            go.AddComponent<MeshFilter>().sharedMesh = mb.Make("thing ice block");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = IceMaterial(Mathf.Clamp01(_iceAlpha.Value));
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = go.AddComponent<BoxCollider>();
            col.center = mid; col.size = new Vector3(BlockHX * 2f, BlockH, BlockHZ * 2f);
            return go.transform;
        }

        // our own bare ice (the material of the floe sides and the ice edge), tinted; plain colour if it is not there
        private static Material Ice(string name, Color tint, float gloss)
        {
            Material src = IslandIce.WallMaterial;
            if (src == null) return Lighthouse.Plain(name, tint * new Color(0.62f, 0.78f, 0.86f, 1f), 0f, gloss);
            var m = new Material(src) { name = "cape mercy " + name, color = tint };
            m.SetFloat("_Glossiness", gloss);
            return m;
        }

        // the block: the same ice, just barely see-through (the light is mixed linearly: even 5% shows a lot) (Standard "Transparent", the lighthouse glass recipe)
        private static Material IceMaterial(float alpha)
        {
            var m = Ice("thing ice", new Color(1.7f, 1.8f, 1.9f, alpha), 0.3f);   // brighter = milky, hides what is inside
            Texture2D pic = m.mainTexture as Texture2D;
            if (pic != null) m.mainTexture = Opaque(pic);   // the ice picture's alpha is 0 (terrain smoothness)
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_ALPHABLEND_ON");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            return m;
        }

        private static Texture2D Opaque(Texture2D src)
        {
            Color32[] px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++) px[i].a = 255;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true) { name = src.name + " (block)", wrapMode = TextureWrapMode.Repeat };
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        // ------------------------------------------------------------ the creature (block frame)
        // A lumpy head (~23 cm), six jointed legs (~60 cm span) folded round it, two eye stalks. One leg reaches out
        // through the block's +x side, its tip ~20 cm outside the ice.
        private static int Creature(Transform block)
        {
            var mb = new MeshBuilder(3);   // 0 flesh, 1 legs, 2 eyes
            Vector3 hc = new Vector3(0.1f, 0.38f, 0.02f);
            Quaternion tilt = Quaternion.Euler(9f, 20f, -7f);
            Func<Vector3, Vector3> P = v => hc + tilt * v;

            mb.Blob(0, hc, tilt, new Vector3(0.12f, 0.10f, 0.115f), 0.22f, 5);
            mb.Blob(0, P(new Vector3(-0.07f, -0.05f, 0.05f)), tilt, new Vector3(0.06f, 0.05f, 0.06f), 0.3f, 9);    // swollen lump

            // folded legs: yaw round the head, (out, up) per joint
            float[] yaws = { 25f, 150f, 205f, 265f, 320f };
            for (int i = 0; i < yaws.Length; i++)
            {
                Quaternion y = Quaternion.Euler(0f, yaws[i] + (i % 2 == 0 ? 6f : -4f), 0f);
                float k = 1f + (i % 3) * 0.06f;
                var pts = new[] { new Vector3(0.08f, 0f, 0f), new Vector3(0.17f * k, 0.12f, 0f), new Vector3(0.27f * k, 0.05f, 0.02f), new Vector3(0.31f * k, -0.12f, 0.04f) };
                for (int j = 0; j < pts.Length; j++) pts[j] = P(y * pts[j]);
                mb.Tube(1, pts, new[] { 0.013f, 0.011f, 0.008f, 0.003f }, 6);
            }
            // the leg that reaches out of the ice: straight towards +x in the block frame (no tilt), tip beyond the side
            mb.Tube(1, new[] { hc + new Vector3(0.07f, 0f, 0f), hc + new Vector3(0.22f, 0.09f, 0.01f), hc + new Vector3(0.45f, 0.06f, -0.02f), hc + new Vector3(0.72f, 0.0f, 0.01f) },
                new[] { 0.013f, 0.011f, 0.008f, 0.003f }, 6);

            // eye stalks with small dark eyes
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = P(new Vector3(0.035f * s, 0.08f, 0.05f)), b = P(new Vector3(0.05f * s, 0.15f, 0.08f)), e = P(new Vector3(0.07f * s, 0.2f, 0.11f));
                mb.Tube(0, new[] { a, b, e }, new[] { 0.009f, 0.006f, 0.005f }, 5);
                mb.Blob(2, e, tilt, new Vector3(0.016f, 0.016f, 0.016f), 0f, 0);
            }

            var go = new GameObject("thing creature");
            go.transform.SetParent(block, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.Make("thing creature");
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // its shadow would give the shape away
            mr.sharedMaterials = new[]
            {
                Lighthouse.Plain("thing flesh", new Color(0.045f, 0.022f, 0.022f), 0f, 0.15f),
                Lighthouse.Plain("thing legs", new Color(0.035f, 0.018f, 0.018f), 0f, 0.15f),
                Lighthouse.Plain("thing eyes", new Color(0.03f, 0.03f, 0.025f), 0f, 0.15f),
            };
            return mb.Tris;
        }

        // ------------------------------------------------------------ tools and lantern left behind (site frame)
        private static string Props(Transform site)
        {
            int tools = 0;
            // a pickaxe struck into the ice west of the pit
            {
                Vector3 p = new Vector3(-1.9f, 0f, 0.9f), dir = new Vector3(-1f, 0f, 0.3f).normalized;
                Vector3 handle = (dir * 0.87f + Vector3.up * 0.5f).normalized;
                Vector3 point = Vector3.ProjectOnPlane(Vector3.down, handle).normalized;
                Quaternion rot = Quaternion.LookRotation(Vector3.Cross(point, handle), handle);
                TradeHouse.PlaceTool(site, "thing pickaxe", ToolModels.Pickaxe(), p + Vector3.down * 0.06f - rot * new Vector3(0.285f, 0.122f, 0f), rot);
                tools++;
            }
            // a shovel planted south of the pit
            TradeHouse.PlaceTool(site, "thing shovel", ToolModels.Shovel(), new Vector3(0.4f, -0.14f, -1.8f),
                Quaternion.LookRotation(new Vector3(0.2f, 0f, -1f)) * Quaternion.Euler(18f, 0f, 0f));
            tools++;
            // a shovel dropped north of the pit
            {
                Quaternion rot = Quaternion.LookRotation(new Vector3(1f, 0f, 0.2f)) * Quaternion.Euler(-90f, 0f, 0f);
                TradeHouse.PlaceTool(site, "thing shovel", ToolModels.Shovel(), new Vector3(-0.6f, 0.035f, 1.75f) - rot * new Vector3(0f, (float)ToolModels.ShovelLen * 0.5f, 0f), rot);
                tools++;
            }
            string lantern = TradeHouse.PlaceGameItem(site, "lantern m big", Quaternion.Euler(0f, 35f, 0f) * Quaternion.Euler(0f, 0f, 90f), new Vector3(1.6f, 0f, -1.3f));
            return tools + " tools, " + lantern;
        }

        // ------------------------------------------------------------ helpers
        private static Vector3[] Rect(float hx, float hz, float y)
        {
            return new[] { new Vector3(-hx, y, -hz), new Vector3(hx, y, -hz), new Vector3(hx, y, hz), new Vector3(-hx, y, hz) };
        }

        private static Vector3 Jit(System.Random r, float h, float v)
        {
            return new Vector3((float)(r.NextDouble() * 2 - 1) * h, (float)(r.NextDouble() * 2 - 1) * v, (float)(r.NextDouble() * 2 - 1) * h);
        }

        private static float IceTop(Transform island, float x, float z)
        {
            Vector3 o = island.TransformPoint(new Vector3(x, 60f, z));
            float best = float.MaxValue, y = 1.0f;
            foreach (RaycastHit h in Physics.RaycastAll(o, Vector3.down, 120f, 1 << 14, QueryTriggerInteraction.Ignore))
                if (h.distance < best) { best = h.distance; y = island.InverseTransformPoint(h.point).y; }
            return y;
        }

        // Small mesh builder: every triangle is turned so that its front faces away from a given "inside" point.
        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int>[] _sub;
            public int Tris;

            public MeshBuilder(int subs)
            {
                _sub = new List<int>[subs];
                for (int i = 0; i < subs; i++) _sub[i] = new List<int>();
            }

            private int V(Vector3 p) { _v.Add(p); _uv.Add(Vector2.zero); return _v.Count - 1; }

            private void Tri(int s, int a, int b, int c, Vector3 inside)
            {
                Vector3 n = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
                Vector3 centre = (_v[a] + _v[b] + _v[c]) / 3f;
                if (Vector3.Dot(n, centre - inside) < 0f) { int t = b; b = c; c = t; }
                _sub[s].Add(a); _sub[s].Add(b); _sub[s].Add(c);
                Tris++;
            }

            // a flat polygon (fan), own vertices so its edges stay sharp
            public void Face(int s, Vector3 inside, params Vector3[] p)
            {
                int b = _v.Count;
                // the picture is laid flat along the face's main direction
                Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                foreach (Vector3 q in p)
                {
                    V(q);
                    _uv[_uv.Count - 1] = (ay >= ax && ay >= az ? new Vector2(q.x, q.z) : ax >= az ? new Vector2(q.z, q.y) : new Vector2(q.x, q.y)) / IceTileM;
                }
                for (int i = 1; i + 1 < p.Length; i++) Tri(s, b, b + i, b + i + 1, inside);
            }

            // a smooth, lumpy ellipsoid: radii r, lumps = relative bump height, seed = lump pattern
            public void Blob(int s, Vector3 c, Quaternion rot, Vector3 r, float lumps, int seed)
            {
                const int lat = 10, lon = 14;
                int b = _v.Count;
                for (int i = 0; i <= lat; i++)
                {
                    float th = Mathf.PI * i / lat;
                    for (int j = 0; j < lon; j++)
                    {
                        float ph = 2f * Mathf.PI * j / lon;
                        var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        float bump = 1f + lumps * (0.5f * Mathf.Sin(d.x * 6f + seed) * Mathf.Sin(d.z * 5f + seed * 0.7f) + 0.35f * Mathf.Sin(d.y * 9f + seed * 1.3f));
                        V(c + rot * Vector3.Scale(d, r) * bump);
                    }
                }
                for (int i = 0; i < lat; i++)
                    for (int j = 0; j < lon; j++)
                    {
                        int a = b + i * lon + j, a2 = b + i * lon + (j + 1) % lon, d0 = a + lon, d2 = a2 + lon;
                        if (i > 0) Tri(s, a, a2, d2, c);
                        if (i < lat - 1) Tri(s, a, d2, d0, c);
                    }
            }

            // a tapered tube through the points, smooth, closed with a point at the far end
            public void Tube(int s, Vector3[] p, float[] r, int sides)
            {
                int b = _v.Count;
                for (int k = 0; k < p.Length; k++)
                {
                    Vector3 t = (k == 0 ? p[1] - p[0] : k == p.Length - 1 ? p[k] - p[k - 1] : p[k + 1] - p[k - 1]).normalized;
                    Vector3 u = Vector3.Cross(t, Vector3.up);
                    if (u.sqrMagnitude < 1e-4f) u = Vector3.Cross(t, Vector3.right);
                    u.Normalize();
                    Vector3 w = Vector3.Cross(t, u);
                    for (int j = 0; j < sides; j++)
                    {
                        float a = 2f * Mathf.PI * j / sides;
                        V(p[k] + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * r[k]);
                    }
                }
                for (int k = 0; k + 1 < p.Length; k++)
                {
                    Vector3 axis = (p[k] + p[k + 1]) * 0.5f;
                    for (int j = 0; j < sides; j++)
                    {
                        int a = b + k * sides + j, a2 = b + k * sides + (j + 1) % sides;
                        Tri(s, a, a2, a2 + sides, axis);
                        Tri(s, a, a2 + sides, a + sides, axis);
                    }
                }
                int last = p.Length - 1;
                Vector3 dir = (p[last] - p[last - 1]).normalized;
                int tip = V(p[last] + dir * r[last] * 2f);
                for (int j = 0; j < sides; j++)
                    Tri(s, b + last * sides + j, b + last * sides + (j + 1) % sides, tip, p[last] - dir * 0.01f);
            }

            public Mesh Make(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_v);
                m.SetUVs(0, _uv);
                m.subMeshCount = _sub.Length;
                for (int i = 0; i < _sub.Length; i++) m.SetTriangles(_sub[i], i);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
