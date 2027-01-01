using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Why a slime leaves an idle parade, or why the parade ends.</summary>
    public enum ParadeLeave
    {
        None, Job, Danger, Hurt, Scared, Fed, Held, Recall, TakeOff, BadPlace, Lost, LeaderArrived, TooFew, Despawn, Timeout,
    }

    /// <summary>What the host knows about one slime when it asks about parading. No game types.</summary>
    public struct ParadeFacts
    {
        public bool Grown, TooBig, Dead, HasJob, MonsterNear, InFacility, Aboard, InHull, ShipLanded, Recall;
        public bool Resting, Hopping, Floating, InChain, Launching, Held, Scared, HurtRecent, Fed, Napping, Stacked;
        /// <summary>Body height in metres. The largest slime leads.</summary>
        public float Size;
        public float Radius;
        public ulong Id;
    }

    /// <summary>A possible follower: its facts and its flat distance to the slime that asks.</summary>
    public readonly struct ParadeCandidate
    {
        public readonly ParadeFacts Facts;
        public readonly float Distance;
        public ParadeCandidate(in ParadeFacts facts, float distance) { Facts = facts; Distance = distance; }
    }

    /// <summary>One member as the line order sees it.</summary>
    public readonly struct ParadeMember
    {
        public readonly float Size, Radius;
        public readonly ulong Id;
        public ParadeMember(float size, float radius, ulong id) { Size = size; Radius = radius; Id = id; }
    }

    /// <summary>
    /// Pure rules for the idle parade: a small group of awake idle slimes walks one route behind a leader, in a line, largest first.
    /// Every number is a code constant: there is no setting. No game types.
    /// </summary>
    public static class ParadeRules
    {
        /// <summary>The rider drop reason of a plain hop. A leader hops all the time, so this reason never takes a slime out of a parade.</summary>
        public const string HopReason = "base hops";

        /// <summary>The drop reason text for a hop, with the cause the hop names. Both the hop and the rule read this one builder.</summary>
        public static string HopReasonFor(string cause) => HopReason + ": " + cause;

        /// <summary>True when a rider drop for this reason also takes the slime out of a parade. Every reason but a plain hop does.</summary>
        public static bool LeavesParade(string? why) =>
            why == null || !(why == HopReason || why.StartsWith(HopReason + ":", System.StringComparison.Ordinal));

        public const int MinMembers = 3, MaxMembers = 6, KeepMembers = 2;
        public const float GatherMeters = 8f;
        public const float TryMin = 25f, TryMax = 50f;
        public const float FormChance = 0.35f;
        public const float Cooldown = 60f;
        public const float GoalMin = 12f, GoalMax = 30f;
        public const float SampleMeters = 2f;
        public const float RoomMargin = 0.5f;
        public const float DoorClear = 6f, HullClear = 2f;
        public const float Gap = 0.3f;
        public const float RippleSeconds = 0.15f;
        public const float LostMeters = 12f;
        public const float LeaderWaitMeters = 6f;
        public const float CheckSeconds = 0.5f;
        public const float ArriveMeters = 2.5f;
        public const float MinStepMeters = 0.5f;
        public const float MaxSeconds = 150f;
        public const int MaxFailedSteps = 3;

        /// <summary>True when this slime may join a new parade. The same idle rule as the stack: awake, standing, on the surface, ship landed.</summary>
        public static bool MayJoin(in ParadeFacts f) =>
            f.Grown && !f.Dead && !f.HasJob && !f.MonsterNear && !f.InFacility && !f.Aboard && !f.InHull && f.ShipLanded && !f.Recall
            && f.Resting && !f.Hopping && !f.Floating && !f.InChain && !f.Launching && !f.Held && !f.Scared && !f.HurtRecent && !f.Fed
            && !f.Napping && !f.Stacked;

        /// <summary>The roll for one try: true with <see cref="FormChance"/>. <paramref name="roll"/> is 0 to 1.</summary>
        public static bool Forms(float roll) => roll < FormChance;

        /// <summary>Seconds until a slime that did not form a parade tries again. <paramref name="roll"/> is 0 to 1.</summary>
        public static float NextTry(float roll) => TryMin + Clamp01(roll) * (TryMax - TryMin);

        /// <summary>True when member a goes ahead of member b: larger first, equal size the lower id.</summary>
        public static bool Ahead(in ParadeMember a, in ParadeMember b) => a.Size > b.Size || (a.Size == b.Size && a.Id < b.Id);

        /// <summary>Sorts the line in place, largest first. Equal size: the lower id. No allocation.</summary>
        public static void Order(List<ParadeMember> members)
        {
            for (int i = 1; i < members.Count; i++)
            {
                var m = members[i];
                int j = i - 1;
                while (j >= 0 && Ahead(m, members[j])) { members[j + 1] = members[j]; j--; }
                members[j + 1] = m;
            }
        }

        /// <summary>
        /// The slimes that form a parade with <paramref name="self"/>: the nearest that may join, within <see cref="GatherMeters"/>,
        /// up to <see cref="MaxMembers"/> with self. Fills <paramref name="picked"/> with candidate indices (nearest first) and returns the
        /// member count with self, or 0 when fewer than <see cref="MinMembers"/> can go.
        /// </summary>
        public static int Pick(in ParadeFacts self, IReadOnlyList<ParadeCandidate> candidates, List<int> picked)
        {
            picked.Clear();
            if (!MayJoin(self)) return 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c.Facts.Id == self.Id || c.Distance > GatherMeters || !MayJoin(c.Facts)) continue;
                int at = picked.Count;
                while (at > 0 && candidates[picked[at - 1]].Distance > c.Distance) at--;
                picked.Insert(at, i);
            }
            if (picked.Count > MaxMembers - 1) picked.RemoveRange(MaxMembers - 1, picked.Count - (MaxMembers - 1));
            if (picked.Count + 1 < MinMembers) { picked.Clear(); return 0; }
            return picked.Count + 1;
        }

        /// <summary>Why a member must leave now, or None. The first matching reason wins.</summary>
        public static ParadeLeave BreakReason(in ParadeFacts f)
        {
            if (f.Held) return ParadeLeave.Held;
            if (f.Recall) return ParadeLeave.Recall;
            if (!f.ShipLanded) return ParadeLeave.TakeOff;
            if (f.Dead) return ParadeLeave.Despawn;
            if (f.Scared) return ParadeLeave.Scared;
            if (f.HurtRecent) return ParadeLeave.Hurt;
            if (f.Fed) return ParadeLeave.Fed;
            if (f.MonsterNear) return ParadeLeave.Danger;
            if (f.HasJob || f.Napping) return ParadeLeave.Job;
            if (f.Aboard || f.InHull || f.InFacility || f.Floating || f.InChain || f.Launching || f.Stacked) return ParadeLeave.BadPlace;
            return ParadeLeave.None;
        }

        /// <summary>
        /// True when one route sample has room for the largest member. <paramref name="edgeDistance"/> is the distance to the nearest
        /// nav mesh edge. A bridge, the ship (hull or the ship below), a doorway, a keep-clear circle or a blocked-wander point refuse it.
        /// </summary>
        public static bool RoomOk(float edgeDistance, float largestRadius, bool onBridge, float hullDistance, float doorDistance,
            bool shipBelow, bool keepClear, bool apiBlocked)
        {
            if (onBridge || shipBelow || keepClear || apiBlocked) return false;
            if (edgeDistance < Math.Max(0f, largestRadius) + RoomMargin) return false;
            if (hullDistance < HullClear) return false;
            if (doorDistance < DoorClear) return false;
            return true;
        }

        /// <summary>Gap between the centres of two neighbours in the line: the radii added plus a little, about one body length.</summary>
        public static float Spacing(float radiusAhead, float radiusSelf) => Math.Max(0f, radiusAhead) + Math.Max(0f, radiusSelf) + Gap;

        /// <summary>Distance from the leader to member <paramref name="index"/> (0 is the leader) along the trail. Radii are in line order.</summary>
        public static float DistanceBehind(IReadOnlyList<float> radii, int index)
        {
            float d = 0f;
            for (int i = 1; i <= index && i < radii.Count; i++) d += Spacing(radii[i - 1], radii[i]);
            return d;
        }

        /// <summary>A follower hops only after the slime ahead landed and <see cref="RippleSeconds"/> passed. This makes the line ripple.</summary>
        public static bool MayStep(bool aheadHopping, float secondsSinceAheadLanded) => !aheadHopping && secondsSinceAheadLanded >= RippleSeconds;

        /// <summary>The point one hop from <paramref name="from"/> toward <paramref name="to"/>, no longer than <paramref name="maxHop"/>. False when already close.</summary>
        public static bool StepPoint((float x, float z) from, (float x, float z) to, float maxHop, out (float x, float z) point)
        {
            point = from;
            float dx = to.x - from.x, dz = to.z - from.z;
            float d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < MinStepMeters) return false;
            point = d <= maxHop ? to : (from.x + dx / d * maxHop, from.z + dz / d * maxHop);
            return true;
        }

        /// <summary>The leader waits (its next hop is delayed) while the last follower lags this far behind the tail position.</summary>
        public static bool LeaderWaits(float tailGap) => tailGap > LeaderWaitMeters;

        /// <summary>A follower that lags this far behind its place, or failed too many steps, is lost and leaves.</summary>
        public static bool IsLost(float gap, int failedSteps) => gap > LostMeters || failedSteps >= MaxFailedSteps;

        /// <summary>The parade ends with fewer than <see cref="KeepMembers"/> members.</summary>
        public static bool Ends(int members) => members < KeepMembers;

        /// <summary>The index of the next leader after the leader left: the first of the order (the line is kept sorted). -1 when none.</summary>
        public static int NextLeader(IReadOnlyList<ParadeMember> ordered) => ordered.Count > 0 ? 0 : -1;

        /// <summary>The leader arrived when its plan rests within <see cref="ArriveMeters"/> of the goal.</summary>
        public static bool Arrived(float distanceToGoal, bool planResting) => planResting && distanceToGoal <= ArriveMeters;

        /// <summary>True when the parade ran out of time (a leader that cannot reach its goal).</summary>
        public static bool TimedOut(float age) => age >= MaxSeconds;

        /// <summary>The goal distance is in the band for a parade walk.</summary>
        public static bool GoalBand(float distance) => distance >= GoalMin && distance <= GoalMax;

        /// <summary>The goal lies inside every member's wander circle (anchor and range, in the same flat plane).</summary>
        public static bool InsideAll((float x, float z) goal, IReadOnlyList<(float x, float z)> anchors, IReadOnlyList<float> ranges)
        {
            for (int i = 0; i < anchors.Count && i < ranges.Count; i++)
            {
                float dx = goal.x - anchors[i].x, dz = goal.z - anchors[i].z;
                if (dx * dx + dz * dz > ranges[i] * ranges[i]) return false;
            }
            return true;
        }

        /// <summary>
        /// The index of the route corner to walk toward from a point: the end of the route segment nearest to the point.
        /// A new leader in the middle of the route starts at the right corner, not at the first.
        /// </summary>
        public static int NextCorner((float x, float z) from, IReadOnlyList<(float x, float z)> corners)
        {
            if (corners.Count == 0) return -1;
            int best = 0;
            float bestD = Flat(from, corners[0]);
            for (int i = 1; i < corners.Count; i++)
            {
                float d = SegmentDistance(from, corners[i - 1], corners[i]);
                if (d < bestD - 0.01f) { bestD = d; best = i; }
            }
            return best;
        }

        private static float SegmentDistance((float x, float z) p, (float x, float z) a, (float x, float z) b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            float len2 = dx * dx + dz * dz;
            float t = len2 < 1e-6f ? 0f : ((p.x - a.x) * dx + (p.z - a.z) * dz) / len2;
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return Flat(p, (a.x + dx * t, a.z + dz * t));
        }

        private static float Flat((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
