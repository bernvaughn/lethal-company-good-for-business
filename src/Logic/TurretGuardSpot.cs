using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Finds a spot near a turret that is inside the aura and outside the turret's line of fire. No game types.</summary>
    public static class TurretGuardSpot
    {
        /// <summary>Distances from the turret to try, as a fraction of the aura range.</summary>
        private static readonly float[] Rings = { 0.5f, 0.4f, 0.6f, 0.3f, 0.7f };
        private const int Steps = 24;
        /// <summary>A spot nearer than this to the turret is too close to its body.</summary>
        public const float MinMeters = 2.5f;

        /// <summary>
        /// The candidate points: rings around the turret, inside range minus the body radius, and not targeted.
        /// Behind the turret comes first, then beside it. Prefer half range, then a short approach.
        /// Returns false with a reason when no point passes.
        /// </summary>
        public static bool Pick((float x, float z) turret, (float x, float z) facing, (float x, float z) fireDir, float rotationRange,
            TurretState state, (float x, float z) slime, float range, float bodyR, out (float x, float z) spot, out string why)
        {
            spot = default;
            float usable = range - bodyR - 0.5f;
            if (state == TurretState.Berserk) { why = $"no spot outside its fire within {range:0.#} m (berserk)"; return false; }
            if (usable < MinMeters) { why = "range too small"; return false; }
            bool found = false;
            float bestScore = float.PositiveInfinity;
            float fl = (float)Math.Sqrt(facing.x * facing.x + facing.z * facing.z);
            var fn = fl < 1e-4f ? (x: 0f, z: 1f) : (x: facing.x / fl, z: facing.z / fl);
            foreach (float ring in Rings)
            {
                float r = Math.Max(MinMeters, Math.Min(usable, range * ring));
                for (int k = 0; k < Steps; k++)
                {
                    float a = k * (float)(Math.PI * 2.0 / Steps);
                    var p = (x: turret.x + (float)Math.Cos(a) * r, z: turret.z + (float)Math.Sin(a) * r);
                    var fire = state == TurretState.Detection ? facing : fireDir;
                    // Test as if the turret were awake and firing, so a spot stays safe when the hold ends.
                    if (TurretCone.Targeted(turret, facing, fire, rotationRange, p, bodyR, false)) continue;
                    float dx = p.x - turret.x, dz = p.z - turret.z;
                    float cos = (dx * fn.x + dz * fn.z) / r; // -1 behind, 0 beside, 1 in front
                    float group = cos < -0.5f ? 0f : 1f;
                    float sx = p.x - slime.x, sz = p.z - slime.z;
                    float score = group * 10000f + Math.Abs(ring - 0.5f) * 100f + (float)Math.Sqrt(sx * sx + sz * sz);
                    if (score < bestScore) { bestScore = score; spot = p; found = true; }
                }
            }
            why = found ? "" : $"no spot outside its fire within {range:0.#} m";
            return found;
        }

        /// <summary>How far from a guarded turret the holder may stand before it goes back to its spot: the snap limit of the spot.</summary>
        public static float KeepMeters(float range, bool group, float bodyR) => group ? range - bodyR : range * 0.75f;

        /// <summary>The holder goes back to its spot when it is off the spot or past the keep distance of any guarded turret.</summary>
        public static bool MustReturn(IEnumerable<float> distances, float keep, float flatFromSpot, float spotTolerance)
        {
            if (flatFromSpot > spotTolerance) return true;
            foreach (var d in distances) if (d > keep) return true;
            return false;
        }

        /// <summary>Two turrets are held from one spot only when they are nearer than this less the margin.</summary>
        public const float GroupMarginMeters = 2f;

        /// <summary>The ring step of the group search, in meters.</summary>
        private const float GroupStepMeters = 1f;

        /// <summary>
        /// The turrets that one spot can hold with the main one: nearest to the main first, a turret joins when it is under
        /// twice the usable range less the margin from every member. Berserk turrets never join. The main turret is first.
        /// </summary>
        public static List<GuardTurret> Group(IReadOnlyList<GuardTurret> turrets, GuardTurret main, float range, float bodyR)
        {
            float usable = range - bodyR - 0.5f;
            float limit = 2f * usable - GroupMarginMeters;
            var group = new List<GuardTurret> { main };
            var rest = new List<GuardTurret>();
            foreach (var t in turrets) if (t.Id != main.Id && t.State != TurretState.Berserk) rest.Add(t);
            rest.Sort((a, b) => Dist(a.Pos, main.Pos).CompareTo(Dist(b.Pos, main.Pos)));
            foreach (var t in rest)
            {
                bool ok = true;
                foreach (var m in group) if (Dist(m.Pos, t.Pos) >= limit) { ok = false; break; }
                if (ok) group.Add(t);
            }
            return group;
        }

        /// <summary>
        /// A spot inside every member's range (minus the body) and at least <see cref="MinMeters"/> from each, near the middle,
        /// and out of every member's fire where one exists. With none found it drops the member farthest from the main one and tries again.
        /// <paramref name="held"/> is the members that the spot holds. False when only the main turret is left.
        /// </summary>
        public static bool PickGroup(IReadOnlyList<GuardTurret> group, (float x, float z) slime, float range, float bodyR,
            out (float x, float z) spot, out List<GuardTurret> held, out string why)
        {
            spot = default;
            held = new List<GuardTurret>();
            why = "no group of turrets";
            if (group.Count < 2) return false;
            float usable = range - bodyR - 0.5f;
            var members = new List<GuardTurret>(group);
            while (members.Count >= 2)
            {
                if (PickMembers(members, slime, usable, bodyR, out spot))
                {
                    held = members;
                    why = "";
                    return true;
                }
                int far = 1;
                for (int i = 2; i < members.Count; i++)
                    if (Dist(members[i].Pos, members[0].Pos) > Dist(members[far].Pos, members[0].Pos)) far = i;
                members.RemoveAt(far);
            }
            why = "no spot inside the range of two turrets";
            return false;
        }

        private static bool PickMembers(List<GuardTurret> m, (float x, float z) slime, float usable, float bodyR, out (float x, float z) spot)
        {
            spot = default;
            float cx = 0f, cz = 0f;
            foreach (var t in m) { cx += t.Pos.x; cz += t.Pos.z; }
            var centre = (x: cx / m.Count, z: cz / m.Count);
            bool found = false;
            float best = float.PositiveInfinity;
            int maxRing = (int)Math.Ceiling(usable / GroupStepMeters);
            for (int ring = 0; ring <= maxRing; ring++)
            {
                int n = ring == 0 ? 1 : Steps;
                for (int k = 0; k < n; k++)
                {
                    float a = k * (float)(Math.PI * 2.0 / Steps);
                    float r = ring * GroupStepMeters;
                    var p = (x: centre.x + (float)Math.Cos(a) * r, z: centre.z + (float)Math.Sin(a) * r);
                    bool valid = true, targeted = false;
                    foreach (var t in m)
                    {
                        float d = Dist(t.Pos, p);
                        if (d > usable || d < MinMeters) { valid = false; break; }
                        var fire = t.State == TurretState.Detection ? t.Facing : t.Fire;
                        if (TurretCone.Targeted(t.Pos, t.Facing, fire, t.RotationRange, p, bodyR, false)) targeted = true;
                    }
                    if (!valid) continue;
                    float score = (targeted ? 10000f : 0f) + Dist(centre, p) * 10f + Dist(slime, p) * 0.01f;
                    if (score < best) { best = score; spot = p; found = true; }
                }
            }
            return found;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>A turret as the group search sees it.</summary>
    public struct GuardTurret
    {
        public ulong Id;
        public (float x, float z) Pos;
        public (float x, float z) Facing;
        public (float x, float z) Fire;
        public float RotationRange;
        public TurretState State;
    }
}
