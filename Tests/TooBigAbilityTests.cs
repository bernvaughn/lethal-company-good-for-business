using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TooBigAbilityTests
    {
        private static readonly float[] Flat = { 1f, 1.4f, 1.4f, 1.4f };
        private static readonly float[] Rising = { 1f, 1.4f, 2f, 3f };

        [Fact]
        public void FirstTooBigStage_IsOne() => Assert.Equal(1f, TooBigAbility.GiantBoostMultiplier(Flat, Flat, 2, 2));

        [Fact]
        public void FlatList_GivesStep() => Assert.Equal(1.4f, TooBigAbility.GiantBoostMultiplier(Flat, Flat, 3, 2), 3);

        [Fact]
        public void RisingList_GivesRatio() => Assert.Equal(1.5f, TooBigAbility.GiantBoostMultiplier(Rising, Flat, 3, 2), 3);

        [Fact]
        public void NeverTooBig_IsOne() => Assert.Equal(1f, TooBigAbility.GiantBoostMultiplier(Flat, Flat, 3, -1));

        [Theory]
        [InlineData(true, true, TooBigAbility.LandingFlight.None, false, TooBigAbility.TooBigFace.Sad)] // orbit, roof, waiting for a spot
        [InlineData(true, false, TooBigAbility.LandingFlight.None, false, TooBigAbility.TooBigFace.Normal)] // on the ground
        [InlineData(true, true, TooBigAbility.LandingFlight.Waiting, true, TooBigAbility.TooBigFace.Sad)]
        [InlineData(true, false, TooBigAbility.LandingFlight.Waiting, false, TooBigAbility.TooBigFace.Normal)]
        [InlineData(true, true, TooBigAbility.LandingFlight.Flying, true, TooBigAbility.TooBigFace.Excited)]
        [InlineData(true, true, TooBigAbility.LandingFlight.Down, true, TooBigAbility.TooBigFace.Normal)]
        [InlineData(false, true, TooBigAbility.LandingFlight.None, false, TooBigAbility.TooBigFace.Normal)]
        [InlineData(false, true, TooBigAbility.LandingFlight.Flying, true, TooBigAbility.TooBigFace.Normal)]
        public void Face_FollowsTheFlight(bool tooBig, bool floating, TooBigAbility.LandingFlight flight, bool fromFloat, TooBigAbility.TooBigFace face)
            => Assert.Equal(face, TooBigAbility.Face(tooBig, floating, flight, fromFloat));

        [Theory]
        [InlineData(-1f, TooBigAbility.LandingFlight.Waiting)]
        [InlineData(0f, TooBigAbility.LandingFlight.Flying)]
        [InlineData(1f, TooBigAbility.LandingFlight.Flying)]
        [InlineData(2f, TooBigAbility.LandingFlight.Down)]
        [InlineData(3f, TooBigAbility.LandingFlight.Down)]
        public void StageAt_SplitsTheFlight(float t, TooBigAbility.LandingFlight stage)
            => Assert.Equal(stage, TooBigAbility.StageAt(t, 2f));

        [Fact]
        public void HappyLandingLine_NamesTheKind() => Assert.Equal("Slime happy landing (Scout).", TooBigAbility.HappyLandingLine("Scout"));
    }
}
