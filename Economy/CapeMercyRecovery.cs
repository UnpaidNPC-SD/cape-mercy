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
        private const float BoatX = -104f;         // the boat's middle along the dock (the user's F9 mark)
        private const float BoatFromIce = 3f;      // the boat's middle from the ice edge (the user's choice; a wide hull may touch)
        private const float PlayerX = -105f, PlayerZ = 136f, PlayerFacing = 353f;   // the player wakes here (the user's F9 mark)
        private const float PlayerUp = 1.3f;       // the player's middle over the ground (a short drop, never inside it)

        private static GameObject _go;
        private static RecoveryPort _rec;
        private static bool _loaded, _noDockSaid, _recovering;
        private static Port _held;                 // our port, taken out of the game's field while it writes a save
        private static float _heldUntil;

        // every frame, once the port works and its data is restored from the save
        internal static void Tick(Transform root, Port port)
        {
            if (_held != null && Time.unscaledTime > _heldUntil) GiveBack();   // the save stopped half way
            if (GameState.recovering) _recovering = true;
            else if (_recovering)
            {
                _recovering = false;
                if (_rec != null && GameState.lastVisitedPort == _rec.parentPort) TieBoat();
            }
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
            // the nearest bollard behind the boat (west) and the nearest ahead of it (east, the bow)
            int west = -1, east = -1;
            float wx = float.MinValue, ex = float.MaxValue;
            for (int i = 0; i < b.Count; i++)
            {
                float bx = root.InverseTransformPoint(b[i].transform.position).x;
                if (bx <= BoatX && bx > wx) { wx = bx; west = i; }
                if (bx > BoatX && bx < ex) { ex = bx; east = i; }
            }
            if (west < 0 || east < 0) { west = 0; east = b.Count - 1; }
            Vector3 w = root.InverseTransformPoint(b[west].transform.position), e = root.InverseTransformPoint(b[east].transform.position);
            float x = BoatX, edge = CapeMercyDock.IceEdgeZ(x);
            if (float.IsNaN(edge)) edge = Mathf.Max(w.z, e.z);
            float boatZ = Mathf.Max(edge, Mathf.Max(w.z, e.z)) + BoatFromIce;

            _go = new GameObject("recovery port Cape Mercy");
            _go.SetActive(false);
            _go.transform.SetParent(Refs.shiftingWorld, true);
            // on the ice, or on whatever is higher there; the ray starts low enough to stay under any roof
            float ground = root.TransformPoint(new Vector3(PlayerX, CapeMercyPort.CfgDockY.Value, PlayerZ)).y;
            Vector3 spot = root.TransformPoint(new Vector3(PlayerX, CapeMercyPort.CfgDockY.Value, PlayerZ));
            RaycastHit hit;
            if (Physics.Raycast(spot + Vector3.up * 2.5f, Vector3.down, out hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                ground = Mathf.Max(ground, hit.point.y);
            spot.y = ground + PlayerUp;
            _go.transform.position = spot;
            _go.transform.rotation = root.rotation * Quaternion.Euler(0f, PlayerFacing, 0f);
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
                    for (float dz = 0f; dz <= 5f; dz += 2.5f)
                        if (IslandIce.OpenAt(x + dx, boatZ + dz) < 0.5f) ice = "; WARNING: ice at the boat's place";
            Plugin.Note("Cape Mercy recovery point: player at x " + PlayerX.ToString("F0") + ", z " + PlayerZ.ToString("F0")
                        + ", boat at z " + boatZ.ToString("F0") + ", tied to bollards " + west + " and " + east + ice + ".");
        }

        // The user saw only one rope after a recovery: the game ties nothing to a bollard that already holds something, and
        // says nothing. So after the recovery every rope is taken in, the boat is put back to its place and one rope is tied
        // to each of our two bollards (or to the nearest free one).
        private static void TieBoat()
        {
            try
            {
                Transform boat = GameState.lastOwnedBoat != null ? GameState.lastOwnedBoat.transform : null;
                BoatMooringRopes set = boat != null ? boat.GetComponent<BoatMooringRopes>() : null;
                var front = _rec.mooringFront != null ? _rec.mooringFront.GetComponent<GPButtonDockMooring>() : null;
                var back = _rec.mooringBack != null ? _rec.mooringBack.GetComponent<GPButtonDockMooring>() : null;
                // not one of ours (the boat was not brought here)
                if (set == null || set.ropes == null || front == null || back == null
                    || (boat.position - front.transform.position).sqrMagnitude > 60f * 60f) return;

                int before = 0;
                foreach (PickupableBoatMooringRope r in set.ropes) if (r != null && r.IsMoored()) before++;
                set.UnmoorAllRopes();

                Rigidbody body = boat.GetComponent<Rigidbody>();
                float drift = Vector3.Distance(boat.position, _rec.boatPos.position);
                // the game puts it 12 m to the left when another boat has the place: that one stays
                Vector3 aside = _rec.boatPos.position + _rec.boatPos.TransformDirection(Vector3.left) * 12f;
                if (GameState.currentBoat == null && drift < 30f && Vector3.Distance(boat.position, aside) > 3f)
                {
                    if (body != null) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                    boat.position = new Vector3(_rec.boatPos.position.x, boat.position.y, _rec.boatPos.position.z);
                    boat.rotation = _rec.boatPos.rotation;
                    Physics.SyncTransforms();
                }

                string held = "";
                GPButtonDockMooring f = FreeBollard(front, null, boat.position.x, body, ref held);
                Vector3 ice = front.transform.position + back.transform.position;
                ice = ice * 0.5f - boat.position;
                PickupableBoatMooringRope a = f != null ? Pick(set, f.transform.position, boat.position, ice, null) : null;
                string at1 = At(a, boat.position);
                if (a != null) a.MoorTo(f);
                GPButtonDockMooring k = FreeBollard(back, f, boat.position.x, body, ref held);
                PickupableBoatMooringRope c = k != null ? Pick(set, k.transform.position, boat.position, ice, a) : null;
                string at2 = At(c, boat.position);
                if (c != null) c.MoorTo(k);
                Plugin.Note("Cape Mercy recovery: the boat had " + before + " rope(s) tied by the game, " + drift.ToString("F1")
                            + " m from its place; tied again: front " + (a != null && a.IsMoored()) + ", back " + (c != null && c.IsMoored())
                            + " (" + set.ropes.Length + " ropes on the boat; tied from: front " + at1 + ", back " + at2 + ")" + (held.Length > 0 ? "; held bollards:" + held : "") + ".");
            }
            catch (Exception e) { Plugin.Note("ERROR: the recovered boat could not be tied: " + e.Message); }
        }

        // the wanted bollard if it can be taken, else the nearest other one on the same side of the boat (never across it)
        private static GPButtonDockMooring FreeBollard(GPButtonDockMooring want, GPButtonDockMooring taken, float middle, Rigidbody mine, ref string held)
        {
            if (want != taken && Free(want, mine, ref held)) return want;
            var near = new System.Collections.Generic.List<GPButtonDockMooring>(CapeMercyDock.Bollards);
            near.RemoveAll(m => m == null || m == want || m == taken
                                || (m.transform.position.x > middle) != (want.transform.position.x > middle)
                                || (m.transform.position - want.transform.position).sqrMagnitude > 40f * 40f);
            near.Sort((x, y) => (x.transform.position - want.transform.position).sqrMagnitude
                                .CompareTo((y.transform.position - want.transform.position).sqrMagnitude));
            foreach (GPButtonDockMooring m in near) if (Free(m, mine, ref held)) return m;
            return null;
        }

        // free, or held by something without a rope on the bollard (then let go); a real rope of another boat stays
        private static bool Free(GPButtonDockMooring m, Rigidbody mine, ref string held)
        {
            if (m.spring == null) return false;
            Rigidbody other = m.spring.connectedBody;
            if (other == null) return true;
            // a rope on the bollard: another boat's stays, ours (seen: the stern rope) is taken off and tied anew
            bool real = false;
            foreach (PickupableBoatMooringRope r in UnityEngine.Object.FindObjectsOfType<PickupableBoatMooringRope>())
                if (r.IsMoored() && r.GetBoatRigidbody() == other && (r.transform.position - m.transform.position).sqrMagnitude < 1f)
                {
                    if (other == mine) { r.Unmoor(); r.ResetRopePos(); }
                    else real = true;
                }
            held += " '" + other.name + (real ? "' (its rope is there)" : "' (let go)");
            if (real) return false;
            m.spring.connectedBody = null;
            m.spring.spring = 0f;
            m.GetComponent<Collider>().enabled = true;
            return true;
        }

        // the rope on the ice side of the boat and at the bollard's end of it: nothing crosses the deck
        private static PickupableBoatMooringRope Pick(BoatMooringRopes set, Vector3 to, Vector3 middle, Vector3 ice, PickupableBoatMooringRope not)
        {
            PickupableBoatMooringRope best = null;
            float d = float.MaxValue;
            foreach (PickupableBoatMooringRope r in set.ropes)
            {
                if (r == null || r == not || r.IsMoored()) continue;
                Vector3 at = r.transform.position - middle;
                float q = Vector3.Distance(r.transform.position, to);
                if (at.z * ice.z < 0f) q += 1000f;                  // the water side
                if (at.x * (to.x - middle.x) < 0f) q += 500f;       // the other end
                if (q < d) { d = q; best = r; }
            }
            return best;
        }

        // for the log, before tying: where the rope sits on the boat (metres east, north of its middle)
        private static string At(PickupableBoatMooringRope r, Vector3 middle)
        {
            if (r == null) return "-";
            Vector3 p = r.transform.position - middle;
            return p.x.ToString("F1") + "/" + p.z.ToString("F1");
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
            _loaded = false; _noDockSaid = false; _recovering = false; _held = null;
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
