using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum ScoutLeg { None, ToMain, Waiting, ToStart }

    public enum ScoutAction { None, GoToDoor, TeleportToDoor, Enter, GoToMain, Wait, GoToStart, TeleportToGoal, FleeInside, TeleportHome, HoldBack }

    public struct ScoutInput
    {
        /// <summary>The outside and gate rules. They are the Lantern rules, so the door crossing exists once. IsLantern is set by the route.</summary>
        public LanternInput Trip;
        public bool IsScout;
        public ScoutLeg Leg;
        /// <summary>Distance in metres to the goal of the current leg.</summary>
        public float DistanceToGoal;
        public float SecondsInLeg;
        public float WaitSeconds;
        /// <summary>A player is close enough to see the slime vanish.</summary>
        public bool PlayerNearby;
    }

    /// <summary>Route rules for a grown Scout Slime. The game code only reads the answer.</summary>
    public static class ScoutRoute
    {
        public const float ArriveRadius = 3f;
        /// <summary>A Scout on another level than its goal has not arrived, however near the flat distance is.</summary>
        public const float SameLevelMeters = 2.5f;

        /// <summary>The distance the route reads for arrival: the flat distance, or never when the levels differ.</summary>
        public static float LegDistance(float flat, float dy) => System.Math.Abs(dy) > SameLevelMeters ? float.MaxValue : flat;
        /// <summary>A leg that does not end in this time is stuck.</summary>
        public const float StuckSeconds = 240f;

        /// <summary>The fire exit id: the lowest id of 1 or more. 0 means there is none, so the main entrance is used.</summary>
        public static int PickEntrance(IReadOnlyList<int> ids)
        {
            int best = 0;
            if (ids == null) return best;
            foreach (var id in ids)
                if (id >= 1 && (best == 0 || id < best)) best = id;
            return best;
        }

        public static ScoutAction Decide(ScoutInput i)
        {
            if (!i.IsScout) return ScoutAction.None;
            var trip = i.Trip;
            trip.IsLantern = true;
            trip.InsideRoute = true;
            switch (LanternTrip.Decide(trip))
            {
                case LanternAction.GoToDoor: return ScoutAction.GoToDoor;
                case LanternAction.TeleportToDoor: return ScoutAction.TeleportToDoor;
                case LanternAction.Enter: return ScoutAction.Enter;
                case LanternAction.FleeInside: return ScoutAction.FleeInside;
                case LanternAction.HoldBack: return ScoutAction.HoldBack;
                case LanternAction.TeleportHome: return ScoutAction.TeleportHome;
                case LanternAction.Wander: return Inside(i);
                default: return ScoutAction.None;
            }
        }

        private static ScoutAction Inside(ScoutInput i)
        {
            bool stuck = i.SecondsInLeg >= StuckSeconds && !i.PlayerNearby;
            switch (i.Leg)
            {
                case ScoutLeg.Waiting:
                    return i.SecondsInLeg >= i.WaitSeconds ? ScoutAction.GoToStart : ScoutAction.Wait;
                case ScoutLeg.ToStart:
                    if (i.DistanceToGoal <= ArriveRadius) return ScoutAction.GoToMain; // walk the route again
                    return stuck ? ScoutAction.TeleportToGoal : ScoutAction.GoToStart;
                default: // None (just came in) or ToMain
                    if (i.Leg == ScoutLeg.ToMain && i.DistanceToGoal <= ArriveRadius) return ScoutAction.Wait;
                    return i.Leg == ScoutLeg.ToMain && stuck ? ScoutAction.TeleportToGoal : ScoutAction.GoToMain;
            }
        }
    }
}
