using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// When one slime may run a floor jump search. It holds the 1 s wait, the backoff per floor pair, the one stuck search per stall,
    /// and the place where a search that the turn limit ended continues. Game time is a plain float, never a clock.
    /// </summary>
    public sealed class FloorSearchGate
    {
        public const float ContinueSeconds = 0.5f;
        public const float ContinueMeters = 0.05f;
        public const float ContinueDelay = 0.05f;

        private readonly FloorTryBackoff _backoff = new FloorTryBackoff();
        private float _next;
        private int _pair = int.MinValue;
        private bool _stuckTried;
        private (float x, float y, float z, float tx, float tz) _at;
        private int _resumeNext;
        private float _resumeTime = float.NegativeInfinity;

        public int Refusals => _backoff.Refusals;

        /// <summary>An idle slime with no trip needs no floor target. It walks its map leg and never searches.</summary>
        public static bool NeedsTarget(bool modeIdle, FloorChangeReason reason) => !(modeIdle && reason == FloorChangeReason.Wander);

        /// <summary>A new floor pair starts a new backoff. A target that only drifts on the same pair does not.</summary>
        public void NotePair(float fromY, float toY)
        {
            int p = FloorSpotKey.Pair(fromY, toY);
            if (p == _pair) return;
            _pair = p;
            Reset();
        }

        /// <summary>A jump, a floor change, a new pair or a map change.</summary>
        public void Reset()
        {
            _backoff.Reset();
            _next = 0f;
            _stuckTried = false;
            _resumeNext = 0;
        }

        /// <summary>The slime may search now. Null when it may, else the skip cause.</summary>
        public FloorSkip? Check(float now, bool due)
        {
            if (due && !_stuckTried) return null; // the first stuck search of a stall runs at once
            if (now < _next) return FloorSkip.Wait;
            if (!_backoff.Allowed(now)) return FloorSkip.Backoff;
            return null;
        }

        /// <summary>A search starts. The next one waits 1 s unless the search ends by the limit.</summary>
        public void Begin(float now, bool stuck)
        {
            _next = now + 1f;
            if (stuck) _stuckTried = true;
        }

        /// <summary>The herd built a list this frame already. Ask again next frame.</summary>
        public void Skipped() { _next = 0f; _stuckTried = false; }

        /// <summary>The search found nothing.</summary>
        public void Refused(float now) => _backoff.Refused(now);

        /// <summary>The search jumped.</summary>
        public void Succeeded() { Reset(); }

        /// <summary>The turn limit ended the search after <paramref name="reached"/> candidates. It continues there, soon, if the slime and target still stand.
        /// A repeat that takes no step forward counts as a refusal (1, 2, 4, 8 s), the first stop at candidate 0 too.</summary>
        public void EndedByLimit(float now, (float x, float y, float z) pos, (float x, float z) target, int reached)
        {
            bool forward = reached > _resumeNext;
            _at = (pos.x, pos.y, pos.z, target.x, target.z);
            _resumeTime = now;
            if (forward)
            {
                _resumeNext = reached;
                _next = now + ContinueDelay; // the spot list is cached, so the next turn is cheap
            }
            else
            {
                _resumeNext = 0;
                _backoff.Refused(now);
                _next = now;
            }
        }

        /// <summary>The candidate index to start at. 0 when the slime or target moved or the progress is older than <see cref="ContinueSeconds"/> of game time.</summary>
        public int ResumeFrom(float now, (float x, float y, float z) pos, (float x, float z) target)
        {
            if (_resumeNext <= 0) return 0;
            bool fresh = now - _resumeTime <= ContinueSeconds
                && Math.Abs(pos.x - _at.x) <= ContinueMeters && Math.Abs(pos.y - _at.y) <= ContinueMeters && Math.Abs(pos.z - _at.z) <= ContinueMeters
                && Math.Abs(target.x - _at.tx) <= ContinueMeters && Math.Abs(target.z - _at.tz) <= ContinueMeters;
            if (!fresh) _resumeNext = 0;
            return _resumeNext;
        }

        public void Finished() => _resumeNext = 0;
    }
}
