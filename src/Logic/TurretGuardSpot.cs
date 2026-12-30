using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Finds a spot near a turret that is inside the aura and outside the turret's line of fire. No game types.</summary>
    public static class TurretGuardSpot
    {
        /// <summary>Distances from the turret to try, as a fraction of the aura range.</summary>
        private static readonly float[] Rings = { 0.5f, 0.4f, 0.6f, 0.3f, 0.7f };
        private const int Steps = 24;
        /// <summary>A spot nearer than this to the turret is too close to its body.</summary>
        public const float MinMeters = 2.5f;

        /// <summary>
        /// The candidate points: rings around the turret, inside range minus the body radius, and not targeted.
        /// Behind the turret comes first, then beside it. Prefer half range, then a short approach.
        /// Returns false with a reason when no point passes.
        /// </summary>
        public static bool Pick((float x, float z) turret, (float x, float z) facing, (float x, float z) fireDir, float rotationRange,
            TurretState state, (float x, float z) slime, float range, float bodyR, out (float x, float z) spot, out string why)
        {
            spot = default;
            float usable = range - bodyR - 0.5f;
            if (state == TurretState.Berserk) { why = $"no spot outside its fire within {range:0.#} m (berserk)"; return false; }
            if (usable < MinMeters) { why = "range too small"; return false; }
            bool found = false;
            float bestScore = float.PositiveInfinity;
            float fl = (float)Math.Sqrt(facing.x * facing.x + facing.z * facing.z);
            var fn = fl < 1e-4f ? (x: 0f, z: 1f) : (x: facing.x / fl, z: facing.z / fl);
            foreach (float ring in Rings)
            {
                float r = Math.Max(MinMeters, Math.Min(usable, range * ring));
                for (int k = 0; k < Steps; k++)
                {
                    float a = k * (float)(Math.PI * 2.0 / Steps);
                    var p = (x: turret.x + (float)Math.Cos(a) * r, z: turret.z + (float)Math.Sin(a) * r);
                    var fire = state == TurretState.Detection ? facing : fireDir;
                    // Test as if the turret were awake and firing, so a spot stays safe when the hold ends.
                    if (TurretCone.Targeted(turret, facing, fire, rotationRange, p, bodyR, false)) continue;
                    float dx = p.x - turret.x, dz = p.z - turret.z;
                    float cos = (dx * fn.x + dz * fn.z) / r; // -1 behind, 0 beside, 1 in front
                    float group = cos < -0.5f ? 0f : 1f;
                    float sx = p.x - slime.x, sz = p.z - slime.z;
                    float score = group * 10000f + Math.Abs(ring - 0.5f) * 100f + (float)Math.Sqrt(sx * sx + sz * sz);
                    if (score < bestScore) { bestScore = score; spot = p; found = true; }
                }
            }
            why = found ? "" : $"no spot outside its fire within {range:0.#} m";
            return found;
        }
    }
}
