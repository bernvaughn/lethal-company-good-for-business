using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeCombatTests
    {
        private static CombatSettings S(int min = 2, int dmg = 1, string kinds = "Equipment,BeeLover") =>
            new CombatSettings { FightBackMinStage = min, FightBackDamage = dmg, FightBackKinds = SlimeCombat.ParseKinds(kinds) };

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
