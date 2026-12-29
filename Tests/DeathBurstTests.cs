using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DeathBurstTests
    {
        [Theory]
        [InlineData("Rocket Launcher", true)]
        [InlineData("RPG", true)]
        [InlineData("Dynamite stick", true)]
        [InlineData("Shovel", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void WeaponKeywords(string? name, bool expected) => Assert.Equal(expected, DeathBurst.IsExplosiveWeapon(name));

        [Fact]
        public void ExplosiveChoice()
        {
            Assert.True(DeathBurst.IsExplosiveDeath(true, false, null));
            Assert.True(DeathBurst.IsExplosiveDeath(false, true, "Shovel"));
            Assert.True(DeathBurst.IsExplosiveDeath(false, false, "Grenade"));
            Assert.False(DeathBurst.IsExplosiveDeath(false, false, "Shovel"));
        }

        [Fact]
        public void BiggerWithScale()
        {
            var small = DeathBurst.Plan(false, 1f, 0, DeathBurst.MaxLive);
            var big = DeathBurst.Plan(false, 6f, 0, DeathBurst.MaxLive);
            Assert.True(big.Blobs > small.Blobs);
            Assert.True(big.Spread > small.Spread);
            Assert.True(big.BlobSize > small.BlobSize);
        }

        [Fact]
        public void ExplosiveIsBigger()
        {
            var n = DeathBurst.Plan(false, 2f, 0, DeathBurst.MaxLive);
            var e = DeathBurst.Plan(true, 2f, 0, DeathBurst.MaxLive);
            Assert.True(e.Blobs > n.Blobs);
            Assert.True(e.Speed > n.Speed);
            Assert.True(e.Spread > n.Spread);
            Assert.True(e.Height > n.Height);
            Assert.True(e.Volume > n.Volume);
            Assert.True(e.SwellSeconds < n.SwellSeconds);
            Assert.Equal(0f, n.ItemThrowMeters);
            Assert.InRange(e.ItemThrowMeters, 2.5f, 4f);
        }

        [Fact]
        public void BlobCountIsCapped()
        {
            Assert.Equal(DeathBurst.PerBurstMax, DeathBurst.Plan(true, 20f, 0, DeathBurst.MaxLive).Blobs);
            Assert.Equal(5, DeathBurst.Plan(true, 20f, DeathBurst.MaxLive - 5, DeathBurst.MaxLive).Blobs);
            Assert.Equal(0, DeathBurst.Plan(true, 5f, DeathBurst.MaxLive, DeathBurst.MaxLive).Blobs);
            Assert.Equal(0, DeathBurst.Plan(true, 5f, DeathBurst.MaxLive + 50, DeathBurst.MaxLive).Blobs);
        }

        [Fact]
        public void BadInputIsSafe()
        {
            var p = DeathBurst.Plan(true, float.NaN, -4, DeathBurst.MaxLive);
            Assert.InRange(p.Blobs, 0, DeathBurst.PerBurstMax);
            Assert.False(float.IsNaN(p.Spread));
        }

        [Fact]
        public void ShrinkIsVisibleAndEndsAtZero()
        {
            const float s = 1.5f; // seconds a burst blob takes to shrink
            Assert.True(DeathBurst.ShrinkFactor(0f, s) >= 1f);
            Assert.True(DeathBurst.ShrinkFactor(0.2f, s) > 1f);
            Assert.True(DeathBurst.ShrinkFactor(0.8f, s) > 0.5f);
            Assert.True(DeathBurst.ShrinkFactor(1.3f, s) < DeathBurst.ShrinkFactor(0.8f, s));
            Assert.Equal(0f, DeathBurst.ShrinkFactor(s, s));
        }

        [Fact]
        public void SplatSamplesAreInRange()
        {
            foreach (var big in new[] { false, true })
            {
                var d = SplatSound.Samples(big);
                Assert.True(d.Length > SplatSound.SampleRate / 4);
                float max = 0f;
                foreach (var v in d) { Assert.InRange(v, -1f, 1f); max = System.Math.Max(max, System.Math.Abs(v)); }
                Assert.True(max > 0.05f);
            }
            Assert.True(SplatSound.Samples(true).Length > SplatSound.Samples(false).Length);
        }
    }
}
