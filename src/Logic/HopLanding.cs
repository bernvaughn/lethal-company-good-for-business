using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum Landing { Ok, NoFloor, FloorStep, OffMap, PathBlocked, BodyBlocked }

    /// <summary>The knobs of a landing decision. The game fills them from the hop rules.</summary>
    public struct LandingRules
    {
        /// <summary>The biggest floor step from the start floor.</summary>
        public float StepLimit;
        /// <summary>The hop follows the walk map: a landing on the ship must be a map floor.</summary>
        public bool MapGate;
        /// <summary>The map gate applies only to a candidate inside the room. Past the exit threshold any ship surface within the step limit is floor (the sill and ramp nodes may be missing from a map).</summary>
        public bool MapGateInside;
        /// <summary>The hop is a leg of the walk map. A step onto another map floor (a stair step) skips the wide path sweep and uses a narrower body.</summary>
        public bool SkipSweepOnMapStep;
    }

    /// <summary>
    /// The landing decision of one hop candidate, without Unity. The game casts the ray and hands over the heights it hit;
    /// the checks that need physics come in as callbacks. One rule for the hop search and for the tests.
    /// </summary>
    public static class HopLanding
    {
        /// <summary>One walk-map edge (0.55 m) and a margin. A map leg climbs or drops no more than this in one hop.</summary>
        public const float LegStep = 0.7f;
        public const float StairBodyFactor = 0.6f;
        public const float StairStep = 0.1f;

        /// <summary>The biggest floor step of a hop outside, for a body of the given scale. The launch floor test uses the same number.</summary>
        public static float OutsideStepLimit(float scale) => 0.6f * scale;

        // The perpendicular distance to the slope is the vertical height times cos(slope).
        public static float OutsideBodyLift(float radius, float maxSlopeDegrees = 35f) =>
            radius / (float)Math.Cos(maxSlopeDegrees * Math.PI / 180d) + 0.05f;

        /// <summary>
        /// The biggest floor step for a hop of the given flat length on a map leg. One map edge (0.7 m) for the shortest hop,
        /// then 1 m more per metre: a long hop crosses several steps of a stair (0.9 m per metre) in one hop,
        /// capped at 3.5 m so it never crosses the 5 m between two decks.
        /// </summary>
        public static float LegStepLimit(float flat) => Math.Min(3.5f, LegStep + Math.Max(0f, flat - 0.5f));

        /// <summary>The probe starts above the highest floor the hop may reach, so the ray crosses every floor within the step limit.</summary>
        public static float ProbeTop(float startFloor, float expected, float stepLimit = 0f) => Math.Max(startFloor + stepLimit, Math.Max(startFloor, expected)) + 0.6f;
        public static float ProbeSpan(float startFloor, float expected, float stepLimit = 0f) =>
            ProbeTop(startFloor, expected, stepLimit) - Math.Min(startFloor - stepLimit, Math.Min(startFloor, expected)) + 0.3f;

        /// <summary>The hit nearest the expected height among the surfaces the probe ray crosses. Null when it crosses none.</summary>
        public static (float y, bool ship)? PickFloor(float startFloor, float expected, IReadOnlyList<(float y, bool ship)> surfaces, float stepLimit = 0f)
        {
            float top = ProbeTop(startFloor, expected, stepLimit), bottom = top - ProbeSpan(startFloor, expected, stepLimit);
            (float y, bool ship)? best = null;
            float bestD = float.MaxValue;
            foreach (var s in surfaces)
            {
                if (s.y > top || s.y < bottom) continue;
                float d = Math.Abs(s.y - expected);
                if (d >= bestD) continue;
                bestD = d; best = s;
            }
            return best;
        }

        /// <param name="surfaces">Heights of every surface under the candidate, with whether the surface is part of the ship.</param>
        /// <param name="onMap">True when a floor of the walk map lies at that height under the candidate.</param>
        /// <param name="sweepBlocked">True when the wide sweep from the start to the landing floor hits something.</param>
        /// <param name="bodyBlocked">True when the body (scaled by the factor) overlaps something at the landing floor.</param>
        public static Landing Decide(float startFloor, float expected, LandingRules rules, IReadOnlyList<(float y, bool ship)> surfaces,
            Func<float, bool> onMap, Func<float, bool> sweepBlocked, Func<float, float, bool> bodyBlocked, out float floor, bool candidateOutside = false)
        {
            floor = 0f;
            var pick = PickFloor(startFloor, expected, surfaces, rules.StepLimit);
            if (pick == null) return Landing.NoFloor;
            floor = pick.Value.y;
            if (Math.Abs(floor - startFloor) > rules.StepLimit) return Landing.FloorStep;
            bool gate = rules.MapGate && !(rules.MapGateInside && candidateOutside);
            if (gate && pick.Value.ship && !onMap(floor)) return Landing.OffMap;
            bool mapStep = rules.SkipSweepOnMapStep && gate && pick.Value.ship && Math.Abs(floor - startFloor) > StairStep;
            if (!mapStep && sweepBlocked(floor)) return Landing.PathBlocked;
            if (bodyBlocked(floor, mapStep ? StairBodyFactor : 1f)) return Landing.BodyBlocked;
            return Landing.Ok;
        }
    }
}
