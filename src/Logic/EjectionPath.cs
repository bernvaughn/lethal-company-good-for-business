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

        public static (float x, float y, float z) DoorPoint((float x, float y, float z) door, int seed, float doorHalfWidth)
        {
            var o = DoorOffset(seed, doorHalfWidth);
            return (door.x + o.x, door.y, door.z + o.z);
        }

        /// <summary>A small sideways spread at the door, so many slimes do not stack on one point.</summary>
        public static (float x, float z) DoorOffset(int seed, float doorHalfWidth)
        {
            float a = Unit(seed, 1) * 2f - 1f;
            float b = Unit(seed, 2) * 2f - 1f;
            return (a * doorHalfWidth, b * doorHalfWidth);
        }

        /// <summary>Euler angles in degrees. The spin starts slow and rises with time. Axis and rate come from the seed.</summary>
        public static (float x, float y, float z) Tumble(float seconds, int seed)
        {
            float t = Math.Max(0f, seconds);
            float k = t * (1f + 0.5f * t);
            float Rate(int salt)
            {
                float r = 90f + Unit(seed, salt) * 180f;
                return Unit(seed, salt + 10) < 0.5f ? -r : r;
            }
            return (Rate(3) * k, Rate(4) * k, Rate(5) * k);
        }

        /// <summary>World point at the given time. A slime inside the ship goes through the door; one on the deck goes straight out.</summary>
        public static (float x, float y, float z) Position(
            (float x, float y, float z) start, (float x, float y, float z) door, (float x, float y, float z) space,
            bool startsInside, float seconds, int seed, float doorHalfWidth = 0.6f)
        {
            float t = Math.Max(0f, seconds);
            if (!startsInside)
            {
                var n = Direction(start, space);
                float d = 0.5f * SpaceAcceleration * t * t;
                return (start.x + n.x * d, start.y + n.y * d, start.z + n.z * d);
            }

            var gate = DoorPoint(door, seed, doorHalfWidth);
            if (t < ToDoorSeconds)
            {
                float f = t / ToDoorSeconds;
                f *= f;
                return (start.x + (gate.x - start.x) * f, start.y + (gate.y - start.y) * f, start.z + (gate.z - start.z) * f);
            }

            float dt = t - ToDoorSeconds;
            var dir = Direction(gate, space);
            float dist = Distance(start, gate);
            float v0 = 2f * dist / ToDoorSeconds;
            float s = v0 * dt + 0.5f * SpaceAcceleration * dt * dt;
            return (gate.x + dir.x * s, gate.y + dir.y * s, gate.z + dir.z * s);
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
