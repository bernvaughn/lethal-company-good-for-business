using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DropshipDispatchTests
    {
        [Fact]
        public void GrownWalksWhenItFits()
        {
            var p = DropshipDispatch.Choose(new DropshipEta { Walk = 10f, Launch = 5f, TimeLeft = 30f });
            Assert.Equal(DropshipWay.Walk, p.Way);
            Assert.False(p.Late);
        }

        [Fact]
        public void GrownLaunchesWhenTheWalkIsTooLate()
        {
            var p = DropshipDispatch.Choose(new DropshipEta { Walk = 40f, Launch = 6f, TimeLeft = 25f });
            Assert.Equal(DropshipWay.Launch, p.Way);
            Assert.False(p.Late);
        }

        [Theory]
        [InlineData(true, DropshipWay.Leap)]
        [InlineData(false, DropshipWay.Walk)]
        public void GrownPrefersAnEnabledSuperJump(bool enabled, DropshipWay expected)
        {
            var plan = DropshipDispatch.Choose(new DropshipEta { Walk = 10f, Leap = 4f, TimeLeft = 30f, LeapOn = enabled });
            Assert.Equal(expected, plan.Way);
        }

        [Fact]
        public void TooBigLeaps()
        {
            var p = DropshipDispatch.Choose(new DropshipEta { Walk = 10f, Leap = 4f, TimeLeft = 30f, TooBig = true, LeapOn = true });
            Assert.Equal(DropshipWay.Leap, p.Way);
        }

        [Fact]
        public void TooBigWalksWhenThereIsNoLeapAndItFits()
        {
            var p = DropshipDispatch.Choose(new DropshipEta { Walk = 10f, Leap = null, TimeLeft = 30f, TooBig = true, LeapOn = true });
            Assert.Equal(DropshipWay.Walk, p.Way);
        }

        [Fact]
        public void NothingFitsTakesTheFastestAndIsLate()
        {
            var p = DropshipDispatch.Choose(new DropshipEta { Walk = 60f, Launch = 30f, TimeLeft = 20f });
            Assert.Equal(DropshipWay.Launch, p.Way);
            Assert.True(p.Late);
        }

        [Fact]
        public void BackupWhenLateStuckRefusedOrFailed()
        {
            Assert.True(DropshipDispatch.NeedBackup(28f, 30f, 0f, false, false));
            Assert.True(DropshipDispatch.NeedBackup(5f, 30f, 4f, false, false));
            Assert.True(DropshipDispatch.NeedBackup(5f, 30f, 0f, true, false));
            Assert.True(DropshipDispatch.NeedBackup(5f, 30f, 0f, false, true));
            Assert.False(DropshipDispatch.NeedBackup(5f, 30f, 1f, false, false));
        }

        [Fact]
        public void SmallestEtaWinsAndTooBigWinsATie()
        {
            var offers = new List<(float, bool)> { (9f, false), (5f, false), (5f, true) };
            Assert.Equal(2, DropshipDispatch.PickBest(offers));
            Assert.Equal(1, DropshipDispatch.PickBest(offers, 2));
            Assert.Null(DropshipDispatch.PickBest(new List<(float, bool)>()));
        }

        [Fact]
        public void OpenDelayShrinksWhenTimeIsShort()
        {
            Assert.Equal(5f, DropshipDispatch.OpenDelay(5f, 30f, 0f));
            Assert.Equal(2f, DropshipDispatch.OpenDelay(5f, 10f, 5f));
            Assert.Equal(0f, DropshipDispatch.OpenDelay(5f, 4f, 5f));
        }

        [Fact]
        public void TallyLine()
        {
            var t = new DropshipTally();
            t.NoteSeen(); t.NoteSeen(); t.NoteOpened(true); t.NoteUnopened("no Porter went");
            Assert.Equal("Dropships this landing: 2 seen, 1 opened by a Porter, 0 opened by a player, 1 left unopened (no Porter went).", t.Line());
        }

        [Fact]
        public void OnlyOneOwnerAndOneBackup()
        {
            var c = new DropshipClaim();
            Assert.True(c.TryAssign(1, 0f));
            Assert.False(c.TryAssign(2, 0f));
            Assert.False(c.CanTake(2));
            c.RequestBackup("late");
            Assert.True(c.CanTake(2));
            Assert.True(c.TryAssign(2, 0f));
            Assert.False(c.TryAssign(3, 0f));
            Assert.True(c.Holds(2));
        }

        [Fact]
        public void OpenNowIgnoresHopping()
        {
            Assert.True(DropshipOpen.OpenNow(true, true, false, true, true));
            Assert.False(DropshipOpen.OpenNow(true, true, true, true, true));
            Assert.False(DropshipOpen.OpenNow(true, true, false, false, true));
            Assert.False(DropshipOpen.OpenNow(true, true, false, true, false));
        }
    }
}
