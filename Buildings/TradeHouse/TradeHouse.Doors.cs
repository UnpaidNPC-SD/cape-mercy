using System;
using BepInEx.Configuration;
using UnityEngine;

namespace LampOilIsland
{
    // Swing doors: the player opens them by walking into them (no click), both ways, and they fall shut behind him.
    // The angle is worked out here, not by a HingeJoint: the game moves the player with a CharacterController, which does
    // not push rigidbodies. Every leaf is solid (BoxCollider, layer 14) and never moves into the player or a loose item.
    // What the player carries pushes a leaf too: the game turns a held item's colliders into triggers, so its box is read here.
    internal static partial class TradeHouse
    {
        private static ConfigEntry<float> _cfgDoorPush, _cfgDoorDelay, _cfgDoorDamping;

        private static void BindDoorsConfig()
        {
            _cfgDoorPush = Dev.File.Bind("Doors", "PushDistance", 0.10f, new ConfigDescription(
                "Swing doors start to give way when you are this close to them (metres).", new AcceptableValueRange<float>(0.02f, 0.4f)));
            _cfgDoorDelay = Dev.File.Bind("Doors", "CloseDelay", 1.0f, new ConfigDescription(
                "Swing doors start to fall shut this long after you let go of them (seconds).", new AcceptableValueRange<float>(0f, 30f)));
            _cfgDoorDamping = Dev.File.Bind("Doors", "Damping", 0.35f, new ConfigDescription(
                "How soon a swing door stops swinging: 0.1 = swings for long, 1 = falls shut without swinging over.", new AcceptableValueRange<float>(0.1f, 1f)));
        }

        // the moving leaves of a model, under _root; returns the triangle count
        private static int BuildSwingDoors(Model m)
        {
            int tris = 0;
            foreach (SwingSpec s in m.Swings)
            {
                // the hinge's frame: x = along the closed leaf, y = up, z = one of the wall's two sides
                Vector3 along = U(s.Along), side = Vector3.Cross(along, Vector3.up);
                bool outIsPlus = Vector3.Dot(side, U(s.Out)) > 0f;
                var frame = new GameObject("swing door: " + s.Leaf.Name);
                frame.transform.SetParent(_root, false);
                frame.transform.localPosition = U(s.Hinge);
                frame.transform.localRotation = Quaternion.LookRotation(side, Vector3.up);

                var leaf = new GameObject("leaf");
                leaf.layer = 14;
                leaf.transform.SetParent(frame.transform, false);
                Part box = Part.Box(s.Leaf.Name, PartKind.Door, s.Leaf.Mat, true, -s.Back, s.Reach, s.Y0, s.Y1, -s.T / 2, s.T / 2);
                var b = new Builder();
                MB mb = b.Get(ModelMat(s.Leaf.Mat));
                for (int f = 0; f < box.Faces.Count; f++) mb.Poly(box.Faces[f], U(box.FaceN[f]), ModelTile(s.Leaf.Mat), false);
                tris += b.Flush(leaf.transform);
                var bc = leaf.AddComponent<BoxCollider>();
                bc.center = U(box.Center);
                bc.size = U(box.Max - box.Min);

                var d = frame.AddComponent<SwingDoor>();
                d.Leaf = leaf.transform;
                d.Box = bc;
                d.Reach = (float)s.Reach;
                d.HalfT = (float)s.T * 0.5f;
                d.MaxPlus = (float)(outIsPlus ? s.MaxOut : s.MaxIn);
                d.MaxMinus = (float)(outIsPlus ? s.MaxIn : s.MaxOut);
            }
            if (m.Swings.Count > 0) m.Notes.Add(m.Swings.Count + " swing door leaf(s)");
            return tris;
        }

        // sits on the hinge; angle in degrees, 0 = shut, > 0 = towards the frame's +z
        internal sealed class SwingDoor : MonoBehaviour
        {
            internal Transform Leaf;
            internal BoxCollider Box;
            internal float Reach, HalfT, MaxPlus, MaxMinus;

            private const float Spring = 2.5f;        // rad/s: how hard it falls shut (its own swing)
            private const float HeldFriction = 2.5f;  // 1/s: slows the leaf while it is not yet falling shut
            private const float MaxSpeed = 220f;      // deg/s: the most speed a push leaves in the leaf
            private const float Awake = 5f;           // m: further away a shut door does nothing

            private const float ItemSpeed = 700f;     // deg/s: the fastest a carried item turns the leaf
            private const float ItemNear = 0.25f;     // m: an item this close to the hinge does not count (no angle clears it)
            private const int EdgeSteps = 6;          // points looked at along each edge of a carried item's box

            private static readonly Collider[] _hits = new Collider[32];
            private static readonly Vector3[] _corner = new Vector3[8];
            private static GoPointer[] _pointers;
            private static float _pointersAt = -99f;
            private float _angle, _speed, _wait;
            private bool _failed;

            private void Update()
            {
                if (_failed) return;
                try { Step(Mathf.Min(Time.deltaTime, 0.05f)); }
                catch (Exception e)
                {
                    _failed = true;
                    Plugin.Note("ERROR in a swing door (it stays as it is): " + e.Message);
                }
            }

            private void Step(float dt)
            {
                if (dt <= 0f) return;
                bool rest = _angle == 0f && _speed == 0f;
                CharacterController cc = Refs.charController;
                Vector3 p = Vector3.zero;
                bool near = false;
                if (cc != null)
                {
                    p = transform.InverseTransformPoint(cc.transform.TransformPoint(cc.center));
                    near = p.sqrMagnitude < Awake * Awake;
                }
                if (rest && !near) return;

                float from = _angle, to = from;
                if (_wait > 0f)
                {
                    _wait -= dt;
                    _speed *= Mathf.Exp(-HeldFriction * dt);
                }
                else if (!rest)
                {
                    _speed += (-Spring * Spring * _angle - 2f * _cfgDoorDamping.Value * Spring * _speed) * dt;
                    if (Mathf.Abs(_angle) < 0.3f && Mathf.Abs(_speed) < 2f) { to = 0f; _speed = 0f; }
                }
                to += _speed * dt;

                // the carried item first, the player after it: he has the last word
                if (near && CarriedPush(p, from, dt, ref to))
                {
                    _speed = Mathf.Clamp((to - from) / dt, -MaxSpeed, MaxSpeed);
                    _wait = _cfgDoorDelay.Value;
                }

                // the player: the leaf keeps clear of him on the side where he stands
                if (near && KeepClear(cc, p, from, ref to))
                {
                    _speed = Mathf.Clamp((to - from) / dt, -MaxSpeed, MaxSpeed);
                    _wait = _cfgDoorDelay.Value;
                }

                if (to > MaxPlus) { to = MaxPlus; _speed = Mathf.Min(0f, -0.2f * _speed); }
                else if (to < -MaxMinus) { to = -MaxMinus; _speed = Mathf.Max(0f, -0.2f * _speed); }

                if (Mathf.Abs(to - from) > 1e-4f && ItemInTheWay(from, to)) { to = from; _speed = 0f; }
                if (to == from) return;
                _angle = to;
                Leaf.localRotation = Turn(to);
            }

            private static Quaternion Turn(float angle) { return Quaternion.Euler(0f, -angle, 0f); }   // +x turns towards +z

            // moves 'to' so far that the leaf clears the player's capsule; false = it was clear anyway
            private bool KeepClear(CharacterController cc, Vector3 p, float from, ref float to)
            {
                Vector3 ls = cc.transform.lossyScale;
                float half = Mathf.Max(cc.height * 0.5f * Mathf.Abs(ls.y), cc.radius * Mathf.Abs(ls.x));
                float y0 = Box.center.y - Box.size.y * 0.5f, y1 = Box.center.y + Box.size.y * 0.5f;
                if (p.y + half < y0 || p.y - half > y1) return false;

                float c = (cc.radius + cc.skinWidth) * Mathf.Abs(ls.x) + HalfT + _cfgDoorPush.Value;
                float d = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                if (d < 0.01f || d >= Reach + c) return false;
                float at = Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg;
                float rel = Mathf.DeltaAngle(from, at);
                if (Mathf.Abs(rel) > 90f) return false;   // behind the hinge

                float need = NeedAngle(d, c);
                float mid = from + rel;
                if (rel >= 0f)
                {
                    if (to <= mid - need) return false;
                    to = mid - need;
                }
                else
                {
                    if (to >= mid + need) return false;
                    to = mid + need;
                }
                return true;
            }

            // the angle between the leaf and a point d from the hinge at which they are exactly c apart
            private float NeedAngle(float d, float c)
            {
                float need = Mathf.Asin(Mathf.Min(1f, c / d));
                if (d * Mathf.Cos(need) > Reach)          // the free edge is the nearest point
                    need = Mathf.Acos(Mathf.Clamp((Reach * Reach + d * d - c * c) / (2f * Reach * d), -1f, 1f));
                return need * Mathf.Rad2Deg;
            }

            // what the player carries turns the leaf away from HIS side, also where the item already sticks through it
            private bool CarriedPush(Vector3 player, float from, float dt, ref float to)
            {
                // both angles lie within the half turn round the closed leaf, so no wrap: the cut is inside the wall
                float side = Mathf.Atan2(player.z, player.x) * Mathf.Rad2Deg >= from ? 1f : -1f;
                float limit = side * to;
                bool hit = false;
                if (_pointers == null || Time.unscaledTime - _pointersAt > 5f)
                {
                    _pointers = FindObjectsOfType<GoPointer>();
                    _pointersAt = Time.unscaledTime;
                }
                foreach (GoPointer g in _pointers)
                {
                    PickupableItem item = g != null ? g.GetHeldItem() : null;
                    if (item == null || !ItemCorners(item)) continue;
                    for (int i = 0; i < 8; i++)
                        for (int bit = 1; bit < 8; bit <<= 1)
                            if ((i & bit) == 0) hit |= EdgePush(_corner[i], _corner[i | bit], side, from, ref limit);
                }
                if (!hit) return false;
                to = side * Mathf.Max(limit, side * from - ItemSpeed * dt);
                return true;
            }

            private bool EdgePush(Vector3 a, Vector3 b, float side, float from, ref float limit)
            {
                float c = HalfT + _cfgDoorPush.Value;
                float y0 = Box.center.y - Box.size.y * 0.5f, y1 = Box.center.y + Box.size.y * 0.5f;
                bool hit = false;
                for (int k = 0; k <= EdgeSteps; k++)
                {
                    Vector3 q = Vector3.Lerp(a, b, k / (float)EdgeSteps);
                    if (q.y < y0 || q.y > y1) continue;
                    float d = Mathf.Sqrt(q.x * q.x + q.z * q.z);
                    if (d < ItemNear || d >= Reach + c) continue;
                    float at = Mathf.Atan2(q.z, q.x) * Mathf.Rad2Deg;
                    if (Mathf.Abs(at) > 100f || Mathf.Abs(at - from) > 90f) continue;   // in the wall / behind the hinge
                    float max = side * at - NeedAngle(d, c);
                    if (max < limit) { limit = max; hit = true; }
                }
                return hit;
            }

            // the corners of the item's box in the hinge's frame; corner i: bit 0 = +x, bit 1 = +y, bit 2 = +z
            private bool ItemCorners(PickupableItem item)
            {
                Vector3 mid, half;
                var box = item.GetComponent<BoxCollider>();
                var cap = item.GetComponent<CapsuleCollider>();
                var mesh = item.GetComponent<MeshCollider>();
                if (box != null) { mid = box.center; half = box.size * 0.5f; }
                else if (cap != null)
                {
                    mid = cap.center;
                    half = Vector3.one * cap.radius;
                    half[cap.direction] = Mathf.Max(cap.radius, cap.height * 0.5f);
                }
                else if (mesh != null && mesh.sharedMesh != null) { mid = mesh.sharedMesh.bounds.center; half = mesh.sharedMesh.bounds.extents; }
                else return false;
                for (int i = 0; i < 8; i++)
                {
                    var o = new Vector3((i & 1) != 0 ? half.x : -half.x, (i & 2) != 0 ? half.y : -half.y, (i & 4) != 0 ? half.z : -half.z);
                    _corner[i] = transform.InverseTransformPoint(item.transform.TransformPoint(mid + o));
                }
                return true;
            }

            // a loose item (not one in the player's hand) on the side the leaf moves to: a barrel props the door
            private bool ItemInTheWay(float from, float to)
            {
                Quaternion rot = transform.rotation * Turn(to);
                int n = Physics.OverlapBoxNonAlloc(transform.position + rot * Box.center, Box.size * 0.5f, _hits, rot, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    Collider h = _hits[i];
                    if (h == Box) continue;
                    ItemRigidbody body = h.GetComponentInParent<ItemRigidbody>();
                    if (body == null) continue;
                    ShipItem item = body.GetShipItem();
                    if (item != null && item.held != null) continue;
                    Vector3 q = transform.InverseTransformPoint(h.bounds.center);
                    float rel = Mathf.DeltaAngle(from, Mathf.Atan2(q.z, q.x) * Mathf.Rad2Deg);
                    if (rel * (to - from) > 0f) return true;
                }
                return false;
            }
        }
    }
}
