using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>The turret modes, as in the game: 0 detection, 1 charging, 2 firing, 3 berserk.</summary>
    public enum TurretState { Detection = 0, Charging = 1, Firing = 2, Berserk = 3 }

    /// <summary>
    /// Pure rules for a turret's danger zone and for the slime's escape from it. No game types.
    /// FairAI 1.6.2 detects with a 15 m ray along a sweep of the rotation range, fires a 30 m ray, and both rays pass through walls.
    /// </summary>
    public static class TurretCone
    {
        public static bool Active(bool spawned, bool enabled, bool held)
            => spawned && enabled && !held;

        public const float DetectMeters = 15f;
        public const float FireMeters = 30f;
        public const float MarginMeters = 2f;
        public const float MarginDeg = 10f;
        /// <summary>The fire ray hits anything this close to its line.</summary>
        public const float RayWidthMeters = 1.5f;

        /// <summary>Half the view angle. The sweep reaches the rotation range and the ray adds a third of it.</summary>
        public static float ViewHalfAngle(float rotationRange) => Math.Abs(rotationRange) * 4f / 3f + MarginDeg;

        /// <summary>The zone a turret in this state endangers. Cover counts only beyond the detection range.</summary>
        public static DangerZone Zone((float x, float z) pos, (float x, float z) facing, float rotationRange, TurretState mode)
        {
            bool far = mode != TurretState.Detection;
            return new DangerZone
            {
                Name = "Turret",
                Pos = pos,
                Forward = facing,
                Range = (far ? FireMeters : DetectMeters) + MarginMeters,
                HalfAngleDeg = mode == TurretState.Berserk ? 180f : ViewHalfAngle(rotationRange),
                Fixed = true,
                CoverFrom = DetectMeters + MarginMeters,
            };
        }

        /// <summary>
        /// The zone that a job target must keep out of: the whole sweep at fire range, in every mode, whatever the current aim.
        /// The answer does not change as the turret turns. Cover counts only beyond the detection range, as in <see cref="Zone"/>.
        /// </summary>
        public static DangerZone JobZone((float x, float z) pos, (float x, float z) facing, float rotationRange, bool berserk)
            => new DangerZone
            {
                Name = "Turret",
                Pos = pos,
                Forward = facing,
                Range = FireMeters + MarginMeters,
                HalfAngleDeg = berserk ? 180f : ViewHalfAngle(rotationRange),
                Fixed = true,
                CoverFrom = DetectMeters + MarginMeters,
            };

        /// <summary>The index of the first zone that covers the point, or -1 when none does (also when no turret is listed).</summary>
        public static int CoveringIndex(IReadOnlyList<DangerZone> zones, (float x, float z) p, float bodyR, Func<DangerZone, (float x, float z), bool>? covered = null)
        {
            if (zones == null) return -1;
            for (int i = 0; i < zones.Count; i++) if (DangerZones.Inside(zones[i], p, bodyR, covered)) return i;
            return -1;
        }

        public static float AngleDeg((float x, float z) a, (float x, float z) b)
        {
            float la = (float)Math.Sqrt(a.x * a.x + a.z * a.z), lb = (float)Math.Sqrt(b.x * b.x + b.z * b.z);
            if (la < 1e-4f || lb < 1e-4f) return 0f;
            float cos = (a.x * b.x + a.z * b.z) / (la * lb);
            if (cos < -1f) cos = -1f; else if (cos > 1f) cos = 1f;
            return (float)(Math.Acos(cos) * 180.0 / Math.PI);
        }

        /// <summary>
        /// True when a turret that targets the slime still reaches it. It is safe only when it is beyond the fire range,
        /// or outside the sweep and off the current fire ray, or beyond the detection range and out of sight.
        /// </summary>
        public static bool Targeted((float x, float z) pos, (float x, float z) facing, (float x, float z) fireDir, float rotationRange, (float x, float z) p, float bodyR, bool covered)
        {
            float dx = p.x - pos.x, dz = p.z - pos.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d > FireMeters + bodyR + MarginMeters) return false;
            if (d > DetectMeters + MarginMeters + bodyR && covered) return false;
            bool outsideSweep = AngleDeg(facing, (dx, dz)) > Math.Abs(rotationRange) + MarginDeg;
            if (outsideSweep && !OnRay(pos, fireDir, p, bodyR)) return false;
            return true;
        }

        /// <summary>True when the point lies within the ray's width of the half-line from pos along dir.</summary>
        public static bool OnRay((float x, float z) pos, (float x, float z) dir, (float x, float z) p, float bodyR)
        {
            float l = (float)Math.Sqrt(dir.x * dir.x + dir.z * dir.z);
            if (l < 1e-4f) return false;
            float ux = dir.x / l, uz = dir.z / l;
            float dx = p.x - pos.x, dz = p.z - pos.z;
            float along = dx * ux + dz * uz;
            if (along < 0f) return false;
            float side = Math.Abs(dx * uz - dz * ux);
            return side <= RayWidthMeters + bodyR;
        }

        /// <summary>How many 0.5 m samples of the leg a to b lie inside a zone.</summary>
        public static int SamplesInside((float x, float z) a, (float x, float z) b, IReadOnlyList<DangerZone> zones, float bodyR, Func<DangerZone, (float x, float z), bool>? covered = null)
        {
            int n = 0;
            foreach (var p in Samples(a, b)) if (!DangerZones.Safe(zones, p, bodyR, covered)) n++;
            return n;
        }

        private static IEnumerable<(float x, float z)> Samples((float x, float z) a, (float x, float z) b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            int steps = Math.Max(1, (int)Math.Ceiling(len / 0.5f));
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                yield return (a.x + dx * t, a.z + dz * t);
            }
        }

        /// <summary>
        /// True when the leg only leaves zones: it never enters a zone that its start is outside of,
        /// and never goes back into a zone it has left.
        /// </summary>
        public static bool LegLeavesOnly((float x, float z) a, (float x, float z) b, IReadOnlyList<DangerZone> zones, float bodyR)
        {
            int count = zones.Count;
            var left = new bool[count];
            bool first = true;
            foreach (var p in Samples(a, b))
            {
                for (int i = 0; i < count; i++)
                {
                    bool inside = DangerZones.Inside(zones[i], p, bodyR);
                    if (first && !inside) left[i] = true;
                    if (inside)
                    {
                        if (left[i]) return false;
                    }
                    else left[i] = true;
                }
                first = false;
            }
            return true;
        }

        /// <summary>
        /// The nearest safe candidate. A spot whose leg only leaves the cones comes first, so the slime does not cross the cone.
        /// Otherwise the spot whose leg spends the fewest samples inside a zone. False when no candidate is safe.
        /// </summary>
        public static bool PickEscape((float x, float z) here, IEnumerable<(float x, float z)> cands, IReadOnlyList<DangerZone> zones, float bodyR,
            Func<DangerZone, (float x, float z), bool>? covered, out (float x, float z) spot)
        {
            spot = default;
            bool found = false, bestLeaves = false;
            int bestIn = int.MaxValue;
            float bestD = float.PositiveInfinity;
            foreach (var c in cands)
            {
                if (!DangerZones.Safe(zones, c, bodyR, covered)) continue;
                float dx = c.x - here.x, dz = c.z - here.z;
                float d = dx * dx + dz * dz;
                bool leaves = LegLeavesOnly(here, c, zones, bodyR);
                int inn = leaves ? 0 : SamplesInside(here, c, zones, bodyR, covered);
                bool better = !found
                    || (leaves && !bestLeaves)
                    || (leaves == bestLeaves && (leaves ? d < bestD : (inn < bestIn || (inn == bestIn && d < bestD))));
                if (better) { found = true; spot = c; bestLeaves = leaves; bestIn = inn; bestD = d; }
            }
            return found;
        }
    }
}
