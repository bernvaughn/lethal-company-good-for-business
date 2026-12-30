using System.Globalization;
using System.Threading;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeHitTests
    {
        [Fact]
        public void ForceHitDamagesByForce() => Assert.Equal(2, SlimeHit.Damage(true, false, false, 2, 3));

        [Fact]
        public void KillCallBecomesAHealthHit() => Assert.Equal(3, SlimeHit.Damage(true, false, true, 0, 3));

        [Fact]
        public void ZeroForceDoesNothing() => Assert.Equal(0, SlimeHit.Damage(true, false, false, 0, 3));

        [Fact]
        public void GraceGivesNoDamage()
        {
            Assert.Equal(0, SlimeHit.Damage(true, true, false, 2, 3));
            Assert.Equal(0, SlimeHit.Damage(true, true, true, 0, 3));
        }

        [Fact]
        public void NotAllowedGivesNoDamage() => Assert.Equal(0, SlimeHit.Damage(false, false, true, 5, 3));

        [Fact]
        public void ListedMonsterDoesNoDamage()
        {
            var notHostile = SlimeCombat.ParseNames(SlimeCombat.DefaultNotHostile);
            bool allowed = SlimeCombat.Attacks("Jumping Spider", SlimeType.Medic, notHostile);
            Assert.Equal(0, SlimeHit.Damage(allowed, false, true, 3, 3));
        }

        [Fact]
        public void GraceWindow()
        {
            Assert.True(SlimeHit.InGrace(10f, 9f));
            Assert.False(SlimeHit.InGrace(10f, 7f));
            Assert.False(SlimeHit.InGrace(10f, -1f));
        }

        [Fact]
        public void NoiseRangesAreFixed()
        {
            Assert.Equal(0f, SlimeHit.HearingRange(SlimeNoise.None));
            Assert.Equal(8f, SlimeHit.HearingRange(SlimeNoise.HopLanding));
            Assert.Equal(14f, SlimeHit.HearingRange(SlimeNoise.Hurt));
        }

        [Fact]
        public void LogLineIsStableUnderAnyCulture()
        {
            var old = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                Assert.Equal("Monster hit: Baboon hawk via OnCollideWithEnemy, 1 damage, 3 health left.",
                    SlimeHit.LogLine("Baboon hawk", "OnCollideWithEnemy", 1, 3));
            }
            finally { Thread.CurrentThread.CurrentCulture = old; }
        }
    }
}
