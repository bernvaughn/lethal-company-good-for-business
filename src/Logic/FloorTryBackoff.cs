using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The wait between floor jump searches. A refused search doubles the wait: 1, 2, 4, then 8 s. A jump or a new target resets it.
    /// Replaces a fixed 1 s wait that made a slime with no clear landing search once a second for as long as it stood there.
    /// </summary>
    public sealed class FloorTryBackoff
    {
        public const float First = 1f, Cap = 8f;
        private int _refusals;
        private float _until;

        public int Refusals => _refusals;
        public static float WaitFor(int refusals) => refusals <= 0 ? First : Math.Min(Cap, First * (float)Math.Pow(2, refusals - 1));

        /// <summary>A search is allowed at this time.</summary>
        public bool Allowed(float now) => now >= _until;

        /// <summary>Call when a search starts. The next one waits the current step.</summary>
        public void Searched(float now) { _until = now + WaitFor(_refusals); }

        /// <summary>The search found nothing: the next wait is longer.</summary>
        public void Refused(float now) { _refusals++; _until = now + WaitFor(_refusals); }

        /// <summary>A jump happened or the target changed.</summary>
        public void Reset() { _refusals = 0; _until = 0f; }

        public void Clear() => _until = 0f;
    }
}
