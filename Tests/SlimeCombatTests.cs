using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeCombatTests
    {
        private static CombatSettings S(int min = 2, int dmg = 1, string kinds = "Equipment,BeeLover") =>
            new CombatSettings { FightBackMinStage = min, FightBackDamage = dmg, FightBackKinds = SlimeCombat.ParseKinds(kinds) };

        private static readonly System.Collections.Generic.ISet<string> Def = SlimeCombat.ParseNames(SlimeCombat.DefaultIgnored);

        [Fact]
        public void DefaultIgnoreListHasTheSevenNames()
        {
            Assert.Equal(7, Def.Count);
            foreach (var n in new[] { "Flowerman", "Girl", "Masked", "Manticoil", "Docile Locust Bees", "Hoarding bug", "Blob" })
            {
                Assert.Contains(n, Def);
                Assert.False(SlimeCombat.Attacks(n, SlimeType.Equipment, Def));
            }
        }

        [Theory]
        [InlineData("Raptor")] [InlineData("T-rex")] [InlineData("MouthDog")] [InlineData("Bunker Spider")] [InlineData("Orb Weaver")] [InlineData("Some Modded Thing")]
        public void OtherMonstersAttack(string name) => Assert.True(SlimeCombat.Attacks(name, SlimeType.Equipment, Def));

        [Fact]
        public void MatchingIgnoresCaseAndSpaces()
        {
            Assert.False(SlimeCombat.Attacks("flowerman", SlimeType.Equipment, Def));
            Assert.False(SlimeCombat.Attacks(" Hoarding bug ", SlimeType.Equipment, Def));
            Assert.False(SlimeCombat.Attacks("Hoarding bug", SlimeType.Equipment, SlimeCombat.ParseNames(" hoarding BUG , ")));
        }

        [Fact]
        public void RedLocustBeesSpareBeeLoverOnly()
        {
            Assert.False(SlimeCombat.Attacks("Red Locust Bees", SlimeType.BeeLover, Def));
            Assert.False(SlimeCombat.Attacks("red locust bees", SlimeType.BeeLover, Def));
            Assert.True(SlimeCombat.Attacks("Red Locust Bees", SlimeType.Equipment, Def));
        }

        [Fact]
        public void NeverGooOrNull()
        {
            var none = SlimeCombat.ParseNames("");
            Assert.False(SlimeCombat.Attacks(GooNames.EnemyName, SlimeType.Equipment, none));
            Assert.False(SlimeCombat.Attacks(null, SlimeType.Equipment, none));
            Assert.False(SlimeCombat.Attacks("", SlimeType.Equipment, none));
            Assert.True(SlimeCombat.Attacks("Hoarding bug", SlimeType.Equipment, none));
        }

        [Fact]
        public void RetiredKeysAreNamed()
        {
            Assert.Contains("MonstersThatAttackSlimes", ConfigRules.RetiredDangerKeys);
            Assert.Contains("HungToDrySpidersAttackSlimes", ConfigRules.RetiredDangerKeys);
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
            var list = SlimeCombat.ParseNames("MouthDog,ForestGiant," + GooNames.EnemyName);
            Assert.True(SlimeCombat.CanAttack("MouthDog", list));
            Assert.False(SlimeCombat.CanAttack(GooNames.EnemyName, list));
            Assert.False(SlimeCombat.CanAttack("Hoarding bug", list));
            Assert.False(SlimeCombat.CanAttack(null, list));
        }
    }
}
