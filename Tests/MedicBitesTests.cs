using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MedicBitesTests
    {
        [Fact]
        public void HurtPlayerCanBiteGrownMedic()
            => Assert.Equal(BiteVerdict.Ok, MedicBites.Check(SlimeType.Medic, true, 4, 1, 50, 100, false));

        [Fact]
        public void FullHealthCannotBite()
            => Assert.Equal(BiteVerdict.FullHealth, MedicBites.Check(SlimeType.Medic, true, 4, 1, 100, 100, false));

        [Fact]
        public void OtherRefusals()
        {
            Assert.Equal(BiteVerdict.NotMedic, MedicBites.Check(SlimeType.Equipment, true, 4, 1, 50, 100, false));
            Assert.Equal(BiteVerdict.NotGrown, MedicBites.Check(SlimeType.Medic, false, 4, 1, 50, 100, false));
            Assert.Equal(BiteVerdict.Dead, MedicBites.Check(SlimeType.Medic, true, 4, 1, 50, 100, true));
        }

        [Fact]
        public void BiteThatWouldKillIsRefused()
        {
            Assert.Equal(BiteVerdict.TooSmall, MedicBites.Check(SlimeType.Medic, true, 1, 1, 50, 100, false));
            Assert.Equal(BiteVerdict.TooSmall, MedicBites.Check(SlimeType.Medic, true, 0, 1, 50, 100, false));
            Assert.Equal(BiteVerdict.TooSmall, MedicBites.Check(SlimeType.Medic, true, 2, 2, 50, 100, false));
            Assert.Equal(BiteVerdict.Ok, MedicBites.Check(SlimeType.Medic, true, 3, 2, 50, 100, false));
        }

        [Theory]
        [InlineData(4, 3, 1)]
        [InlineData(9, 3, 3)]
        [InlineData(12, 0, 12)]
        [InlineData(2, 10, 1)]
        public void HealthStepRounds(int baseFull, int steps, int expected)
            => Assert.Equal(expected, MedicBites.HealthStep(baseFull, steps));

        [Theory]
        [InlineData(4, 3)]
        [InlineData(6, 5)]
        [InlineData(9, 8)]
        [InlineData(12, 11)]
        public void BitesFromFullPerStage(int full, int bites)
        {
            int step = MedicBites.HealthStep(4, 3);
            int hp = full, n = 0;
            while (MedicBites.Check(SlimeType.Medic, true, hp, step, 50, 100, false) == BiteVerdict.Ok) { hp -= step; n++; }
            Assert.Equal(bites, n);
            Assert.True(hp >= 1);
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
    }
}
