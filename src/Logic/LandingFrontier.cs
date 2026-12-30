using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// How far the landing search of one landing has looked, in metres from the hull. A retry starts where the last one ended and goes
    /// farther. At the limit the search is done: it logs that once and retries slowly.
    /// </summary>
    public sealed class LandingFrontier
    {
        public float Limit { get; }
        public float Searched { get; private set; }
        public bool AtLimit => Searched >= Limit;
        private bool _logged;

        public LandingFrontier(float limit) { Limit = Math.Max(0f, limit); }

        /// <summary>Only moves outward. NaN is ignored.</summary>
        public void Advance(float completed)
        {
            if (float.IsNaN(completed)) return;
            Searched = Math.Min(Limit, Math.Max(Searched, completed));
        }

        /// <summary>True once, the first time the limit is reached.</summary>
        public bool TakeLimitLog()
        {
            if (!AtLimit || _logged) return false;
            _logged = true;
            return true;
        }

        /// <summary>Seconds to the next retry: short while the search still widens, slow at the limit.</summary>
        public float RetrySeconds => AtLimit ? RoofRetry.SlowSeconds : RoofRetry.FirstSeconds;

        /// <summary>The search limit: the wide launch limit, cut to the jump limit when super jump is on, then to the edge of the walkable ground (0 or less = unknown).</summary>
        public static float LimitOf(float wide, bool superJump, float jumpLimit, float groundEdge)
        {
            float limit = superJump ? Math.Min(wide, jumpLimit) : wide;
            if (groundEdge > 0f) limit = Math.Min(limit, groundEdge);
            return limit;
        }
    }
}
