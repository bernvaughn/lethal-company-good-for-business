using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// How long a slime waits before it searches for a floor jump again. A search that finds nothing waits longer each time
    /// (1, 2, 4, 8 s, capped). A jump or a new target starts over. The search is ray casts on every landing spot, so idle slimes
    /// must not repeat it every second.
    /// </summary>
    public sealed class FloorSearchBackoff
    {
        public const float First = 1f, Cap = 8f;
        private int _failures;

        public int Failures => _failures;

        /// <summary>The wait after the n-th failed search in a row (1-based).</summary>
        public static float WaitFor(int failures) => failures <= 0 ? First : Math.Min(Cap, First * (float)Math.Pow(2, failures - 1));

        /// <summary>Notes a search that found nothing. Returns how long to wait for the next one.</summary>
        public float Failed() { _failures++; return WaitFor(_failures); }

        public void Reset() => _failures = 0;
    }

    /// <summary>At most <see cref="PerFrame"/> floor jump searches start in one frame, across the whole herd.</summary>
    public sealed class FloorSearchGate
    {
        public const int PerFrame = 2;
        /// <summary>How long a slime that was turned away waits. Slimes are turned away in turn, so the wait is short.</summary>
        public const float RetrySeconds = 0.1f;
        private int _frame = -1, _count;

        public bool TryBegin(int frame)
        {
            if (frame != _frame) { _frame = frame; _count = 0; }
            if (_count >= PerFrame) return false;
            _count++;
            return true;
        }
    }
}
