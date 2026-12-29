using System;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DoorLandingTests
    {
        private const float R = 0.5f, Half = 1f;
        private static readonly (float x, float z) Door = (10f, 20f);
        private static readonly (float x, float z) Out = (0f, 1f);

        [Fact]
        public void NoSpotInDoorwayOrOnDoor()
        {
            for (int slot = 0; slot < 5; slot++)
                foreach (var c in DoorLanding.Candidates(Door, Out, R, Half, slot))
                {
                    float along = c.z - Door.z, side = c.x - Door.x;
                    Assert.False(Math.Abs(side) < Half + R && along < 2.5f + R);
                    Assert.NotEqual(Door, c);
                }
        }

        [Fact]
        public void SpotsLieThreeToSixMetersInFront()
        {
            var list = DoorLanding.Candidates(Door, Out, R, Half, 0);
            Assert.NotEmpty(list);
            foreach (var c in list)
            {
                float d = (float)Math.Sqrt((c.x - Door.x) * (c.x - Door.x) + (c.z - Door.z) * (c.z - Door.z));
                Assert.InRange(d, 3f + R - 0.01f, 6f + R + 0.01f);
                Assert.True(c.z > Door.z);
            }
        }

        [Fact]
        public void SlotsStartAtDifferentSpots()
        {
            var firsts = Enumerable.Range(0, 3).Select(s => DoorLanding.Candidates(Door, Out, R, Half, s)[0]).Distinct().Count();
            Assert.Equal(3, firsts);
        }

        [Fact]
        public void SecondSlimeSeesFirstSpotClaimed()
        {
            var claims = new DoorLanding.Claims();
            claims.Claim("main", 1, 5f, 6f, R, 0f);
            Assert.Empty(claims.Discs("main", 1, 1f));
            var discs = claims.Discs("main", 2, 1f);
            Assert.Single(discs);
            Assert.Equal(5f, discs[0].x);
            Assert.Equal(1, claims.SlotFor("main", 2, 1f));
            Assert.Empty(claims.Discs("fire 1", 2, 1f));
        }

        [Fact]
        public void ClaimExpiresAndReleases()
        {
            var claims = new DoorLanding.Claims();
            claims.Claim("main", 1, 0f, 0f, R, 0f);
            Assert.Empty(claims.Discs("main", 2, 20.5f));
            claims.Claim("main", 1, 0f, 0f, R, 100f);
            claims.Release(1);
            Assert.Empty(claims.Discs("main", 2, 101f));
        }

        [Fact]
        public void DoorTurnLetsOneThroughAtATime()
        {
            var turn = new DoorTurn();
            Assert.True(turn.MayEnter("main", 10f));
            turn.NoteEnter("main", 10f);
            Assert.False(turn.MayEnter("main", 10.5f));
            Assert.True(turn.MayEnter("main", 11.3f));
            Assert.True(turn.MayEnter("casino", 10.5f));
        }

        [Fact]
        public void ReasonsNameTheDoor()
        {
            Assert.Equal("to door, main entrance", DoorLanding.ToDoor(DoorLanding.Label(0)));
            Assert.Equal("home, from fire exit 1", DoorLanding.Home(DoorLanding.Label(1)));
            Assert.Equal("fire 2", DoorLanding.Key(2));
        }
    }
}
