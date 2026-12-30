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
        private readonly HashSet<int> _held = new HashSet<int>();

        public bool Any => _held.Count > 0;

        public bool Holds(int turret) => _held.Contains(turret);

        /// <summary>Gives the turret ids that hold a target now. Returns the ones that started and the ones that ended.</summary>
        public (List<int> held, List<int> released) Update(IEnumerable<int> holdingNow)
        {
            var now = new HashSet<int>(holdingNow);
            var held = new List<int>();
            var released = new List<int>();
            foreach (var id in now) if (_held.Add(id)) held.Add(id);
            foreach (var id in new List<int>(_held)) if (!now.Contains(id)) { _held.Remove(id); released.Add(id); }
            return (held, released);
        }

        public void Clear() => _held.Clear();

        public static string HeldLine(int turret, float meters)
            => "held by Turret #" + turret + " (" + meters.ToString("0.0", CultureInfo.InvariantCulture) + " m away): leaves targets in its fire.";

        /// <summary>The why is "off", "gone" or "eaten".</summary>
        public static string ReleasedLine(int turret, string why, float meters)
            => "released by Turret #" + turret + " (" + why + ", " + meters.ToString("0.0", CultureInfo.InvariantCulture) + " m away): takes targets there again.";
    }
}
