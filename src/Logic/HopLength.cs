using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The length, the arc and the speed of a slime hop. One rule for the hopper, the travel AI and the tests.
    /// A hop has a length factor k: the multiplier, or less when the hop is shortened to fit the room.
    /// </summary>
    public static class HopLength
    {
        public const float MinHop = 0.5f;
        public const float MaxHop = 0.9f;
        public const float Peak = 0.25f;
        public const float Duration = 0.45f;
        public const float TakeOffSeconds = 0.12f;

        /// <summary>The share of the full length tried in each tier. A hop is shortened before it is refused.</summary>
        public static readonly float[] Tiers = { 1f, 0.6f, 0.35f };
        public const int ShortCandidateCount = 6;

        public static float ClampMultiplier(float m) =>
            ConfigRules.Clamp(m, ConfigRules.HopLengthMultiplierMin, ConfigRules.HopLengthMultiplierMax);

        /// <summary>The shortest and longest hop (m) of a slime of this scale.</summary>
        public static (float min, float max) Range(float scale, float multiplier)
        {
            float m = ClampMultiplier(multiplier);
            return (MinHop * scale * m, MaxHop * scale * m);
        }

        /// <summary>
        /// The range for hops toward a goal at flat distance goalDist. A hop never reaches past the goal, so a long hop
        /// does not bounce around a goal with a small arrive radius.
        /// </summary>
        public static (float min, float max) CandidateRange(float min, float max, float? goalDist)
        {
            if (!goalDist.HasValue || goalDist.Value >= max) return (min, max);
            float d = Math.Max(0.1f, goalDist.Value);
            return (Math.Min(min, 0.8f * d), d);
        }

        /// <summary>Length factor of a hop: its flat length over the plain mean hop (0.7 x scale), kept within 0.3..multiplier.</summary>
        public static float Factor(float flatLength, float scale, float multiplier)
        {
            float k = flatLength / ((MinHop + MaxHop) * 0.5f * Math.Max(0.01f, scale));
            return ConfigRules.Clamp(k, 0.3f, Math.Max(0.3f, ClampMultiplier(multiplier)));
        }

        /// <summary>Peak height and air time of a hop with length factor k. Height grows faster than air time.</summary>
        public static (float peak, float duration) Arc(float scale, float k)
        {
            k = Math.Max(0.01f, k);
            if (k < 1f) k = 1f; // a short hop keeps the plain arc
            return (Peak * scale * (float)Math.Pow(k, 0.75), Duration * (float)Math.Sqrt(scale) * (float)Math.Pow(k, 0.2));
        }

        /// <summary>
        /// Draws candidate spots tier by tier, full length first, then shorter. ok decides one spot.
        /// Returns the first spot that passes, with the length factor of its tier (tier share x multiplier).
        /// </summary>
        public static bool Pick(
            (float x, float z) from, float heading, (float min, float max) range, float multiplier, Random rng,
            Func<(float x, float z), bool> ok, out (float x, float z) spot, out float k) =>
            Pick(from, heading, range, multiplier, rng, ok, out spot, out k, null);

        /// <summary>
        /// As above, with a draw that remembers the candidates. The first pass stores them and the tests that want a second look (Again).
        /// A replay pass tests only those, in the same order, so a second pass does not repeat what it cannot change.
        /// </summary>
        public static bool Pick(
            (float x, float z) from, float heading, (float min, float max) range, float multiplier, Random rng,
            Func<(float x, float z), bool> ok, out (float x, float z) spot, out float k, HopDraw? draw)
        {
            spot = default;
            k = 0f;
            float m = ClampMultiplier(multiplier);
            for (int t = 0; t < Tiers.Length; t++)
            {
                float share = Tiers[t];
                List<(float x, float z)> list;
                if (draw != null && draw.Replay)
                {
                    if (draw.Spots[t] == null) break;
                    list = draw.Spots[t]!;
                }
                else
                {
                    float lo = range.min * share, hi = range.max * share;
                    var cands = HopTargets.Candidates(from, heading, lo, hi, rng);
                    int take = t == 0 ? cands.Count : Math.Min(ShortCandidateCount, cands.Count);
                    list = new List<(float x, float z)>(take);
                    for (int i = 0; i < take; i++) list.Add(cands[i]);
                    if (draw != null) draw.Store(t, list);
                }
                for (int i = 0; i < list.Count; i++)
                {
                    if (DriveDeadline.Expired) return false;
                    if (draw != null)
                    {
                        if (draw.Replay && !draw.WantsAgain(t, i)) continue;
                        draw.At(t, i);
                    }
                    if (!ok(list[i])) continue;
                    spot = list[i];
                    k = m * share;
                    return true;
                }
            }
            return false;
        }
    }

    /// <summary>The candidates of one search, and which of them a second (squeeze) pass must test again.</summary>
    public sealed class HopDraw
    {
        internal readonly List<(float x, float z)>?[] Spots = new List<(float x, float z)>?[HopLength.Tiers.Length];
        private readonly List<bool>?[] _again = new List<bool>?[HopLength.Tiers.Length];
        private int _tier, _index;

        /// <summary>True in the second pass: only the marked candidates are tested.</summary>
        public bool Replay { get; private set; }
        public int AgainCount { get; private set; }

        internal void Store(int tier, List<(float x, float z)> list)
        {
            Spots[tier] = list;
            var flags = new List<bool>(list.Count);
            for (int i = 0; i < list.Count; i++) flags.Add(false);
            _again[tier] = flags;
        }

        internal void At(int tier, int index) { _tier = tier; _index = index; }
        internal bool WantsAgain(int tier, int index) => _again[tier] != null && _again[tier]![index];

        /// <summary>Marks the candidate under test: the second pass tests it again.</summary>
        public void Again()
        {
            var flags = _again[_tier];
            if (flags == null || flags[_index]) return;
            flags[_index] = true;
            AgainCount++;
        }

        public void StartReplay() { Replay = true; }
    }

    /// <summary>Which trips run in a steady, quick hop pace.</summary>
    public static class TravelPace
    {
        /// <summary>The pause scale: the multiplier while travelling, 1 while idle.</summary>
        public static float PauseScale(bool travelling, float multiplier) =>
            travelling ? ConfigRules.Clamp(multiplier, ConfigRules.TravelPauseMultiplierMin, ConfigRules.TravelPauseMultiplierMax) : 1f;
    }
}
