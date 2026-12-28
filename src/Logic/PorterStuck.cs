using System;

namespace GoodForBusiness.Logic
{
    /// <summary>What a stuck Porter with cargo does next.</summary>
    public enum PorterStuckStep { None, OtherApproach, SpitHere, MoveCloser, LastResort }

    /// <summary>Tracks the seconds since a slime last got 1 m closer to its goal. A flee or hold pauses it.</summary>
    public sealed class CargoProgressWatch
    {
        public const float StepMeters = 1f;
        private float _best = float.MaxValue, _since = -1f, _last = -1f;

        public void Reset() { _best = float.MaxValue; _since = -1f; _last = -1f; }

        /// <summary>Seconds without progress. While paused, the time does not count.</summary>
        public float Tick(float now, float distToGoal, bool paused)
        {
            if (_since < 0f) { _since = now; _best = distToGoal; _last = now; return 0f; }
            if (paused) _since += now - _last;
            _last = now;
            if (distToGoal <= _best - StepMeters) { _best = distToGoal; _since = now; }
            return Math.Max(0f, now - _since);
        }
    }

    /// <summary>Pure rules for a Porter that carries cargo to the ship and does not get there.</summary>
    public static class PorterStuck
    {
        public const float OtherApproachSeconds = 10f;
        public const float GiveUpSeconds = 30f;
        public const int RetryCap = 2;

        /// <summary>How far from the doorway threshold a too-big Porter spits from where it stands, in metres.</summary>
        public const float SpitReachMeters = 25f;
        /// <summary>How many times a far, stuck Porter moves closer before it gives up.</summary>
        public const int MoveCap = 2;

        public struct Input
        {
            public float NoProgressSeconds;
            public bool Carrying, TooBig, TriedOther, OtherRoute, StandRoute;
            public float DoorMeters;
            public int MovesUsed;
        }

        public static PorterStuckStep Decide(Input i)
        {
            if (!i.Carrying) return PorterStuckStep.None;
            bool reach = i.DoorMeters <= SpitReachMeters;
            if (!i.TooBig)
            {
                if (i.NoProgressSeconds >= GiveUpSeconds) return PorterStuckStep.LastResort;
                if (i.NoProgressSeconds >= OtherApproachSeconds && !i.TriedOther) return PorterStuckStep.OtherApproach;
                return PorterStuckStep.None;
            }
            if (!i.StandRoute && !i.OtherRoute && reach) return PorterStuckStep.SpitHere;
            if (i.NoProgressSeconds >= GiveUpSeconds) return reach ? PorterStuckStep.SpitHere : PorterStuckStep.LastResort;
            if (i.NoProgressSeconds >= OtherApproachSeconds)
            {
                if (!i.TriedOther && i.OtherRoute) return PorterStuckStep.OtherApproach;
                if (reach) return PorterStuckStep.SpitHere;
                if (i.MovesUsed < MoveCap) return PorterStuckStep.MoveCloser;
            }
            return PorterStuckStep.None;
        }

        public static string SpitHereLine(float meters) =>
            "Porter Slime: spits its cargo from " + meters.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m (stuck)";

        public static string LastResortLine(string item) => "Porter Slime: last resort, " + item + " goes on the ship floor (stuck by the ship door)";

        /// <summary>Whether set-down cargo goes back on the pile. It needs a route now and retries left.</summary>
        public static (bool requeue, string why) Requeue(bool routeExists, int retriesUsed, int cap)
        {
            if (!routeExists) return (false, "no route");
            if (retriesUsed >= cap) return (false, "retries used " + retriesUsed + " of " + cap);
            return (true, "retry " + (retriesUsed + 1) + " of " + cap);
        }
    }
}
