using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>Which rod takes a lightning strike. Pure logic, flat distance on the ground plane.</summary>
    public static class LightningRod
    {
        /// <summary>
        /// Index of the nearest active rod within <paramref name="range"/> metres of the strike, or -1.
        /// The range is inclusive. A range of 0 or less is never.
        /// </summary>
        public static int Pick(float strikeX, float strikeZ, IReadOnlyList<(float X, float Z, bool Active)> rods, float range)
        {
            if (rods == null || float.IsNaN(range) || range <= 0f) return -1;
            int best = -1;
            float bestSq = float.MaxValue;
            float rangeSq = range * range;
            for (int i = 0; i < rods.Count; i++)
            {
                if (!rods[i].Active) continue;
                float dx = rods[i].X - strikeX, dz = rods[i].Z - strikeZ;
                float sq = dx * dx + dz * dz;
                if (sq <= rangeSq && sq < bestSq) { bestSq = sq; best = i; }
            }
            return best;
        }
    }
}
