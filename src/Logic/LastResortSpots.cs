using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The last resort for too-big slimes that found no landing spot and would hang above the roof: each takes the nearest open ground that
    /// passes the hop's floor test, however far from the hull, clear of the slimes that already took a spot.
    /// </summary>
    public static class LastResortSpots
    {
        /// <summary>Seconds a slime waits above the roof before the last resort runs, when the search has not reached its limit.</summary>
        public const float WaitSeconds = 45f;
        /// <summary>The most candidates the game side tests with rays for one slime.</summary>
        public const int MaxTested = 120;

        public static bool Due(bool atLimit, float waitedSeconds) => atLimit || waitedSeconds >= WaitSeconds;

        /// <summary>
        /// Candidates are sorted nearest first. Returns, per radius, the index of the chosen candidate or -1. A candidate is taken by one slime
        /// only; two slimes keep their discs apart. <paramref name="accept"/> is the game's ray test and may be costly: it runs at most
        /// <see cref="MaxTested"/> times per slime.
        /// </summary>
        public static int[] Assign(IReadOnlyList<float> radii, IReadOnlyList<(float x, float z)> candidates, float margin, Func<int, int, bool> accept)
        {
            var res = new int[radii.Count];
            var taken = new List<(float x, float z, float r)>();
            for (int i = 0; i < radii.Count; i++)
            {
                res[i] = -1;
                int tested = 0;
                for (int k = 0; k < candidates.Count && tested < MaxTested; k++)
                {
                    var c = candidates[k];
                    bool apart = true;
                    foreach (var t in taken)
                    {
                        float dx = c.x - t.x, dz = c.z - t.z, need = radii[i] + t.r + margin;
                        if (dx * dx + dz * dz < need * need) { apart = false; break; }
                    }
                    if (!apart) continue;
                    tested++;
                    if (!accept(i, k)) continue;
                    res[i] = k;
                    taken.Add((c.x, c.z, radii[i]));
                    break;
                }
            }
            return res;
        }
    }
}

namespace GoodForBusiness.Logic
{
    /// <summary>The rest-spot search of a too-big slime widens by a step on each failed retry, up to a cap.</summary>
    public static class RestWiden
    {
        public const float StepMeters = 10f;
        public const float MaxMeters = 60f;
    }
}
