using System.Collections.Generic;
using UnityEngine;

namespace LampOilIsland
{
    // The island is streamed like the game's own ones (IslandHorizon / IslandPerformanceSwitcher):
    //  - past DetailDistance the details (houses, rocks, props, lamps) are not drawn; terrain and lighthouse stay,
    //  - past ShapeDistance nothing is drawn,
    //  - far away the LAND sinks under the horizon by the game's curvature formula. The ice, the dock and what stands
    //    on the ice do not move: boats are moored there and the player can be among the floes.
    // Only renderers are switched: colliders and scripts stay, so nothing falls through and the port keeps working.
    // Exception: the shops' unsold goods are removed past DetailDistance (TradeHouse.ClearFarShops), as the game does with its islands.
    internal static class IslandRange
    {
        internal const float DetailDistance = 1800f;
        private const float ShapeDistance = 10000f;   // the game's islandLoad / fullySunk
        private const float SinkFrom = 1800f, SinkFull = 4000f;               // nothing moves while the details are on
        private const float CurveRadius = 515662f;                            // IslandHorizon.ApplyNewHorizon

        private static readonly List<Transform> _land = new List<Transform>();
        private static readonly List<float> _landY = new List<float>();
        private static readonly HashSet<Transform> _keepShape = new HashSet<Transform>();
        private static readonly HashSet<Renderer> _off = new HashSet<Renderer>();
        private static Terrain[] _terrains;
        private static Transform _root;
        private static float _drop, _next;
        private static int _level;                                            // 0 = all drawn, 1 = shape only, 2 = nothing

        internal static void Reset(Transform root)
        {
            _root = root;
            _land.Clear(); _landY.Clear(); _keepShape.Clear(); _off.Clear();
            _terrains = null; _drop = 0f; _next = 0f; _level = 0;
        }

        // runs `build`; what it puts under the root is land: it sinks, and past DetailDistance it is hidden unless `shape`
        internal static void Land(System.Action build, bool shape = false)
        {
            if (_root == null) { build(); return; }          // the fallback ground
            int before = _root.childCount;
            build();
            for (int i = before; i < _root.childCount; i++)
            {
                Transform c = _root.GetChild(i);
                _land.Add(c); _landY.Add(c.localPosition.y);
                if (shape) _keepShape.Add(c);
            }
        }

        // something built LATER over a land piece (the snow surface over the ground): it sinks with `like`. Built while the
        // land is sunk, it copied the sunk height: put it at like's own height, then back down by the present drop.
        internal static void Follow(Transform t, Transform like)
        {
            if (_root == null || t == null || t.parent != _root) return;
            int i = _land.IndexOf(like);
            float y = i >= 0 ? _landY[i] : t.localPosition.y;
            _land.Add(t); _landY.Add(y);
            if (i >= 0 && _keepShape.Contains(like)) _keepShape.Add(t);
            Vector3 p = t.localPosition; p.y = y - _drop / Mathf.Max(0.01f, _root.lossyScale.y); t.localPosition = p;
            _terrains = null;                                 // a new terrain: list them again
            _next = 0f;
        }

        // something built late that reads the land (raycasts, the wave shelter's depth picture): the land at its real height
        internal static void AtFullHeight(System.Action build)
        {
            if (_root == null || _drop == 0f) { build(); return; }
            Sink(0f); Physics.SyncTransforms();
            try { build(); }
            finally { Sink(_drop); Physics.SyncTransforms(); }
        }

        private static void Sink(float drop)
        {
            float local = drop / Mathf.Max(0.01f, _root.lossyScale.y);
            for (int i = 0; i < _land.Count; i++)
            {
                Transform c = _land[i];
                if (c == null) continue;
                Vector3 p = c.localPosition; p.y = _landY[i] - local; c.localPosition = p;
            }
        }

        internal static void Tick()
        {
            Camera cam = Plugin.MainCam;
            if (_root == null || cam == null) return;
            Vector3 eye = cam.transform.position, to = _root.position - eye;
            to.y = 0f;
            float d = to.magnitude;

            // 50 m of slack, so the edge does not flicker
            int level = d > ShapeDistance + (_level == 2 ? -50f : 50f) ? 2 : d > DetailDistance + (_level >= 1 ? -50f : 50f) ? 1 : 0;
            if (level >= 1 && (level != _level || Time.time >= _next)) TradeHouse.ClearFarShops();   // before the land sinks

            float drop = Mathf.Max(0f, d * d / (2f * CurveRadius) - 2f * Mathf.Max(0f, eye.y)) * Mathf.InverseLerp(SinkFrom, SinkFull, d);
            if (Mathf.Abs(drop - _drop) > 0.05f || (drop == 0f && _drop != 0f))
            {
                _drop = drop;
                Sink(drop);
            }

            if (level == _level && (level == 0 || Time.time < _next)) return;    // while hidden: catch what was built since
            _next = Time.time + 5f;
            if (level != _level) Restore();
            _level = level;
            if (level == 2) Hide(_root);
            else if (level == 1)
                foreach (Transform c in _land)
                    if (c != null && !_keepShape.Contains(c)) Hide(c);
            if (_terrains == null) _terrains = _root.GetComponentsInChildren<Terrain>(true);
            foreach (Terrain t in _terrains)
                if (t != null) t.drawHeightmap = level < 2;
        }

        private static void Hide(Transform under)
        {
            foreach (Renderer r in under.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; _off.Add(r); }
        }

        private static void Restore()
        {
            foreach (Renderer r in _off)
                if (r != null) r.enabled = true;
            _off.Clear();
        }
    }
}
