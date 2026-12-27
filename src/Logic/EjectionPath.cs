using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The flight of a slime out of the ship when the crew is fired. Pure maths: the point depends only on the
    /// time and the seed, so every peer draws the same motion with no network message.
    /// </summary>
    public static class EjectionPath
    {
        /// <summary>Seconds to reach the door from inside the ship.</summary>
        public const float ToDoorSeconds = 1.5f;
        /// <summary>Acceleration toward space after the door, in metres per second squared.</summary>
        public const float SpaceAcceleration = 14f;
        /// <summary>Half-angle of the cone the slimes fan out in, in degrees.</summary>
        public const float ConeDegrees = 30f;
        /// <summary>Time between two launches, when few slimes fly.</summary>
        public const float StepSeconds = 0.06f;
        /// <summary>The last slime leaves no later than this, however many fly.</summary>
        public const float MaxStaggerSeconds = 1.5f;
        /// <summary>A slime already on the outer deck drifts at once, from its own spot, with this share of the acceleration. All deck slimes use the same share, so one never runs through another.</summary>
        public const float DeckAccelerationFactor = 0.4f;
        /// <summary>A deck slime drifts straight from its own spot. Its paths stay parallel, because a fan from spread-out starts would cross.</summary>
        public const float DeckSpreadFactor = 0f;
        /// <summary>Gap between neighbours at the door gate, as a multiple of the biggest body radius.</summary>
        public const float GateSpacing = 2.6f;

        /// <summary>The own path of one slime: when it leaves, how it fans out, how fast and how it spins.</summary>
        public struct Lane
        {
            public float Delay;
            public float DirU, DirV;
            public float GateU, GateV;
            public float Speed;
            public (float x, float y, float z) Spin;
        }

        /// <summary>The time between launches for a group of the given size.</summary>
        public static float Step(int count) => Math.Min(StepSeconds, MaxStaggerSeconds / Math.Max(1, count));

        /// <summary>
        /// The lane for the slime of the given rank. The rank is its place in the sorted group. The direction and the
        /// gate offset follow one golden-angle spiral, so neighbours fan apart and never cross.
        /// </summary>
        public static Lane Plan(int rank, int count, int seed, float maxRadius, bool outside)
        {
            count = Math.Max(1, count);
            rank = Math.Max(0, rank);
            float angle = rank * 2.39996323f;
            float q = (float)Math.Sqrt((rank + 0.5f) / count);
            float tan = (float)Math.Tan(ConeDegrees * Math.PI / 180.0);
            float gate = GateSpacing * Math.Max(0.05f, maxRadius) * (float)Math.Sqrt(rank + 0.5f);
            float spread = outside ? DeckSpreadFactor : 1f;
            float ca = (float)Math.Cos(angle), sa = (float)Math.Sin(angle);
            float Rate(int salt)
            {
                float r = 20f + Unit(seed, salt) * 40f;
                return Unit(seed, salt + 10) < 0.5f ? -r : r;
            }
            return new Lane
            {
                Delay = outside ? 0f : rank * Step(count),
                DirU = tan * q * ca * spread,
                DirV = tan * q * sa * spread,
                GateU = outside ? 0f : gate * ca,
                GateV = outside ? 0f : gate * sa,
                Speed = outside ? DeckAccelerationFactor : 0.9f + Unit(seed, 6) * 0.2f,
                Spin = (Rate(3), Rate(4), Rate(5)),
            };
        }

        /// <summary>Euler angles in degrees. A slow, constant spin that starts when the slime leaves.</summary>
        public static (float x, float y, float z) Tumble(float seconds, Lane lane)
        {
            float t = Math.Max(0f, seconds - lane.Delay);
            return (lane.Spin.x * t, lane.Spin.y * t, lane.Spin.z * t);
        }

        /// <summary>World point at the given time. A slime inside the ship goes through the door; one on the deck drifts from where it is.</summary>
        public static (float x, float y, float z) Position(
            (float x, float y, float z) start, (float x, float y, float z) door, (float x, float y, float z) space,
            bool startsInside, float seconds, Lane lane)
        {
            float t = Math.Max(0f, seconds - lane.Delay);
            var from = door;
            var n = Direction(from, space);
            var (u, v) = Basis(n);
            var dir = Normalize((n.x + u.x * lane.DirU + v.x * lane.DirV, n.y + u.y * lane.DirU + v.y * lane.DirV, n.z + u.z * lane.DirU + v.z * lane.DirV));
            float accel = SpaceAcceleration * lane.Speed;

            if (!startsInside)
            {
                float d = 0.5f * accel * t * t;
                return (start.x + dir.x * d, start.y + dir.y * d, start.z + dir.z * d);
            }

            var gate = (x: door.x + u.x * lane.GateU + v.x * lane.GateV, y: door.y + u.y * lane.GateU + v.y * lane.GateV, z: door.z + u.z * lane.GateU + v.z * lane.GateV);
            if (t < ToDoorSeconds)
            {
                float f = t / ToDoorSeconds;
                f *= f;
                return (start.x + (gate.x - start.x) * f, start.y + (gate.y - start.y) * f, start.z + (gate.z - start.z) * f);
            }

            float dt = t - ToDoorSeconds;
            float dist = Distance(start, gate);
            float v0 = 2f * dist / ToDoorSeconds;
            float s = v0 * dt + 0.5f * accel * dt * dt;
            return (gate.x + dir.x * s, gate.y + dir.y * s, gate.z + dir.z * s);
        }

        /// <summary>The seconds after the launch when a slime from inside is at its gate.</summary>
        public static float GateTime(Lane lane) => lane.Delay + ToDoorSeconds;

        private static (float x, float y, float z) Normalize((float x, float y, float z) a)
        {
            float len = (float)Math.Sqrt(a.x * a.x + a.y * a.y + a.z * a.z);
            if (len < 1e-6f || float.IsNaN(len) || float.IsInfinity(len)) return (0f, 0f, 1f);
            return (a.x / len, a.y / len, a.z / len);
        }

        private static ((float x, float y, float z) u, (float x, float y, float z) v) Basis((float x, float y, float z) n)
        {
            var up = Math.Abs(n.y) > 0.95f ? (1f, 0f, 0f) : (0f, 1f, 0f);
            var u = Normalize((up.Item2 * n.z - up.Item3 * n.y, up.Item3 * n.x - up.Item1 * n.z, up.Item1 * n.y - up.Item2 * n.x));
            var v = (n.y * u.z - n.z * u.y, n.z * u.x - n.x * u.z, n.x * u.y - n.y * u.x);
            return (u, v);
        }

        private static float Distance((float x, float y, float z) a, (float x, float y, float z) b)
        {
            float dx = b.x - a.x, dy = b.y - a.y, dz = b.z - a.z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        private static (float x, float y, float z) Direction((float x, float y, float z) from, (float x, float y, float z) to)
        {
            float dx = to.x - from.x, dy = to.y - from.y, dz = to.z - from.z;
            float len = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (len < 1e-4f || float.IsNaN(len) || float.IsInfinity(len)) return (0f, 0f, 1f);
            return (dx / len, dy / len, dz / len);
        }

        /// <summary>A repeatable number in [0, 1) from the seed and a salt.</summary>
        private static float Unit(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u + (uint)salt * 40503u + 0x9E3779B9u;
                h ^= h >> 15; h *= 2246822519u;
                h ^= h >> 13; h *= 3266489917u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
