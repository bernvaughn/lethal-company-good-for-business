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
        public void DefaultIgnoreListHasTheEightNames()
        {
            Assert.Equal(9, Def.Count); Assert.Contains("Tulip Snake", Def);
            foreach (var n in new[] { "Flowerman", "Girl", "Masked", "Manticoil", "Docile Locust Bees", "Hoarding bug", "Blob", "Puffer" })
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

        private static readonly System.Collections.Generic.ISet<string> Big = SlimeCombat.ParseNames(SlimeCombat.DefaultIgnoredTooBig);

        [Fact] public void DefaultTooBigListHasTenNames() { Assert.Equal(11, Big.Count); Assert.DoesNotContain("Puffer", Big); Assert.Contains("Red Locust Bees", Big); }

        [Theory]
        [InlineData("Raptor")] [InlineData("Bunker Spider")] [InlineData("Centipede")] [InlineData("Baboon hawk")]
        [InlineData("Old Tarantula")] [InlineData("Orb Weaver")] [InlineData("Ogre-faced Spider")] [InlineData("Trapdoor Spider")]
        [InlineData("Tarantula Wolf Spider")] [InlineData("Jumping Spider")]
        public void ListedMonsterAttacksGrownButNotTooBig(string name)
        {
            Assert.True(SlimeCombat.Attacks(name, SlimeType.Equipment, false, Def, Big));
            Assert.False(SlimeCombat.Attacks(name, SlimeType.Equipment, true, Def, Big));
        }

        [Theory]
        [InlineData("MouthDog")] [InlineData("ForestGiant")] [InlineData("T-rex")] [InlineData("Crawler")] [InlineData("Stegosaurus")] [InlineData("Some Modded Thing")]
        public void OtherMonstersAttackBothSizes(string name)
        {
            Assert.True(SlimeCombat.Attacks(name, SlimeType.Equipment, false, Def, Big));
            Assert.True(SlimeCombat.Attacks(name, SlimeType.Equipment, true, Def, Big));
        }

        [Fact]
        public void TooBigListMatchesCaseAndSpaces()
        {
            Assert.False(SlimeCombat.Attacks(" raptor ", SlimeType.Equipment, true, Def, Big));
            Assert.False(SlimeCombat.Attacks("Dog", SlimeType.Equipment, true, Def, SlimeCombat.ParseNames(" DOG , ")));
        }

        [Fact]
        public void ShrinkingBelowTheLimitMakesItAttackableAgain()
        {
            Assert.False(SlimeCombat.Attacks("Raptor", SlimeType.Equipment, true, Def, Big));
            Assert.True(SlimeCombat.Attacks("Raptor", SlimeType.Equipment, false, Def, Big));
        }

        [Fact]
        public void IgnoreListStillWinsAtBothSizes()
        {
            Assert.False(SlimeCombat.Attacks("Flowerman", SlimeType.Equipment, false, Def, Big));
            Assert.False(SlimeCombat.Attacks("Flowerman", SlimeType.Equipment, true, Def, Big));
            Assert.False(SlimeCombat.Attacks("Red Locust Bees", SlimeType.BeeLover, false, Def, Big));
            Assert.False(SlimeCombat.Attacks("Red Locust Bees", SlimeType.Equipment, true, Def, Big));
            Assert.True(SlimeCombat.Attacks("Red Locust Bees", SlimeType.Equipment, false, Def, Big));
        }

        [Fact]
        public void PufferIgnoresEverySlimeAndScaresNone()
        {
            foreach (SlimeType k in System.Enum.GetValues(typeof(SlimeType)))
                foreach (var big in new[] { false, true })
                {
                    Assert.False(SlimeCombat.Attacks("Puffer", k, big, Def, Big));
                    Assert.False(SlimeCombat.Threatens("Puffer", k, big, Def, Big, SlimeCombat.ParseNames("")));
                }
        }

        [Fact]
        public void LeavesTooBigAloneOnlyWhenTooBig()
        {
            Assert.False(SlimeCombat.LeavesTooBigAlone("Raptor", false, Big));
            Assert.True(SlimeCombat.LeavesTooBigAlone("Raptor", true, Big));
            Assert.False(SlimeCombat.LeavesTooBigAlone("MouthDog", true, Big));
            Assert.False(SlimeCombat.LeavesTooBigAlone(null, true, Big));
        }

        private static readonly System.Collections.Generic.ISet<string> Harm = SlimeCombat.ParseNames(SlimeCombat.DefaultHarmless);
        private static readonly System.Collections.Generic.ISet<string> TooBigList = SlimeCombat.ParseNames(SlimeCombat.DefaultIgnoredTooBig);
        private static readonly SlimeType[] Kinds = (SlimeType[])System.Enum.GetValues(typeof(SlimeType));

        [Theory]
        [InlineData("Manticoil")] [InlineData("Docile Locust Bees")] [InlineData(" manticoil ")]
        public void HarmlessCreatureNeverThreatensAnyKindOrSize(string name)
        {
            foreach (var k in Kinds)
                foreach (var big in new[] { false, true })
                {
                    Assert.False(SlimeCombat.Threatens(name, k, big, Def, TooBigList, Harm));
                    // Even with empty ignore lists the harmless list wins.
                    Assert.False(SlimeCombat.Threatens(name, k, big, SlimeCombat.ParseNames(""), SlimeCombat.ParseNames(""), Harm));
                }
        }

        [Theory]
        [InlineData("Flowerman")] [InlineData("Girl")] [InlineData("Masked")] [InlineData("Hoarding bug")] [InlineData("Blob")]
        public void MonsterOnIgnoreListDoesNotThreaten(string name)
            => Assert.False(SlimeCombat.Threatens(name, SlimeType.Scout, false, Def, TooBigList, Harm));

        [Fact]
        public void TooBigIgnoreListOnlySparesTooBigSlimes()
        {
            Assert.False(SlimeCombat.Threatens("Raptor", SlimeType.Scout, true, Def, TooBigList, Harm));
            Assert.False(SlimeCombat.Threatens("Bunker Spider", SlimeType.Scout, true, Def, TooBigList, Harm));
            Assert.True(SlimeCombat.Threatens("Raptor", SlimeType.Scout, false, Def, TooBigList, Harm));
            Assert.True(SlimeCombat.Threatens("Red Locust Bees", SlimeType.Scout, false, Def, TooBigList, Harm));
            Assert.False(SlimeCombat.Threatens("Red Locust Bees", SlimeType.Scout, true, Def, TooBigList, Harm));
            Assert.False(SlimeCombat.Attacks("Red Locust Bees", SlimeType.Scout, true, Def, TooBigList));
            Assert.True(SlimeCombat.Attacks("Red Locust Bees", SlimeType.Scout, false, Def, TooBigList));
            foreach (var big in new[] { false, true })
            {
                Assert.False(SlimeCombat.Threatens("Tulip Snake", SlimeType.Scout, big, Def, TooBigList, Harm));
                Assert.False(SlimeCombat.Attacks("Tulip Snake", SlimeType.Scout, big, Def, TooBigList));
            }
            Assert.Contains("Tulip Snake", Harm);
            Assert.True(SlimeCombat.Threatens("Trapdoor Spider", SlimeType.Scout, false, Def, TooBigList, Harm));
        }

        [Fact]
        public void StegosaurusAlwaysThreatensEvenOnBothIgnoreLists()
        {
            var both = SlimeCombat.ParseNames("Stegosaurus");
            foreach (var big in new[] { false, true })
                Assert.True(SlimeCombat.Threatens("Stegosaurus", SlimeType.Scout, big, both, both, Harm));
            Assert.True(SlimeCombat.Threatens("Stegosaurus", SlimeType.Scout, false, Def, TooBigList, Harm));
        }

        [Fact]
        public void HarmlessBeatsStegosaurus()
            => Assert.False(SlimeCombat.Threatens("Stegosaurus", SlimeType.Scout, false, Def, TooBigList, SlimeCombat.ParseNames("Stegosaurus")));

        [Fact]
        public void NoNameOrASlimeNeverThreatens()
        {
            Assert.False(SlimeCombat.Threatens(null, SlimeType.Scout, false, Def, TooBigList, Harm));
            Assert.False(SlimeCombat.Threatens("", SlimeType.Scout, false, Def, TooBigList, Harm));
            Assert.False(SlimeCombat.Threatens(GooNames.EnemyName, SlimeType.Scout, false, Def, TooBigList, Harm));
        }

        [Fact]
        public void HarmlessNamesAreTrimmedAndCaseInsensitive()
        {
            var h = SlimeCombat.ParseNames(" some BIRD , ");
            Assert.True(SlimeCombat.IsHarmless("Some Bird", h));
            Assert.True(SlimeCombat.IsHarmless(" some bird ", h));
            Assert.False(SlimeCombat.Attacks("Some Bird", SlimeType.Scout, false, SlimeCombat.ParseNames(""), SlimeCombat.ParseNames(""), h));
        }
    
        private static bool Keeps(string name, SlimeType kind, bool tooBig, string ignored = "", string ignoredTooBig = "", string harmless = "")
            => SlimeCombat.KeepsClearOf(name, kind, tooBig, SlimeCombat.ParseNames(SlimeCombat.DefaultAlwaysKeepClear),
                SlimeCombat.ParseNames(ignored), SlimeCombat.ParseNames(ignoredTooBig), SlimeCombat.ParseNames(harmless));

        [Fact]
        public void KeepsClearOf_ListedName_AnySize()
        {
            Assert.True(Keeps("Stegosaurus", SlimeType.Porter, true));
            Assert.True(Keeps("Red Locust Bees", SlimeType.Lantern, false));
            Assert.False(Keeps("Hoarding bug", SlimeType.Porter, false));
        }

        [Fact]
        public void KeepsClearOf_IgnoreListsWin()
        {
            Assert.False(Keeps("Stegosaurus", SlimeType.Porter, false, ignored: "Stegosaurus"));
            Assert.True(Keeps("Red Locust Bees", SlimeType.Porter, true, ignoredTooBig: SlimeCombat.DefaultIgnoredTooBig)); // too-big slimes keep clear of bees too
            Assert.True(Keeps("Red Locust Bees", SlimeType.Porter, false, ignoredTooBig: SlimeCombat.DefaultIgnoredTooBig));
            Assert.False(Keeps("Stegosaurus", SlimeType.Porter, false, harmless: "Stegosaurus"));
        }

        [Fact]
        public void TurretIsOnTheDefaultKeepClearListAndMigrates()
        {
            Assert.Contains("Turret", SlimeCombat.ParseNames(SlimeCombat.DefaultAlwaysKeepClear));
            Assert.True(Keeps("Turret", SlimeType.Porter, true));
            foreach (var prev in SlimeCombat.PreviousAlwaysKeepClear)
                Assert.Equal(SlimeCombat.DefaultAlwaysKeepClear, ConfigRules.MigratedNameList(prev, SlimeCombat.DefaultAlwaysKeepClear, SlimeCombat.PreviousAlwaysKeepClear));
        }

        [Fact]
        public void KeepsClearOf_BeeLoverIsNeverKeptClearOfBees()
        {
            Assert.False(Keeps("Red Locust Bees", SlimeType.BeeLover, false));
            Assert.True(Keeps("Stegosaurus", SlimeType.BeeLover, false));
        }
    }
}
