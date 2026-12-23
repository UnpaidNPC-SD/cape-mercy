using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace LampOilIsland
{
    // Where the collectible snow globes lie (docs/snowglobes.md). They are never sold, only found.
    //  - The landmarks call Set() when they are built (a floor point and a heading); the wreck's table and Point Randy's head
    //    are looked up when the player comes near.
    //  - A globe nobody has picked up is NOT in the save: it is put out when the player comes within Near and taken away again
    //    beyond Far (or when it has slipped from its place), so it cannot get lost. The first pick up registers it for saving
    //    and the save's notes (GameState.modData "CapeMercy.Globe.<id>") remember it, so it is never put out again.
    internal static class SnowGlobeSpots
    {
        private const float Near = 60f, Far = 90f, Slip = 1.5f;
        private const string Key = "CapeMercy.Globe.";

        private sealed class Spot
        {
            public string Id;
            public Transform Parent;          // Local / Yaw are in its space
            public Vector3 Local;
            public float Yaw;
            public ShipItem Item;             // put out, not yet picked up
            public Vector3 PutAt;             // in Parent space
        }

        private static readonly Dictionary<string, Spot> _spots = new Dictionary<string, Spot>();
        private static object _save;
        private static float _readyAt = -1f, _next;
        private static Transform _randyTop;

        internal static void Set(string id, Transform parent, Vector3 floorPoint, float yaw)
        {
            Spot s;
            if (!_spots.TryGetValue(id, out s)) _spots[id] = s = new Spot { Id = id };
            Drop(s);
            s.Parent = parent; s.Local = floorPoint; s.Yaw = yaw;
        }

        // LostFinds: the game destroyed a found globe far from the player: its place gets it back
        internal static void NoteLost(string id) { GameState.modData.Remove(Key + id); }

        internal static void Tick()
        {
            if (!GameState.playing || GameState.currentlyLoading || GameState.modData == null) { _readyAt = -1f; return; }
            if (!ReferenceEquals(_save, GameState.modData))     // another save was loaded
            {
                foreach (Spot s in _spots.Values) Drop(s);
                _save = GameState.modData; _readyAt = -1f;
            }
            if (_readyAt < 0f) { _readyAt = Time.unscaledTime + 5f; return; }   // let the save's own items settle first
            if (Time.unscaledTime < _readyAt) return;

            foreach (Spot s in _spots.Values) if (s.Item != null) Watch(s);
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            Camera cam = Plugin.MainCam;
            if (cam == null) return;
            FindMoving(cam.transform.position);
            foreach (Spot s in _spots.Values) Update(s, cam.transform.position);
        }

        // the chart table (built with the wreck) and the top of Randy's head (the figure comes later than the island)
        private static void FindMoving(Vector3 player)
        {
            Transform table = WreckTable.Spot;
            Spot w;
            if (table != null && (!_spots.TryGetValue("wreck", out w) || w.Parent != table))
                Set("wreck", table, new Vector3(0f, 0f, 0.47f), 0f);   // on the table, beside the chart

            Transform seat = PointRandy.Seat;
            if (seat == null || _randyTop != null || (seat.position - player).sqrMagnitude > Near * Near) return;
            float top = float.MinValue;
            Transform head = null;
            foreach (Transform t in seat.GetComponentsInChildren<Transform>()) if (t.name == "Head") { head = t; break; }
            foreach (Renderer r in seat.GetComponentsInChildren<Renderer>()) if (r.enabled) top = Mathf.Max(top, r.bounds.max.y);
            if (top == float.MinValue) return;
            if (head == null) head = seat;
            var go = new GameObject("randy head rest") { layer = 14 };   // the figure has no colliders: something to stand on
            go.transform.SetParent(seat, false);
            // the head is slumped forward: in front of the bone and a little below the highest point (seen in the game)
            go.transform.position = new Vector3(head.position.x, top - 0.08f, head.position.z) + seat.forward * 0.05f;
            var c = go.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, -0.02f, 0f);
            c.size = new Vector3(0.24f, 0.04f, 0.24f);
            _randyTop = go.transform;
            Set("kingcrab", _randyTop, Vector3.zero, 0f);
            Plugin.Note("snow globe: Randy's head top " + (top - seat.position.y).ToString("F2") + " m above the seat.");
        }

        private static void Update(Spot s, Vector3 player)
        {
            if (s.Parent == null) { Drop(s); return; }
            string v;
            if (GameState.modData.TryGetValue(Key + s.Id, out v) && v == "1") return;
            float d = (s.Parent.TransformPoint(s.Local) - player).sqrMagnitude;
            if (s.Item != null)
            {
                if (d > Far * Far || (s.Item.transform.position - s.Parent.TransformPoint(s.PutAt)).sqrMagnitude > Slip * Slip) Drop(s);
                return;
            }
            if (d > Near * Near) return;
            Vector3 up = s.Parent.up;
            Vector3 pos = s.Parent.TransformPoint(s.Local) + up * ((float)SnowGlobeModel.Height / 2f + 0.005f);
            s.Item = SnowGlobe.Spawn(s.Id, pos, s.Parent.rotation * Quaternion.Euler(0f, s.Yaw, 0f));
            if (s.Item == null) return;
            s.PutAt = s.Parent.InverseTransformPoint(pos);
            Plugin.Note("snow globe: '" + s.Id + "' put out.");
        }

        // picked up for the first time: from now on it is the game's own saved item
        // made once: FieldRefAccess builds a new dynamic method on every call, and Watch runs every frame
        private static AccessTools.FieldRef<PickupableItem, GoPointer> _held;
        private static GoPointer Held(PickupableItem it)
        {
            if (_held == null) _held = AccessTools.FieldRefAccess<PickupableItem, GoPointer>("held");
            return _held(it);
        }

        private static void Watch(Spot s)
        {
            if (Held(s.Item) == null) return;
            SaveablePrefab sp = s.Item.GetComponent<SaveablePrefab>();
            if (sp != null) sp.RegisterToSave();
            GameState.modData[Key + s.Id] = "1";
            s.Item = null;
            Plugin.Note("snow globe: '" + s.Id + "' found (registered for saving=" + (sp != null) + ").");
        }

        private static void Drop(Spot s)
        {
            if (s.Item != null) UnityEngine.Object.Destroy(s.Item.gameObject);
            s.Item = null;
        }
    }
}
