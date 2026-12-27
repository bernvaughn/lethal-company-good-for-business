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
        /// <summary>Height of the slot above (or below) the ring's middle height, in metres.</summary>
        public readonly float Height;
        /// <summary>Speed of the vertical bob, in radians per second. Each slime has its own.</summary>
        public readonly float BobSpeed;

        public OrbitSlot(float angle0, float distance, float phase) : this(angle0, distance, phase, 0f, OrbitFloat.BobRadiansPerSecond) { }

        public OrbitSlot(float angle0, float distance, float phase, float height, float bobSpeed)
        {
            Angle0 = angle0;
            Distance = distance;
            Phase = phase;
            Height = height;
            BobSpeed = bobSpeed;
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
        public const float DefaultHeightSpread = 10f;
        public const float MaxSizeSpread = 1.5f;
        public const float MinBobSpeed = 0.35f;
        public const float MaxBobSpeed = 0.7f;
        private const float GoldenRatio = 0.6180339887f;
        private const float Plastic = 0.7548776662f;
        private const float GoldenAngle = 2.3999632f;

        private static float Frac(float x) => x - (float)Math.Floor(x);

        /// <summary>
        /// Gives each slime a ring slot. <paramref name="radii"/> are body radii, in the caller's order; the result has the
        /// same order. Smaller slimes take the inner rings, so the distance grows with size. At server time
        /// <paramref name="now"/> the slimes stand at their layout angles.
        /// </summary>
        public static OrbitSlot[] Layout(IReadOnlyList<float> radii, float shipClear, float gap, float now, float heightSpread = 0f)
        {
            var result = new OrbitSlot[radii.Count];
            var order = new List<int>(radii.Count);
            for (int i = 0; i < radii.Count; i++) order.Add(i);
            order.Sort((a, b) => radii[a] != radii[b] ? radii[a].CompareTo(radii[b]) : a.CompareTo(b));

            float rMin = float.MaxValue, rMax = 0f;
            foreach (var r in radii) { rMin = Math.Min(rMin, r); rMax = Math.Max(rMax, r); }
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
                    // Each slime gets its own height, bob phase and bob speed from fixed golden-ratio sequences, so
                    // neighbours differ and the same input gives the same slots on every peer.
                    float sizeFactor = rMax > 0f ? Math.Min(MaxSizeSpread, 1f + (radii[idx] - rMin) / rMax) : 1f;
                    float height = heightSpread * sizeFactor * (2f * Frac(0.5f + GoldenRatio * (idx + 1)) - 1f);
                    float bobSpeed = MinBobSpeed + (MaxBobSpeed - MinBobSpeed) * Frac(0.1f + Plastic * (idx + 1));
                    result[idx] = new OrbitSlot(Wrap(a0), d, Wrap(GoldenAngle * (idx + 1)), height, bobSpeed);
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
            float bob = BobMeters * (float)Math.Sin(slot.Phase + slot.BobSpeed * t);
            return (slot.Distance * (float)Math.Cos(a), slot.Height + bob, slot.Distance * (float)Math.Sin(a));
        }

        /// <summary>Metres per second of the straight leg out from the door.</summary>
        public const float OutSpeed = 2.5f;
        /// <summary>Metres per second along the ring while catching up with the slot.</summary>
        public const float ArcSpeed = 3f;
        private const float MinLegSeconds = 1f;

        private struct DriftPlan
        {
            public float FromX, FromY, FromZ;
            public float DirX, DirZ;
            public float Leg1, Leg1Seconds, Leg2Seconds;
            public float EndX, EndZ;
            public float Angle1, Rem;
            public bool Valid;
        }

        private static DriftPlan PlanDrift((float x, float y, float z) from, (float x, float z) outward, OrbitSlot slot, float start)
        {
            var p = new DriftPlan { FromX = from.x, FromY = from.y, FromZ = from.z, Valid = slot.Distance > 0f };
            if (!p.Valid) return p;
            float d = slot.Distance;
            float r = (float)Math.Sqrt(from.x * from.x + from.z * from.z);
            float ox = outward.x, oz = outward.z;
            float on = (float)Math.Sqrt(ox * ox + oz * oz);
            if (on < 1e-4f) { ox = r > 1e-4f ? from.x / r : 1f; oz = r > 1e-4f ? from.z / r : 0f; }
            else { ox /= on; oz /= on; }
            if (r >= d)
            {
                // Already past the ring (a slime flying back): straight in along the radius, which never crosses the hull.
                ox = -from.x / r; oz = -from.z / r;
                p.Leg1 = r - d;
            }
            else
            {
                float b = from.x * ox + from.z * oz;
                float c = r * r - d * d;
                p.Leg1 = -b + (float)Math.Sqrt(Math.Max(0f, b * b - c));
            }
            p.DirX = ox; p.DirZ = oz;
            p.EndX = from.x + ox * p.Leg1;
            p.EndZ = from.z + oz * p.Leg1;
            p.Leg1Seconds = p.Leg1 <= 0.01f ? 0f : Math.Max(MinLegSeconds, p.Leg1 / (r >= d ? FlySpeed : OutSpeed));
            p.Angle1 = (float)Math.Atan2(p.EndZ, p.EndX);
            float slotAngle = slot.Angle0 + DriftMetersPerSecond / d * (start + p.Leg1Seconds);
            float rem = slotAngle - p.Angle1;
            rem = (float)Math.IEEERemainder(rem, TwoPi);
            p.Rem = rem;
            p.Leg2Seconds = Math.Max(MinLegSeconds, Math.Abs(rem) * d / ArcSpeed);
            return p;
        }

        /// <summary>How long the drift from <paramref name="from"/> to the slot takes, in seconds.</summary>
        public static float DriftSeconds((float x, float y, float z) from, (float x, float z) outward, OrbitSlot slot, float start)
        {
            var p = PlanDrift(from, outward, slot, start);
            return p.Valid ? p.Leg1Seconds + p.Leg2Seconds : 0f;
        }

        /// <summary>
        /// Where a slime is, <paramref name="now"/> after the drift began at <paramref name="start"/>, on its way from
        /// <paramref name="from"/> to its ring slot. All points are offsets from the ring centre. Leg 1 goes straight out along
        /// <paramref name="outward"/> (flat) until it reaches the ring radius, so it only moves away from the ship. Leg 2 follows
        /// the ring to the moving slot. Every point has flat distance from the centre at least that of the start or the ring,
        /// so a start outside the hull gives a path outside the hull. The height rises on leg 1 and settles on leg 2.
        /// </summary>
        public static (float x, float y, float z) DriftPath((float x, float y, float z) from, (float x, float z) outward, OrbitSlot slot, float start, float now)
        {
            var p = PlanDrift(from, outward, slot, start);
            if (!p.Valid) return from;
            float t = now - start;
            float d = slot.Distance;
            if (t >= p.Leg1Seconds + p.Leg2Seconds) return Position(slot, now);
            float yTarget1 = Position(slot, start + p.Leg1Seconds).y;
            float rise = Math.Max(0f, yTarget1 - p.FromY);
            if (t < p.Leg1Seconds)
            {
                float u = Smooth01(t / p.Leg1Seconds);
                return (p.FromX + p.DirX * p.Leg1 * u, p.FromY + rise * u, p.FromZ + p.DirZ * p.Leg1 * u);
            }
            float yEnd1 = p.FromY + rise;
            float u2 = Smooth01((t - p.Leg1Seconds) / p.Leg2Seconds);
            float slotAngleNow = slot.Angle0 + DriftMetersPerSecond / d * (start + t);
            float ang = slotAngleNow - p.Rem * (1f - u2);
            float y = yEnd1 + (Position(slot, start + t).y - yEnd1) * u2;
            return (d * (float)Math.Cos(ang), y, d * (float)Math.Sin(ang));
        }

        private static float Smooth01(float u)
        {
            u = Math.Max(0f, Math.Min(1f, u));
            return u * u * (3f - 2f * u);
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
