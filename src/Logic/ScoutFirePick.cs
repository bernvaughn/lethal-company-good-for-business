using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// A grown Scout picks its own fire exit for each trip. It takes one that the fewest other Scouts claimed,
    /// so two Scouts prefer different exits. No Unity types.
    /// </summary>
    public static class ScoutFirePick
    {
        /// <summary>
        /// The fire exit id to use. 0 means the moon has none, so the Scout goes in by the main entrance.
        /// <paramref name="claims"/> holds how many other Scouts claimed each id. <paramref name="exclude"/> is the last pick of this Scout (0 for none).
        /// <paramref name="roll"/> is a value from 0 up to but not including 1.
        /// </summary>
        public static int Pick(IReadOnlyList<int> fireIds, IReadOnlyDictionary<int, int> claims, int exclude, float roll)
        {
            var ids = new List<int>();
            if (fireIds != null)
                foreach (var id in fireIds)
                    if (id >= 1 && !ids.Contains(id)) ids.Add(id);
            if (ids.Count == 0) return 0;
            if (ids.Count >= 2 && exclude >= 1) ids.Remove(exclude);
            int fewest = int.MaxValue;
            foreach (var id in ids)
            {
                int c = claims != null && claims.TryGetValue(id, out var n) ? n : 0;
                if (c < fewest) fewest = c;
            }
            var best = new List<int>();
            foreach (var id in ids)
            {
                int c = claims != null && claims.TryGetValue(id, out var n) ? n : 0;
                if (c == fewest) best.Add(id);
            }
            best.Sort();
            if (roll < 0f) roll = 0f;
            int index = (int)(roll * best.Count);
            if (index >= best.Count) index = best.Count - 1;
            return best[index];
        }
    }
}
