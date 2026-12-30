using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TipScheduleTests
    {
        private static ModTip T(string h, string b = "x") => new ModTip(h, b, false);

        [Fact]
        public void FirstTipShowsAtOnce()
        {
            var s = new TipSchedule();
            s.Enqueue(T("a"));
            Assert.True(s.TryNext(0f, out var t));
            Assert.Equal("a", t.Header);
        }

        [Fact]
        public void SecondTipWaitsTheGap_AndOrderIsFifo()
        {
            var s = new TipSchedule();
            s.Enqueue(T("a")); s.Enqueue(T("b"));
            s.TryNext(10f, out _);
            Assert.False(s.TryNext(10f + TipSchedule.GapSeconds - 0.1f, out _));
            Assert.True(s.TryNext(10f + TipSchedule.GapSeconds, out var t));
            Assert.Equal("b", t.Header);
        }

        [Fact]
        public void IdenticalPendingTipIsDropped_DifferentBodyKept()
        {
            var s = new TipSchedule();
            Assert.True(s.Enqueue(T("a", "1")));
            Assert.False(s.Enqueue(T("a", "1")));
            Assert.True(s.Enqueue(T("a", "2")));
            Assert.Equal(2, s.Count);
        }

        [Fact]
        public void EmptyShowsNothing_ClearEmpties()
        {
            var s = new TipSchedule();
            Assert.False(s.TryNext(0f, out _));
            s.Enqueue(T("a"));
            s.Clear();
            Assert.Equal(0, s.Count);
            Assert.False(s.TryNext(99f, out _));
        }
    }
}
