using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum TripDoorMode { Jump, Walk, Stage }

    public readonly struct TripDoorOption
    {
        public readonly int Id;
        public readonly float StraightMeters;
        public readonly bool Walkable;

        public TripDoorOption(int id, float straightMeters, bool walkable) { Id = id; StraightMeters = straightMeters; Walkable = walkable; }
    }

    /// <summary>
    /// Which outside door a trip uses. A door past the jump limit is no choice unless the slime can walk to it.
    /// Two slimes may share a door. No Unity types.
    /// </summary>
    public static class TripDoor
    {
        /// <summary>The preferred door when it is within the limit or walkable. Else the nearest door within the limit. Else stage: walk and jump from nearer.</summary>
        public static TripDoorMode Pick(IReadOnlyList<TripDoorOption> doors, float jumpLimit, int preferredId, out int id)
        {
            id = preferredId;
            foreach (var d in doors)
                if (d.Id == preferredId && d.StraightMeters <= jumpLimit) return TripDoorMode.Jump;
            foreach (var d in doors)
                if (d.Id == preferredId && d.Walkable) return TripDoorMode.Walk;
            bool found = false;
            float best = float.MaxValue;
            foreach (var d in doors)
            {
                if (d.StraightMeters > jumpLimit || d.StraightMeters >= best) continue;
                best = d.StraightMeters;
                id = d.Id;
                found = true;
            }
            if (found) return TripDoorMode.Jump;
            id = preferredId;
            return TripDoorMode.Stage;
        }
    }
}
