using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Finds the top of game water under a point. Water is a trigger collider with QuicksandTrigger.isWater.</summary>
    public static class WaterSurface
    {
        private const float Above = 40f;
        private const float Reach = 80f;

        /// <summary>True when water covers the point above the given ground height. Quicksand is not water.</summary>
        public static bool TryFind(Vector3 world, float groundY, out float surfaceY)
        {
            surfaceY = 0f;
            var origin = new Vector3(world.x, groundY + Above, world.z);
            var hits = Physics.RaycastAll(origin, Vector3.down, Reach, Physics.AllLayers, QueryTriggerInteraction.Collide);
            bool found = false;
            foreach (var h in hits)
            {
                if (h.point.y < groundY) continue;
                var q = h.collider.GetComponent<QuicksandTrigger>() ?? h.collider.GetComponentInParent<QuicksandTrigger>();
                if (q == null || !q.isWater) continue;
                if (!found || h.point.y > surfaceY) surfaceY = h.point.y;
                found = true;
            }
            return found;
        }

        /// <summary>The height a slime of this scale rests at: the ground, or the water surface when water is higher.</summary>
        public static float SupportY(Vector3 world, float groundY, float scale)
        {
            float? surface = TryFind(world, groundY, out float s) ? s : (float?)null;
            return SlimeBuoyancy.RestY(groundY, surface, SlimeBuoyancy.SinkFraction * scale);
        }
    }
}
