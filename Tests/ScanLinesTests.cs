using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ScanLinesTests
    {
        private static readonly int[] Extra = SizeStages.ParseCosts(SizeStages.DefaultCosts);
        private const int Door = SizeStages.DefaultDoorLimit;
        private const int Cost = 100;

        private static IEnumerable<SlimeType> Kinds()
        {
            foreach (SlimeType k in Enum.GetValues(typeof(SlimeType)))
                if (k != SlimeType.None) yield return k;
        }

        private static string Build(SlimeType k, bool item, bool grown, int stage, int fed, bool pays = true, bool keys = true, bool spits = true)
            => ScanLines.Build(k, item, grown, stage, fed, Cost, Extra, Door, pays, keys, spits, "");

        private static void AssertShort(string header, string text)
        {
            Assert.True(header.Length <= ScanLines.MaxLineChars, header);
            foreach (var line in text.Split('\n')) Assert.True(line.Length <= ScanLines.MaxLineChars, $"'{line}' in '{text}'");
        }

        [Fact]
        public void EveryKindAtEveryStageFitsTheTag()
        {
            foreach (var k in Kinds())
            {
                AssertShort("Baby " + Growth.KindName(k), Build(k, false, false, 0, 0));
                AssertShort("Baby " + Growth.KindName(k), Build(k, false, false, 0, Cost - 1));
                AssertShort("Baby " + Growth.KindName(k), Build(k, true, false, 0, 50));
                for (int s = 0; s <= SizeStages.MaxStage(Extra); s++)
                    foreach (int fed in new[] { (int)SizeStages.Threshold(s, Cost, Extra), (int)SizeStages.NextThreshold(s, Cost, Extra) - 1 })
                        AssertShort(Growth.KindName(k), Build(k, false, true, s, fed));
            }
        }

        [Fact]
        public void GrownTextHasNoBabyWording()
        {
            foreach (var k in Kinds())
                for (int s = 0; s <= SizeStages.MaxStage(Extra); s++)
                {
                    var text = Build(k, false, true, s, (int)SizeStages.Threshold(s, Cost, Extra));
                    Assert.DoesNotContain("when grown", text);
                    Assert.DoesNotContain("Baby", text);
                    Assert.DoesNotContain($"fed {(int)SizeStages.Threshold(s, Cost, Extra)} / {Cost}", text);
                }
        }

        [Fact]
        public void CasinoLineByStage()
        {
            Assert.Contains("start when grown", Build(SlimeType.Casino, false, false, 0, 10));
            var grown = Build(SlimeType.Casino, false, true, 0, 100);
            Assert.Contains(CasinoRules.LuckyScanGrown, grown);
            Assert.DoesNotContain("when grown", grown);
            Assert.Contains(CasinoRules.LuckyScanGrownNoKeys, Build(SlimeType.Casino, false, true, 0, 100, keys: false));
            Assert.Contains(CasinoRules.LuckyScanTooBig, Build(SlimeType.Casino, false, true, 2, 500));
            Assert.Contains(CasinoRules.LuckyScanTooBig, Build(SlimeType.Casino, false, true, 3, 900));
        }

        [Fact]
        public void CasinoTooBigWithNoChipRange()
            => Assert.Contains(CasinoRules.LuckyScanGrown, Build(SlimeType.Casino, false, true, 2, 500, spits: false));

        [Fact]
        public void LuckyFeedOffShowsNoLuckyLine()
        {
            foreach (var (grown, stage, fed) in new[] { (false, 0, 10), (true, 0, 100), (true, 1, 300), (true, 2, 500) })
            {
                var text = Build(SlimeType.Casino, false, grown, stage, fed, pays: false, spits: false);
                Assert.DoesNotContain("Lucky", text);
                Assert.DoesNotContain("chips", text);
            }
            Assert.Contains(CasinoRules.ChipsScanTooBig, Build(SlimeType.Casino, false, true, 2, 500, pays: false));
            Assert.DoesNotContain("Lucky", Build(SlimeType.Casino, false, true, 2, 500, pays: false));
        }

        [Fact]
        public void OtherKindsShowOnlyTheSizeLine()
        {
            Assert.Equal("size 1 of 4, fed 100 / 300", Build(SlimeType.Scout, false, true, 0, 100));
            Assert.Equal("fully grown", Build(SlimeType.Scout, false, true, 3, 900));
        }
    }
}
