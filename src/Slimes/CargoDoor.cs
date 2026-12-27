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
    /// The one place that says where the ship doorway is for cargo. It reads <see cref="ShipExit"/>.
    /// </summary>
    internal static class CargoDoor
    {
        /// <summary>How far the slime stands from the doorway, in body radii plus this many metres.</summary>
        private const float StandOff = 1f;

        public static bool TryGet(BusinessGooAI goo, StartOfRound round, out CargoDoorInfo info)
        {
            info = default;
            var ship = round != null ? round.elevatorTransform : null;
            var exit = ShipExit.Get(round);
            if (exit == null || ship == null) return false;
            var dw = exit.Doorway;
            var threshold = ship.TransformPoint(exit.Threshold);
            var outward = ship.TransformDirection(exit.Normal);
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) return false;
            outward.Normalize();
            var stand = threshold + outward * (EquipmentDrop.BodyRadius(goo) + StandOff);
            if (NavMesh.SamplePosition(stand, out var hit, 3f, NavMesh.AllAreas)) stand = hit.position;
            else stand = ship.TransformPoint(exit.Outside);
            info = new CargoDoorInfo
            {
                Threshold = threshold,
                Outward = outward,
                Lateral = new Vector3(-outward.z, 0f, outward.x),
                Stand = stand,
                HalfWidth = dw.HalfWidth,
                Source = "ShipExit (" + exit.Source + ")",
            };
            return true;
        }
    }
}
