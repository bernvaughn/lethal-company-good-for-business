using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CasinoTourTests
    {
        [Fact]
        public void TheOnlyFreeGameWinsEvenWhenItWasLast()
        {
            var round = new CasinoTourRound();
            var held = Games.Skip(1).ToHashSet();
            Assert.Equal(0, round.Choose(Games, 0, (1f, 0f), 0f, new Random(1), out var line, held));
            Assert.Contains("skipped 4 claimed", line);
        }

        [Fact]
        public void AllClaimedMayShareButNeverRetryFailedGames()
        {
            var round = new CasinoTourRound();
            round.Fail(Games[0], TourEnd.Stalled);
            var held = Games.Skip(1).ToHashSet();
            Assert.InRange(round.Choose(Games, -1, (0f, 0f), 0f, new Random(1), out _, held), 1, 4);
        }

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

        private static (int choices, int rests, int retries, float firstRestEnd) RunRound(CasinoTourRound r, Random rng, float seconds, Action<float>? each = null)
        {
            int choices = 0, rests = 0, retries = 0;
            float restStart = -1, restEnd = -1;
            int last = -1;
            (float, float) at = (0f, 0f);
            for (float t = 0; t < seconds; t += 0.2f)
            {
                each?.Invoke(t);
                int i = r.Choose(Games, last, at, t, rng, out var line);
                if (r.TakeRetry()) { retries++; if (restEnd < 0) restEnd = t; }
                if (line != null && line.Contains("resting")) { rests++; if (restStart < 0) restStart = t; }
                else if (line != null) { choices++; last = i; r.Fail(Games[i], TourEnd.NoFreeSpot); }
            }
            return (choices, rests, retries, restEnd - restStart);
        }

        [Fact]
        public void NoReachableGameDoesNotSpin()
        {
            var r = new CasinoTourRound();
            var res = RunRound(r, new Random(5), 19f);
            Assert.Equal(5, res.choices);
            Assert.Equal(1, res.rests);
            Assert.Equal(0, res.retries);
        }

        [Fact]
        public void RetryComesAfterTwentyToThirtySeconds()
        {
            var r = new CasinoTourRound();
            var res = RunRound(r, new Random(6), 80f);
            Assert.True(res.retries >= 1);
            Assert.InRange(res.firstRestEnd, 19.9f, 30.3f);
        }

        [Fact]
        public void RestLinesNameTheRestOnce()
        {
            var r = new CasinoTourRound();
            for (int i = 0; i < Games.Length; i++) r.Fail(Games[i], TourEnd.Stalled);
            Assert.Equal(-1, r.Choose(Games, -1, (1f, 2f), 0f, new Random(1), out var line));
            Assert.Contains("no game reachable", line);
            Assert.Contains("5 tried", line);
            Assert.Equal(-1, r.Choose(Games, -1, (1f, 2f), 1f, new Random(1), out var again));
            Assert.Null(again);
        }

        [Fact]
        public void PlayerStartedEndsTheRest()
        {
            var r = new CasinoTourRound();
            foreach (var g in Games) r.Fail(g, TourEnd.NoFreeSpot);
            r.Choose(Games, -1, (0f, 0f), 0f, new Random(1), out _);
            Assert.True(r.Resting);
            r.PlayerStarted();
            Assert.False(r.Resting);
            Assert.True(r.Choose(Games, -1, (0f, 0f), 1f, new Random(1), out var line) >= 0);
            Assert.Contains("player took over", line);
        }

        [Fact]
        public void FailedGameIsNotChosenAgainAndReachedClears()
        {
            var r = new CasinoTourRound();
            r.Fail(Games[1], TourEnd.Stalled);
            var rng = new Random(7);
            for (int i = 0; i < 100; i++) Assert.NotEqual(1, r.Choose(Games, 0, (0f, 0f), 0f, rng, out _));
            r.Reached();
            Assert.False(r.Failed(Games[1]));
        }

        [Fact]
        public void ChoiceLineNamesWhyTheLastGameEnded()
        {
            var r = new CasinoTourRound();
            r.DwellOver();
            r.Choose(Games, 0, (0f, 0f), 0f, new Random(1), out var line);
            Assert.Contains("last ended: dwell over", line);
        }

        [Fact]
        public void RestIsTwentyToThirtySeconds()
        {
            Assert.Equal(20f, CasinoTour.Rest(0));
            Assert.Equal(30f, CasinoTour.Rest(1));
        }
    }
}
