using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum TurretWaitStep { Wait, Approach, Drop }

    /// <summary>Only the final approach can ignore the delivered turret.</summary>
    public static class PorterTurretWait
    {
        public static bool Finish(bool settled, bool approaching, float eatMeters, float escapeMeters) =>
            settled && approaching && eatMeters <= escapeMeters;

        /// <summary>
        /// What a Porter does while it waits for a delivered turret. It takes no time input, so it never gives up on a clock.
        /// It drops the hunt only when the turret is off or gone.
        /// </summary>
        public static TurretWaitStep WaitStep(bool settled, bool ready, bool turretActive)
        {
            if (!turretActive) return TurretWaitStep.Drop;
            return settled && ready ? TurretWaitStep.Approach : TurretWaitStep.Wait;
        }

        public static bool CanApproach(bool settled, bool targeted, bool safe) => settled && !targeted && safe;

        /// <summary>The walk-in leg also stays out of every zone in <paramref name="others"/> (the other live turrets).</summary>
        public static bool CanWalkIn(DangerZone turret, (float x, float z) here, float body, IReadOnlyList<DangerZone>? others)
        {
            if (!CanWalkIn(turret, here, body)) return false;
            if (others == null || others.Count == 0) return true;
            float dx = here.x - turret.Pos.x, dz = here.z - turret.Pos.z;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            float reach = body + PorterRules.LoadMeters;
            var end = distance <= reach ? here : (turret.Pos.x + dx * reach / distance, turret.Pos.z + dz * reach / distance);
            return TurretCone.SamplesInside(here, end, others, body) == 0;
        }

        public static bool CanWalkIn(DangerZone turret, (float x, float z) here, float body)
        {
            float dx = here.x - turret.Pos.x, dz = here.z - turret.Pos.z;
            // A radial walk keeps the same angle. Check the widest point before the Porter can eat.
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            float reach = body + PorterRules.LoadMeters;
            if (distance <= reach) return true;
            var last = (turret.Pos.x + dx * reach / distance, turret.Pos.z + dz * reach / distance);
            return !DangerZones.Inside(turret, last, body);
        }

        public static string Side(DangerZone turret, (float x, float z) p)
        {
            var delta = (p.x - turret.Pos.x, p.z - turret.Pos.z);
            if (turret.HalfAngleDeg < 180f && TurretCone.AngleDeg(turret.Forward!.Value, delta) >= 150f)
                return "behind the turret";
            if (!DangerZones.Inside(turret, p, 0f))
                return delta.Item1 * delta.Item1 + delta.Item2 * delta.Item2 > turret.Range * turret.Range
                    ? "out of range" : "outside its arc";
            return "behind cover";
        }

        // Stay on the safe side of the sweep. The last radial step ends as soon as the mouth reaches the trap.
        public static bool PickSpot(DangerZone turret, (float x, float z) here, IEnumerable<(float x, float z)> candidates,
            IReadOnlyList<DangerZone> zones, float body, Func<DangerZone, (float x, float z), bool> covered,
            out (float x, float z) spot)
        {
            spot = default;
            var current = TurretCone.AngleDeg(turret.Forward!.Value, (here.x - turret.Pos.x, here.z - turret.Pos.z));
            int bestRank = int.MaxValue;
            float best = float.PositiveInfinity;
            foreach (var p in candidates)
            {
                if (!DangerZones.Safe(zones, p, body, covered)) continue;
                float dx = p.x - turret.Pos.x, dz = p.z - turret.Pos.z;
                float angle = TurretCone.AngleDeg(turret.Forward.Value, (dx, dz));
                int rank = angle >= 150f ? 0 : 1;
                float score = dx * dx + dz * dz;
                if (!CanWalkIn(turret, p, body))
                {
                    // Beyond range, follow safe chords around the sweep until a flank opens.
                    bool advancing = angle > current;
                    rank = advancing ? 2 : 3;
                    if (advancing) score = -angle;
                }
                if (rank > bestRank || (rank == bestRank && score >= best)) continue;
                if (!TurretCone.LegLeavesOnly(here, p, zones, body)) continue;
                bestRank = rank;
                best = score;
                spot = p;
            }
            return best < float.PositiveInfinity;
        }
    }
}
