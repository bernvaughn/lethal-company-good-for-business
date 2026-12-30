using System.Globalization;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class NestBabyTests
    {
        [Fact]
        public void DefaultChanceIs35() => Assert.Equal(35, NestBaby.DefaultChance);

        private static readonly (SlimeType, bool, int)[] Kinds =
        {
            (SlimeType.Medic, false, 100),
            (SlimeType.Equipment, true, 2),
            (SlimeType.BeeLover, true, 1)
        };

        [Fact]
        public void ChanceEndpointsAndDisabledKinds()
        {
            for (int roll = 0; roll < 100; roll++)
            {
                Assert.Equal((SlimeType.None, "chance 0"), NestBaby.Decide(0, false, roll, Kinds, roll));
                var kind = roll % 3 == 2 ? SlimeType.BeeLover : SlimeType.Equipment;
                Assert.Equal((kind, "hit"), NestBaby.Decide(100, false, roll, Kinds, roll));
            }
        }

        [Fact]
        public void MissAndEmptyTableHaveSeparateReasons()
        {
            Assert.Equal("miss", NestBaby.Decide(10, false, 10, Kinds, 0).Result);
            Assert.Equal("hit", NestBaby.Decide(10, false, 9, Kinds, 0).Result);
            var disabled = new[] { (SlimeType.Medic, false, 1), (SlimeType.Equipment, true, 0) };
            Assert.Equal((SlimeType.None, "no kind enabled"), NestBaby.Decide(100, false, 0, disabled, 0));
        }

        [Fact]
        public void MovingAndSharingCannotReroll()
        {
            var book = new NestRollBook();
            Assert.True(book.TryClaim(1, (0, 2, 0), out bool taken));
            Assert.False(taken);
            Assert.False(book.TryClaim(1, (5, 2, 0), out _));
            Assert.True(book.TryClaim(2, (0.2f, 2, 0), out taken));
            Assert.True(taken);
            Assert.Equal(SlimeType.None, NestBaby.Decide(100, taken, 0, Kinds, 0).Kind);
            Assert.False(book.TryClaim(2, (8, 2, 0), out _));
            Assert.True(book.TryClaim(3, (5, 2, 0), out taken));
            Assert.False(taken);
            book.Clear();
            Assert.True(book.TryClaim(1, (0, 2, 0), out taken));
            Assert.False(taken);
        }

        [Fact]
        public void BlockedNestHasNoFallbackInsideThePile()
        {
            int probes = 0;
            var spot = NestBaby.FirstClear((2, 1, 4), (x, z) =>
            {
                probes++;
                float distance = MathF.Sqrt((x - 2) * (x - 2) + (z - 4) * (z - 4));
                Assert.InRange(distance, ClearSpots.Step - 0.0001f, NestBaby.SpotRadius);
                return null;
            });
            Assert.True(probes > 0);
            Assert.Null(spot);
        }

        [Fact]
        public void SearchStopsAtFirstClearFloorPoint()
        {
            int probes = 0;
            var spot = NestBaby.FirstClear((2, 1, 4), (x, z) => ++probes switch
            {
                1 => null,
                2 => (2, 1, 4),
                3 => (4, 1, 4),
                4 => (x, 3, z),
                _ => (x, 1.1f, z)
            });
            Assert.Equal(5, probes);
            Assert.Equal(1.1f, spot?.y);
        }

        [Fact]
        public void DebugLineUsesInvariantPositions()
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                var nest = (1.25f, -3.5f, 5f);
                string hit = NestBaby.LogLine(42, nest, 10, "hit", SlimeType.Medic, (1.75f, -3.5f, 5f));
                Assert.Contains("bug 42, nest (1.25, -3.50, 5.00), chance 10%, hit, Medic at (1.75", hit);
                Assert.Contains("no clear spot", NestBaby.LogLine(42, nest, 10, "no clear spot", SlimeType.Medic, null));
            }
            finally { CultureInfo.CurrentCulture = previous; }
        }
    }
}
