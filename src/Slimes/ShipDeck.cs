using System.Collections.Generic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The deck: a ship-local spot on the ship's outside walkway, next to the exit. A too-big slime lives there.
    /// It is a point on a ship collider, so the slime rides with the ship in orbit, on landing and at take-off.
    /// </summary>
    internal static class ShipDeck
    {
        /// <summary>A slime this close (flat, in metres) to the deck point counts as on the deck.</summary>
        public const float Radius = 3f;
        private static Transform? _ship;
        private static bool _has;
        private static Vector3 _local;

        public static Vector3 World(StartOfRound round, float floorWorldY)
            => round.elevatorTransform.TransformPoint(Local(round, floorWorldY));

        public static Vector3 Local(StartOfRound round, float floorWorldY)
        {
            var ship = round.elevatorTransform;
            if (_ship != ship) { _ship = ship; _has = false; }
            if (_has) return _local;
            var exit = ShipExit.Get(round);
            if (exit == null) return ship.InverseTransformPoint(new Vector3(ship.position.x, floorWorldY, ship.position.z));

            if (TrySearch(round, exit, out var hit))
            {
                _local = ship.InverseTransformPoint(hit);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship deck spot found at ship-local {_local} (outside walkway).");
            }
            else
            {
                _local = new Vector3(exit.Outside.x, exit.Outside.y, exit.Outside.z);
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] No ship collider found outside the exit. Deck is the outside exit point, ship-local {_local}.");
            }
            _has = true;
            return _local;
        }

        private static bool TrySearch(StartOfRound round, ShipExitResult exit, out Vector3 spot)
        {
            spot = default;
            var ship = round.elevatorTransform;
            var panels = ShipExit.Panels;
            var origin = ship.TransformPoint(exit.Threshold);
            var outward = ship.TransformDirection(exit.Normal);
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
