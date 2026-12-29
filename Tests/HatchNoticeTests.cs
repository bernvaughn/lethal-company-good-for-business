using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HatchNoticeTests
    {
        private static Dictionary<SlimeType, int> Alive(params (SlimeType, int)[] rows) => rows.ToDictionary(r => r.Item1, r => r.Item2);

        [Fact] public void FirstOfItsKind_IsShown()
        {
            var (d, a) = HatchNotice.Decide(Alive(), new[] { SlimeType.Lantern }, true);
            Assert.True(d[0].Shown); Assert.Equal("new kind", d[0].Reason);
            Assert.Equal(new[] { SlimeType.Lantern }, a);
        }

        [Fact] public void SecondOfTheSameKind_IsNotShown()
        {
            var (d, a) = HatchNotice.Decide(Alive((SlimeType.Lantern, 1)), new[] { SlimeType.Lantern }, true);
            Assert.False(d[0].Shown); Assert.Contains("1 alive", d[0].Reason); Assert.Empty(a);
        }

        // The host-side count includes babies and floating slimes, so each of these arrives as a count of 1.
        [Fact] public void OneAliveOnlyAsABaby_IsNotShown()
        {
            var (_, a) = HatchNotice.Decide(Alive((SlimeType.Scout, 1)), new[] { SlimeType.Scout }, true);
            Assert.Empty(a);
        }

        [Fact] public void OneAliveOnlyInOrbit_IsNotShown()
        {
            var (_, a) = HatchNotice.Decide(Alive((SlimeType.Medic, 1)), new[] { SlimeType.Medic }, true);
            Assert.Empty(a);
        }

        [Fact] public void OnlyADeadOne_CountsAsZero_AndIsShown()
        {
            var (_, a) = HatchNotice.Decide(Alive((SlimeType.Medic, 0)), new[] { SlimeType.Medic }, true);
            Assert.Single(a);
        }

        [Fact] public void TwoEggsOfOneNewKind_GiveOneTip()
        {
            var (d, a) = HatchNotice.Decide(Alive(), new[] { SlimeType.Porter, SlimeType.Porter }, true);
            Assert.Single(a);
            Assert.False(d[1].Shown); Assert.Contains("earlier in this batch", d[1].Reason);
        }

        [Fact] public void SettingOff_ShowsNothing()
        {
            var (d, a) = HatchNotice.Decide(Alive(), new[] { SlimeType.Lantern }, false);
            Assert.Empty(a); Assert.Equal("setting off", d[0].Reason);
        }

        [Fact] public void Tips_CapAtThree_WithSummary()
        {
            var kinds = new[] { SlimeType.Lantern, SlimeType.Scout, SlimeType.Medic, SlimeType.Porter, SlimeType.Casino };
            var tips = HatchNotice.Tips(kinds);
            Assert.Equal(HatchNotice.MaxTips, tips.Count);
            Assert.Equal(HatchNotice.SummaryHeader, tips[2].Header);
            Assert.Contains(SlimeRoster.NameOf(SlimeType.Casino), tips[2].Body);
        }

        [Fact] public void Tips_ThreeKinds_ThreeSingleTips()
        {
            var tips = HatchNotice.Tips(new[] { SlimeType.Lantern, SlimeType.Scout, SlimeType.Medic });
            Assert.Equal(3, tips.Count);
            Assert.Equal("Lantern Slime", tips[0].Header);
            Assert.Equal("A Lantern Slime has hatched. It lights the way.", tips[0].Body);
        }

        [Fact] public void EveryLoreRow_HasShortHatchedLine()
        {
            foreach (var e in SlimeLore.All)
            {
                Assert.False(string.IsNullOrWhiteSpace(e.Hatched), e.Kind.ToString());
                Assert.True(e.Hatched.Length < 40, e.Kind.ToString());
                Assert.DoesNotContain("{", e.Hatched);
            }
        }
    }
}
