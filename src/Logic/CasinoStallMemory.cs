using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public sealed class CasinoStallMemory
    {
        private readonly List<(float x, float z, float dx, float dz)> _stalls = new();

        public void Clear() => _stalls.Clear();

        public void Note((float x, float z) point, (float x, float z) goal)
        {
            float dx = goal.x - point.x, dz = goal.z - point.z;
            float length = MathF.Sqrt(dx * dx + dz * dz);
            if (length > 0.001f) _stalls.Add((point.x, point.z, dx / length, dz / length));
        }

        public bool RoutesThrough((float x, float z) from, (float x, float z) to, float radius)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            float length2 = dx * dx + dz * dz;
            if (length2 < 0.000001f) return false;
            float near2 = (radius + 0.5f) * (radius + 0.5f);
            foreach (var stall in _stalls)
            {
                float x = stall.x - from.x, z = stall.z - from.z;
                if (x * x + z * z <= near2)
                {
                    // Allow a turn away from a stall, even when still standing on it.
                    if (dx * stall.dx + dz * stall.dz >= MathF.Sqrt(length2 * 0.5f)) return true;
                    continue;
                }
                float t = Math.Clamp((x * dx + z * dz) / length2, 0f, 1f);
                x -= t * dx;
                z -= t * dz;
                if (x * x + z * z <= near2) return true;
            }
            return false;
        }
    }
}
