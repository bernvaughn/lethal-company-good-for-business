using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractBeamRulesTests
    {
        private static List<(ulong, float)> T(params (ulong, float)[] t) => new List<(ulong, float)>(t);

        [Theory]
        [InlineData(true, true, true, DistractBeamRules.BeamEnd.Aim)]
        [InlineData(true, false, true, DistractBeamRules.BeamEnd.Centre)]
        [InlineData(true, false, false, DistractBeamRules.BeamEnd.Body)]
        [InlineData(false, true, true, DistractBeamRules.BeamEnd.Body)]
        public void BeamEndsAtTurretHeadOrBody(bool turret, bool aim, bool centre, DistractBeamRules.BeamEnd expected)
            => Assert.Equal(expected, DistractBeamRules.EndPoint(turret, aim, centre));

        [Fact]
        public void Pick_MonsterFirstThenFourNearestTurrets()
        {
            var ids = DistractBeamRules.Pick(7, T((10, 30f), (11, 5f), (12, 20f), (13, 10f), (14, 1f), (15, 2f)));
            Assert.Equal(new ulong[] { 7, 14, 15, 11, 13 }, ids);
        }

        [Fact]
        public void Pick_TieGoesToLowerId()
        {
            var ids = DistractBeamRules.PickTurrets(T((9, 5f), (3, 5f), (4, 5f), (8, 5f), (2, 5f)));
            Assert.Equal(new ulong[] { 2, 3, 4, 8 }, ids);
        }

        [Fact]
        public void Pick_NoMonsterOrNoTurrets()
        {
            Assert.Equal(new ulong[] { 5 }, DistractBeamRules.Pick(5, T()));
            Assert.Equal(new ulong[] { 6 }, DistractBeamRules.Pick(0, T((6, 1f))));
            Assert.Empty(DistractBeamRules.Pick(0, T()));
            Assert.Empty(DistractBeamRules.Pick(0, T((0, 1f))));
        }

        [Fact]
        public void Pick_DuplicateIdsCountOnce()
        {
            Assert.Equal(new ulong[] { 6 }, DistractBeamRules.PickTurrets(T((6, 1f), (6, 2f))));
        }

        [Fact]
        public void Fade_HoldsWhileOnAndReachesZeroIn03Seconds()
        {
            Assert.Equal(1f, DistractBeamRules.Fade(0.2f, true, 0.016f));
            float level = 1f;
            for (int i = 0; i < 3; i++) level = DistractBeamRules.Fade(level, false, 0.1f);
            Assert.True(level <= 0.0001f);
            Assert.Equal(0.5f, DistractBeamRules.Fade(1f, false, 0.15f), 3);
            Assert.Equal(0f, DistractBeamRules.Fade(0.1f, false, 1f));
        }

        [Fact]
        public void Wall_HitBeforeTargetCuts_HitNearTargetIgnored_NoHitFull()
        {
            Assert.Equal(4f, DistractBeamRules.Length(10f, true, 4f));
            Assert.Equal(10f, DistractBeamRules.Length(10f, true, 9.7f));
            Assert.Equal(10f, DistractBeamRules.Length(10f, false, 0f));
            Assert.True(DistractBeamRules.Blocked(10f, 4f));
            Assert.False(DistractBeamRules.Blocked(10f, 10f));
        }

        [Fact]
        public void Width_ScalesAndClamps()
        {
            Assert.Equal(0.04f, DistractBeamRules.Width(1f), 4);
            Assert.Equal(0.04f, DistractBeamRules.Width(0.5f), 4);
            Assert.Equal(0.048f, DistractBeamRules.Width(2f), 4);
            Assert.Equal(0.08f, DistractBeamRules.Width(100f), 4);
        }

        [Fact]
        public void Pulse_FollowsTheCallThenBreathesUntilTheNextOne()
        {
            float previous = DistractBeamRules.Pulse(0f);
            for (int i = 1; i <= 1200; i++)
            {
                float p = DistractBeamRules.Pulse(i / 100f);
                Assert.InRange(p, 0.3999f, 1.0001f);
                Assert.InRange(p - previous, -0.05f, 0.05f);
                previous = p;
            }
            Assert.Equal(1f, DistractBeamRules.Pulse(0f), 4);
            Assert.Equal(0.4f, DistractBeamRules.Pulse(DistractCall.Seconds / 2), 4);
            Assert.Equal(1f, DistractBeamRules.Pulse(DistractCall.Seconds), 4);
            Assert.Equal(0.4f, DistractBeamRules.Pulse((DistractCall.Seconds + DistractCall.RepeatSeconds) / 2), 4);
            Assert.Equal(1f, DistractBeamRules.Pulse(DistractCall.RepeatSeconds), 4);
        }

        [Fact]
        public void Logs_NameTheTarget()
        {
            Assert.Equal("Distraction Slime beam: starts on Turret", DistractBeamRules.StartLog("Turret"));
            Assert.Equal("Distraction Slime beam: ends on Hoarding bug", DistractBeamRules.EndLog("Hoarding bug"));
        }
    }
}
