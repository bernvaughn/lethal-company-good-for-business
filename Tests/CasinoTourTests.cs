using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoTourTests
    {
        private static readonly (float x, float z)[] Games = { (0f, 0f), (5f, 0f), (10f, 0f), (40f, 0f), (80f, 0f) };

        [Fact]
        public void NeverTheLastGame()
        {
            var rng = new Random(1);
            for (int i = 0; i < 200; i++) Assert.NotEqual(1, CasinoTour.Next(Games, 1, (4f, 0f), rng));
        }

        [Fact]
        public void PicksOneOfTheNearestThree()
        {
            var rng = new Random(2);
            for (int i = 0; i < 200; i++) Assert.InRange(CasinoTour.Next(Games, 0, (0f, 0f), rng), 1, 3);
        }

        [Fact]
        public void OneGameIsTheOnlyChoice() => Assert.Equal(0, CasinoTour.Next(new[] { (1f, 1f) }, 0, (0f, 0f), new Random(3)));

        [Fact]
        public void NoGamesGiveMinusOne() => Assert.Equal(-1, CasinoTour.Next(new (float, float)[0], -1, (0f, 0f), new Random(4)));

        [Fact]
        public void DwellIsTwelveToTwentyFiveSeconds()
        {
            Assert.Equal(12f, CasinoTour.Dwell(0));
            Assert.Equal(25f, CasinoTour.Dwell(1));
            Assert.Equal(12f, CasinoTour.Dwell(double.NaN));
        }
    }
}
