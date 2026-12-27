using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host side of the shut-door rule (see <see cref="DoorGate"/>). While the ship door is shut, no slime crosses the doorway
    /// except by an intended passage. Every movement kind asks <see cref="Blocks"/> before it moves, and logs a crossing with its cause.
    /// </summary>
    internal static class ShipDoorGate
    {
        public static bool IsShut(StartOfRound? round) =>
            round != null && DoorGate.Shut(round.inShipPhase, round.shipHasLanded, round.hangarDoorsClosed, round.shipIsLeaving);

        private static bool TryWay(StartOfRound? round, out ShotDoorway way)
        {
            way = default;
            if (round == null || round.elevatorTransform == null) return false;
            var exit = ShipExit.Get(round);
            if (exit == null) return false;
            way = exit.GateDoorway;
            return true;
        }

        private static P3 Local(StartOfRound round, Vector3 world)
        {
            var l = round.elevatorTransform.InverseTransformPoint(world);
            return new P3(l.x, l.y, l.z);
        }

        /// <summary>True when a move of this cause from one world point to another must be refused: the door is shut and the path crosses the doorway.</summary>
        public static bool Blocks(StartOfRound? round, Vector3 fromWorld, Vector3 toWorld, DoorCross cause, bool log = true)
        {
            if (round == null || !IsShut(round) || DoorGate.Allowed(cause, true)) return false;
            if (!TryWay(round, out var way)) return false;
            var a = Local(round, fromWorld);
            var b = Local(round, toWorld);
            if (!DoorGate.Crosses(a, b, way)) return false;
            if (log && GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {DoorGate.RefusalLine(cause, a, b)}");
            return true;
        }

        /// <summary>True when the world point is on the outer deck and the door is shut: not a target for a wander or a nudge.</summary>
        public static bool IsOuterSpot(Vector3 world)
        {
            var round = StartOfRound.Instance;
            if (round == null || !IsShut(round) || !TryWay(round, out var way)) return false;
            return DoorGate.IsOuter(Local(round, world), way);
        }

        /// <summary>True when the point is outside the door plane at the doorway, whatever the door state.</summary>
        public static bool OutsideDoorway(StartOfRound round, Vector3 world) =>
            TryWay(round, out var way) && DoorGate.IsOuter(Local(round, world), way);

        /// <summary>Logs a doorway crossing with its cause, when the path crossed the plane. Any door state.</summary>
        public static void Note(StartOfRound? round, Vector3 fromWorld, Vector3 toWorld, DoorCross cause)
        {
            if (round == null || !GoodForBusinessPlugin.ModConfig.DebugLogging.Value || !TryWay(round, out var way)) return;
            var a = Local(round, fromWorld);
            var b = Local(round, toWorld);
            if (!DoorGate.Crosses(a, b, way)) return;
            GoodForBusinessPlugin.Log.LogInfo($"[GoodForBusiness] {DoorGate.Line(cause, DoorGate.Outward(a, way), a, b)}");
        }
    }
}
