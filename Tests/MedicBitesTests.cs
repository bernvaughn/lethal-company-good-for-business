using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MedicBitesTests
    {
        [Fact]
        public void HurtPlayerCanBiteGrownMedic()
            => Assert.Equal(BiteVerdict.Ok, MedicBites.Check(SlimeType.Medic, true, 300, 50, 100, false));

        [Fact]
        public void FullHealthCannotBite()
            => Assert.Equal(BiteVerdict.FullHealth, MedicBites.Check(SlimeType.Medic, true, 300, 100, 100, false));

        [Fact]
        public void OtherRefusals()
        {
            Assert.Equal(BiteVerdict.NotMedic, MedicBites.Check(SlimeType.Equipment, true, 300, 50, 100, false));
            Assert.Equal(BiteVerdict.NotGrown, MedicBites.Check(SlimeType.Medic, false, 300, 50, 100, false));
            Assert.Equal(BiteVerdict.TooSmall, MedicBites.Check(SlimeType.Medic, true, 0, 50, 100, false));
            Assert.Equal(BiteVerdict.Dead, MedicBites.Check(SlimeType.Medic, true, 300, 50, 100, true));
        }

        [Fact]
        public void BitesStepDownToBabyAndStop()
        {
            int fed = 300;
            fed = MedicBites.FedAfterBite(fed, 300, 3); Assert.Equal(200, fed);
            fed = MedicBites.FedAfterBite(fed, 300, 3); Assert.Equal(100, fed);
            fed = MedicBites.FedAfterBite(fed, 300, 3); Assert.Equal(0, fed);
            fed = MedicBites.FedAfterBite(fed, 300, 3); Assert.Equal(0, fed);
        }

        [Fact]
        public void OverfedIsClampedToCostFirst()
            => Assert.Equal(200, MedicBites.FedAfterBite(5000, 300, 3));

        [Theory]
        [InlineData(300, 3, 100)]
        [InlineData(100, 3, 34)]
        [InlineData(10, 0, 10)]
        [InlineData(0, 3, 1)]
        [InlineData(2, 10, 1)]
        public void StepCostRounds(int cost, int steps, int expected)
            => Assert.Equal(expected, MedicBites.StepCost(cost, steps));

        [Fact]
        public void FillFollowsFed()
        {
            Assert.Equal(0f, MedicBites.Fill(SlimeType.Medic, false, 300, 300));
            Assert.Equal(1f, MedicBites.Fill(SlimeType.Equipment, true, 0, 300));
            Assert.Equal(0f, MedicBites.Fill(SlimeType.Medic, true, 0, 300));
            Assert.Equal(0.5f, MedicBites.Fill(SlimeType.Medic, true, 150, 300));
            Assert.Equal(1f, MedicBites.Fill(SlimeType.Medic, true, 900, 300));
        }

        [Fact]
        public void GrownMedicBelowCostAcceptsFood()
        {
            Assert.True(MedicBites.AcceptsFood(SlimeType.Medic, true, 200, 300));
            Assert.False(MedicBites.AcceptsFood(SlimeType.Medic, true, 300, 300));
            Assert.False(MedicBites.AcceptsFood(SlimeType.Equipment, true, 0, 300));
            Assert.True(MedicBites.AcceptsFood(SlimeType.Equipment, false, 0, 300));
        }

        [Fact]
        public void HealCapsAtMax()
        {
            Assert.Equal(70, MedicBites.HealedHealth(50, 20));
            Assert.Equal(100, MedicBites.HealedHealth(90, 20));
        }

        [Fact]
        public void Tips()
        {
            Assert.Equal("Eat a bite: [E]", MedicBites.TipFor(BiteVerdict.Ok));
            Assert.Equal("Full health", MedicBites.TipFor(BiteVerdict.FullHealth));
            Assert.Equal("Too small to bite", MedicBites.TipFor(BiteVerdict.TooSmall));
        }
    
        [Fact]
        public void MinBiteFedValues()
        {
            Assert.Equal(100, MedicBites.MinBiteFed(300, 3));
            Assert.Equal(32, MedicBites.MinBiteFed(100, 3));
            Assert.Equal(1, MedicBites.MinBiteFed(2, 3));
            Assert.Equal(300, MedicBites.MinBiteFed(300, 1));
        }

        [Fact]
        public void RegrownPointCannotBite()
            => Assert.Equal(BiteVerdict.TooSmall, MedicBites.Check(SlimeType.Medic, true, 1, 50, 100, false, 100));

        [Fact]
        public void EveryBiteFromFullWorks()
        {
            int fed = 300;
            for (int i = 0; i < 3; i++)
            {
                Assert.Equal(BiteVerdict.Ok, MedicBites.Check(SlimeType.Medic, true, fed, 50, 100, false, MedicBites.MinBiteFed(300, 3)));
                fed = MedicBites.FedAfterBite(fed, 300, 3);
            }
            Assert.Equal(0, fed);
        }
    }
}
