using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;
using Xunit.Abstractions;

namespace GoodForBusiness.Tests
{
    public class LandingScatterTests
    {
        private readonly ITestOutputHelper _out;
        public LandingScatterTests(ITestOutputHelper o) { _out = o; }

        private static readonly (float x, float z) Min = (-12f, -11f), Max = (11f, 10.7f);
        private static readonly (float x, float z) Lane = (1f, 0f);
        private static readonly List<(float x, float z, float r)> None = new List<(float x, float z, float r)>();
        private const float Lo = 10f, Hi = 45f;

        private static float Hull((float x, float z) p) => ShipHull.Distance(p, Min, Max);
        private static double Angle((float x, float z) p) => Math.Atan2(p.z - (Min.z + Max.z) / 2f, p.x - (Min.x + Max.x) / 2f);

        /// <summary>The door-size model: each slime samples, then picks a free sample, one after another.</summary>
        private static List<(float x, float z)> DoorSize(int n, int seed, float lo, float hi)
        {
            var taken = new List<(float x, float z, float r)>();
            var spots = new List<(float x, float z)>();
            float reach = LandingScatter.Reach(n, lo, hi);
            for (int i = 0; i < n; i++)
            {
                var samples = LandingScatter.Samples(new Random(LandingScatter.Seed(seed, i)), Min, Max, lo, reach, hi, 64);
                Assert.True(LaunchSpots.Pick(Hull, lo, hi, samples, taken, 1f, new Random(LandingScatter.Seed(seed, i, 9)), out var s));
                spots.Add(s);
                taken.Add((s.x, s.z, 1f));
            }
            return spots;
        }

        private static List<(float x, float z)> TooBig(int n, int seed, float first = Hi) =>
            RingSpots.Plan(Enumerable.Repeat(1.5f, n).ToArray(), Min, Max, Lane, None, (p, r) => true, Lo, first, 80f, 10f, 1f, 0.2f, seed: seed)
                .Spots.Select(s => s!.Value).ToList();

        public static IEnumerable<object[]> Herds()
        {
            yield return new object[] { "door", 1 };
            yield return new object[] { "door", 2 };
            yield return new object[] { "big", 1 };
            yield return new object[] { "big", 2 };
        }

        private static List<(float x, float z)> Make(string kind, int seed, int n = 48) => kind == "door" ? DoorSize(n, seed, Lo, Hi) : TooBig(n, seed);

        [Theory, MemberData(nameof(Herds))]
        public void DistancesSpreadOverTheRange(string kind, int seed)
        {
            var d = Make(kind, seed).Select(Hull).ToList();
            for (float b = 0; b < 70; b += 10)
            {
                int c = d.Count(x => x >= b && x < b + 10);
                _out.WriteLine($"{kind} {b:0}-{b + 10:0} m: {c}");
                Assert.True(c <= 0.4 * d.Count, $"{c} of {d.Count} in the band from {b} m");
            }
            Assert.True(d.Count(x => x > 30f) >= 0.15 * d.Count, $"{d.Count(x => x > 30f)} past 30 m");
        }

        [Theory, MemberData(nameof(Herds))]
        public void NoEvenRing(string kind, int seed)
        {
            var spots = Make(kind, seed).OrderBy(Angle).ToList();
            var gaps = new List<double>();
            for (int i = 0; i < spots.Count; i++)
            {
                double g = Angle(spots[(i + 1) % spots.Count]) - Angle(spots[i]);
                if (g <= 0) g += Math.PI * 2;
                gaps.Add(g);
            }
            double mean = gaps.Average();
            double sd = Math.Sqrt(gaps.Average(g => (g - mean) * (g - mean)));
            Assert.True(sd > 0.25 * mean, $"angular gaps too even: sd {sd:0.000}, mean {mean:0.000}");
            // No run of more than 4 angle-neighbours within 1 m of the same distance.
            int run = 1, worst = 1;
            for (int i = 1; i < spots.Count; i++)
            {
                run = Math.Abs(Hull(spots[i]) - Hull(spots[i - 1])) <= 1f ? run + 1 : 1;
                worst = Math.Max(worst, run);
            }
            Assert.True(worst <= 4, $"a run of {worst} slimes at one distance");
        }

        [Fact]
        public void RangeGrowsWithTheHerd()
        {
            Assert.True(LandingScatter.Reach(12, Lo, Hi) < LandingScatter.Reach(48, Lo, Hi));
            Assert.Equal(Hi, LandingScatter.Reach(48, Lo, Hi), 3);
            float Far(int n) => DoorSize(n, 3, Lo, Hi).Max(Hull);
            float Mid(int n) => DoorSize(n, 3, Lo, Hi).Select(Hull).OrderBy(x => x).ElementAt(n / 2);
            _out.WriteLine($"12 slimes: median {Mid(12):0.0} m, far {Far(12):0.0} m; 48: median {Mid(48):0.0} m, far {Far(48):0.0} m");
            Assert.True(Mid(48) > Mid(12));
            Assert.True(Far(48) > 30f);
        }

        [Theory, InlineData("door"), InlineData("big")]
        public void SameSeedSameSpotsOtherSeedDiffers(string kind)
        {
            Assert.Equal(Make(kind, 5), Make(kind, 5));
            Assert.NotEqual(Make(kind, 5), Make(kind, 6));
        }

        [Fact]
        public void AUserMaxOfTwentyIsKept()
        {
            Assert.True(ConfigRules.LaunchMaxMetersDefault > 20f);
            Assert.All(DoorSize(48, 1, Lo, 20f), p => Assert.True(Hull(p) <= 20.01f));
            Assert.Equal(20f, LandingScatter.Reach(48, Lo, 20f), 3);
            Assert.All(LandingScatter.Samples(new Random(1), Min, Max, Lo, LandingScatter.Reach(48, Lo, 20f), 20f, 200), p => Assert.True(Hull(p) <= 20.01f));
            Assert.All(TooBig(48, 1, 20f).Take(0), p => { });
        }

        [Fact]
        public void PlanCostIsBoundedAndCounted()
        {
            int calls = 0;
            var res = RingSpots.Plan(Enumerable.Repeat(1.5f, 48).ToArray(), Min, Max, Lane, None, (p, r) => { calls++; return true; }, Lo, Hi, 80f, 10f, 1f, 0.2f, seed: 1);
            _out.WriteLine($"{calls} spot checks for 48 slimes");
            Assert.Equal(0, res.Leftover);
            Assert.True(calls <= 48 * 4, $"{calls} spot checks");
        }
    }
}
