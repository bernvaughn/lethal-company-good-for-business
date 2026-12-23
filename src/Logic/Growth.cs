using System;

namespace GoodForBusiness.Logic
{
    public static class Growth
    {
        /// <summary>Adds scrap value to growth progress. Progress is clamped to 0..1.</summary>
        public static float AddScrap(float progress, int scrapValue, int growthCost)
        {
            if (float.IsNaN(progress)) progress = 0f;
            progress = Math.Min(1f, Math.Max(0f, progress));
            if (scrapValue <= 0)
                return progress;
            if (growthCost <= 0) growthCost = 1;
            return Math.Min(1f, Math.Max(0f, progress + scrapValue / (float)growthCost));
        }

        public static bool IsGrown(float progress) => progress >= 1f;
    }
}
