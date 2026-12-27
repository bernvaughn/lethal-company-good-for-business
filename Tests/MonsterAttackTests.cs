using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MonsterAttackTests
    {
        private static readonly MonsterProfile Dog = MonsterAttack.ProfileFor("MouthDog");
        private static readonly MonsterProfile Gen = MonsterAttack.ProfileFor("Some Modded Thing");

        [Theory]
        [InlineData("mouthdog", AttackStyle.DogLunge)] [InlineData("ForestGiant", AttackStyle.GiantGrab)]
        [InlineData("Bunker Spider", AttackStyle.SpiderStrike)] [InlineData("Orb Weaver", AttackStyle.SpiderStrike)]
        [InlineData("Raptor", AttackStyle.Generic)] [InlineData(null, AttackStyle.Generic)]
        public void TableLookup(string? name, AttackStyle style) => Assert.Equal(style, MonsterAttack.ProfileFor(name).Style);

        [Fact]
        public void DogIsBlindAndHearsOnlyFreshNoiseInRange()
        {
            Assert.Equal(NoticeReason.None, MonsterAttack.Notice(Dog, 2f, true, SlimeNoise.None, 0f));
            Assert.Equal(NoticeReason.Noise, MonsterAttack.Notice(Dog, 7f, false, SlimeNoise.HopLanding, 0.5f));
            Assert.Equal(NoticeReason.None, MonsterAttack.Notice(Dog, 9f, true, SlimeNoise.HopLanding, 0.5f));
            Assert.Equal(NoticeReason.None, MonsterAttack.Notice(Dog, 5f, true, SlimeNoise.HopLanding, 2f));
            Assert.Equal(NoticeReason.Noise, MonsterAttack.Notice(Dog, 13f, false, SlimeNoise.Hurt, 0f));
        }

        [Fact]
        public void SightedMonsterNeedsLineOfSightAndRange()
        {
            Assert.Equal(NoticeReason.Sight, MonsterAttack.Notice(Gen, 5f, true, SlimeNoise.None, 0f));
            Assert.Equal(NoticeReason.None, MonsterAttack.Notice(Gen, 5f, false, SlimeNoise.Dance, 0f));
            Assert.Equal(NoticeReason.None, MonsterAttack.Notice(Gen, 9f, true, SlimeNoise.None, 0f));
        }

        [Fact]
        public void IgnoreListWinsBeforeNotice()
        {
            var ignored = SlimeCombat.ParseNames("Raptor");
            Assert.False(SlimeCombat.Attacks("Raptor", Core.SlimeType.Equipment, ignored));
        }

        [Fact]
        public void NoDamageInApproachOrContact()
        {
            // Standing inside the slime (distance 0) during approach does nothing but start the wind-up.
            var (n, hit) = MonsterAttack.Step(Gen, AttackPhase.Approach, 0f, 0.1f, 0f, true, false, false);
            Assert.Equal(AttackPhase.Windup, n); Assert.False(hit);
            (n, hit) = MonsterAttack.Step(Gen, AttackPhase.Windup, 0.1f, 0.2f, 0f, true, false, false);
            Assert.Equal(AttackPhase.Windup, n); Assert.False(hit);
        }

        [Fact]
        public void HitOnlyAtHitPhaseInReach()
        {
            var (n, hit) = MonsterAttack.Step(Gen, AttackPhase.Windup, 0f, 0.6f, 1f, true, false, false);
            Assert.Equal(AttackPhase.Hit, n); Assert.False(hit);
            (n, hit) = MonsterAttack.Step(Gen, AttackPhase.Hit, 0.6f, 0.6f, 1f, true, false, false);
            Assert.Equal(AttackPhase.Recover, n); Assert.True(hit);
            (n, hit) = MonsterAttack.Step(Gen, AttackPhase.Hit, 0.6f, 0.6f, 3f, true, false, false);
            Assert.Equal(AttackPhase.Recover, n); Assert.False(hit);
        }

        [Fact]
        public void GraceBlocksSecondHit()
        {
            Assert.True(MonsterAttack.InGrace(10f, 9f));
            Assert.False(MonsterAttack.InGrace(10f, 7f));
            Assert.False(MonsterAttack.InGrace(10f, -1f));
            var (_, hit) = MonsterAttack.Step(Gen, AttackPhase.Hit, 0f, 0f, 1f, true, false, true);
            Assert.False(hit);
        }

        [Fact]
        public void RecoveryBlocksNewAttack()
        {
            var (n, _) = MonsterAttack.Step(Gen, AttackPhase.Recover, 0f, 1f, 1f, true, false, false);
            Assert.Equal(AttackPhase.Recover, n);
            (n, _) = MonsterAttack.Step(Gen, AttackPhase.Recover, 0f, 2.5f, 1f, true, false, false);
            Assert.Equal(AttackPhase.Idle, n);
        }

        [Fact]
        public void AbortsOnDeadSlimeFarSlimeTimeoutAndPlayerTarget()
        {
            Assert.Equal(AttackPhase.Idle, MonsterAttack.Step(Gen, AttackPhase.Windup, 0f, 0.1f, 1f, false, false, false).Next);
            Assert.Equal(AttackPhase.Idle, MonsterAttack.Step(Gen, AttackPhase.Approach, 0f, 0.1f, 20f, true, false, false).Next);
            Assert.Equal(AttackPhase.Idle, MonsterAttack.Step(Gen, AttackPhase.Approach, 0f, 9f, 5f, true, false, false).Next);
            Assert.Equal(AttackPhase.Idle, MonsterAttack.Step(Gen, AttackPhase.Windup, 0f, 0.1f, 1f, true, true, false).Next);
        }

        [Fact]
        public void DogBitesOneSlimePerLunge()
        {
            var d = new[] { 1.8f, 0.9f, 5f };
            Assert.Equal(1, MonsterAttack.PickDogBite(d, false));
            Assert.Equal(-1, MonsterAttack.PickDogBite(d, true));
            Assert.Equal(-1, MonsterAttack.PickDogBite(new[] { 4f }, false));
        }
    
        [Fact]
        public void SpiderWithoutTriggerFallsBackToGeneric()
        {
            Assert.Equal(AttackStyle.Generic, MonsterAttack.ResolveStyle(AttackStyle.SpiderStrike, false));
            Assert.Equal(AttackStyle.SpiderStrike, MonsterAttack.ResolveStyle(AttackStyle.SpiderStrike, true));
            Assert.Equal(AttackStyle.GiantGrab, MonsterAttack.ResolveStyle(AttackStyle.GiantGrab, false));
        }

        [Fact]
        public void GenericAndGiantLunge()
        {
            Assert.True(MonsterAttack.Lunges(AttackStyle.Generic));
            Assert.True(MonsterAttack.Lunges(AttackStyle.GiantGrab));
            Assert.False(MonsterAttack.Lunges(AttackStyle.SpiderStrike));
            Assert.False(MonsterAttack.Lunges(AttackStyle.DogLunge));
        }
    }
}
