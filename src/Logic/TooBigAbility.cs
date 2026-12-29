using System;

namespace GoodForBusiness.Logic
{
    /// <summary>Rules for the jobs a too-big Lantern, Scout or Bee Lover does from the deck.</summary>
    public static class TooBigAbility
    {
        public const float StepMultiplier = 1.4f;

        /// <summary>The host decides when a grounded Scout or Lantern can show its moon effects.</summary>
        public static bool GiantOnMoon(bool tooBig, bool landed, bool leaving, bool shipPhase, bool floating, bool dead, bool captured)
            => tooBig && landed && !leaving && !shipPhase && !floating && !dead && !captured;

        /// <summary>1 at the first too-big stage. Above it, the ratio of the lantern list when that rises, else 1.4 per stage.</summary>
        public static float GiantBoostMultiplier(float[]? table, float[]? defaults, int stage, int firstTooBig)
        {
            if (firstTooBig < 0 || stage <= firstTooBig) return 1f;
            float at = StageBonus.ForStage(table!, defaults!, stage);
            float first = StageBonus.ForStage(table!, defaults!, firstTooBig);
            if (first > 0f && at / first > 1.0001f) return at / first;
            return (float)Math.Pow(StepMultiplier, stage - firstTooBig);
        }

        /// <summary>Seconds of the happy dance when a too-big slime lands on a moon.</summary>
        public const float LandingCheerSeconds = 2.5f;

        /// <summary>Where a landing flight is. None = no landing flight.</summary>
        public enum LandingFlight { None, Waiting, Flying, Down }

        /// <summary>The face a too-big slime shows.</summary>
        public enum TooBigFace { Normal, Sad, Excited }

        /// <summary>Sad while it floats outside the ship (orbit, above the roof, waiting for a spot). Excited on the way down. Normal once down. A flight that waits to start stays sad when it came from outside the ship.</summary>
        public static TooBigFace Face(bool tooBig, bool floating, LandingFlight flight, bool fromFloat)
        {
            if (!tooBig) return TooBigFace.Normal;
            switch (flight)
            {
                case LandingFlight.Waiting: return fromFloat ? TooBigFace.Sad : TooBigFace.Normal;
                case LandingFlight.Flying: return TooBigFace.Excited;
                case LandingFlight.Down: return TooBigFace.Normal;
                default: return floating ? TooBigFace.Sad : TooBigFace.Normal;
            }
        }

        public static string HappyLandingLine(string kind) => $"Slime happy landing ({kind}).";
    }
}
