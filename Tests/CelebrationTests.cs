using GoodForBusiness.Logic;
using Xunit;
using Api = GoodForBusiness.GoodForBusinessAPI;

namespace GoodForBusiness.Tests
{
    public class CelebrationTests
    {
        [Theory]
        [InlineData(SlimeEmotion.Scared, false)]
        [InlineData(SlimeEmotion.Hurt, false)]
        [InlineData(SlimeEmotion.Happy, true)]
        [InlineData(SlimeEmotion.Excited, true)]
        [InlineData(SlimeEmotion.Sad, true)]
        public void CanStart_follows_priority(SlimeEmotion e, bool expected) => Assert.Equal(expected, Celebration.CanStart(e));

        [Fact]
        public void A_new_trigger_restarts_and_does_not_stack()
        {
            float first = Celebration.Until(0f, 6f);
            float second = Celebration.Until(3f, 6f);
            Assert.Equal(6f, first);
            Assert.Equal(9f, second);
        }

        [Fact]
        public void Sound_gate_is_ten_seconds()
        {
            Assert.True(Celebration.SoundDue(0f, float.NegativeInfinity));
            Assert.False(Celebration.SoundDue(9.9f, 0f));
            Assert.True(Celebration.SoundDue(10f, 0f));
        }

        [Fact]
        public void Log_line_holds_kind_and_reason()
        {
            string s = Celebration.LogLine("Medic Slime", DanceReason.MedicBite, 6f);
            Assert.Contains("Medic Slime", s);
            Assert.Contains("MedicBite", s);
        }

        [Fact]
        public void Api_reason_numbers_match_logic()
        {
            foreach (DanceReason r in System.Enum.GetValues(typeof(DanceReason)))
                Assert.Equal((int)r, (int)Api.ToApi(r));
            Assert.Equal(System.Enum.GetValues(typeof(DanceReason)).Length, System.Enum.GetValues(typeof(Api.DanceReason)).Length);
        }
    }
}
