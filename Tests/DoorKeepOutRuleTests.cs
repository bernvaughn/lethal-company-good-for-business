using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorKeepOutRuleTests
    {
        private static readonly (float x, float z) Door = (0f, 0f);
        private const float R = 1.5f;

        [Theory]
        [InlineData(true, false, false)] // orbit
        [InlineData(false, true, false)] // take-off
        [InlineData(true, true, false)]
        [InlineData(false, false, true)] // descent or landed
        public void ActiveOnlyOnTheMoon(bool inShipPhase, bool leaving, bool expected) =>
            Assert.Equal(expected, DoorKeepOutRule.Active(inShipPhase, leaving));

        [Fact]
        public void InactiveRefusesNothing() =>
            Assert.False(DoorKeepOutRule.Refuses(false, (0.2f, 0.2f), (0.1f, 0.1f), Door, R));

        [Fact]
        public void ASpotOutsideTheZoneIsNeverRefused()
        {
            Assert.False(DoorKeepOutRule.Refuses(true, (0.5f, 0f), (3f, 0f), Door, R));
            Assert.False(DoorKeepOutRule.Refuses(true, (5f, 0f), (3f, 0f), Door, R));
        }

        [Fact]
        public void FromInsideAnOutwardSpotIsAllowed() =>
            Assert.False(DoorKeepOutRule.Refuses(true, (0.5f, 0f), (1.2f, 0f), Door, R));

        [Fact]
        public void FromInsideAnInwardOrLevelSpotIsRefused()
        {
            Assert.True(DoorKeepOutRule.Refuses(true, (1.2f, 0f), (0.5f, 0f), Door, R));
            Assert.True(DoorKeepOutRule.Refuses(true, (1.0f, 0f), (0f, 1.0f), Door, R));
        }

        [Fact]
        public void FromOutsideASpotInsideIsRefused() =>
            Assert.True(DoorKeepOutRule.Refuses(true, (4f, 0f), (1f, 0f), Door, R));
    }
}
