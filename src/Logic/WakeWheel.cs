using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A slime that has nothing to do is not driven. It sleeps until its wake time, and its first wake is put in a frame bucket
    /// chosen by its id, so the wake-ups of a big herd do not land in the same frame. The rest lengths do not change: only the polling stops.
    /// </summary>
    public static class WakeWheel
    {
        public const int Buckets = 8;

        /// <summary>
        /// True when a resting slime must be driven this frame. <paramref name="timerLeft"/> is the rest time left after this frame (above 0: sleep).
        /// A slime whose rest ended is driven in its bucket frame, or at once when it is already overdue by <see cref="BucketDelay"/>.
        /// </summary>
        public static bool ShouldDrive(float timerLeft, ulong id, int frame)
        {
            if (timerLeft > 0f) return false;
            return (int)((ulong)frame % Buckets) == (int)(id % Buckets) || -timerLeft > BucketDelay;
        }

        /// <summary>A slime never waits more than this past its wake time for its bucket (seconds). About 8 frames at 60 fps.</summary>
        public const float BucketDelay = 0.15f;
    }

    /// <summary>
    /// After a refused hop (another slime in the way, no floor) the next try waits longer each time: 0.5, 1, 2, then 4 s. A hop that
    /// lands resets it. The wait only adds to the crowd rules.
    /// </summary>
    public sealed class HopBackoff
    {
        public const float First = 0.5f, Cap = 4f;
        private int _refusals;
        private float _until;

        public int Refusals => _refusals;

        /// <summary>The wait after the n-th refusal in a row (1-based).</summary>
        public static float WaitFor(int refusals) => refusals <= 0 ? 0f : Math.Min(Cap, First * (float)Math.Pow(2, refusals - 1));

        public void Refused(float now) { _refusals++; _until = now + WaitFor(_refusals); }
        public void Hopped() { _refusals = 0; _until = 0f; }
        public bool Waiting(float now) => now < _until;
        public float Left(float now) => Math.Max(0f, _until - now);
    }

    /// <summary>How long idle slimes rest on the ship when many of them wander at once.</summary>
    public static class IdleScale
    {
        public const int PerGroup = 12;

        /// <summary>1 up to 12 idle slimes aboard, then grows by one for each further 12 (a code constant, not a setting).</summary>
        public static float RestScale(int aboardIdle) => Math.Max(1f, aboardIdle / (float)PerGroup);
    }

    /// <summary>When the shared scene snapshot of items must be rebuilt, and the cursor of a sliced pile build.</summary>
    public sealed class ItemSnapshotRules
    {
        public const float RefreshSeconds = 2f;
        private float _next = float.NegativeInfinity;
        public int Scans { get; private set; }

        /// <summary>True when one scene scan is due. A true answer starts the wait for the next one.</summary>
        public bool Due(float now)
        {
            if (now < _next) return false;
            _next = now + RefreshSeconds;
            Scans++;
            return true;
        }

        public void Invalidate() => _next = float.NegativeInfinity;
    }

    /// <summary>
    /// Where a pile build stopped when its time ran out. The next build over the same snapshot resumes there and keeps the
    /// items found so far, so a long build finishes over several turns and never restarts from the first item.
    /// </summary>
    public sealed class PileResume
    {
        public const float MaxAgeSeconds = 1.5f;
        private object? _items;
        private bool _keepNull;
        private float _at;
        public int Index { get; private set; }
        public bool Paused => _items != null;

        /// <summary>True when the build continues from <see cref="Index"/>. False: start fresh from 0.</summary>
        public bool TryResume(object items, bool keepNull, float now)
        {
            bool ok = _items != null && ReferenceEquals(_items, items) && _keepNull == keepNull && now - _at <= MaxAgeSeconds;
            if (!ok) { Finish(); Index = 0; }
            return ok;
        }

        /// <summary>The time ran out before item <paramref name="index"/>.</summary>
        public void Pause(object items, bool keepNull, float now, int index) { _items = items; _keepNull = keepNull; _at = now; Index = index; }

        public void Finish() { _items = null; Index = 0; }
    }

    /// <summary>How often the per-slime host chores that only poll run.</summary>
    public static class HostChoreRates
    {
        /// <summary>The turret escape check of a slime outdoors (it was the top polled step). It runs every frame while an escape is active.</summary>
        public const float TurretEscapeSeconds = 0.1f;
    }
}
