using System.Linq;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class KindConversionTests
    {
        private static readonly int[] Extra = { 500, 800 };

        private static IReadOnlyList<(SlimeType Kind, bool Enabled, int Weight)> Table(params (SlimeType, bool, int)[] rows) => rows;

        [Fact]
        public void AvailabilityFollowsKindState()
        {
            var casino = SlimeKindTable.All.First(d => d.Kind == SlimeType.Casino);
            var lantern = SlimeKindTable.All.First(d => d.Kind == SlimeType.Lantern);
            Assert.True(KindConversion.IsUnavailable(SlimeKindTable.State(lantern, false, _ => true)));
            Assert.True(KindConversion.IsUnavailable(SlimeKindTable.State(casino, true, _ => false)));
            Assert.True(KindConversion.IsUnavailable(SlimeKindTable.State(casino, false, _ => false)));
            Assert.False(KindConversion.IsUnavailable(SlimeKindTable.State(casino, true, _ => true)));
            Assert.Equal("required mod missing", KindConversion.Reason(KindState.OffMissingMod));
            Assert.Equal("turned off in config", KindConversion.Reason(KindState.OffByConfig));
        }

        public static IEnumerable<object[]> ModGatedKinds() => SlimeKindTable.All.Where(d => d.RequiredModGuid != null).Select(d => new object[] { d.Kind });

        [Fact]
        public void The_mod_gated_kinds_are_rescue_scavenger_casino_and_cooking()
            => Assert.Equal(new[] { SlimeType.Rescue, SlimeType.Scavenger, SlimeType.Casino, SlimeType.Cooking },
                SlimeKindTable.All.Where(d => d.RequiredModGuid != null).Select(d => d.Kind).ToArray());

        [Theory, MemberData(nameof(ModGatedKinds))]
        public void A_kind_whose_mod_is_gone_is_unavailable_and_never_picked(SlimeType kind)
        {
            var def = SlimeKindTable.All.Single(d => d.Kind == kind);
            foreach (bool configOn in new[] { true, false })
            {
                var state = SlimeKindTable.State(def, configOn, _ => false);
                Assert.Equal(KindState.OffMissingMod, state);
                Assert.True(KindConversion.IsUnavailable(state));
            }
            var rows = SlimeKindTable.All
                .Select(d => (d.Kind, !KindConversion.IsUnavailable(SlimeKindTable.State(d, true, _ => false)), 10))
                .ToList();
            Assert.False(rows.Single(r => r.Kind == kind).Item2);
            for (int roll = 0; roll < 500; roll++) Assert.NotEqual(kind, KindConversion.PickReplacement(rows, roll));
            // With the mod back, the same kind is available again.
            Assert.False(KindConversion.IsUnavailable(SlimeKindTable.State(def, true, _ => true)));
        }

        [Fact]
        public void PickSkipsUnavailableAndZeroWeight()
        {
            var t = Table((SlimeType.Casino, false, 100), (SlimeType.Lantern, true, 0), (SlimeType.Scout, true, 1));
            for (int r = 0; r < 50; r++) Assert.Equal(SlimeType.Scout, KindConversion.PickReplacement(t, r));
        }

        [Fact]
        public void PickRespectsWeights()
        {
            var t = Table((SlimeType.Lantern, true, 1), (SlimeType.Scout, true, 3));
            int scout = 0;
            for (int r = 0; r < 400; r++) if (KindConversion.PickReplacement(t, r) == SlimeType.Scout) scout++;
            Assert.Equal(300, scout);
        }

        [Fact]
        public void NothingAvailableGivesNone()
        {
            Assert.Equal(SlimeType.None, KindConversion.PickReplacement(Table((SlimeType.Casino, false, 5)), 3));
        }

        [Fact]
        public void SeedIsStableAndDiffers()
        {
            var a = KindConversion.Seed("f", "egg", 11, 1f, 2f, 3f);
            Assert.Equal(a, KindConversion.Seed("f", "egg", 11, 1.01f, 2f, 3f));
            Assert.NotEqual(a, KindConversion.Seed("g", "egg", 11, 1f, 2f, 3f));
            Assert.NotEqual(a, KindConversion.Seed("f", "baby", 11, 1f, 2f, 3f));
            Assert.NotEqual(a, KindConversion.Seed("f", "egg", 12, 1f, 2f, 3f));
            Assert.NotEqual(a, KindConversion.Seed("f", "egg", 11, 1f, 2f, 4f));
            Assert.True(a >= 0);
        }

        [Fact]
        public void BabyNotGrownKeepsFraction()
        {
            Assert.Equal(200, KindConversion.MapBabyFed(100, false, 300, 600, Extra, Extra));
            Assert.Equal(50, KindConversion.MapBabyFed(100, false, 300, 150, Extra, Extra));
            Assert.Equal(149, KindConversion.MapBabyFed(299, false, 300, 150, Extra, Extra));
        }

        [Theory]
        [InlineData(0, 300, 400)]
        [InlineData(1, 300, 400)]
        [InlineData(2, 300, 200)]
        [InlineData(1, 300, 300)]
        public void GrownFedKeepsStage(int stage, int oldCost, int newCost)
        {
            long lo = SizeStages.Threshold(stage, oldCost, Extra);
            long hi = SizeStages.Threshold(stage + 1, oldCost, Extra);
            foreach (var fed in new[] { (int)lo, (int)(lo + hi) / 2, (int)hi - 1 })
            {
                if (stage >= 2) break;
                var m = KindConversion.MapGrownFed(fed, stage, oldCost, newCost, Extra, Extra);
                Assert.Equal(stage, SizeStages.StageFor(m, newCost, Extra));
            }
            var mid = (int)((lo + hi) / 2);
            if (stage < 2 && oldCost == newCost) Assert.Equal(mid, KindConversion.MapGrownFed(mid, stage, oldCost, newCost, Extra, Extra));
        }

        [Fact]
        public void TopStageKeepsOverflowAndMedicClamps()
        {
            long oldTop = SizeStages.Threshold(2, 300, Extra);
            long newTop = SizeStages.Threshold(2, 400, Extra);
            Assert.Equal((int)newTop + 50, KindConversion.MapGrownFed((int)oldTop + 50, 2, 300, 400, Extra, Extra));
            Assert.Equal((int)newTop, KindConversion.MapGrownFed((int)oldTop - 10, 2, 300, 400, Extra, Extra));
            Assert.Equal(300, KindConversion.MapGrownFed(0, 0, 300, 300, Extra, Extra));
        }

        [Fact]
        public void ConvertResetsKindStateAndKeepsRest()
        {
            var r = new GrownSlimeRecord
            {
                Kind = "Scout", X = 1, Y = 2, Z = 3, Fed = 900, LifetimeFed = 900, Health = 7, SizeStage = 1,
                SizeFactor = 1.2f, AbilityUsedToday = true,
                CookHeld = new List<HeldIngredientRecord> { new HeldIngredientRecord { Name = "x", Value = 1 } },
            };
            KindConversion.Convert(r, SlimeType.Lantern, 300, 300, Extra, Extra);
            Assert.Equal("Lantern", r.Kind);
            Assert.Null(r.CookHeld);
            Assert.Equal(7, r.Health);
            Assert.Equal(1, r.SizeStage);
            Assert.Equal(900, r.LifetimeFed);
            Assert.Equal(1.2f, r.SizeFactor);
            Assert.True(r.AbilityUsedToday);
            Assert.Equal(3f, r.Z);
            Assert.Equal(900, r.Fed);
        }

        [Fact]
        public void LogLineText()
        {
            Assert.Equal("Kind unavailable: Casino (required mod missing) -> Lantern, size stage 2",
                KindConversion.LogLine(SlimeType.Casino, KindState.OffMissingMod, SlimeType.Lantern, KindConversion.StageForm(1)));
            Assert.Equal("Kind unavailable: Cooking (turned off in config) -> Scout, egg",
                KindConversion.LogLine(SlimeType.Cooking, KindState.OffByConfig, SlimeType.Scout, "egg"));
        }

        [Fact]
        public void NoticeText()
        {
            Assert.Null(KindConversion.Notice(new Dictionary<SlimeType, int>()));
            Assert.Equal("1 Casino slime became another kind", KindConversion.Notice(new Dictionary<SlimeType, int> { { SlimeType.Casino, 1 } }));
            Assert.Equal("2 Casino slimes became other kinds", KindConversion.Notice(new Dictionary<SlimeType, int> { { SlimeType.Casino, 2 } }));
            Assert.Equal("2 Casino and 1 Cooking slimes became other kinds",
                KindConversion.Notice(new Dictionary<SlimeType, int> { { SlimeType.Cooking, 1 }, { SlimeType.Casino, 2 } }));
        }
    }
}
