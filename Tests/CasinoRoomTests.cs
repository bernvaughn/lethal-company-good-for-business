using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoRoomTests
    {
        // A square-ish room round the game with walls `wall` m away and an opening toward -z (angle 180) of `openDeg` degrees.
        private static List<(float angle, float dist)> Room(float wall, float openDeg)
        {
            var list = new List<(float, float)>();
            for (int i = 0; i < 36; i++)
            {
                float a = i * 10f;
                float off = System.Math.Abs(((a - 180f + 540f) % 360f) - 180f);
                list.Add((a, off <= openDeg / 2f ? float.PositiveInfinity : wall));
            }
            return list;
        }

        [Fact]
        public void DeathRouletteLikeRoomGivesASpotInTheHall()
        {
            var game = (7.3f, 27.1f);
            var shape = CasinoRoom.Read(game, Room(6f, 40f));
            Assert.True(shape.HasOpening);
            Assert.True(CasinoRoom.TooSmall(shape.RoomRadius, 1.4f, 1.1f));
            var spots = CasinoRoom.DoorSpots(shape.Threshold, shape.Out, 1.4f, 1.1f, 1);
            // The owner's marked point is (7.18, 19.13): the walls here are 6 m away, so the threshold is about 21 m on z.
            Assert.Equal(7.3f, spots[0].x, 0);
            Assert.True(spots[0].z < shape.Threshold.z);
            Assert.True(System.Math.Abs(spots[0].z - 19.13f) <= 1.5f + 1.5f);
        }

        [Fact]
        public void BigRoomIsNotTooSmall()
            => Assert.False(CasinoRoom.TooSmall(9f, 6f, 1.1f));

        [Fact]
        public void NarrowOpeningIsTooSmall()
            => Assert.True(CasinoRoom.TooSmall(9f, 1.4f, 1.1f));

        [Fact]
        public void ThreeSpotsKeepTheOpeningFree()
        {
            float body = 1.1f, width = 1.4f;
            var spots = CasinoRoom.DoorSpots((0f, 0f), (0f, -1f), width, body, 3);
            Assert.Equal(3, spots.Count);
            Assert.Equal(0f, spots[0].x, 3);
            for (int i = 1; i < 3; i++)
                Assert.True(System.Math.Abs(spots[i].x) >= width / 2f + body);
            Assert.True(spots[1].x * spots[2].x < 0f);
        }

        [Fact]
        public void NoOpeningWhenWallsAreClosed()
            => Assert.False(CasinoRoom.Read((0f, 0f), Room(6f, -1f)).HasOpening);
    }
}
