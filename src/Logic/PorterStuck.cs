using System;

namespace GoodForBusiness.Logic
{
    /// <summary>What a stuck Porter with cargo does next.</summary>
    public enum PorterStuckStep { None, OtherApproach, Spit, SetDown }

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

        public static PorterStuckStep Decide(float noProgressSeconds, bool carrying, bool tooBig, bool triedOther, bool arcClear)
        {
            if (!carrying) return PorterStuckStep.None;
            if (noProgressSeconds >= GiveUpSeconds) return tooBig && arcClear ? PorterStuckStep.Spit : PorterStuckStep.SetDown;
            if (noProgressSeconds >= OtherApproachSeconds && !triedOther) return PorterStuckStep.OtherApproach;
            return PorterStuckStep.None;
        }

        /// <summary>Whether set-down cargo goes back on the pile. It needs a route now and retries left.</summary>
        public static (bool requeue, string why) Requeue(bool routeExists, int retriesUsed, int cap)
        {
            if (!routeExists) return (false, "no route");
            if (retriesUsed >= cap) return (false, "retries used " + retriesUsed + " of " + cap);
            return (true, "retry " + (retriesUsed + 1) + " of " + cap);
        }
    }
}
