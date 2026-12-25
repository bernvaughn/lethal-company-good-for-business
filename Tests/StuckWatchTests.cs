using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class StuckWatchTests
    {
        [Fact]
        public void RescueAfterTwentySeconds()
        {
            var w = new StuckWatch();
            w.NoteWant(0f);
            Assert.False(w.RescueDue(19f));
            Assert.True(w.RescueDue(20f));
        }

        [Fact]
        public void NoWantNoRescue() => Assert.False(new StuckWatch().RescueDue(100f));

        [Fact]
        public void HopResetsTheClock()
        {
            var w = new StuckWatch();
            w.NoteWant(0f);
            w.NoteHop(15f);
            Assert.False(w.RescueDue(30f));
            w.NoteWant(30f);
            Assert.True(w.RescueDue(50f));
        }

        [Fact]
        public void RefusalStartsTheClockOnce()
        {
            var w = new StuckWatch();
            w.NoteRefusal(HopRefusal.BodyBlocked, 0f);
            w.NoteRefusal(HopRefusal.PathBlocked, 10f);
            Assert.Equal(HopRefusal.PathBlocked, w.LastRefusal);
            Assert.True(w.RescueDue(20f));
        }

        [Fact]
        public void LogAtMostEveryTenSeconds()
        {
            var w = new StuckWatch();
            Assert.True(w.LogDue(1f));
            Assert.False(w.LogDue(5f));
            Assert.False(w.LogDue(10.5f));
            Assert.True(w.LogDue(11f));
        }

        [Fact]
        public void TallyNamesTheMostCommon()
        {
            var t = new RefusalTally();
            Assert.Equal(HopRefusal.None, t.Top);
            t.Add(HopRefusal.OtherSlime);
            t.Add(HopRefusal.BodyBlocked);
            t.Add(HopRefusal.BodyBlocked);
            Assert.Equal(HopRefusal.BodyBlocked, t.Top);
            t.Reset();
            Assert.Equal(HopRefusal.None, t.Top);
        }
    }
}
