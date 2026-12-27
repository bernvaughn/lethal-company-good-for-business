using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The real exit opening of the ship in use, found at run time and cached per ship. Ship-local. The place comes from the walk map
    /// (where the route out leaves the room); the width comes from raycasts to the jambs. A measure that breaks a sanity rule
    /// is not used: the walk-map point with a default width is.
    /// </summary>
    internal static class ShipDoorway
    {
        private static Transform? _ship;
        private static bool _has;
        private static ShotDoorway _doorway;
        private static float _jamb;
        private static bool _legacyLogged;

        /// <summary>How the doorway was found. For the log.</summary>
        public static string Measure { get; private set; } = "";

        /// <summary>The measured opening width of the ship, when the jamb raycast was used and passed the rules.</summary>
        public static bool TryJambWidth(Transform? ship, out float width)
        {
            width = _jamb;
            return ship != null && _ship == ship && _has && _jamb > 0f;
        }

        public static ShotDoorway Get(StartOfRound round, HangarShipDoor door)
        {
            var ship = round.elevatorTransform;
            if (_ship == ship && _has) return _doorway;
            var ex = ShipWalkMap.Exit(round);
            if (ex != null && ex.Found) return FromWalkMap(round, door, ship, ex);
            return Legacy(round, door, ship);
        }

        private static ShotDoorway FromWalkMap(StartOfRound round, HangarShipDoor door, Transform ship, ExitCrossingResult ex)
        {
            var panels = door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            var cross = new Vector3(ex.Point.X, ex.Point.Y, ex.Point.Z);
            var normal = new Vector3(ex.DirX, 0f, ex.DirZ);
            var lateral = new Vector3(-normal.z, 0f, normal.x);
            float floorY = cross.y;

            // The narrowest gap between the jambs at three heights.
            var jambs = new System.Collections.Generic.List<(float left, float right)>();
            foreach (float h in new[] { 0.5f, 1f, 1.5f })
            {
                var o = ship.TransformPoint(new Vector3(cross.x, floorY + h, cross.z));
                var lw = ship.TransformDirection(lateral).normalized;
                if (ShipDoorGauge.NearestSolid(round, o, -lw, panels, out float l) && ShipDoorGauge.NearestSolid(round, o, lw, panels, out float r)) jambs.Add((l, r));
            }
            bool measured = ExitRules.Narrowest(jambs, out float bestGap, out float bestOffset);
            var centre = cross + lateral * bestOffset;
            string? broke = null;
            if (!measured) broke = "no jamb hit";
            else broke = ExitRules.Check(bestGap, Mathf.Abs(bestOffset), 1f);

            float width, half;
            string method;
            if (broke == null)
            {
                width = bestGap; half = bestGap * 0.5f;
                method = "jamb raycast";
                _jamb = width;
            }
            else
            {
                centre = cross;
                half = ExitRules.DefaultHalfWidth;
                width = half * 2f;
                method = "walk-map crossing, default width";
                _jamb = 0f;
            }

            // The header: the lowest solid above either jamb.
            float top = floorY + 2.4f, lowest = float.MaxValue;
            foreach (float side in new[] { -1f, 1f })
            {
                var o = ship.TransformPoint(new Vector3(centre.x, floorY + 1f, centre.z) + lateral * (side * Mathf.Max(0.1f, half - 0.15f)));
                foreach (var h in Physics.RaycastAll(o, Vector3.up, 4f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.isTrigger || (panels != null && h.collider.transform.IsChildOf(panels))) continue;
                    lowest = Mathf.Min(lowest, h.distance);
                }
            }
            if (lowest < float.MaxValue) top = floorY + 1f + lowest;
            top = Mathf.Max(top, floorY + 2f);

            _ship = ship;
            _doorway = new ShotDoorway(new P3(centre.x, floorY + 1f, centre.z), normal.x, normal.z, half, floorY, top);
            _has = true;
            Measure = method;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship doorway found ({method}): ship-local centre ({centre.x:0.00}, {floorY + 1f:0.00}, {centre.z:0.00}), normal ({normal.x:0.00}, {normal.z:0.00}), half width {half:0.00} m, floor y {floorY:0.00}, top y {top:0.00}."
                + (broke != null ? $" Rejected: {broke}." : "") + $" Walk-map crossing ({cross.x:0.00}, {cross.z:0.00}).");
            return _doorway;
        }

        /// <summary>No walk map or no exit on it: the point of the door object and the outside door point. Not cached.</summary>
        private static ShotDoorway Legacy(StartOfRound round, HangarShipDoor door, Transform ship)
        {
            var panels = door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            var centreW = door.transform.position + Vector3.up;
            var centre = ship.InverseTransformPoint(centreW);
            Vector3 outward = door.outsideDoorPoint != null
                ? ship.InverseTransformPoint(door.outsideDoorPoint.position) - centre
                : ship.InverseTransformDirection(door.transform.forward);
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = ship.InverseTransformDirection(door.transform.forward);
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = Vector3.right;
            outward.Normalize();

            float floorY = centre.y - 1f;
            float best = float.MaxValue;
            foreach (var h in Physics.RaycastAll(centreW, Vector3.down, 6f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.isTrigger || (panels != null && h.collider.transform.IsChildOf(panels))) continue;
                if (h.distance < best) { best = h.distance; floorY = ship.InverseTransformPoint(h.point).y; }
            }
            float width = ShipDoorGauge.Width;
            float half = width > 0f ? width * 0.5f : ExitRules.DefaultHalfWidth;
            Measure = "door object (no walk map)";
            if (!_legacyLogged)
            {
                _legacyLogged = true;
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship doorway found ({Measure}): ship-local centre {centre}, normal ({outward.x:0.00}, {outward.z:0.00}), half width {half:0.00} m, floor y {floorY:0.00}.");
            }
            return new ShotDoorway(new P3(centre.x, centre.y, centre.z), outward.x, outward.z, half, floorY, floorY + 2.5f);
        }
    }
}
