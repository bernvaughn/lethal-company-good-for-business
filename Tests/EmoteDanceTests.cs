using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class EmoteDanceTests
    {
        private static EmoteDanceInput Base() => new EmoteDanceInput
        {
            Enabled = true, WatchedPlayerEmoting = true, WatchedDistance = 4f, Emotion = SlimeEmotion.Happy, OnFloor = true,
        };

        [Fact] public void Baseline_Dances() => Assert.True(EmoteDance.ShouldDance(Base()));

        [Theory]
        [InlineData(SlimeEmotion.Hurt, false)]
        [InlineData(SlimeEmotion.Scared, false)]
        [InlineData(SlimeEmotion.Sad, true)]
        [InlineData(SlimeEmotion.Excited, true)]
        [InlineData(SlimeEmotion.Happy, true)]
        public void FacePriority(SlimeEmotion e, bool dances)
        {
            var i = Base(); i.Emotion = e;
            Assert.Equal(dances, EmoteDance.ShouldDance(i));
        }

        [Fact] public void SadShowsHappyWhileDancing() => Assert.Equal(SlimeEmotion.Happy, SlimeEmotions.Shown(SlimeEmotion.Sad, true));

        [Fact] public void Floating_NoDance() { var i = Base(); i.Floating = true; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void Trip_NoDance() { var i = Base(); i.OnTrip = true; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void Disabled_NoDance() { var i = Base(); i.Enabled = false; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void NotEmoting_NoDance() { var i = Base(); i.WatchedPlayerEmoting = false; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void OutOfRange_NoDance() { var i = Base(); i.WatchedDistance = EmoteDance.Range + 0.1f; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void Held_NoDance() { var i = Base(); i.Held = true; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void Airborne_NoDance() { var i = Base(); i.OnFloor = false; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void Recall_NoDance() { var i = Base(); i.RecallActive = true; Assert.False(EmoteDance.ShouldDance(i)); }
        [Fact] public void Ejecting_NoDance() { var i = Base(); i.Ejecting = true; Assert.False(EmoteDance.ShouldDance(i)); }

        [Fact]
        public void Envelope_RampsInAndOut()
        {
            Assert.Equal(0f, SlimeDance.OpenEnvelope(0f, null));
            Assert.Equal(1f, SlimeDance.OpenEnvelope(SlimeDance.Ease, null), 3);
            Assert.Equal(1f, SlimeDance.OpenEnvelope(30f, null), 3);
            Assert.Equal(0f, SlimeDance.OpenEnvelope(30f, SlimeDance.Ease), 3);
            Assert.True(SlimeDance.Ease < 1f);
        }
    }
}
