using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>What the trap hunt needs to know about one delivered trap. No game types.</summary>
    public struct TrapFacts
    {
        public bool IsTurret;
        public float PileMeters, SlimeMeters;
        public bool GivenUp, Gone;
        /// <summary>A landmine that has already gone off. It counts as gone.</summary>
        public bool Spent;
        /// <summary>Still coming out of the dropship: not on the ground or still moving.</summary>
        public bool Settling;
        /// <summary>A Distraction Slime holds this turret: the safest one to eat.</summary>
        public bool Held;
        /// <summary>The walk-in leg and the wait spot of this turret lie outside the sweep of every other live turret.</summary>
        public bool ApproachClear;
    }

    /// <summary>Rules for a too-big Porter that goes to a delivered trap on purpose and eats it before the items.</summary>
    public static class PorterTrapHunt
    {
        public const float ReachMeters = 10f;
        public const float GiveUpSeconds = 15f;

        /// <summary>The trap to go for, or -1. Turrets come first, then landmines. A settling trap counts when <paramref name="includeWaiting"/> is set: the Porter waits and eats it first. Within turrets: a held one first, then one whose approach is clear of the other arcs, then the nearest to the slime.</summary>
        public static int Pick(IReadOnlyList<TrapFacts> traps, float reach, bool includeWaiting = false)
        {
            int best = -1;
            for (int i = 0; i < traps.Count; i++)
            {
                var t = traps[i];
                if (t.Gone || t.Spent || t.GivenUp || (t.Settling && !includeWaiting) || t.PileMeters > reach) continue;
                if (best < 0) { best = i; continue; }
                var b = traps[best];
                if (t.IsTurret != b.IsTurret) { if (t.IsTurret) best = i; continue; }
                if (t.IsTurret)
                {
                    if (t.Held != b.Held) { if (t.Held) best = i; continue; }
                    if (t.ApproachClear != b.ApproachClear) { if (t.ApproachClear) best = i; continue; }
                }
                if (t.SlimeMeters < b.SlimeMeters) best = i;
            }
            return best;
        }

        private static string M(float m) => m.ToString("0.0", CultureInfo.InvariantCulture);

        public static string GoLine(string trap, float meters) => $"goes to eat a trap ({trap}), {M(meters)} m away.";

        public static string GiveUpLine(string trap, float meters) =>
            $"gave up on a trap ({trap}): no progress for {GiveUpSeconds:0} s, {M(meters)} m away; carries on with the items, tries again in {TrapGiveUps.RetrySeconds:0} s or when it is held.";

        public static string FreedLine(int n) => $"turret fire cleared for {n} deferred item(s).";
    }
}

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The give-up clock of one trap approach. It counts only time without progress: a gain of
    /// <see cref="ProgressMeters"/> resets it, and paused time (hop, escape, wait) does not count.
    /// </summary>
    public sealed class TrapApproach
    {
        public const float ProgressMeters = 1f;

        private float _best, _stalledAt, _pausedAt;
        private bool _paused;

        public void Start(float now, float meters)
        {
            _best = meters;
            _stalledAt = now;
            _paused = false;
        }

        public void Tick(float now, float meters, bool paused)
        {
            if (paused)
            {
                if (!_paused) { _paused = true; _pausedAt = now; }
                return;
            }
            if (_paused)
            {
                _stalledAt += now - _pausedAt; // the pause does not count
                _paused = false;
            }
            if (meters <= _best - ProgressMeters)
            {
                _best = meters;
                _stalledAt = now;
            }
        }

        public bool Stalled(float now) => !_paused && now - _stalledAt >= PorterTrapHunt.GiveUpSeconds;
    }

    /// <summary>Remembers which traps a Porter gave up on. A give-up ends after <see cref="RetrySeconds"/> or when the turret becomes held.</summary>
    public sealed class TrapGiveUps
    {
        public const float RetrySeconds = 25f;

        private readonly Dictionary<int, (float at, bool held)> _gave = new Dictionary<int, (float, bool)>();

        public void Reset() => _gave.Clear();

        public void Note(int id, float now, bool heldNow) => _gave[id] = (now, heldNow);

        public bool Blocks(int id, float now, bool heldNow)
        {
            if (!_gave.TryGetValue(id, out var g)) return false;
            if (now - g.at >= RetrySeconds || (heldNow && !g.held))
            {
                _gave.Remove(id);
                return false;
            }
            return true;
        }
    }
}
