using System;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class FirstTipsTests
    {
        [Fact]
        public void EachTipShowsOnceThenSkips()
        {
            foreach (FirstTip tip in Enum.GetValues(typeof(FirstTip)))
            {
                var record = new FirstTipRecord();
                Assert.True(record.Decide(tip, true, out _));
                Assert.False(record.Decide(tip, true, out var reason));
                Assert.Equal("already shown", reason);
            }
        }

        [Fact]
        public void TipsAreIndependent()
        {
            var record = new FirstTipRecord();
            Assert.True(record.Decide(FirstTip.Egg, true, out _));
            Assert.True(record.Decide(FirstTip.Hatch, true, out _));
        }

        [Fact]
        public void SettingOffShowsNothingAndDoesNotMark()
        {
            var record = new FirstTipRecord();
            Assert.False(record.Decide(FirstTip.Feed, false, out _));
            Assert.False(record.Has(FirstTip.Feed));
            Assert.True(record.Decide(FirstTip.Feed, true, out _));
        }

        [Fact]
        public void TwoPlayersDoNotShareState()
        {
            var a = new FirstTipRecord();
            var b = new FirstTipRecord();
            Assert.True(a.Decide(FirstTip.Egg, true, out _));
            Assert.True(b.Decide(FirstTip.Egg, true, out _));
        }

        [Fact]
        public void WriteAndReadRoundTrip_IgnoringUnknownNames()
        {
            var record = new FirstTipRecord();
            record.Decide(FirstTip.Egg, true, out _);
            record.Decide(FirstTip.TooBig, true, out _);
            var back = FirstTipRecord.Read(record.Write() + ",Bogus,,99");
            Assert.True(back.Has(FirstTip.Egg));
            Assert.True(back.Has(FirstTip.TooBig));
            Assert.False(back.Has(FirstTip.Hatch));
            Assert.False(FirstTipRecord.Read(null).Has(FirstTip.Egg));
        }

        [Fact]
        public void LuckyTextAsWritten()
        {
            Assert.Equal("Feeling lucky!", FirstTipText.Header(FirstTip.Lucky));
            Assert.Equal("A worthless item or a key gets a random value. Part can come out as chips; the rest feeds the slime.", FirstTipText.Body(FirstTip.Lucky, SlimeType.None));
        }

        [Fact]
        public void RecordWithLuckyReadsBack()
        {
            var back = FirstTipRecord.Read("Egg,Lucky");
            Assert.True(back.Has(FirstTip.Lucky));
            Assert.False(back.Has(FirstTip.Feed));
        }

        [Fact]
        public void EggAndHatchTextAsWritten()
        {
            Assert.Equal("A slime egg. Keep it on the ship: it hatches after a few take-offs. Look at it to see when.", FirstTipText.Body(FirstTip.Egg, SlimeType.None));
            Assert.Equal("Feed a baby slime scrap: hold an item and press E.", FirstTipText.Body(FirstTip.Hatch, SlimeType.None));
        }

        [Fact]
        public void GrownBodyNamesTheTerminalCommandOfEveryKind()
        {
            foreach (var entry in SlimeLore.All)
                Assert.Equal("Type slime " + entry.Keyword + " at the terminal to learn its job.", FirstTipText.Body(FirstTip.Grown, entry.Kind));
        }

        [Fact]
        public void TextUsesAmericanSpelling()
        {
            foreach (FirstTip tip in Enum.GetValues(typeof(FirstTip)))
            {
                var text = (FirstTipText.Header(tip) + " " + FirstTipText.Body(tip, SlimeType.Porter)).ToLowerInvariant();
                Assert.DoesNotContain("colour", text);
                Assert.DoesNotContain("behaviour", text);
                Assert.DoesNotContain("neighbour", text);
            }
        }
    }
}
