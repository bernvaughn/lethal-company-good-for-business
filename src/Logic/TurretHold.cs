using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Tracks which turrets hold back one slime's targets. It reports a turret once when it starts to hold
    /// and once when it lets go. No game types.
    /// </summary>
    public sealed class TurretHold
    {
        private readonly HashSet<ulong> _held = new HashSet<ulong>();

        public bool Any => _held.Count > 0;

        public bool Holds(ulong turret) => _held.Contains(turret);

        /// <summary>Gives the turret ids that hold a target now. Returns the ones that started and the ones that ended.</summary>
        public (List<ulong> held, List<ulong> released) Update(IEnumerable<ulong> holdingNow)
        {
            var now = new HashSet<ulong>(holdingNow);
            var held = new List<ulong>();
            var released = new List<ulong>();
            foreach (var id in now) if (_held.Add(id)) held.Add(id);
            foreach (var id in new List<ulong>(_held)) if (!now.Contains(id)) { _held.Remove(id); released.Add(id); }
            return (held, released);
        }

        public void Clear() => _held.Clear();

        public static string HeldOffLine(ulong turret)
            => $"wait ends: a Distraction Slime holds Turret #{turret} off.";

        public static string HeldLine(ulong turret, float meters)
            => "held by Turret #" + turret + " (" + meters.ToString("0.0", CultureInfo.InvariantCulture) + " m from slime): leaves targets in its fire.";

        /// <summary>The why is "off", "gone" or "eaten".</summary>
        public static string ReleasedLine(ulong turret, string why, float meters)
            => "released by Turret #" + turret + " (" + why + ", " + meters.ToString("0.0", CultureInfo.InvariantCulture) + " m from slime): takes targets there again.";
    }
}
