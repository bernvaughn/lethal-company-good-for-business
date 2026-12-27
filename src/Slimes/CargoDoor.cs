using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>The ship doorway as a too-big slime needs it, in world space.</summary>
    internal struct CargoDoorInfo
    {
        public Vector3 Threshold, Outward, Lateral, Stand;
        public float HalfWidth;
        public string Source;
    }

    /// <summary>
    /// The one place that says where the ship doorway is for cargo. It uses <see cref="ShipDoorway"/> now.
    /// When the single door position (ShipExit) is merged, only this file switches to it.
    /// </summary>
    internal static class CargoDoor
    {
        /// <summary>How far the slime stands from the doorway, in body radii plus this many metres.</summary>
        private const float StandOff = 1f;

        public static bool TryGet(BusinessGooAI goo, StartOfRound round, out CargoDoorInfo info)
        {
            info = default;
            var door = ShipClearance.Door;
            var ship = round != null ? round.elevatorTransform : null;
            if (door == null || ship == null) return false;
            var dw = ShipDoorway.Get(round!, door);
            var threshold = ship.TransformPoint(new Vector3(dw.Centre.X, dw.Bottom, dw.Centre.Z));
            var outward = ship.TransformDirection(new Vector3(dw.NormalX, 0f, dw.NormalZ));
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) return false;
            outward.Normalize();
            var stand = threshold + outward * (EquipmentDrop.BodyRadius(goo) + StandOff);
            if (NavMesh.SamplePosition(stand, out var hit, 3f, NavMesh.AllAreas)) stand = hit.position;
            else if (door.outsideDoorPoint != null) stand = door.outsideDoorPoint.position;
            info = new CargoDoorInfo
            {
                Threshold = threshold,
                Outward = outward,
                Lateral = new Vector3(-outward.z, 0f, outward.x),
                Stand = stand,
                HalfWidth = dw.HalfWidth,
                Source = "ShipDoorway (" + ShipDoorway.Measure + ")",
            };
            return true;
        }
    }
}
