using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class OldBirdAimTests
    {
        private static IReadOnlyList<(float dist, float angle, bool seen, bool eligible)> L(params (float, float, bool, bool)[] a) => a;

        [Fact] public void PicksNearestSeen() => Assert.Equal(1, OldBirdAim.Pick(false, L((30f, 0f, true, true), (10f, 10f, true, true))));
        [Fact] public void VisiblePlayerWins() => Assert.Equal(-1, OldBirdAim.Pick(true, L((10f, 0f, true, true))));
        [Fact] public void OutOfRange() => Assert.Equal(-1, OldBirdAim.Pick(false, L((61f, 0f, true, true))));
        [Fact] public void OutOfAngle() => Assert.Equal(-1, OldBirdAim.Pick(false, L((10f, 90f, true, true))));
        [Fact] public void NegativeAngleCounts() => Assert.Equal(-1, OldBirdAim.Pick(false, L((10f, -90f, true, true))));
        [Fact] public void NotSeen() => Assert.Equal(-1, OldBirdAim.Pick(false, L((10f, 0f, false, true))));
        [Fact] public void NotEligible() => Assert.Equal(0, OldBirdAim.Pick(false, L((10f, 0f, true, true), (5f, 0f, true, false))));
        [Fact] public void Empty() => Assert.Equal(-1, OldBirdAim.Pick(false, L()));

        [Fact]
        public void EligibleByDefault()
            => Assert.True(OldBirdAim.Eligible("RadMech", SlimeType.Equipment, true,
                SlimeCombat.ParseNames(SlimeCombat.DefaultIgnored), SlimeCombat.ParseNames(SlimeCombat.DefaultIgnoredTooBig)));

        [Fact]
        public void IgnoreListExcludes()
            => Assert.False(OldBirdAim.Eligible("RadMech", SlimeType.Equipment, false,
                SlimeCombat.ParseNames("RadMech"), SlimeCombat.ParseNames("")));

        [Fact]
        public void TooBigIgnoreListExcludesOnlyTooBig()
        {
            var none = SlimeCombat.ParseNames("");
            var big = SlimeCombat.ParseNames("RadMech");
            Assert.False(OldBirdAim.Eligible("RadMech", SlimeType.Equipment, true, none, big));
            Assert.True(OldBirdAim.Eligible("RadMech", SlimeType.Equipment, false, none, big));
        }
    }
}
