using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class EggKindsTests
    {
        [Fact]
        public void BothEnabledUsesRoll()
        {
            Assert.Equal(SlimeType.Equipment, EggKinds.Pick(true, true, 0));
            Assert.Equal(SlimeType.BeeLover, EggKinds.Pick(true, true, 1));
        }

        [Fact]
        public void OneEnabled()
        {
            Assert.Equal(SlimeType.Equipment, EggKinds.Pick(true, false, 1));
            Assert.Equal(SlimeType.BeeLover, EggKinds.Pick(false, true, 0));
        }

        [Fact]
        public void NoneEnabledFallsBackToEquipment()
        {
            Assert.Equal(SlimeType.Equipment, EggKinds.Pick(false, false, 1));
        }

        private static (SlimeType, bool, int)[] Kinds(bool eq, int eqW, bool bee, int beeW, bool med, int medW) => new[]
        {
            (SlimeType.Equipment, eq, eqW), (SlimeType.BeeLover, bee, beeW), (SlimeType.Medic, med, medW),
        };

        [Theory]
        [InlineData(0, SlimeType.Equipment)]
        [InlineData(9, SlimeType.Equipment)]
        [InlineData(10, SlimeType.BeeLover)]
        [InlineData(19, SlimeType.BeeLover)]
        [InlineData(20, SlimeType.Medic)]
        [InlineData(29, SlimeType.Medic)]
        [InlineData(30, SlimeType.Equipment)]
        public void WeightedPickUsesWeights(int roll, SlimeType expected)
        {
            Assert.Equal(expected, EggKinds.Pick(Kinds(true, 10, true, 10, true, 10), roll));
        }

        [Fact]
        public void WeightedPickSkipsDisabledAndZeroWeight()
        {
            for (int roll = 0; roll < 50; roll++)
            {
                Assert.Equal(SlimeType.Medic, EggKinds.Pick(Kinds(false, 10, true, 0, true, 5), roll));
            }
        }

        [Fact]
        public void WeightedPickWithNothingGivesNone()
        {
            Assert.Equal(SlimeType.None, EggKinds.Pick(Kinds(false, 10, false, 10, false, 10), 7));
            Assert.Equal(SlimeType.None, EggKinds.Pick(Kinds(true, 0, true, 0, true, 0), 7));
        }

        [Fact]
        public void WeightedPickWeightsTheOdds()
        {
            int medic = 0;
            for (int roll = 0; roll < 100; roll++)
                if (EggKinds.Pick(Kinds(true, 10, true, 10, true, 30), roll) == SlimeType.Medic) medic++;
            Assert.Equal(60, medic);
        }

        [Theory]
        [InlineData(3, SlimeType.Medic)]
        [InlineData(1, SlimeType.Equipment)]
        [InlineData(2, SlimeType.BeeLover)]
        [InlineData(0, SlimeType.None)]
        [InlineData(4, SlimeType.Lantern)]
        [InlineData(5, SlimeType.Scout)]
        [InlineData(6, SlimeType.None)]
        [InlineData(7, SlimeType.Prospector)]
        [InlineData(8, SlimeType.Battery)]
        [InlineData(9, SlimeType.Rescue)]
        [InlineData(10, SlimeType.Porter)]
        [InlineData(11, SlimeType.Scavenger)]
        [InlineData(12, SlimeType.Casino)]
        [InlineData(13, SlimeType.Distraction)]
        [InlineData(14, SlimeType.Cooking)]
        [InlineData(15, SlimeType.Forager)]
        [InlineData(16, SlimeType.None)]
        [InlineData(-5, SlimeType.None)]
        public void FromSave(int data, SlimeType expected)
        {
            Assert.Equal(expected, EggKinds.FromSave(data));
        }

        [Theory]
        [InlineData(5, 13)]
        [InlineData(0, 3)]
        [InlineData(-4, 3)]
        [InlineData(40, 100)]
        public void RawScrapValue(int wanted, int expected)
        {
            Assert.Equal(expected, EggKinds.RawScrapValue(wanted));
        }

        private static readonly (SlimeType Kind, bool Enabled, int Weight)[] Table =
        {
            (SlimeType.Equipment, true, 10), (SlimeType.BeeLover, true, 1), (SlimeType.Medic, true, 50),
        };

        [Fact]
        public void PickEqual_EqualShares()
        {
            var counts = new System.Collections.Generic.Dictionary<SlimeType, int>();
            for (int r = 0; r < 300; r++)
            {
                var k = EggKinds.PickEqual(Table, r);
                counts[k] = counts.TryGetValue(k, out var c) ? c + 1 : 1;
            }
            Assert.Equal(3, counts.Count);
            foreach (var c in counts.Values) Assert.Equal(100, c);
        }

        [Fact]
        public void PickEqual_SkipsDisabledAndZeroWeight()
        {
            var t = new[] { (SlimeType.Equipment, false, 10), (SlimeType.BeeLover, true, 0), (SlimeType.Medic, true, 5) };
            for (int r = 0; r < 20; r++) Assert.Equal(SlimeType.Medic, EggKinds.PickEqual(t, r));
        }

        [Fact]
        public void PickEqual_NoneEnabledIsNone()
        {
            var t = new[] { (SlimeType.BeeLover, false, 1), (SlimeType.Medic, false, 1) };
            Assert.Equal(SlimeType.None, EggKinds.PickEqual(t, 7));
        }

        [Fact]
        public void PickEqual_NegativeRoll() => Assert.Contains(EggKinds.PickEqual(Table, -5), EggKinds.Hatchable(Table));

        [Fact]
        public void Hatchable_KeepsTableOrder()
            => Assert.Equal(new[] { SlimeType.Equipment, SlimeType.BeeLover, SlimeType.Medic }, EggKinds.Hatchable(Table));

        [Fact]
        public void PicksSkipKindsThatAreOff()
        {
            var t = new[] { (SlimeType.Equipment, false, 10), (SlimeType.BeeLover, true, 10), (SlimeType.Medic, false, 10), (SlimeType.Lantern, true, 10) };
            for (int r = 0; r < 200; r++)
            {
                var a = EggKinds.Pick(t, r);
                var b = EggKinds.PickEqual(t, r);
                Assert.True(a == SlimeType.BeeLover || a == SlimeType.Lantern);
                Assert.True(b == SlimeType.BeeLover || b == SlimeType.Lantern);
            }
        }

        [Fact]
        public void RemainingKindsShareTheChance()
        {
            var t = new[] { (SlimeType.Equipment, false, 10), (SlimeType.BeeLover, true, 10), (SlimeType.Lantern, true, 10) };
            int bee = 0;
            for (int r = 0; r < 100; r++) if (EggKinds.Pick(t, r) == SlimeType.BeeLover) bee++;
            Assert.Equal(50, bee);
        }

        [Fact]
        public void AllOffGivesNoneEverywhere()
        {
            var t = new[] { (SlimeType.Equipment, false, 10), (SlimeType.BeeLover, false, 10) };
            for (int r = 0; r < 20; r++)
            {
                Assert.Equal(SlimeType.None, EggKinds.Pick(t, r));
                Assert.Equal(SlimeType.None, EggKinds.PickEqual(t, r));
            }
            Assert.Empty(EggKinds.Hatchable(t));
        }
    }
}
