using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for a too-big Porter that opens the dropship. No game types.</summary>
    public static class DropshipOpen
    {
        public const float FleeGiveUpSeconds = 20f;
        public const float BaseReachMeters = 4f;

        /// <summary>True when a landed, shut dropship has waited long enough for a Porter to open it.</summary>
        public static bool Ready(bool landed, bool opened, bool vehicle, bool enabled, float landedFor, float delay)
            => enabled && landed && !opened && !vehicle && landedFor >= delay;

        /// <summary>How close the Porter must be to open it: 4 m plus the body radius.</summary>
        public static float ReachMeters(float bodyRadius) => BaseReachMeters + System.Math.Max(0f, bodyRadius);

        public static string GoLine(float landedFor) => "goes to open the dropship (landed " + F(landedFor) + " s ago)";
        public static string OpenedLine() => "opened the dropship";
        public static string CannotLine(string reason) => "cannot open the dropship: " + reason;

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>Lets one Porter at a time own the job of opening one landed dropship.</summary>
    public sealed class DropshipClaim
    {
        private readonly HashSet<int> _failed = new HashSet<int>();
        private float _fleeStart = -1f;

        public int? Owner { get; private set; }

        /// <summary>Gives the claim to <paramref name="id"/> when it is free and the id did not fail. True when it owns it.</summary>
        public bool TryAssign(int id, float now)
        {
            if (Owner == id) return true;
            if (Owner.HasValue || _failed.Contains(id)) return false;
            Owner = id;
            _fleeStart = -1f;
            return true;
        }

        /// <summary>True when this id may take the job: it owns the claim, or the claim is free and it did not fail.</summary>
        public bool CanTake(int id) => Owner == id || (!Owner.HasValue && !_failed.Contains(id));

        public void Release(int id, bool failed)
        {
            if (Owner != id) return;
            Owner = null;
            _fleeStart = -1f;
            if (failed) _failed.Add(id);
        }

        /// <summary>Call every tick for the owner. True once it has fled for more than 20 s in a row.</summary>
        public bool FleeTick(int id, bool fleeing, float now)
        {
            if (Owner != id) return false;
            if (!fleeing) { _fleeStart = -1f; return false; }
            if (_fleeStart < 0f) _fleeStart = now;
            return now - _fleeStart > DropshipOpen.FleeGiveUpSeconds;
        }

        /// <summary>A new landing, or the dropship opened: the job is gone.</summary>
        public void Reset()
        {
            Owner = null;
            _fleeStart = -1f;
            _failed.Clear();
        }
    }
}
