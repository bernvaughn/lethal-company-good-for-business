using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>The collider shapes that Unity's ClosestPoint accepts or refuses.</summary>
    public enum ColliderShape { Box, Sphere, Capsule, Mesh, Terrain, Wheel, Other }

    /// <summary>Unity refuses Collider.ClosestPoint on any shape but Box, Sphere, Capsule and a convex Mesh. It logs a warning and answers wrongly.</summary>
    public static class ClosestPointRule
    {
        public static bool Supported(ColliderShape shape, bool convex) =>
            shape == ColliderShape.Box || shape == ColliderShape.Sphere || shape == ColliderShape.Capsule || (shape == ColliderShape.Mesh && convex);
    }

    /// <summary>A crowded ship is a normal state. A slime with no place to go waits, then tries again later.</summary>
    public sealed class CrowdBackoff
    {
        public const double MinSeconds = 5.0, MaxSeconds = 10.0, Growth = 1.25;
        private double _until = double.NegativeInfinity;
        private int _neighboursAtFail;

        /// <summary>Failed searches in a row.</summary>
        public int Streak { get; private set; }

        /// <summary>The wait for the nth failure (1-based) before the random spread, in seconds.</summary>
        public static double BaseWait(int streak) =>
            Math.Min(MaxSeconds, Math.Max(MinSeconds, MinSeconds * Math.Pow(Growth, Math.Max(0, streak - 1))));

        /// <summary>Records a failed search. rand01 spreads the wait so slimes do not all search in one frame.</summary>
        public double Fail(double now, double rand01, int neighbours)
        {
            Streak++;
            double wait = BaseWait(Streak) * (0.85 + 0.3 * Math.Max(0.0, Math.Min(1.0, rand01)));
            wait = Math.Max(MinSeconds, Math.Min(MaxSeconds, wait));
            _until = now + wait;
            _neighboursAtFail = neighbours;
            return wait;
        }

        /// <summary>True while the slime rests: the wait is not over and no neighbour has left.</summary>
        public bool Blocks(double now, int neighboursNow) => now < _until && neighboursNow >= _neighboursAtFail;

        public void Success() { Streak = 0; _until = double.NegativeInfinity; }
    }

    /// <summary>Which refusals count as a crowd, not as a stuck slime.</summary>
    public static class CrowdRules
    {
        public static bool IdleAboard(bool idle, bool aboard, bool travelJob, bool hasJobGoal) =>
            idle && aboard && !travelJob && !hasJobGoal;

        public static bool IsCrowdRefusal(bool aboard, bool tooBig, bool hasGoalOutside, bool hasJob, bool atRamp, bool returning, HopRefusal refusal)
        {
            if (tooBig || hasJob) return false;
            if (refusal != HopRefusal.OtherSlime && refusal != HopRefusal.DoorKeepOut) return false;
            if (returning) return atRamp;
            return aboard && !hasGoalOutside;
        }
    }

    /// <summary>One synchronous search on the host. Nested probes share the caller's deadline.</summary>
    public readonly struct DriveDeadline
    {
        public const double LimitMs = 4;
        private readonly long _end;
        public DriveDeadline(long start, long frequency)
        {
            _end = start + (long)(frequency * LimitMs / 1000);
        }

        public bool Over(long now) => _end != 0 && now >= _end;

        [ThreadStatic] private static DriveDeadline _current;
        public static DriveDeadline Current { get => _current; set => _current = value; }
        public static bool Expired => _current.Over(System.Diagnostics.Stopwatch.GetTimestamp());
    }

    /// <summary>One time budget per frame for heavy searches, shared by all slimes. A waiting slime keeps its place in the queue.</summary>
    public sealed class SearchTurns
    {
        public const int StaleFrames = 3;
        private readonly FrameBudget _budget;
        private readonly List<(ulong id, int seen, int first)> _queue = new List<(ulong, int, int)>();
        private int _frame = -1, _ranThisFrame;

        /// <param name="budgetMs">The ms searches may take in one frame.</param>
        /// <param name="shared">The frame budget to charge. Pass the think budget's, so searches, AI intervals and checks add up to one cap.</param>
        /// <param name="maxWaitFrames">A hop decision that waited this long runs anyway, so the hop rhythm holds.</param>
        public SearchTurns(double budgetMs = 3.0, FrameBudget? shared = null, int maxWaitFrames = ThinkBudget.HopDecisionWait)
        {
            BudgetMs = budgetMs;
            _budget = shared ?? new FrameBudget();
            MaxWaitFrames = maxWaitFrames;
        }

        public double BudgetMs { get; }
        public int MaxWaitFrames { get; }
        public int Waiting => _queue.Count;

        /// <summary>True when this slime may search now. Turns go in asking order. At least one search runs per frame, so nothing starves.</summary>
        public bool TryBegin(ulong id, int frame)
        {
            if (frame != _frame)
            {
                _frame = frame;
                _ranThisFrame = 0;
                // Evict slimes that left the queue without another drive tick.
                for (int i = _queue.Count - 1; i >= 0; i--)
                    if (frame - _queue[i].seen > StaleFrames) _queue.RemoveAt(i);
            }
            // Avoid allocating predicates in the per-hop path.
            int pos = -1;
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].id != id) continue;
                pos = i;
                break;
            }
            if (pos < 0)
            {
                _queue.Add((id, frame, frame));
                pos = _queue.Count - 1;
            }
            else _queue[pos] = (id, frame, _queue[pos].first);
            bool overdue = frame - _queue[pos].first >= MaxWaitFrames;
            bool canRun = _ranThisFrame == 0 || _budget.Remaining(frame, BudgetMs) > 0.0;
            if (!overdue && (pos != 0 || !canRun)) return false;
            _queue.RemoveAt(pos);
            _ranThisFrame++;
            return true;
        }

        /// <summary>Charges the time of a finished search to this frame.</summary>
        public void End(int frame, double ms) => _budget.Spend(frame, ms);

        /// <summary>A slime that no longer wants to search leaves the queue.</summary>
        public void Cancel(ulong id)
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].id != id) continue;
                _queue.RemoveAt(i);
                return;
            }
        }
    }

    /// <summary>Spreads the AI intervals of slimes over frames. The shared <see cref="ThinkBudget"/> decides when one runs.</summary>
    public static class AiStagger
    {
        public const int MaxWaitFrames = ThinkBudget.AiIntervalWait;

        /// <summary>A fixed phase in [0, interval) from the slime's id.</summary>
        public static double Offset(ulong id, double interval)
        {
            ulong h = id * 11400714819323198485UL;
            return interval * ((h >> 11) / (double)(1UL << 53));
        }
    }
}
