using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GrowthTests
    {
        [Fact] public void Facility_NearInnerDoorIsInside() => Assert.True(Growth.IsInFacility(4f, 40000f));
        [Fact] public void Facility_NearOuterDoorIsOutside() => Assert.False(Growth.IsInFacility(40000f, 4f));
        [Fact] public void Facility_NoInnerDoorIsOutside() => Assert.False(Growth.IsInFacility(float.MaxValue, 100f));
        [Fact] public void Facility_NoDoorsIsOutside() => Assert.False(Growth.IsInFacility(float.MaxValue, float.MaxValue));
        [Fact] public void Facility_TieIsOutside() => Assert.False(Growth.IsInFacility(9f, 9f));

        [Fact] public void Become_BabyWaits() => Assert.Equal(Growth.BecomeVerdict.Wait, Growth.CheckBecome(false, false, false, false, false));
        [Fact] public void Become_GrownBecomes() => Assert.Equal(Growth.BecomeVerdict.Become, Growth.CheckBecome(true, false, false, false, false));
        [Fact] public void Become_HeldDropsFirst()
        {
            Assert.Equal(Growth.BecomeVerdict.DropFirst, Growth.CheckBecome(true, false, false, true, false));
            Assert.Equal(Growth.BecomeVerdict.DropFirst, Growth.CheckBecome(true, false, false, false, true));
        }
        [Fact] public void Become_CapturedOrEjectingWaits()
        {
            Assert.Equal(Growth.BecomeVerdict.Wait, Growth.CheckBecome(true, true, false, false, false));
            Assert.Equal(Growth.BecomeVerdict.Wait, Growth.CheckBecome(true, false, true, false, false));
            Assert.Equal(Growth.BecomeVerdict.Wait, Growth.CheckBecome(true, true, false, true, true));
        }
        [Fact] public void Become_GrownItemFromSaveBecomes()
        {
            Assert.True(BabySlimeSave.TryUnpack(BabySlimeSave.Pack(SlimeType.Equipment, 300, true), out _, out _, out var grown));
            Assert.Equal(Growth.BecomeVerdict.Become, Growth.CheckBecome(grown, false, false, false, false));
        }

        [Fact] public void ExactCost_IsGrown() { Assert.True(Growth.IsGrown(Growth.AddFed(0, 300), 300)); Assert.False(Growth.IsGrown(299, 300)); }
        [Fact] public void Overfeed_IsGrownAndKeepsTotal()
        {
            Assert.Equal(350, Growth.AddFed(250, 100));
            Assert.True(Growth.IsGrown(350, 300));
            Assert.Equal("grown", Growth.ScanText(350, 300, true));
        }
        [Fact] public void CostChangedAfterFeeding()
        {
            Assert.False(Growth.IsGrown(200, 300));
            Assert.True(Growth.IsGrown(200, 150));
            Assert.Equal("fed 200 / 400", Growth.ScanText(200, 400, false));
        }
        [Fact] public void Add_ClampsAtMax() => Assert.Equal(int.MaxValue, Growth.AddFed(int.MaxValue - 1, 10));
        [Theory]
        [InlineData(0)]
        [InlineData(-50)]
        public void NonPositiveScrap_ChangesNothing(int scrap) => Assert.Equal(25, Growth.AddFed(25, scrap));
        [Fact] public void NegativeFed_BecomesZero() => Assert.Equal(5, Growth.AddFed(-3, 5));
        [Fact] public void ZeroCost_CountsAsOne() { Assert.True(Growth.IsGrown(1, 0)); Assert.False(Growth.IsGrown(0, 0)); }
        [Fact] public void CostFor_PicksPerKind()
        {
            Assert.Equal(300, Growth.CostFor(SlimeType.Equipment, 300, 400, 500));
            Assert.Equal(400, Growth.CostFor(SlimeType.BeeLover, 300, 400, 500));
            Assert.Equal(500, Growth.CostFor(SlimeType.Medic, 300, 400, 500));
            Assert.Equal("Medic Slime", Growth.KindName(SlimeType.Medic));
            Assert.Equal(600, Growth.CostFor(SlimeType.Lantern, 300, 400, 500, 600));
            Assert.Equal("Lantern Slime", Growth.KindName(SlimeType.Lantern));
            Assert.Equal(700, Growth.CostFor(SlimeType.Scout, 300, 400, 500, 600, 700));
            Assert.Equal("Scout Slime", Growth.KindName(SlimeType.Scout));
            Assert.Equal(800, Growth.CostFor(SlimeType.Prospector, 300, 400, 500, 600, 700, 800));
            Assert.Equal("Prospector Slime", Growth.KindName(SlimeType.Prospector));
            Assert.Equal("Battery Slime", Growth.KindName(SlimeType.Battery));
            Assert.Equal(900, Growth.CostFor(SlimeType.Rescue, 300, 400, 500, 600, 700, 800, 850, 900));
            Assert.Equal("Rescue Slime", Growth.KindName(SlimeType.Rescue));
            Assert.Equal(900, Growth.CostFor(SlimeType.Porter, 300, 400, 500, 600, 700, 800, porterCost: 900));
            Assert.Equal("Porter Slime", Growth.KindName(SlimeType.Porter));
            Assert.Equal("Scavenger Slime", Growth.KindName(SlimeType.Scavenger));
            Assert.Equal("Casino Slime", Growth.KindName(SlimeType.Casino));
            Assert.Equal(910, Growth.CostFor(SlimeType.Distraction, 300, 400, 500, 600, 700, 800, distractionCost: 910));
            Assert.Equal("Distraction Slime", Growth.KindName(SlimeType.Distraction));
            Assert.Equal("Cooking Slime", Growth.KindName(SlimeType.Cooking));
            Assert.Equal("Forager Slime", Growth.KindName(SlimeType.Forager));
            Assert.Equal("fed 100 / 300", Growth.ScanText(SlimeType.Medic, 100, 300, true));
            Assert.Equal("grown", Growth.ScanText(SlimeType.Medic, 300, 300, true));
            Assert.Equal("grown", Growth.ScanText(SlimeType.Equipment, 0, 300, true));
        }
        [Fact] public void KindNames()
        {
            Assert.Equal("Equipment Slime", Growth.KindName(SlimeType.Equipment));
            Assert.Equal("Bee Lover Slime", Growth.KindName(SlimeType.BeeLover));
        }
        [Fact] public void ScanText_Progress() => Assert.Equal("fed 120 / 300", Growth.ScanText(120, 300, false));
    }
}
