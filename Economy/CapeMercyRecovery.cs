using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace LampOilIsland
{
    // The recovery point of Cape Mercy: a player who passes out (hunger, thirst, world border...) after having been here
    // wakes up on the dock ice, the boat tied to two of our bollards. The game does the work (Recovery, RecoveryPort):
    // it takes the last visited port, and only a port with a RecoveryPort can be one.
    //
    // The game saves the last visited port's NUMBER and reads Port.ports[number] while loading: with our slot 40 a save
    // could not be loaded any more without the mods (34 slots). So the save gets "none", and ours goes into modData.
    internal static class CapeMercyRecovery
    {
        private const string SaveKey = "CapeMercy.LastPort";
        private const float BoatFromIce = 9f;      // the boat's middle from the ice edge (half a big hull's width + room)
        private const float PlayerFromEdge = 5f;   // the player stands on the ice, this far from its edge
        private const float PlayerUp = 1.3f;       // the player's middle over the ice (a short drop, never inside it)

        private static GameObject _go;
        private static RecoveryPort _rec;
        private static bool _loaded, _noDockSaid;
        private static Port _held;                 // our port, taken out of the game's field while it writes a save
        private static float _heldUntil;

        // every frame, once the port works and its data is restored from the save
        internal static void Tick(Transform root, Port port)
        {
            if (_held != null && Time.unscaledTime > _heldUntil) GiveBack();   // the save stopped half way
            if (_rec == null || _rec.mooringFront == null || _rec.mooringBack == null)
            {
                if (GameState.recovering) return;
                Make(root, port);
                if (_rec == null) return;
            }
            if (_loaded) return;
            _loaded = true;
            string v;
            if (GameState.lastVisitedPort == null && GameState.modData != null && GameState.modData.TryGetValue(SaveKey, out v) && v == "1")
                GameState.lastVisitedPort = port;
        }

        private static void Make(Transform root, Port port)
        {
            Destroy();
            var b = CapeMercyDock.Bollards;
            b.RemoveAll(m => m == null);
            if (b.Count < 2)
            {
                if (!_noDockSaid) { _noDockSaid = true; Plugin.Note("Cape Mercy recovery point: not made, the dock has " + b.Count + " bollard(s) (2 needed)."); }
                return;
            }
            // two bollards round the middle of the row, about 25 m apart, the boat lies between them
            int mid = b.Count / 2, west = Mathf.Max(0, mid - 1), east = Mathf.Min(b.Count - 1, mid + 1);
            Vector3 w = root.InverseTransformPoint(b[west].transform.position), e = root.InverseTransformPoint(b[east].transform.position);
            float x = (w.x + e.x) * 0.5f, edge = CapeMercyDock.IceEdgeZ(x);
            if (float.IsNaN(edge)) edge = Mathf.Max(w.z, e.z);
            float boatZ = Mathf.Max(edge, Mathf.Max(w.z, e.z)) + BoatFromIce;

            _go = new GameObject("recovery port Cape Mercy");
            _go.SetActive(false);
            _go.transform.SetParent(Refs.shiftingWorld, true);
            _go.transform.position = root.TransformPoint(new Vector3(x, CapeMercyPort.CfgDockY.Value + PlayerUp, edge - PlayerFromEdge));
            _go.transform.rotation = root.rotation * Quaternion.Euler(0f, 180f, 0f);      // looks at the village
            var boat = new GameObject("boat pos").transform;
            boat.SetParent(_go.transform, false);
            boat.position = root.TransformPoint(new Vector3(x, 0f, boatZ));
            boat.rotation = root.rotation * Quaternion.Euler(0f, 90f, 0f);                // along the ice edge, bow to the east

            _rec = _go.AddComponent<RecoveryPort>();
            _rec.parentPort = port;
            _rec.boatPos = boat;
            _rec.mooringFront = b[east].transform;
            _rec.mooringBack = b[west].transform;
            _rec.goLeft = true;      // place taken by another boat: 12 m to the left = out to the open water, not into the ice
            _go.SetActive(true);     // its Start registers it in the game's list

            string ice = "";
            if (IslandIce.OpenAt != null)
                for (float dx = -12f; dx <= 12f; dx += 4f)
                    for (float dz = -5f; dz <= 5f; dz += 5f)
                        if (IslandIce.OpenAt(x + dx, boatZ + dz) < 0.5f) ice = "; WARNING: ice at the boat's place";
            Plugin.Note("Cape Mercy recovery point: player at x " + x.ToString("F0") + ", z " + (edge - PlayerFromEdge).ToString("F0")
                        + ", boat at z " + boatZ.ToString("F0") + ", tied to bollards " + west + " and " + east + ice + ".");
        }

        // ------------------------------------------------------------ saving

        // before the game starts to write a save
        internal static void HoldForSave()
        {
            if (_rec == null || GameState.lastVisitedPort == null || GameState.lastVisitedPort != _rec.parentPort) return;
            _held = GameState.lastVisitedPort;
            _heldUntil = Time.unscaledTime + 5f;
            GameState.lastVisitedPort = null;
            _rec.enabled = false;     // its Update would put our port back while the player is near
        }

        // from SaveLoadManager.SaveModData: the game has already noted the port's number
        internal static void WriteForSave()
        {
            if (_loaded && GameState.modData != null)
            {
                bool ours = _held != null || (_rec != null && GameState.lastVisitedPort != null && GameState.lastVisitedPort == _rec.parentPort);
                if (ours) GameState.modData[SaveKey] = "1";
                else GameState.modData.Remove(SaveKey);
            }
            GiveBack();
        }

        private static void GiveBack()
        {
            if (_held != null && GameState.lastVisitedPort == null) GameState.lastVisitedPort = _held;
            _held = null;
            if (_rec != null) _rec.enabled = true;
        }

        // ------------------------------------------------------------ taking down

        internal static void TakeDown()
        {
            Destroy();
            _loaded = false; _noDockSaid = false; _held = null;
        }

        // the game never empties its list; a destroyed entry in it would stop every later recovery with an error
        private static void Destroy()
        {
            if ((object)_rec != null)
            {
                try
                {
                    FieldInfo f = typeof(Recovery).GetField("ports", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    var list = f != null ? f.GetValue(null) as IList : null;
                    if (list != null) list.Remove(_rec);
                }
                catch (Exception e) { Plugin.Note("ERROR: the old recovery point stays in the game's list: " + e.Message); }
            }
            if (_go != null) UnityEngine.Object.Destroy(_go);
            _go = null; _rec = null;
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(SaveLoadManager), "SaveGame")]
    internal static class CapeMercyRecoverySavePatch
    {
        private static void Prefix()
        {
            try { CapeMercyRecovery.HoldForSave(); }
            catch (Exception e) { Plugin.Note("ERROR: the last visited port could not be put aside for the save: " + e.Message); }
        }
    }
}
