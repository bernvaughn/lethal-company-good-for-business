using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeCombatTests
    {
        private static CombatSettings S(int min = 2, int dmg = 1, string kinds = "Equipment,BeeLover") =>
            new CombatSettings { FightBackMinStage = min, FightBackDamage = dmg, FightBackKinds = SlimeCombat.ParseKinds(kinds) };

        private static readonly System.Collections.Generic.ISet<string> Def = SlimeCombat.ParseNames(SlimeCombat.DefaultNotHostile);
        private static readonly System.Collections.Generic.ISet<string> None = SlimeCombat.ParseNames("");
        private static readonly SlimeType[] Kinds = (SlimeType[])System.Enum.GetValues(typeof(SlimeType));

        [Fact]
        public void DefaultListHasTheSixNames()
        {
            Assert.Equal(6, Def.Count);
            foreach (var n in new[] { "Manticoil", "Docile Locust Bees", "Tulip Snake", "Jumping Spider", "Crystal Ray", "Stingray" })
            {
                Assert.Contains(n, Def);
                Assert.False(SlimeCombat.Attacks(n, SlimeType.Equipment, Def));
            }
        }

        [Theory]
        [InlineData("Raptor")] [InlineData("T-rex")] [InlineData("MouthDog")] [InlineData("Bunker Spider")] [InlineData("Orb Weaver")] [InlineData("Some Modded Thing")]
        public void OtherMonstersMayAttack(string name) => Assert.True(SlimeCombat.Attacks(name, SlimeType.Equipment, Def));

        [Fact]
        public void MatchingIgnoresCaseAndSpaces()
        {
            Assert.False(SlimeCombat.Attacks("jumping spider", SlimeType.Equipment, Def));
            Assert.False(SlimeCombat.Attacks(" Tulip Snake ", SlimeType.Equipment, Def));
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
            Assert.False(SlimeCombat.Attacks(GooNames.EnemyName, SlimeType.Equipment, None));
            Assert.False(SlimeCombat.Attacks(null, SlimeType.Equipment, None));
            Assert.False(SlimeCombat.Attacks("", SlimeType.Equipment, None));
            Assert.True(SlimeCombat.Attacks("Hoarding bug", SlimeType.Equipment, None));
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

        [Theory]
        [InlineData("Manticoil")] [InlineData("Docile Locust Bees")] [InlineData(" manticoil ")] [InlineData("Jumping Spider")] [InlineData("Tulip Snake")] [InlineData("Crystal Ray")] [InlineData("Stingray")] [InlineData(" crystal ray ")]
        public void ListedCreatureNeverThreatensNorHurts(string name)
        {
            foreach (var k in Kinds)
            {
                Assert.False(SlimeCombat.Threatens(name, k, Def, true));
                Assert.False(SlimeCombat.CanHurt(name, k, Def, true));
            }
        }

        [Fact]
        public void MonsterWithoutAnAttackDoesNotThreatenOrHurt()
        {
            foreach (var k in Kinds)
            {
                Assert.False(SlimeCombat.Threatens("Hoarding bug", k, Def, false));
                Assert.False(SlimeCombat.CanHurt("Hoarding bug", k, Def, false));
                Assert.True(SlimeCombat.Threatens("Raptor", k, Def, true));
                Assert.True(SlimeCombat.CanHurt("Raptor", k, Def, true));
            }
        }

        [Fact]
        public void BeesSpareBeeLoverEvenWithAnAttack()
        {
            Assert.False(SlimeCombat.CanHurt("Red Locust Bees", SlimeType.BeeLover, Def, true));
            Assert.True(SlimeCombat.CanHurt("Red Locust Bees", SlimeType.Scout, Def, true));
        }

        [Fact]
        public void StegosaurusIsAlwaysFearedUnlessListed()
        {
            Assert.True(SlimeCombat.Threatens("Stegosaurus", SlimeType.Scout, Def, false));
            Assert.False(SlimeCombat.Threatens("Stegosaurus", SlimeType.Scout, SlimeCombat.ParseNames("Stegosaurus"), true));
        }

        [Fact]
        public void NoNameOrASlimeNeverThreatens()
        {
            Assert.False(SlimeCombat.Threatens(null, SlimeType.Scout, Def, true));
            Assert.False(SlimeCombat.Threatens("", SlimeType.Scout, Def, true));
            Assert.False(SlimeCombat.Threatens(GooNames.EnemyName, SlimeType.Scout, Def, true));
        }

        [Fact]
        public void NamesAreTrimmedAndCaseInsensitive()
        {
            var h = SlimeCombat.ParseNames(" some BIRD , ");
            Assert.True(SlimeCombat.IsNotHostile("Some Bird", h));
            Assert.True(SlimeCombat.IsNotHostile(" some bird ", h));
            Assert.False(SlimeCombat.Attacks("Some Bird", SlimeType.Scout, h));
        }

        private static bool Keeps(string name, SlimeType kind, string notHostile = "")
            => SlimeCombat.KeepsClearOf(name, kind, SlimeCombat.ParseNames(SlimeCombat.DefaultAlwaysKeepClear), SlimeCombat.ParseNames(notHostile));

        [Fact]
        public void KeepsClearOf_ListedName_AnySize()
        {
            Assert.True(Keeps("Stegosaurus", SlimeType.Porter));
            Assert.True(Keeps("Red Locust Bees", SlimeType.Lantern));
            Assert.False(Keeps("Hoarding bug", SlimeType.Porter));
        }

        [Fact]
        public void KeepsClearOf_NotHostileListWins()
        {
            Assert.False(Keeps("Stegosaurus", SlimeType.Porter, notHostile: "Stegosaurus"));
            Assert.True(Keeps("Red Locust Bees", SlimeType.Porter));
        }

        [Fact]
        public void TurretIsOnTheDefaultKeepClearList()
        {
            Assert.Contains("Turret", SlimeCombat.ParseNames(SlimeCombat.DefaultAlwaysKeepClear));
            Assert.True(Keeps("Turret", SlimeType.Porter));
        }

        [Fact]
        public void KeepsClearOf_BeeLoverIsNeverKeptClearOfBees()
        {
            Assert.False(Keeps("Red Locust Bees", SlimeType.BeeLover));
            Assert.True(Keeps("Stegosaurus", SlimeType.BeeLover));
        }
    }
}
