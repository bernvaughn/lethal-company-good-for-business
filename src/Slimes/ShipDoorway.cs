using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The real doorway of the ship in use, found at run time from the door panels and the outside door point, and cached per
    /// ship. Ship-local. The same source as <see cref="ShipDoorGauge"/>.
    /// </summary>
    internal static class ShipDoorway
    {
        private static Transform? _ship;
        private static bool _has;
        private static ShotDoorway _doorway;

        public static ShotDoorway Get(StartOfRound round, HangarShipDoor door)
        {
            var ship = round.elevatorTransform;
            if (_ship == ship && _has) return _doorway;
            _ship = ship;
            var panels = door.shipDoorsAnimator != null ? door.shipDoorsAnimator.transform : null;
            Bounds? pb = null;
            if (panels != null)
                foreach (var r in panels.GetComponentsInChildren<Renderer>())
                {
                    if (pb == null) pb = r.bounds;
                    else { var b = pb.Value; b.Encapsulate(r.bounds); pb = b; }
                }
            string method = pb.HasValue ? "door panel bounds" : "door object";
            var centreW = pb.HasValue ? pb.Value.center : door.transform.position + Vector3.up;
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
            var hits = Physics.RaycastAll(centreW, Vector3.down, 6f, round.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.isTrigger || (panels != null && h.collider.transform.IsChildOf(panels))) continue;
                if (h.distance < best) { best = h.distance; floorY = ship.InverseTransformPoint(h.point).y; }
            }
            float height = pb.HasValue ? Mathf.Max(2f, pb.Value.size.y) : 2.5f;
            float width = ShipDoorGauge.Width;
            float half = width > 0f ? width * 0.5f : 0.8f;
            _doorway = new ShotDoorway(new P3(centre.x, centre.y, centre.z), outward.x, outward.z, half, floorY, floorY + height);
            _has = true;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] Ship doorway found ({method}): ship-local centre {centre}, normal ({outward.x:0.00}, {outward.z:0.00}), half width {half:0.00} m, floor y {floorY:0.00}, top y {floorY + height:0.00}.");
            return _doorway;
        }
    }
}
