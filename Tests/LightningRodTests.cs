using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class LightningRodTests
    {
        private static List<(float X, float Z, bool Active)> Rods(params (float, float, bool)[] r) => new List<(float, float, bool)>(r);

        [Fact] public void NoRods_IsNever() => Assert.Equal(-1, LightningRod.Pick(0, 0, Rods(), 25f));
        [Fact] public void InRange_Picks() => Assert.Equal(0, LightningRod.Pick(10, 0, Rods((0, 0, true)), 25f));
        [Fact] public void OutOfRange_IsNever() => Assert.Equal(-1, LightningRod.Pick(30, 0, Rods((0, 0, true)), 25f));
        [Fact] public void ExactRange_Counts() => Assert.Equal(0, LightningRod.Pick(25, 0, Rods((0, 0, true)), 25f));
        [Fact] public void NearestWins() => Assert.Equal(1, LightningRod.Pick(0, 0, Rods((20, 0, true), (5, 5, true)), 25f));
        [Fact] public void InactiveRodIsSkipped() => Assert.Equal(1, LightningRod.Pick(0, 0, Rods((1, 0, false), (10, 0, true)), 25f));
        [Fact] public void ZeroRange_IsNever() => Assert.Equal(-1, LightningRod.Pick(0, 0, Rods((0, 0, true)), 0f));
        [Fact] public void NegativeRange_IsNever() => Assert.Equal(-1, LightningRod.Pick(0, 0, Rods((0, 0, true)), -5f));
        [Fact] public void HeightIsIgnored_ByDesign() => Assert.Equal(0, LightningRod.Pick(3, 4, Rods((0, 0, true)), 5f));
    }

    public class SlimeLoreTests
    {
        [Fact] public void RescueRow_HasKeywordAndText()
        {
            var e = SlimeLore.Find("rescue");
            Assert.NotNull(e);
            Assert.Contains("Too big:", e!.Text());
        }

        [Fact] public void ScavengerRow_HasKeywordAndText()
        {
            var e = SlimeLore.Find("scavenger");
            Assert.NotNull(e);
            Assert.Contains("Too big:", e!.Text());
        }

        [Fact] public void CasinoRow_HasKeywordAndText()
        {
            var e = SlimeLore.Find("casino");
            Assert.NotNull(e);
            Assert.Contains("Lucky chips", e!.Text());
        }

        [Fact] public void BatteryRow_HasKeywordAndText()
        {
            var e = SlimeLore.Find("Battery");
            Assert.NotNull(e);
            Assert.Contains("Baby:", e!.Text());
            Assert.Contains("Too big:", e.Text());
        }
    }
}
