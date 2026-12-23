using System.Globalization;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeSaveSerializerTests
    {
        private static SlimeSaveRecord[] Sample() => new[]
        {
            new SlimeSaveRecord { Type = SlimeType.Equipment, X = 1.5f, Y = -2.25f, Z = 3.125f, GrowthProgress = 0.5f, IsGrown = false, OwnerPlayerId = 2 },
            new SlimeSaveRecord { Type = SlimeType.BeeLover, X = 0f, Y = 10f, Z = -7.5f, GrowthProgress = 1f, IsGrown = true, OwnerPlayerId = -1 },
        };

        [Fact]
        public void RoundTrip_KeepsEveryField()
        {
            var back = SlimeSaveSerializer.FromJson(SlimeSaveSerializer.ToJson(Sample()));
            Assert.Equal(2, back.Length);
            foreach (var (a, b) in Sample().Zip(back))
            {
                Assert.Equal(a.Type, b.Type);
                Assert.Equal(a.X, b.X);
                Assert.Equal(a.Y, b.Y);
                Assert.Equal(a.Z, b.Z);
                Assert.Equal(a.GrowthProgress, b.GrowthProgress);
                Assert.Equal(a.IsGrown, b.IsGrown);
                Assert.Equal(a.OwnerPlayerId, b.OwnerPlayerId);
            }
        }

        [Fact]
        public void EmptyList_RoundTrips() =>
            Assert.Empty(SlimeSaveSerializer.FromJson(SlimeSaveSerializer.ToJson(Array.Empty<SlimeSaveRecord>())));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not json")]
        [InlineData("{\"a\":1}")]
        [InlineData("[{\"type\":")]
        public void BadInput_GivesEmpty(string? json) => Assert.Empty(SlimeSaveSerializer.FromJson(json));

        [Fact]
        public void UnknownProperty_IsIgnored()
        {
            var r = SlimeSaveSerializer.FromJson("[{\"type\":1,\"x\":1,\"extra\":{\"a\":[1]},\"ownerPlayerId\":4}]");
            Assert.Single(r);
            Assert.Equal(4, r[0].OwnerPlayerId);
        }

        [Fact]
        public void UndefinedType_IsDropped()
        {
            var r = SlimeSaveSerializer.FromJson("[{\"type\":99},{\"type\":2}]");
            Assert.Single(r);
            Assert.Equal(SlimeType.BeeLover, r[0].Type);
        }

        [Fact]
        public void Output_IsCultureInvariant()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                var expected = SlimeSaveSerializer.ToJson(Sample());
                // Built by hand so it works without ICU: comma decimal, dot group, like de-DE.
                var de = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                de.NumberFormat.NumberDecimalSeparator = ",";
                de.NumberFormat.NumberGroupSeparator = ".";
                CultureInfo.CurrentCulture = de;
                Assert.Equal(expected, SlimeSaveSerializer.ToJson(Sample()));
                Assert.Equal(1.5f, SlimeSaveSerializer.FromJson(expected)[0].X);
            }
            finally { CultureInfo.CurrentCulture = old; }
        }
    }
}
