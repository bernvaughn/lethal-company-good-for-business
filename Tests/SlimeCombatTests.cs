using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeCombatTests
    {
        private static CombatSettings S(int min = 2, int dmg = 1, string kinds = "Equipment,BeeLover") =>
            new CombatSettings { FightBackMinStage = min, FightBackDamage = dmg, FightBackKinds = SlimeCombat.ParseKinds(kinds) };

        [Fact]
        public void DefaultHasBunkerSpiderAndOldNames()
        {
            var set = SlimeCombat.ParseNames(SlimeCombat.DefaultMonsters);
            Assert.Contains("bunker spider", set);
            Assert.Contains("MouthDog", set);
            Assert.Contains("ForestGiant", set);
            Assert.Contains("Earth Leviathan", set);
        }

        [Fact]
        public void HungToDrySpidersOnlyWhenLoadedAndEnabled()
        {
            var on = SlimeCombat.AttackerNames(SlimeCombat.DefaultMonsters, true, true);
            foreach (var n in SlimeCombat.ParseNames(SlimeCombat.HungToDrySpiders)) Assert.Contains(n, on);
            Assert.DoesNotContain("Jumping Spider", on);
            Assert.Equal(5, SlimeCombat.ParseNames(SlimeCombat.HungToDrySpiders).Count);
            Assert.DoesNotContain("Orb Weaver", SlimeCombat.AttackerNames(SlimeCombat.DefaultMonsters, false, true));
            Assert.DoesNotContain("Orb Weaver", SlimeCombat.AttackerNames(SlimeCombat.DefaultMonsters, true, false));
            Assert.Equal(5, SlimeCombat.AttackerNames(null, true, true).Count);
        }

        [Fact] public void SmallSlimeFlees() =>
            Assert.Equal(HitReaction.Flee, SlimeCombat.React(1, SlimeType.Equipment, true, S()));

        [Fact] public void LargeSlimeFightsMonster() =>
            Assert.Equal(HitReaction.FightBack, SlimeCombat.React(3, SlimeType.Equipment, true, S()));

        [Fact] public void BoundaryStageFights() =>
            Assert.Equal(HitReaction.FightBack, SlimeCombat.React(2, SlimeType.BeeLover, true, S()));

        [Fact] public void LargeSlimeIgnoresPlayerOrExplosion() =>
            Assert.Equal(HitReaction.None, SlimeCombat.React(3, SlimeType.Equipment, false, S()));

        [Fact] public void KindOutsideListFlees() =>
            Assert.Equal(HitReaction.Flee, SlimeCombat.React(3, SlimeType.BeeLover, true, S(kinds: "Equipment")));

        [Fact] public void ZeroDamageFlees() =>
            Assert.Equal(HitReaction.Flee, SlimeCombat.React(3, SlimeType.Equipment, true, S(dmg: 0)));

        [Fact]
        public void ParseNamesTrimsAndIgnoresCase()
        {
            var set = SlimeCombat.ParseNames(" MouthDog, ,forestgiant,MouthDog,Earth Leviathan ");
            Assert.Equal(3, set.Count);
            Assert.Contains("FORESTGIANT", set);
            Assert.Empty(SlimeCombat.ParseNames(null));
        }

        [Fact]
        public void ParseKindsSkipsUnknown()
        {
            var set = SlimeCombat.ParseKinds("Equipment,Nope,None,1");
            Assert.Single(set);
            Assert.Contains(SlimeType.Equipment, set);
        }

        [Fact]
        public void CanAttackNeverGoo()
        {
            var list = SlimeCombat.ParseNames(SlimeCombat.DefaultMonsters + "," + GooNames.EnemyName);
            Assert.True(SlimeCombat.CanAttack("MouthDog", list));
            Assert.False(SlimeCombat.CanAttack(GooNames.EnemyName, list));
            Assert.False(SlimeCombat.CanAttack("Hoarding bug", list));
            Assert.False(SlimeCombat.CanAttack(null, list));
        }
    }
}
