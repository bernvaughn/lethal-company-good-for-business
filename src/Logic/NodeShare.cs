using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum NodeChoice { Go, Alternate, BackOff, Wait }

    public static class NodeShare
    {
        public static (NodeChoice kind, int index) Choose((float x, float z) from, (float x, float z) next,
            IReadOnlyList<(float x, float z)> alternates, IReadOnlyList<(float x, float z, float r)> slimes, float radius)
        {
            float distance = FlatSquared(from, next);
            bool taken = false, close = false;
            foreach (var other in slimes)
            {
                float gap = radius + other.r;
                if (FlatSquared(next, (other.x, other.z)) >= gap * gap) continue;
                taken = true;
                if (distance < 4f * gap * gap) close = true;
            }
            if (!taken) return (NodeChoice.Go, -1);

            int nearest = -1, farthest = -1;
            float best = distance, far = distance;
            for (int i = 0; i < alternates.Count; i++)
            {
                var spot = alternates[i];
                if (!HopTargets.IsClear(spot, radius, slimes)) continue;
                float d = FlatSquared(spot, next);
                if (d <= best) { best = d; nearest = i; }
                if (d > far) { far = d; farthest = i; }
            }
            if (nearest >= 0) return (NodeChoice.Alternate, nearest);
            if (close && farthest >= 0) return (NodeChoice.BackOff, farthest);
            return (NodeChoice.Wait, -1);
        }

        private static float FlatSquared((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
