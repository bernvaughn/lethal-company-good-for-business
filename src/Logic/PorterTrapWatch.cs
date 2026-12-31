using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>One delivered trap as the Porter sees it on one scan. No game types.</summary>
    public struct TrapSighting
    {
        public int Id;
        public bool IsTurret;
        /// <summary>RandomDelivery lists it as a delivered trap.</summary>
        public bool Listed;
        public bool Spawned;
        /// <summary>A landmine that has already gone off.</summary>
        public bool Spent;
        /// <summary>Stands on the ground (a down probe hits close by).</summary>
        public bool Grounded;
        public float X, Y, Z;
        /// <summary>Metres to the nearest pile item, or null when there is no pile.</summary>
        public float? PileMeters;
        public float SlimeMeters;
    }

    /// <summary>
    /// Watches delivered traps for the whole run. It tells when a trap is new, when it stands still on the ground,
    /// and why a too-big Porter does not go for it. A trap that comes out of a dropship late is still found.
    /// </summary>
    public sealed class TrapWatch
    {
        public const float SettleSeconds = 1f;
        public const float SettleMeters = 0.1f;
        /// <summary>A trap that lies still this long counts as settled even when the ground probe misses it.</summary>
        public const float StillSettleSeconds = 4f;

        private struct Still { public float X, Y, Z, Since; }

        private readonly Dictionary<int, Still> _still = new Dictionary<int, Still>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly HashSet<(int, string)> _whyLogged = new HashSet<(int, string)>();
        private readonly HashSet<int> _grounded = new HashSet<int>();

        public void Reset()
        {
            _still.Clear();
            _seen.Clear();
            _whyLogged.Clear();
            _grounded.Clear();
        }

        /// <summary>Records one scan. Returns the sightings seen for the first time (log each once).</summary>
        public List<TrapSighting> Update(float now, IReadOnlyList<TrapSighting> sightings)
        {
            var fresh = new List<TrapSighting>();
            foreach (var s in sightings)
            {
                if (_seen.Add(s.Id)) fresh.Add(s);
                if (s.Grounded) _grounded.Add(s.Id); else _grounded.Remove(s.Id);
                if (!_still.TryGetValue(s.Id, out var st) || Moved(st, s))
                    _still[s.Id] = new Still { X = s.X, Y = s.Y, Z = s.Z, Since = now };
            }
            return fresh;
        }

        private static bool Moved(Still a, TrapSighting b)
        {
            float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz > SettleMeters * SettleMeters;
        }

        /// <summary>The trap stands on the ground and has not moved for <see cref="SettleSeconds"/> (or has lain still for <see cref="StillSettleSeconds"/>).</summary>
        public bool Settled(int id, float now) =>
            _still.TryGetValue(id, out var st) && (_grounded.Contains(id) ? now - st.Since >= SettleSeconds : now - st.Since >= StillSettleSeconds);

        /// <summary>Why the Porter does not go for this trap now, or null when it may.</summary>
        public string? WhyNot(TrapSighting s, bool tooBig, bool givenUp, float now, float reach)
        {
            if (!tooBig) return "not too big";
            if (!s.Listed) return "not listed yet";
            if (!s.Spawned) return "not spawned";
            if (s.Spent) return MineKeepClear.SpentReason;
            if (givenUp) return "given up";
            if (s.PileMeters.HasValue && s.PileMeters.Value > reach) return "too far from the pile (" + M(s.PileMeters.Value) + " m)";
            if (!Settled(s.Id, now)) return "still coming out of the dropship";
            return null;
        }

        /// <summary>True once per trap and reason.</summary>
        public bool ShouldLogWhy(int id, string reason) => _whyLogged.Add((id, reason));

        private static string M(float m) => m.ToString("0.0", CultureInfo.InvariantCulture);

        public static string SeenLine(string kind, float? pileMeters, float slimeMeters, string? porterSize = null) =>
            "sees a delivered " + kind + (porterSize != null ? " (" + porterSize + ")" : "") + ": " + (pileMeters.HasValue ? M(pileMeters.Value) + " m from the pile" : "no pile") + ", " + M(slimeMeters) + " m from the slime.";

        /// <summary>The decision of a grown Porter for a delivered turret: it keeps out of the range, or it may fetch under a hold.</summary>
        public static string GrownDecisionLine(bool held, bool active, float range) =>
            held ? "may fetch under the hold of a Distraction Slime."
            : active ? "keeps out of its range (" + M(range) + " m): live, not held."
            : "the turret is off: carries on.";

        public static string WhyNotLine(string trap, string reason, float slimeMeters) =>
            "does not go for the " + trap + " (" + M(slimeMeters) + " m away): " + reason + ".";
    }
}
