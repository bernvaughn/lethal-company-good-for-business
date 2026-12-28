using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Column test for a too-big body at a landing spot. The lifted sphere of BuildingClearance misses a low box that stands
    /// beside the body (a shipping container); this test reads the nearest point of each collider at a few heights of the
    /// body column. No Unity types. The layer of the collider never matters: the caller queries every solid layer.
    /// </summary>
    public static class BodyClear
    {
        /// <summary>Anything that rises less than this above the floor is a kerb or a step, never a wall.</summary>
        public const float StepMeters = 0.5f;
        /// <summary>Planners use this extra margin, so the live check never fires right after a landing.</summary>
        public const float PlanMargin = 0.25f;

        /// <summary>Heights above the floor at which the column is sampled: just over the step, the middle and just under the top.</summary>
        public static float[] SampleHeights(float bodyRadius) =>
            new[] { StepMeters + 0.05f, Math.Max(StepMeters + 0.1f, bodyRadius), Math.Max(StepMeters + 0.2f, 2f * bodyRadius - 0.05f) };

        /// <summary>
        /// True when this collider blocks the body column. <paramref name="closest"/> is the collider's nearest point to the body axis at
        /// the sample height. It blocks when it lies higher than a step above the floor, lower than the body top and within the radius plus the margin.
        /// </summary>
        public static bool Blocks(ColliderFacts facts, (float x, float y, float z) closest, (float x, float z) axis, float floorY, float bodyRadius, float margin)
        {
            if (!BuildingClearance.Counts(facts)) return false;
            if (closest.y <= floorY + StepMeters || closest.y >= floorY + 2f * bodyRadius) return false;
            float dx = closest.x - axis.x, dz = closest.z - axis.z;
            float r = bodyRadius + Math.Max(0f, margin);
            return dx * dx + dz * dz < r * r;
        }

        /// <summary>The line for a spot that was refused for a solid collider.</summary>
        public static string RefusedLine(string kind, string collider, string layer) =>
            $"Slime launch spot refused ({kind}): overlaps {collider} (layer {layer})";
    }
}
