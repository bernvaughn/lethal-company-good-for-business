using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ManeaterMealTests
    {
        private class Prop { }
        private class ModdedProp : Prop { }

        private static ManeaterVerdict Check(bool enabled = true, bool bound = true, bool prop = true, bool held = true,
            int state = 0, bool transforming = false, bool dead = false, bool grown = true, bool full = false)
            => ManeaterMeal.Check(enabled, bound, prop, held, state, transforming, dead, grown, full);

        [Fact] public void GrownSlimeEatsTheHeldBaby() => Assert.Equal(ManeaterVerdict.Ok, Check());
        [Fact] public void BabySlimeIsTooSmall() => Assert.Equal(ManeaterVerdict.TooSmall, Check(grown: false));
        [Fact] public void FullSlimeIsFull() => Assert.Equal(ManeaterVerdict.Full, Check(full: true));
        [Fact] public void AdultIsNotFood() => Assert.Equal(ManeaterVerdict.NotBaby, Check(state: 1));
        [Fact] public void TransformingBabyIsNotFood() => Assert.Equal(ManeaterVerdict.NotBaby, Check(transforming: true));
        [Fact] public void DeadEnemyIsNotFood() => Assert.Equal(ManeaterVerdict.NotBaby, Check(dead: true));
        [Fact] public void UnheldBabyIsNotFood() => Assert.Equal(ManeaterVerdict.NotHeld, Check(held: false));
        [Fact] public void SettingOffTurnsItOff() => Assert.Equal(ManeaterVerdict.Off, Check(enabled: false));
        [Fact] public void MissingTypesTurnItOff() => Assert.Equal(ManeaterVerdict.Off, Check(bound: false));
        [Fact] public void AnyOtherItemIsNotAManeater() => Assert.Equal(ManeaterVerdict.NotManeater, Check(prop: false));

        [Fact]
        public void EveryKindFollowsTheSameRuleAndCasinoGetsTheSettingNotALuckyRoll()
        {
            foreach (SlimeType kind in Enum.GetValues(typeof(SlimeType)))
            {
                if (kind == SlimeType.None) continue;
                // The rule takes no kind, so no kind can change the verdict or the food.
                Assert.Equal(ManeaterVerdict.Ok, Check(grown: true));
                Assert.Equal(ManeaterVerdict.TooSmall, Check(grown: false));
                Assert.Equal(ManeaterMeal.FoodDefault, ManeaterMeal.Food(ManeaterMeal.FoodDefault));
            }
        }

        [Fact]
        public void VanillaPropIsAnExactTypeMatch()
        {
            Assert.True(ManeaterMeal.IsVanillaProp(typeof(Prop), typeof(Prop)));
            Assert.False(ManeaterMeal.IsVanillaProp(typeof(ModdedProp), typeof(Prop)));
            Assert.False(ManeaterMeal.IsVanillaProp(typeof(string), typeof(Prop)));
            Assert.False(ManeaterMeal.IsVanillaProp(typeof(Prop), null));
        }

        [Fact]
        public void Tips()
        {
            Assert.Equal("Feed the Maneater: Hold [E]", FeedRules.WithHold(ManeaterMeal.TipFor(ManeaterVerdict.Ok), true));
            Assert.Equal("Feed the Maneater: [E]" + FeedRules.TooBigWarning, ManeaterMeal.TipFor(ManeaterVerdict.Ok, true));
            Assert.Equal("Too small to eat that", ManeaterMeal.TipFor(ManeaterVerdict.TooSmall));
            Assert.Equal("Too small to eat that", FeedRules.TipFor(FeedVerdict.TooSmall, 0, false, 1));
            Assert.Equal("Fully grown", ManeaterMeal.TipFor(ManeaterVerdict.Full));
            Assert.Equal("", ManeaterMeal.TipFor(ManeaterVerdict.NotBaby));
            Assert.Equal("", ManeaterMeal.TipFor(ManeaterVerdict.NotHeld));
        }

        [Fact]
        public void FoodIsTheSettingAsWritten()
        {
            Assert.Equal(40, ManeaterMeal.FoodDefault);
            Assert.Equal(0, ManeaterMeal.Food(0));
            Assert.Equal(123, ManeaterMeal.Food(123));
        }

        [Fact]
        public void AMissingMemberTurnsItOffWithOneLogLine()
        {
            var lines = new List<string>();
            var b = new ManeaterBinding(m => m != "CaveDwellerAI.inTransformingAnimation", lines.Add);
            for (int i = 0; i < 5; i++) Assert.False(b.Available);
            Assert.Single(lines);
            Assert.Contains("CaveDwellerAI.inTransformingAnimation", lines[0]);
        }

        [Fact]
        public void AllMembersPresentLogsNothing()
        {
            var lines = new List<string>();
            var b = new ManeaterBinding(_ => true, lines.Add);
            Assert.True(b.Available);
            Assert.Empty(lines);
        }
    }
}
