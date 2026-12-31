using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretItemRulesTests
    {
        private static TurretItemFacts F(bool covered = true, bool hunt = false) => new TurretItemFacts { Covered = covered, CanHunt = hunt };

        [Fact]
        public void ItemOutOfFireIsTaken() => Assert.Equal(TurretItemAction.Take, TurretItemRules.Decide(F(false)).Action);

        [Fact]
        public void TooBigPorterEatsAnEatableTurretFirst() => Assert.Equal(TurretItemAction.Hunt, TurretItemRules.Decide(F(hunt: true)).Action);

        [Fact]
        public void ItemInFireWaitsWithoutAHunt_ForEveryJob()
        {
            // The same verdict serves a grown Porter, a too-big Porter with no hunt, a Forager and a Scavenger.
            var v = TurretItemRules.Decide(F());
            Assert.Equal(TurretItemAction.Wait, v.Action);
            Assert.Equal(TurretItemRules.WaitReason, v.Reason);
        }

        [Fact]
        public void ReasonHoldsNoNumbers_SoTheSkipLineLogsOnce()
        {
            foreach (var c in TurretItemRules.WaitReason) Assert.False(char.IsDigit(c));
        }

        [Fact]
        public void NoGiveUpAtAnyTime_InFireStaysWait()
        {
            // There is no clock input: the verdict is the same at any time, so a covered item is never risked.
            for (int i = 0; i < 3; i++) Assert.Equal(TurretItemAction.Wait, TurretItemRules.Decide(F()).Action);
        }

        [Fact]
        public void WorkResumesWhenTheTurretIsOff()
        {
            Assert.Equal(TurretItemAction.Wait, TurretItemRules.Decide(F(true)).Action);
            Assert.Equal(TurretItemAction.Take, TurretItemRules.Decide(F(false)).Action);
        }
    
        [Fact]
        public void ALiveDeliveredTurretNearMakesTheItemWaitForTheHunt_EvenOutsideTheSweep()
        {
            var v = TurretItemRules.Decide(new TurretItemFacts { Covered = false, LiveTrapNear = true });
            Assert.Equal(TurretItemAction.Hunt, v.Action);
            Assert.Equal(TurretItemRules.LiveTrapReason, v.Reason);
            Assert.Equal(TurretItemAction.Take, TurretItemRules.Decide(new TurretItemFacts { Covered = false, LiveTrapNear = false }).Action);
        }
    }
}
