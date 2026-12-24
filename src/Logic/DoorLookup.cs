namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Decides when to ask the game for the main entrance. The game logs an error each time it cannot find one,
    /// so the lookup only runs while the ship is landed, once per landing, and a miss waits before the next try.
    /// </summary>
    public sealed class DoorLookup
    {
        public const float RetrySeconds = 10f;

        private bool _have;
        private float _nextTry;

        /// <summary>True when the caller should ask the game now. Forgets the result when the ship is not landed.</summary>
        public bool ShouldLookup(bool shipLanded, float now)
        {
            if (!shipLanded)
            {
                _have = false;
                _nextTry = 0f;
                return false;
            }
            return !_have && now >= _nextTry;
        }

        /// <summary>Tell the cache what the game answered.</summary>
        public void Report(bool found, float now)
        {
            if (found) _have = true;
            else _nextTry = now + RetrySeconds;
        }

        public bool HasResult => _have;
    }
}
