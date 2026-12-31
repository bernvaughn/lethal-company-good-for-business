using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeStandoffTests
    {
        [Fact]
        public void BusyOrLowerIdHasRightOfWay()
        {
            Assert.True(SlimeStandoff.HasRightOfWay(9, 1, true, false));
            Assert.False(SlimeStandoff.HasRightOfWay(1, 9, false, true));
            Assert.True(SlimeStandoff.HasRightOfWay(1, 9, false, false));
            Assert.False(SlimeStandoff.HasRightOfWay(9, 1, false, false));
        }

        [Fact]
        public void YielderBacksOffWithGrowingDelayAndCaps()
        {
            var w = new StandoffWatch();
            var waits = new System.Collections.Generic.List<float>();
            float t = 0f;
            for (int i = 0; i < 5; i++)
            {
                Assert.Equal(StandoffStep.Wait, w.Note(t, 7, false));
                waits.Add(w.WaitSeconds);
                t += 0.1f;
            }
            Assert.Equal(new[] { 0.5f, 1f, 2f, 4f, 4f }, waits);
        }

        [Fact]
        public void NewBlockerRestartsGrowth()
        {
            var w = new StandoffWatch();
            w.Note(0f, 7, false); w.Note(0.1f, 7, false); w.Note(0.2f, 7, false);
            Assert.Equal(StandoffStep.Wait, w.Note(0.3f, 8, false));
            Assert.Equal(0.5f, w.WaitSeconds);
        }

        [Fact]
        public void TwoSlimesResolveWithinThreeSeconds()
        {
            // A has the right of way, B yields. Both refuse each other every 0.25 s of sim time until one passes.
            var a = new StandoffWatch(); var b = new StandoffWatch();
            float aRest = 0f, bRest = 0f, t = 0f, passedAt = -1f;
            int searches = 0;
            while (t < 10f && passedAt < 0f)
            {
                if (t >= aRest)
                {
                    searches++;
                    var s = a.Note(t, 2, SlimeStandoff.HasRightOfWay(1, 2, false, false));
                    if (s == StandoffStep.PassThrough) passedAt = t;
                    else if (s == StandoffStep.Wait) aRest = t + a.WaitSeconds;
                    else aRest = t + 0.25f;
                }
                if (t >= bRest)
                {
                    searches++;
                    var s = b.Note(t, 1, SlimeStandoff.HasRightOfWay(2, 1, false, false));
                    if (s == StandoffStep.PassThrough) passedAt = t;
                    else if (s == StandoffStep.Wait) bRest = t + b.WaitSeconds;
                }
                t += 0.05f;
            }
            Assert.InRange(passedAt, 0f, 3f);
            Assert.True(searches <= 12);
        }

        [Fact]
        public void TwoYieldersPassBySixSeconds()
        {
            var w = new StandoffWatch();
            float t = 0f, rest = 0f, passedAt = -1f;
            while (t < 20f && passedAt < 0f)
            {
                if (t >= rest)
                {
                    var s = w.Note(t, 5, false);
                    if (s == StandoffStep.PassThrough) passedAt = t;
                    else rest = t + w.WaitSeconds;
                }
                t += 0.05f;
            }
            Assert.InRange(passedAt, 0f, 7f);
        }

        [Fact]
        public void AtMostSixSearchesAgainstTheSameBlockerInTenSeconds()
        {
            var w = new StandoffWatch();
            float t = 0f, rest = 0f;
            int searches = 0;
            while (t < 10f)
            {
                if (t >= rest)
                {
                    searches++;
                    var s = w.Note(t, 5, false);
                    if (s == StandoffStep.PassThrough) break; // the hop goes, the standoff is over
                    rest = t + w.WaitSeconds;
                }
                t += 0.05f;
            }
            Assert.True(searches <= 6, "searches " + searches);
        }

        [Fact]
        public void FailedTryFiresOncePerSixSecondsAndResetsOnHop()
        {
            var w = new StandoffWatch();
            w.Note(0f, 3, false);
            Assert.False(w.FailedTryDue(3f));
            Assert.True(w.FailedTryDue(6f));
            Assert.False(w.FailedTryDue(7f));
            Assert.True(w.FailedTryDue(12f));
            w.Hop();
            w.Note(13f, 3, false);
            Assert.False(w.FailedTryDue(18f));
            Assert.True(w.FailedTryDue(19.5f));
        }
    }
}
