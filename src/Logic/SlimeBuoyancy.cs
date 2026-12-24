using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Where a slime rests when water may cover the ground. Pure, so unit tests cover it.</summary>
    public static class SlimeBuoyancy
    {
        /// <summary>How far the slime sits under the surface, as a share of its scale (metres at scale 1).</summary>
        public const float SinkFraction = 0.1f;

        /// <summary>Highest speed at which a floating slime follows the water, in metres per second.</summary>
        public const float RiseSpeed = 1.5f;

        /// <summary>The ground when there is no water or the water is below it. Otherwise the surface minus the sink depth.</summary>
        public static float RestY(float groundY, float? surfaceY, float sinkDepth)
        {
            if (surfaceY == null || surfaceY.Value <= groundY) return groundY;
            return Math.Max(groundY, surfaceY.Value - sinkDepth);
        }

        /// <summary>Moves from current toward target by at most maxSpeed * dt. It never overshoots.</summary>
        public static float Step(float current, float target, float maxSpeed, float dt)
        {
            float max = Math.Max(0f, maxSpeed * dt);
            float d = target - current;
            if (Math.Abs(d) <= max) return target;
            return current + Math.Sign(d) * max;
        }
    }
}
