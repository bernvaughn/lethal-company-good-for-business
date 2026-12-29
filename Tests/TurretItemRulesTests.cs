using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretItemRulesTests
    {
        private static TurretItemFacts F(bool covered = true) => new TurretItemFacts { Covered = covered, Self = 1, LastRiskAt = -1f };

        [Fact]
        public void ItemOutOfFireIsTaken() => Assert.Equal(TurretItemAction.Take, TurretItemRules.Decide(F(false), 0f).Action);

        [Fact]
        public void TooBigPorterEatsAnEatableTurretFirst()
        {
            var f = F(); f.CanHunt = true;
            Assert.Equal(TurretItemAction.Hunt, TurretItemRules.Decide(f, 0f).Action);
        }

        [Fact]
        public void ADeliveredTurretTakesPriorityOverAnExistingRiskSlot()
        {
            var f = F();
            f.RiskOwner = f.Self;
            f.CanHunt = true;
            Assert.Equal(TurretItemAction.Hunt, TurretItemRules.Decide(f, 100f).Action);
        }

        [Fact]
        public void GrownPorterWaitsUntilTheItemIsClear()
        {
            var f = F();
            f.GrownPorter = true;
            Assert.Equal(TurretItemAction.Wait, TurretItemRules.Decide(f, 100f).Action);
            f.Covered = false;
            Assert.Equal(TurretItemAction.Take, TurretItemRules.Decide(f, 101f).Action);
        }

        [Fact]
        public void FirstPorterTakesTheRisk() => Assert.Equal(TurretItemAction.Risk, TurretItemRules.Decide(F(), 100f).Action);

        [Fact]
        public void OnlyOneLiveRiskTakerAtATime()
        {
            var f = F(); f.RiskOwner = 2; f.RiskOwnerLive = true; f.LastRiskAt = 90f;
            var v = TurretItemRules.Decide(f, 100f);
            Assert.Equal(TurretItemAction.Wait, v.Action);
            Assert.Equal(2, v.Holder);
            f.RiskOwner = 1;
            Assert.Equal(TurretItemAction.Risk, TurretItemRules.Decide(f, 100f).Action);
        }

        [Fact]
        public void CooldownRunsFromTheLastAttempt()
        {
            var f = F(); f.LastRiskAt = 100f;
            Assert.Equal(TurretItemAction.Wait, TurretItemRules.Decide(f, 200f).Action);
            Assert.Equal(TurretItemAction.Risk, TurretItemRules.Decide(f, 281f).Action);
        }

        [Fact]
        public void DeadOwnerFreesTheSlotAfterTheCooldown()
        {
            var f = F(); f.RiskOwner = 2; f.RiskOwnerLive = false; f.LastRiskAt = 0f;
            Assert.Equal(TurretItemAction.Risk, TurretItemRules.Decide(f, 200f).Action);
        }
    }
}
