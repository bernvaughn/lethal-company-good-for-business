using System;

namespace GoodForBusiness.Logic
{
    public enum LeaveStep { None, Wait, Launch, CannotLeave }

    public enum LeaveReason { NoWalkRoute, StuckLeaving }

    public struct LeaveInput
    {
        public bool LaunchOn, Aboard, TooBig, GoalOutside, Landed, DoorOpen;
        /// <summary>The slime is walking out (mode Out or ToDoor).</summary>
        public bool Leaving;
        public bool InShipPhase, Recall;
        /// <summary>Floating, captured, in the facility, launching, hopping or on an errand in progress.</summary>
        public bool Busy;
        public bool HasWalkRoute;
        public float StalledSeconds;
        public bool GaveUpLeaving;
        public float SecondsSinceLastLeaveLaunch;
    }

    /// <summary>Pure rule: a slime aboard with a goal outside and no way to walk out leaves by a door launch.</summary>
    public static class LeaveByLaunch
    {
        public const float StallSeconds = 12f;
        public const float StallMeters = 0.5f;
        public const float Cooldown = 10f;

        /// <summary>Why a leave launch must wait for the ship, or null when the ship is landed with the door open and no recall.</summary>
        public static string? ShipWhy(bool landed, bool doorOpen, bool inShipPhase, bool recall)
            => inShipPhase ? "ship in orbit" : recall ? "recall" : !landed ? "ship not landed" : !doorOpen ? "door shut" : null;

        public static (LeaveStep step, LeaveReason reason, string why) Decide(LeaveInput i)
        {
            if (i.TooBig || !i.Aboard || !i.GoalOutside || i.InShipPhase || i.Recall) return (LeaveStep.None, LeaveReason.NoWalkRoute, "");
            if (!i.LaunchOn) return (LeaveStep.CannotLeave, LeaveReason.NoWalkRoute, "launch is off");
            if (!i.Landed || !i.DoorOpen) return (LeaveStep.Wait, LeaveReason.NoWalkRoute, "ship not landed or door shut");
            if (i.Busy) return (LeaveStep.Wait, LeaveReason.NoWalkRoute, "busy");
            if (i.SecondsSinceLastLeaveLaunch < Cooldown) return (LeaveStep.Wait, LeaveReason.NoWalkRoute, "cooling down");
            if (!i.HasWalkRoute) return (LeaveStep.Launch, LeaveReason.NoWalkRoute, "no walk route");
            if (i.GaveUpLeaving || (i.Leaving && i.StalledSeconds >= StallSeconds)) return (LeaveStep.Launch, LeaveReason.StuckLeaving, "stuck leaving");
            return (LeaveStep.None, LeaveReason.NoWalkRoute, "");
        }
    }

    /// <summary>Tracks the best flat distance to the exit. Stalled means no gain of <see cref="LeaveByLaunch.StallMeters"/> in <see cref="LeaveByLaunch.StallSeconds"/>.</summary>
    public sealed class LeaveStall
    {
        private float _best = float.MaxValue, _since = -1f;

        public void Reset() { _best = float.MaxValue; _since = -1f; }

        public void Note(float now, float distance)
        {
            if (_since < 0f || distance < _best - LeaveByLaunch.StallMeters) { _best = Math.Min(_best, distance); _since = now; }
        }

        public float Stalled(float now) => _since < 0f ? 0f : now - _since;
    }
}
