using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>Rules for the jobs a too-big Lantern, Scout or Bee Lover does from the deck.</summary>
    public static class TooBigAbility
    {
        public const float StepMultiplier = 1.4f;

        /// <summary>1 at the first too-big stage. Above it, the ratio of the lantern list when that rises, else 1.4 per stage.</summary>
        public static float LighthouseMultiplier(float[]? table, float[]? defaults, int stage, int firstTooBig)
        {
            if (firstTooBig < 0 || stage <= firstTooBig) return 1f;
            float at = StageBonus.ForStage(table!, defaults!, stage);
            float first = StageBonus.ForStage(table!, defaults!, firstTooBig);
            if (first > 0f && at / first > 1.0001f) return at / first;
            return (float)Math.Pow(StepMultiplier, stage - firstTooBig);
        }

        /// <summary>True when the sad face shows. Lantern, Scout and Bee Lover are sad only when the job has nothing to do. Others are sad whenever too big.</summary>
        public static bool IsSad(SlimeType kind, bool tooBig, bool landed, bool hasWork)
        {
            if (!tooBig) return false;
            if (kind == SlimeType.Lantern || kind == SlimeType.Scout || kind == SlimeType.BeeLover) return !(landed && hasWork);
            return true;
        }
    }
}
