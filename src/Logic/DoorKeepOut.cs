using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The doorway keep-out lets players walk through the ship door on a moon. In orbit, and while the ship takes off, the door is shut
    /// and the rule only traps the slimes already in it. So it is off then. A hop that leaves the zone is never refused.
    /// </summary>
    public static class DoorKeepOutRule
    {
        /// <summary>True on the descent and when landed. False in orbit and during take-off.</summary>
        public static bool Active(bool inShipPhase, bool shipIsLeaving) => !inShipPhase && !shipIsLeaving;

        /// <summary>True when the rule refuses a hop from "from" to "spot".</summary>
        public static bool Refuses(bool active, (float x, float z) from, (float x, float z) spot, (float x, float z) door, float radius)
        {
            if (!active) return false;
            if (HopTargets.OutsideKeepOut(spot, door, radius)) return false;
            // A slime inside the zone may hop farther from the door, so a short hop chain leaves the zone.
            if (!HopTargets.OutsideKeepOut(from, door, radius) && Dist(spot, door) > Dist(from, door)) return false;
            return true;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }

    /// <summary>Landing anchors spread over the cabin floor, so take-off arrivals do not all land at the door.</summary>
    public static class ArrivalSpread
    {
        /// <summary>Grid points inside the box shrunk by radius, outside the keep-out disc, farthest from the door first.</summary>
        public static List<(float x, float z)> Anchors(
            (float x, float z) boundsMin, (float x, float z) boundsMax, (float x, float z) door, float radius, float keepOut)
        {
            var list = new List<(float d, float x, float z)>();
            float cell = 2f * radius + 0.3f;
            if (cell <= 0f) return new List<(float, float)>();
            float x0 = boundsMin.x + radius, x1 = boundsMax.x - radius, z0 = boundsMin.z + radius, z1 = boundsMax.z - radius;
            for (float x = x0; x <= x1 + 0.0001f; x += cell)
                for (float z = z0; z <= z1 + 0.0001f; z += cell)
                {
                    if (!HopTargets.OutsideKeepOut((x, z), door, keepOut)) continue;
                    list.Add((Dist((x, z), door), x, z));
                }
            list.Sort((a, b) => b.d.CompareTo(a.d));
            var res = new List<(float x, float z)>(list.Count);
            foreach (var c in list) res.Add((c.x, c.z));
            return res;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
