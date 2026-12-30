using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>One slime of a group, for picking the nearest free one.</summary>
    public struct GuardSlime
    {
        public ulong Id;
        public (float x, float z) Pos;
        public bool Free;
    }

    /// <summary>Pure rules for when a guarding Distraction Slime leaves a turret and when it goes back. No game types.</summary>
    public static class GuardLeave
    {
        /// <summary>A lure that did not start within this time counts as over.</summary>
        public const float LureStartSeconds = 2f;

        public static string Reason(ThreatChoice c) => c.Threat.Kind == ThreatKind.Monster
            ? c.Threat.Name + (c.Threat.ChasesPlayer ? " chases a player" : c.Threat.NearWorker ? " is near a working slime" : " is the nearest threat")
            : c.Reason;

        public static string TurretList(IReadOnlyList<ulong> ids)
        {
            var parts = new List<string>();
            foreach (var id in ids) parts.Add("#" + id.ToString(CultureInfo.InvariantCulture));
            return string.Join(", ", parts);
        }

        public static string LeaveLine(IReadOnlyList<ulong> ids, string why)
            => "Distraction Slime leaves Turret " + TurretList(ids) + ": " + why + ".";

        public static string ReturnLine(IReadOnlyList<ulong> ids)
            => "Distraction Slime goes back to Turret " + TurretList(ids) + ": the lure ended.";

        /// <summary>
        /// True when a slime that left a turret for a lure should go back now: the lure ran and ended,
        /// or no lure started within <see cref="LureStartSeconds"/>.
        /// </summary>
        public static bool ReturnNow(bool hasLeft, bool leading, bool wasLeading, float sinceLeft)
        {
            if (!hasLeft) return false;
            if (leading) return false;
            return wasLeading || sinceLeft >= LureStartSeconds;
        }
    }

    /// <summary>Splits turrets and threats over several Distraction Slimes.</summary>
    public static class GuardSplit
    {
        /// <summary>The id of the nearest free slime to the turret, or 0 when none is free.</summary>
        public static ulong NearestFree((float x, float z) turret, IReadOnlyList<GuardSlime> slimes)
        {
            ulong best = 0;
            float bd = float.PositiveInfinity;
            foreach (var s in slimes)
            {
                if (!s.Free) continue;
                float dx = s.Pos.x - turret.x, dz = s.Pos.z - turret.z;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = s.Id; }
            }
            return best;
        }
    }
}
