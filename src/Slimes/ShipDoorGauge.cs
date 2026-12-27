using System.Collections.Generic;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Measures the ship door opening once per ship and logs the width. Every peer measures, because every peer draws the slimes.
    /// Width 0 means unknown, and then no size is clamped.
    /// </summary>
    internal static class ShipDoorGauge
    {
        private const float MinSane = 0.8f;
        private const float MaxSane = 8f;
        private static Transform? _ship;
        private static bool _done;
        private static float _width;
        private static float _retryAt;

        public static float Width
        {
            get
            {
                var round = StartOfRound.Instance;
                if (round == null || round.elevatorTransform == null) return 0f;
                if (_ship != round.elevatorTransform)
                {
                    _ship = round.elevatorTransform;
                    _done = false;
                    _width = 0f;
                }
                if (ShipDoorway.TryJambWidth(_ship, out float jamb)) return jamb;
                if (_done) return _width;
                if (Time.time < _retryAt) return 0f;
                var door = Object.FindObjectOfType<HangarShipDoor>();
                if (door == null)
                {
                    _retryAt = Time.time + 2f;
                    return 0f;
                }
                try { Measure(round, door); }
                catch (System.Exception e)
                {
                    GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Ship door measure problem: {e.Message}");
                    _width = 0f;
                }
                _done = true;
                return _width;
            }
        }

        private static void Measure(StartOfRound round, HangarShipDoor door)
        {
            var panels = door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            Bounds? panelBounds = null;
            if (panels != null)
                foreach (var r in panels.GetComponentsInChildren<Renderer>())
                {
                    if (panelBounds == null) panelBounds = r.bounds;
                    else { var b = panelBounds.Value; b.Encapsulate(r.bounds); panelBounds = b; }
                }

            // The door object, not the box round the door panels: that box is wider than the opening on some ships.
            var centre = door.transform.position + Vector3.up;
            var outward = door.outsideDoorPoint != null ? door.outsideDoorPoint.position - door.transform.position : door.transform.forward;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = door.transform.forward;
            outward.y = 0f;
            outward.Normalize();
            var lateral = Vector3.Cross(Vector3.up, outward).normalized;

            float width = 0f;
            string method = "unknown";
            if (TryJamb(round, centre, lateral, panels, out float left, out float right))
            {
                float w = SizeStages.DoorWidthFromHits(left, right);
                if (w >= MinSane && w <= MaxSane) { width = w; method = "jamb raycast"; }
            }
            if (width <= 0f && panelBounds.HasValue)
            {
                var b = panelBounds.Value;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + new Vector3(((i & 1) == 0 ? -1 : 1) * b.extents.x, ((i & 2) == 0 ? -1 : 1) * b.extents.y, ((i & 4) == 0 ? -1 : 1) * b.extents.z);
                    float d = Vector3.Dot(corner - centre, lateral);
                    lo = Mathf.Min(lo, d);
                    hi = Mathf.Max(hi, d);
                }
                float w = SizeStages.DoorWidthFromHits(lo, hi);
                if (w >= MinSane && w <= MaxSane) { width = w; method = "door panel bounds"; }
            }
            _width = width;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship door opening measured: {width:0.00} m ({method}).");
        }

        private static bool TryJamb(StartOfRound round, Vector3 centre, Vector3 lateral, Transform? panels, out float left, out float right)
        {
            left = right = 0f;
            if (!NearestSolid(round, centre, -lateral, panels, out float l)) return false;
            if (!NearestSolid(round, centre, lateral, panels, out float r)) return false;
            left = -l;
            right = r;
            return true;
        }

        internal static bool NearestSolid(StartOfRound round, Vector3 from, Vector3 dir, Transform? panels, out float distance)
        {
            distance = 0f;
            var hits = Physics.RaycastAll(from, dir, MaxSane, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.isTrigger || (panels != null && h.collider.transform.IsChildOf(panels))) continue;
                if (h.distance < 0.05f) continue;
                if (h.distance < best) best = h.distance;
            }
            if (best >= float.MaxValue) return false;
            distance = best;
            return true;
        }
    }

    /// <summary>
    /// The deck: a ship-local spot on the ship's outside walkway, next to the door. A too-big slime lives there.
    /// It is a point on a ship collider, so the slime rides with the ship in orbit, on landing and at take-off.
    /// </summary>
    internal static class ShipDeck
    {
        /// <summary>A slime this close (flat, in metres) to the deck point counts as on the deck.</summary>
        public const float Radius = 3f;
        private static Transform? _ship;
        private static bool _has;
        private static Vector3 _local;

        public static Vector3 World(StartOfRound round, HangarShipDoor? door, float floorWorldY)
            => round.elevatorTransform.TransformPoint(Local(round, door, floorWorldY));

        public static Vector3 Local(StartOfRound round, HangarShipDoor? door, float floorWorldY)
        {
            var ship = round.elevatorTransform;
            if (_ship != ship) { _ship = ship; _has = false; }
            if (_has) return _local;
            if (door == null) return ship.InverseTransformPoint(new Vector3(ship.position.x, floorWorldY, ship.position.z));

            if (TrySearch(round, door, out var hit))
            {
                _local = ship.InverseTransformPoint(hit);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship deck spot found at ship-local {_local} (outside walkway).");
            }
            else
            {
                var p = door.outsideDoorPoint != null ? door.outsideDoorPoint.position : door.transform.position;
                _local = ship.InverseTransformPoint(new Vector3(p.x, floorWorldY, p.z));
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] No ship collider found outside the door. Deck is the outside door point, ship-local {_local}.");
            }
            _has = true;
            return _local;
        }

        private static bool TrySearch(StartOfRound round, HangarShipDoor door, out Vector3 spot)
        {
            spot = default;
            var ship = round.elevatorTransform;
            var panels = door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            var origin = door.transform.position;
            var outward = door.outsideDoorPoint != null ? door.outsideDoorPoint.position - origin : door.transform.forward;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) return false;
            outward.Normalize();
            var lateral = Vector3.Cross(Vector3.up, outward).normalized;
            var bounds = round.shipInnerRoomBounds != null ? round.shipInnerRoomBounds.bounds : new Bounds(origin, Vector3.zero);
            float best = float.MaxValue;
            for (float d = 1f; d <= 6f; d += 0.5f)
                for (int l = -3; l <= 3; l++)
                {
                    float score = d + 0.5f * Mathf.Abs(l);
                    if (score >= best) continue;
                    var p = origin + outward * d + lateral * l;
                    var hits = Physics.RaycastAll(p + Vector3.up * 4f, Vector3.down, 9f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                    var list = new List<RaycastHit>(hits);
                    list.Sort((a, b) => a.distance.CompareTo(b.distance));
                    foreach (var h in list)
                    {
                        if (h.collider.isTrigger || (panels != null && h.collider.transform.IsChildOf(panels))) continue;
                        // The first solid thing below decides. It must be a flat part of the ship, outside the room.
                        if (h.normal.y > 0.7f && h.collider.transform.IsChildOf(ship) && !bounds.Contains(h.point + Vector3.up * 0.3f))
                        {
                            best = score;
                            spot = h.point + Vector3.up * 0.05f;
                        }
                        break;
                    }
                }
            return best < float.MaxValue;
        }
    }
}
