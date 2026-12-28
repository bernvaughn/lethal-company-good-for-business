using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Which solid hit in one column of a down-cast is the floor a player stands on. The top hit alone is wrong where an awning, a
    /// rail or a building overhang covers the floor. A standable hit has no solid within the headroom above it; of those, the one
    /// nearest the reference height (the dock) wins, and the higher on a tie.
    /// </summary>
    public static class ProbeSurface
    {
        public const float Headroom = 1f;

        /// <summary>The index of the floor hit, or -1 with no hits. With no standable hit the highest hit is taken.</summary>
        public static int Pick(IReadOnlyList<float> ys, float refY, float headroom = Headroom)
        {
            int best = -1, top = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < ys.Count; i++)
            {
                if (top < 0 || ys[i] > ys[top]) top = i;
                bool covered = false;
                for (int j = 0; j < ys.Count && !covered; j++)
                    if (j != i && ys[j] > ys[i] + 0.01f && ys[j] - ys[i] < headroom) covered = true;
                if (covered) continue;
                float d = System.Math.Abs(ys[i] - refY);
                if (d < bestD - 0.01f || (System.Math.Abs(d - bestD) <= 0.01f && best >= 0 && ys[i] > ys[best])) { bestD = d; best = i; }
            }
            return best >= 0 ? best : top;
        }
    }
}
