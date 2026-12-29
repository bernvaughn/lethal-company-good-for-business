using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TooBigRestTests
    {
        private static readonly (float x, float z) Threshold = (0f, 0f);
        private static readonly (float x, float z) Foot = (4f, 0f);
        private static readonly (float x, float z) Dir = (1f, 0f);

        [Fact]
        public void OnGround_WhenLanded() => Assert.True(TooBigRest.OnGround(true, false, false, false, 0f));

        [Fact]
        public void OnGround_FalseWhenLeavingOrInOrbitOrRecallOver()
        {
            Assert.False(TooBigRest.OnGround(true, true, false, false, 0f));
            Assert.False(TooBigRest.OnGround(true, false, true, false, 0f));
            Assert.False(TooBigRest.OnGround(false, false, false, false, 0f));
            Assert.False(TooBigRest.OnGround(true, false, false, true, 0f));
            Assert.True(TooBigRest.OnGround(true, false, false, true, 5f));
        }

        [Fact]
        public void ClearOfDoor_RefusesLane() => Assert.False(TooBigRest.ClearOfDoor((8f, 1f), Threshold, Foot, Dir, 2f));

        [Fact]
        public void ClearOfDoor_RefusesStairsSegment() => Assert.False(TooBigRest.ClearOfDoor((2f, 4f), Threshold, Foot, Dir, 2f));

        [Fact]
        public void ClearOfDoor_RefusesSmallGap() => Assert.False(TooBigRest.ClearOfDoor((-1f, 5f), Threshold, Foot, Dir, 2f));

        [Fact]
        public void ClearOfDoor_AcceptsBesideHull() => Assert.True(TooBigRest.ClearOfDoor((-3f, 12f), Threshold, Foot, Dir, 2f));

        [Fact]
        public void ClearOfDoor_BiggerBodyNeedsMore()
        {
            Assert.True(TooBigRest.ClearOfDoor((-4f, 7f), Threshold, Foot, Dir, 1f));
            Assert.False(TooBigRest.ClearOfDoor((-4f, 7f), Threshold, Foot, Dir, 3f));
        }

        [Fact]
        public void DoorWatch_DueAfterOneSecond()
        {
            var w = new TooBigRest.DoorWatch();
            Assert.False(w.Update(true, 10f));
            Assert.False(w.Update(true, 10.9f));
            Assert.True(w.Update(true, 11.1f));
        }

        [Fact]
        public void DoorWatch_GivesTheRescueTimeThenClearsTheLane()
        {
            var watch = new TooBigRest.DoorWatch();
            Assert.False(watch.Update(true, 0f));
            Assert.False(watch.Update(true, 1.1f, rescuing: true));
            Assert.False(watch.Update(true, 9f, rescuing: true));
            Assert.False(watch.Update(true, 10f));
            Assert.True(watch.Update(true, 11.1f));
        }

        [Fact]
        public void DoorWatch_StepOutResets()
        {
            var w = new TooBigRest.DoorWatch();
            w.Update(true, 10f);
            Assert.False(w.Update(false, 10.8f));
            Assert.False(w.Update(true, 11.5f));
            Assert.True(w.Update(true, 12.6f));
        }

        [Fact]
        public void Tally_NamesDominantReason()
        {
            var t = new TooBigRest.RejectTally { Lane = 5, Body = 2 };
            Assert.Contains("door lane", t.Describe());
            Assert.Equal("no candidate points", new TooBigRest.RejectTally().Describe());
        }
    }
}
