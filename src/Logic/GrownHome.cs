using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>One facility entrance with its distance from the slime. NavMeters is null when the indoor nav mesh has no route.</summary>
    public readonly struct EntranceOption
    {
        public readonly int Id;
        public readonly float? NavMeters;
        public readonly float FlatMeters;

        public EntranceOption(int id, float? navMeters, float flatMeters)
        {
            Id = id;
            NavMeters = navMeters;
            FlatMeters = flatMeters;
        }
    }

    /// <summary>What a grown-inside slime does next on its trip out of the facility.</summary>
    public enum GrownHomeStep { Walk, Exit, Climb, Waypoint, OtherDoor, Teleport }

    /// <summary>The facts one tick of the trip home decides on.</summary>
    public struct GrownHomeInput
    {
        public float DistanceToDoor;
        /// <summary>Flat distance to the nearest inside door point of any entrance.</summary>
        public float NearestInsideDoorMeters;
        public bool StallDue;
        public bool RealClimb;
        public int WaypointsTried;
        public bool OtherDoorAvailable;
        public bool OnOtherDoor;
        public float NoProgressSeconds;
    }

    /// <summary>
    /// A slime that grows inside the facility walks to the nearest entrance, leaves by it and goes home outdoors.
    /// This holds the decisions and the log text. No Unity types.
    /// </summary>
    public static class GrownHome
    {
        /// <summary>Within this distance of the inside door point the slime is at the door and leaves.</summary>
        public const float ArriveMeters = 3f;
        /// <summary>A stalled slime this near any inside door point uses that door.</summary>
        public const float DoorUseMeters = 5f;
        /// <summary>Seconds with no gain toward the door before the teleport to the ship.</summary>
        public const float TeleportSeconds = 60f;
        /// <summary>The gain in metres that counts as progress.</summary>
        public const float ProgressMeters = 1f;
        /// <summary>Waypoints tried toward one door before the other door.</summary>
        public const int MaxWaypoints = 2;

        /// <summary>The id of the nearest entrance by nav length (flat distance when none has a route). -1 when the list is empty.</summary>
        public static int PickNearest(IList<EntranceOption> list, int exclude = -1)
        {
            int best = -1;
            bool bestNav = false;
            float bestDist = float.PositiveInfinity;
            foreach (var e in list)
            {
                if (e.Id == exclude) continue;
                bool nav = e.NavMeters.HasValue;
                float d = nav ? e.NavMeters!.Value : e.FlatMeters;
                if (best < 0 || (nav && !bestNav) || (nav == bestNav && d < bestDist))
                {
                    best = e.Id; bestNav = nav; bestDist = d;
                }
            }
            return best;
        }

        public static string Label(int id) => id == 0 ? "main entrance" : "fire exit " + id.ToString(CultureInfo.InvariantCulture);

        public static GrownHomeStep Decide(GrownHomeInput i)
        {
            if (i.DistanceToDoor <= ArriveMeters) return GrownHomeStep.Exit;
            bool stuck = i.StallDue || i.NoProgressSeconds >= TeleportSeconds;
            if (stuck && i.NearestInsideDoorMeters <= DoorUseMeters) return GrownHomeStep.Exit;
            if (i.NoProgressSeconds >= TeleportSeconds) return GrownHomeStep.Teleport;
            if (!i.StallDue) return GrownHomeStep.Walk;
            if (i.RealClimb) return GrownHomeStep.Climb;
            if (i.WaypointsTried < MaxWaypoints) return GrownHomeStep.Waypoint;
            if (i.OtherDoorAvailable && !i.OnOtherDoor) return GrownHomeStep.OtherDoor;
            return GrownHomeStep.Waypoint;
        }

        public static string GoingHomeLine(string kind, string via) => $"Slime grown inside, going home ({kind}): via {via}";

        public static string StallLine(string kind, GrownHomeStep step, string via) =>
            $"Slime grown inside, stalled ({kind}): {(step == GrownHomeStep.OtherDoor ? "trying the other entrance" : step == GrownHomeStep.Climb ? "jumping a climb" : step == GrownHomeStep.Exit ? "using the door" : "trying another route")} to the {via}";

        public static string TeleportLine(string kind, float seconds, string why, float distance, string via) =>
            $"Slime grown inside, teleport home ({kind}): no progress for {seconds.ToString("0", CultureInfo.InvariantCulture)} s, {why}, {distance.ToString("0.0", CultureInfo.InvariantCulture)} m from the {via}";
    }

    /// <summary>Tracks the best distance to the door. A new best by <see cref="GrownHome.ProgressMeters"/> restarts the clock.</summary>
    public sealed class ProgressWatch
    {
        private float _best = float.PositiveInfinity;
        private float _since;

        /// <summary>Starts or restarts at a distance. A change of door does this and does not count as progress.</summary>
        public void Seed(float time, float distance)
        {
            _best = distance;
            _since = time;
        }

        public void Note(float time, float distance)
        {
            if (distance <= _best - GrownHome.ProgressMeters)
            {
                _best = distance;
                _since = time;
            }
        }

        public float NoProgressSeconds(float time) => time - _since;
    }
}
