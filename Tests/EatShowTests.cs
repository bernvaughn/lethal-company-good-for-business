using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class EatShowTests
    {
        [Fact]
        public void DurationsMatchTheSpec()
        {
            Assert.Equal(1.2f, EatShow.FoodSeconds);
            Assert.Equal(2.05f, EatShow.MonsterSeconds);
        }

        [Fact]
        public void FoodOpensTheMouthThenFliesTheItemThenChews()
        {
            var open = EatShow.Sample(EatKind.Food, 0.3f);
            Assert.True(open.MouthOpen);
            Assert.InRange(open.ItemT, 0.01f, 0.99f);
            Assert.True(open.ItemScale < 1f);
            var chew = EatShow.Sample(EatKind.Food, 0.78f);
            Assert.False(chew.MouthOpen);
            Assert.Equal(-1f, chew.ItemT);
            Assert.True(chew.Squash < 1f);
        }

        [Fact]
        public void NoPauseAfterTheLastChew()
        {
            Assert.True(EatShow.FoodSeconds - 1.15f <= 0.05f + 1e-4f);
            Assert.True(EatShow.MonsterSeconds - 2.0f <= 0.05f + 1e-4f);
        }

        [Fact]
        public void ShowEndsInactive()
        {
            Assert.False(EatShow.Sample(EatKind.Food, 1.2f).Active);
            Assert.False(EatShow.Sample(EatKind.Monster, 2.05f).Active);
            Assert.False(EatShow.Sample(EatKind.Food, -1f).Active);
        }

        [Fact]
        public void MonsterLungesWithMouthOpenThenChewsBig()
        {
            var lunge = EatShow.Sample(EatKind.Monster, 0.8f);
            Assert.True(lunge.MouthOpen);
            Assert.Equal(1f, lunge.Lunge);
            Assert.True(EatShow.Sample(EatKind.Monster, 1.65f).Squash < 1f);
            Assert.Equal(0f, EatShow.Sample(EatKind.Monster, 1.9f).Lunge);
        }

        [Fact]
        public void RefuseShakesTheHeadWithAClosedMouth()
        {
            var p = EatShow.Sample(EatKind.Refuse, 0.15f);
            Assert.False(p.MouthOpen);
            Assert.True(p.ShakeDegrees > 0f);
            Assert.True(EatShow.Sample(EatKind.Refuse, 0.45f).ShakeDegrees < 0f);
        }

        [Theory]
        [InlineData(SlimeEmotion.Hurt)]
        [InlineData(SlimeEmotion.Scared)]
        [InlineData(SlimeEmotion.Dead)]
        public void HurtAndScaredFacesWinOverTheOpenMouth(SlimeEmotion e) => Assert.False(EatShow.OpenMouthShown(e, true));

        [Fact]
        public void OpenMouthShowsOnOtherFaces()
        {
            Assert.True(EatShow.OpenMouthShown(SlimeEmotion.Happy, true));
            Assert.False(EatShow.OpenMouthShown(SlimeEmotion.Happy, false));
        }

        [Fact]
        public void ShakeIsForRefusedItemsOnly()
        {
            Assert.True(EatShow.ShakeFor(FeedVerdict.StoreTool, false));
            Assert.True(EatShow.ShakeFor(FeedVerdict.NeverEat, false));
            Assert.False(EatShow.ShakeFor(FeedVerdict.NothingHeld, false));
            Assert.False(EatShow.ShakeFor(FeedVerdict.Ok, false));
            Assert.False(EatShow.ShakeFor(FeedVerdict.Egg, true));
        }

        [Fact]
        public void SecondFeedDuringTheShowRestartsItAndReportsTheCut()
        {
            var s = new EatShowState();
            Assert.False(s.Begin(EatKind.Food, 10f));
            Assert.True(s.Begin(EatKind.Food, 10.5f));
            Assert.True(s.IsActive(11.6f));
            Assert.False(s.IsActive(11.8f));
            Assert.Equal(0.7f, s.Remaining(11.0f), 3);
        }

        [Fact]
        public void InterruptedShowCancelsAndKeepsNoState()
        {
            var s = new EatShowState();
            s.Begin(EatKind.Monster, 5f);
            s.Cancel();
            Assert.False(s.Sample(5.5f).Active);
            Assert.Equal(0f, EatShow.DanceStartDelay(s, 5.5f));
            Assert.Empty(s.Cues(5f, 6f));
            Assert.False(s.Begin(EatKind.Food, 6f));
        }

        [Fact]
        public void DanceWaitsForTheShow()
        {
            var s = new EatShowState();
            s.Begin(EatKind.Food, 0f);
            Assert.Equal(0.9f, EatShow.DanceStartDelay(s, 0.3f), 3);
            Assert.Equal(0f, EatShow.DanceStartDelay(s, 2f));
        }

        [Fact]
        public void CuesFireOnceAndAreCrunchesNotGulps()
        {
            var s = new EatShowState();
            s.Begin(EatKind.Food, 0f);
            var all = new System.Collections.Generic.List<EatCue>();
            float prev = float.NegativeInfinity;
            for (float now = 0f; now <= 2f; now += 0.016f)
            {
                all.AddRange(s.Cues(prev, now));
                prev = now;
            }
            Assert.Equal(3, all.Count);
            Assert.All(all, c => Assert.Equal(EatCue.Chew, c));
        }

        [Fact]
        public void RefuseCueIsNo()
        {
            var s = new EatShowState();
            s.Begin(EatKind.Refuse, 1f);
            Assert.Equal(new[] { EatCue.No }, s.Cues(float.NegativeInfinity, 1.01f).ToArray());
        }

        [Fact]
        public void CrunchSoundIsBoundedAndSilentAtTheEnd()
        {
            var d = CrunchSound.Samples();
            Assert.Equal((int)(CrunchSound.SampleRate * CrunchSound.Seconds), d.Length);
            foreach (var v in d) Assert.InRange(v, -1f, 1f);
            Assert.Equal(0f, d[d.Length - 1]);
            Assert.Contains(d, v => v != 0f);
        }

        [Fact]
        public void RefuseNoteIsOneSoftFadedTone()
        {
            var d = RefuseNote.Samples();
            Assert.Equal((int)(RefuseNote.SampleRate * RefuseNote.Seconds), d.Length);
            Assert.Equal(0f, d[0]);
            Assert.Equal(0f, d[d.Length - 1]);
            int ms = RefuseNote.SampleRate / 1000;
            float peak = d.Max(System.Math.Abs);
            Assert.InRange(peak, 0.1f, RefuseNote.Peak + 1e-4f);
            Assert.All(d.Take(ms), v => Assert.True(System.Math.Abs(v) < 0.05f * peak));
            Assert.All(d.Skip(d.Length - ms), v => Assert.True(System.Math.Abs(v) < 0.05f * peak));
            int Cross(int a, int b) { int c = 0; for (int i = a + 1; i < b; i++) if ((d[i - 1] < 0) != (d[i] < 0)) c++; return c; }
            int all = Cross(0, d.Length), h1 = Cross(0, d.Length / 2), h2 = Cross(d.Length / 2, d.Length);
            double expect = 2 * RefuseNote.Hz * RefuseNote.Seconds;
            Assert.InRange(all, expect * 0.9, expect * 1.1);
            Assert.InRange(System.Math.Abs(h1 - h2), 0, 2);
            Assert.True(RefuseNote.Peak * RefuseNote.VolumeDefault < 0.6f * CrunchSound.Volume / 2);
            Assert.True(RefuseNote.MaxDistance <= 15f && RefuseNote.MinDistance < 8f);
            Assert.Equal(0.25f, RefuseNote.VolumeDefault);
            Assert.Equal(0f, RefuseNote.VolumeMin);
            Assert.Equal(1f, RefuseNote.VolumeMax);
        }

        [Fact]
        public void TryBeginRefuseNeverRestartsAShake()
        {
            var s = new EatShowState();
            Assert.True(s.TryBeginRefuse(0f));
            Assert.False(s.TryBeginRefuse(0.1f));
            Assert.False(s.TryBeginRefuse(0.5f));
            Assert.Single(s.Cues(float.NegativeInfinity, 0.6f).Where(c => c == EatCue.No));
            Assert.True(s.TryBeginRefuse(EatShow.RefuseSeconds + 0.01f));
        }

        [Fact]
        public void TryBeginRefuseDoesNotCutAnEat()
        {
            var s = new EatShowState();
            s.Begin(EatKind.Food, 0f);
            Assert.False(s.TryBeginRefuse(0.1f));
            Assert.Equal(EatKind.Food, s.Kind);
        }
    }
}
