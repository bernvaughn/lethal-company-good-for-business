using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Where one floating slime sits: a ring around the ship. Same numbers on every peer.</summary>
    public readonly struct OrbitSlot
    {
        /// <summary>Angle in radians at server time 0 (so the angle at time t is Angle0 + Omega * t).</summary>
        public readonly float Angle0;
        /// <summary>Flat distance from the ship centre, in metres. Zero means not floating.</summary>
        public readonly float Distance;
        /// <summary>Phase of the small vertical bob, in radians.</summary>
        public readonly float Phase;

        public OrbitSlot(float angle0, float distance, float phase)
        {
            Angle0 = angle0;
            Distance = distance;
            Phase = phase;
        }
    }

    /// <summary>
    /// Too-big slimes float on rings around the ship while it is in orbit. Pure maths: the host writes one slot per
    /// slime, and every peer draws the same spot from the slot and the server clock. All slimes of one ring turn at one
    /// speed, so they never close up. Rings are far enough apart that slimes of different rings never touch.
    /// </summary>
    public static class OrbitFloat
    {
        public const float Gap = 1.5f;
        public const float LiftSeconds = 4f;
        public const float DriftMetersPerSecond = 0.4f;
        public const float BobMeters = 0.3f;
        public const float BobRadiansPerSecond = 0.5f;
        private const float TwoPi = (float)(Math.PI * 2.0);

        /// <summary>
        /// Gives each slime a ring slot. <paramref name="radii"/> are body radii, in the caller's order; the result has the
        /// same order. Smaller slimes take the inner rings, so the distance grows with size. At server time
        /// <paramref name="now"/> the slimes stand at their layout angles.
        /// </summary>
        public static OrbitSlot[] Layout(IReadOnlyList<float> radii, float shipClear, float gap, float now)
        {
            var result = new OrbitSlot[radii.Count];
            var order = new List<int>(radii.Count);
            for (int i = 0; i < radii.Count; i++) order.Add(i);
            order.Sort((a, b) => radii[a] != radii[b] ? radii[a].CompareTo(radii[b]) : a.CompareTo(b));

            float baseDist = shipClear + gap;
            int pos = 0, ring = 0;
            while (pos < order.Count)
            {
                var members = new List<int> { order[pos] };
                float d = baseDist + radii[order[pos]];
                int next = pos + 1;
                while (next < order.Count)
                {
                    var trial = new List<int>(members) { order[next] };
                    float td = baseDist + radii[order[next]]; // the last one is the largest
                    if (SumWidths(trial, radii, td, gap) > TwoPi) break;
                    members = trial;
                    d = td;
                    next++;
                }
                float widthSum = SumWidths(members, radii, d, gap);
                float slack = members.Count > 1 ? Math.Max(0f, TwoPi - widthSum) / members.Count : 0f;
                float omega = DriftMetersPerSecond / d;
                float angle = ring * 0.9f;
                for (int k = 0; k < members.Count; k++)
                {
                    int idx = members[k];
                    float a0 = angle - omega * now;
                    result[idx] = new OrbitSlot(Wrap(a0), d, Wrap(angle * 2f + ring));
                    if (members.Count > 1)
                    {
                        int nxt = members[(k + 1) % members.Count];
                        angle += PairWidth(radii[idx], radii[nxt], d, gap) + slack;
                    }
                }
                baseDist = d + radii[members[members.Count - 1]] + gap;
                pos = next;
                ring++;
            }
            return result;
        }

        private static float SumWidths(List<int> members, IReadOnlyList<float> radii, float d, float gap)
        {
            if (members.Count < 2) return 0f;
            float sum = 0f;
            for (int k = 0; k < members.Count; k++)
                sum += PairWidth(radii[members[k]], radii[members[(k + 1) % members.Count]], d, gap);
            return sum;
        }

        /// <summary>The angle two neighbours need on a ring of radius d so their bodies keep the gap.</summary>
        private static float PairWidth(float ri, float rj, float d, float gap)
        {
            float s = (ri + rj + gap) / (2f * d);
            return 2f * (float)Math.Asin(Math.Min(1f, s));
        }

        private static float Wrap(float a)
        {
            a %= TwoPi;
            return a < 0f ? a + TwoPi : a;
        }

        /// <summary>The offset from the ship centre at server time <paramref name="t"/>.</summary>
        public static (float x, float y, float z) Position(OrbitSlot slot, float t)
        {
            if (slot.Distance <= 0f) return (0f, 0f, 0f);
            float omega = DriftMetersPerSecond / slot.Distance;
            float a = slot.Angle0 + omega * t;
            float bob = BobMeters * (float)Math.Sin(slot.Phase + BobRadiansPerSecond * t);
            return (slot.Distance * (float)Math.Cos(a), bob, slot.Distance * (float)Math.Sin(a));
        }

        /// <summary>A smooth glide from one point to another over <paramref name="duration"/> seconds.</summary>
        public static (float x, float y, float z) Glide((float x, float y, float z) from, (float x, float y, float z) to, float t, float duration)
        {
            float u = duration <= 0f ? 1f : Math.Max(0f, Math.Min(1f, t / duration));
            u = u * u * (3f - 2f * u);
            return (from.x + (to.x - from.x) * u, from.y + (to.y - from.y) * u, from.z + (to.z - from.z) * u);
        }

        /// <summary>Metres per second of a lift from far away (a slime flying back from the ground).</summary>
        public const float FlySpeed = 8f;

        /// <summary>How long a lift takes: at least <see cref="LiftSeconds"/>, longer when it starts far from the ship.</summary>
        public static float LiftDuration(float distanceFromShip)
            => Math.Min(14f, Math.Max(LiftSeconds, distanceFromShip / FlySpeed));

        /// <summary>Extra height on a long flight, so the slime flies back in a visible arc. Zero at both ends and for a short lift.</summary>
        public static float ArcHeight(float distanceFromShip, float t, float duration)
        {
            if (distanceFromShip <= 15f || duration <= 0f) return 0f;
            float u = Math.Max(0f, Math.Min(1f, t / duration));
            return Math.Min(10f, distanceFromShip * 0.2f) * (float)Math.Sin(Math.PI * u);
        }

        /// <summary>
        /// The ship clear radius: the farthest of the given ship-local points from the centre, plus a margin for the hull.
        /// </summary>
        public static float ClearRadius(IEnumerable<(float x, float y, float z)> points, (float x, float y, float z) centre, float margin)
        {
            float best = 0f;
            foreach (var p in points)
            {
                float dx = p.x - centre.x, dy = p.y - centre.y, dz = p.z - centre.z;
                best = Math.Max(best, (float)Math.Sqrt(dx * dx + dy * dy + dz * dz));
            }
            return best + margin;
        }
    }
}
