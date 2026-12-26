using System.Globalization;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class GrownSlimeSaveTests
    {
        private static GrownSlimeRecord[] Sample() => new[]
        {
            new GrownSlimeRecord { Kind = "Equipment", X = 1.5f, Y = -2.25f, Z = 3.125f, Fed = 3, Health = 7, SizeStage = 2, AbilityUsedToday = true },
            new GrownSlimeRecord { Kind = "BeeLover", X = 0f, Y = 10f, Z = -7.5f, Fed = 1, Health = 0, SizeStage = 1, AbilityUsedToday = false },
        };

        [Fact]
        public void RoundTrip_KeepsEveryField()
        {
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(Sample()));
            Assert.Null(load.Warning);
            Assert.Equal(2, load.Records.Length);
            foreach (var (a, b) in Sample().Zip(load.Records))
            {
                Assert.Equal(a.Kind, b.Kind);
                Assert.Equal(a.X, b.X);
                Assert.Equal(a.Y, b.Y);
                Assert.Equal(a.Z, b.Z);
                Assert.Equal(a.Fed, b.Fed);
                Assert.Equal(a.Health, b.Health);
                Assert.Equal(a.SizeStage, b.SizeStage);
                Assert.Equal(a.AbilityUsedToday, b.AbilityUsedToday);
            }
        }

        [Fact]
        public void Charge_RoundTrips()
        {
            var rec = new GrownSlimeRecord { Kind = "Battery", Charge = 37.5f };
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(new[] { rec }));
            Assert.Equal(37.5f, load.Records[0].Charge);
        }

        [Fact]
        public void MissingCharge_LoadsAsFull()
        {
            var load = GrownSlimeSave.Read("{\"v\":1,\"slimes\":[{\"kind\":\"Battery\",\"fed\":3}]}");
            Assert.Equal(100f, load.Records[0].Charge);
        }

        [Theory]
        [InlineData(-5f, 0f)]
        [InlineData(250f, 100f)]
        public void Charge_IsClamped(float saved, float expected)
        {
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(new[] { new GrownSlimeRecord { Kind = "Battery", Charge = saved } }));
            Assert.Equal(expected, load.Records[0].Charge);
        }

        [Fact]
        public void EmptyList_RoundTrips()
        {
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(Array.Empty<GrownSlimeRecord>()));
            Assert.Empty(load.Records);
            Assert.Null(load.Warning);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("  ")]
        public void BlankInput_GivesNoSlimesAndNoWarning(string? json)
        {
            var load = GrownSlimeSave.Read(json);
            Assert.Empty(load.Records);
            Assert.Null(load.Warning);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("[{\"type\":1}]")]
        [InlineData("{}")]
        [InlineData("{\"v\":1}")]
        [InlineData("{\"slimes\":[]}")]
        [InlineData("{\"v\":1,\"slimes\":")]
        public void BrokenInput_GivesNoSlimesAndOneWarning(string json)
        {
            var load = GrownSlimeSave.Read(json);
            Assert.Empty(load.Records);
            Assert.NotNull(load.Warning);
        }

        [Fact]
        public void UnknownAndNoneKinds_AreDroppedWithOneWarning()
        {
            var load = GrownSlimeSave.Read(
                "{\"v\":1,\"slimes\":[{\"kind\":\"Dragon\"},{\"kind\":\"None\"},{\"kind\":\"2\"},{\"x\":1},{\"kind\":\"Equipment\",\"fed\":4}]}");
            Assert.Single(load.Records);
            Assert.Equal(4, load.Records[0].Fed);
            Assert.NotNull(load.Warning);
            Assert.Contains("4", load.Warning);
        }

        [Fact]
        public void NewerVersionWithExtraFields_Loads()
        {
            var load = GrownSlimeSave.Read(
                "{\"v\":2,\"extra\":[1],\"slimes\":[{\"kind\":\"BeeLover\",\"sizeStage\":-3,\"mood\":{\"a\":1}}]}");
            Assert.Null(load.Warning);
            Assert.Single(load.Records);
            Assert.Equal(0, load.Records[0].SizeStage);
        }

        [Fact]
        public void Output_IsCultureInvariant()
        {
            var old = CultureInfo.CurrentCulture;
            try
            {
                var expected = GrownSlimeSave.Write(Sample());
                var de = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                de.NumberFormat.NumberDecimalSeparator = ",";
                de.NumberFormat.NumberGroupSeparator = ".";
                CultureInfo.CurrentCulture = de;
                Assert.Equal(expected, GrownSlimeSave.Write(Sample()));
                Assert.Equal(1.5f, GrownSlimeSave.Read(expected).Records[0].X);
            }
            finally { CultureInfo.CurrentCulture = old; }
        }

        [Fact]
        public void SlimeKinds_RoundTripEveryKindExceptNone()
        {
            foreach (var t in Enum.GetValues<SlimeType>())
            {
                if (t == SlimeType.None) { Assert.False(SlimeKinds.TryParse("None", out _)); continue; }
                Assert.True(SlimeKinds.TryParse(SlimeKinds.Name(t), out var back));
                Assert.Equal(t, back);
            }
            Assert.False(SlimeKinds.TryParse("equipment", out _));
            Assert.False(SlimeKinds.TryParse("1", out _));
            Assert.False(SlimeKinds.TryParse(null, out _));
        }

        [Fact]
        public void CookHeld_RoundTrips()
        {
            var rec = new GrownSlimeRecord
            {
                Kind = "Cooking",
                CookHeld = new System.Collections.Generic.List<HeldIngredientRecord>
                {
                    new HeldIngredientRecord { Name = "Carrot", Value = 12 },
                    new HeldIngredientRecord { Name = "Beet", Value = 9 },
                },
            };
            var back = GrownSlimeSave.Read(GrownSlimeSave.Write(new[] { rec })).Records[0];
            Assert.Equal(2, back.CookHeld!.Count);
            Assert.Equal("Carrot", back.CookHeld[0].Name);
            Assert.Equal(9, back.CookHeld[1].Value);
        }

        [Fact]
        public void CookHeld_MissingMeansNone()
        {
            var back = GrownSlimeSave.Read("{\"v\":1,\"slimes\":[{\"kind\":\"Cooking\"}]}").Records[0];
            Assert.True(back.CookHeld == null || back.CookHeld.Count == 0);
        }

        [Fact]
        public void SizeFactorRoundTrips()
        {
            var rec = new GrownSlimeRecord { Kind = "Equipment", SizeFactor = 1.17f };
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(new[] { rec }));
            Assert.Equal(1.17f, load.Records[0].SizeFactor, 3);
        }

        [Fact]
        public void MissingSizeFactorLoadsAsOne()
        {
            var load = GrownSlimeSave.Read("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"fed\":2}]}");
            Assert.Equal(1f, load.Records[0].SizeFactor);
        }

        [Fact]
        public void LifetimeFedRoundTrips()
        {
            var rec = new GrownSlimeRecord { Kind = "Equipment", LifetimeFed = 123 };
            var load = GrownSlimeSave.Read(GrownSlimeSave.Write(new[] { rec }));
            Assert.Equal(123, load.Records[0].LifetimeFed);
        }

        [Fact]
        public void MissingLifetimeFedLoadsAsZero()
        {
            var load = GrownSlimeSave.Read("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"fed\":2}]}");
            Assert.Equal(0, load.Records[0].LifetimeFed);
        }

        [Fact]
        public void NegativeLifetimeFedIsClamped()
        {
            var load = GrownSlimeSave.Read("{\"v\":1,\"slimes\":[{\"kind\":\"Equipment\",\"lifetimeFed\":-5}]}");
            Assert.Equal(0, load.Records[0].LifetimeFed);
        }
    }
}
