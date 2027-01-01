using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DistractMenaceTests
    {
        private static HawkFacts H(float x, float z, int focus = -1) => new HawkFacts { Pos = (x, z), FocusedPlayer = focus };
        private static readonly (float x, float z)[] Player = { (0f, 0f) };

        [Fact]
        public void SingleCalmHawkNearAPlayerIsNotAMenace()
            => Assert.False(DistractMenace.HawkMenaces(0, new[] { H(10, 0) }, Player, out _, out int size) || size != 1);

        [Fact]
        public void PairNearAPlayerMenaces()
        {
            var hawks = new[] { H(10, 0), H(18, 0) };
            Assert.True(DistractMenace.HawkMenaces(0, hawks, Player, out int victim, out int size));
            Assert.Equal(0, victim);
            Assert.Equal(2, size);
        }

        [Fact]
        public void FocusedSingleWithinRangeMenacesButNotBeyond()
        {
            Assert.True(DistractMenace.HawkMenaces(0, new[] { H(12, 0, 0) }, Player, out int v, out _));
            Assert.Equal(0, v);
            Assert.False(DistractMenace.HawkMenaces(0, new[] { H(20, 0, 0) }, Player, out _, out _));
        }

        [Fact]
        public void PairFarFromEveryPlayerIsNotAMenace()
            => Assert.False(DistractMenace.HawkMenaces(0, new[] { H(200, 0), H(205, 0) }, Player, out _, out _));

        [Fact]
        public void GroupsChain()
        {
            var g = DistractMenace.Groups(new (float, float)[] { (0, 0), (14, 0), (28, 0), (100, 0) }, 15f);
            Assert.Equal(g[0], g[1]);
            Assert.Equal(g[1], g[2]);
            Assert.NotEqual(g[0], g[3]);
        }

        [Fact]
        public void FoxMenacesOnlyAStaredAtPlayerWithinRange()
        {
            Assert.True(DistractMenace.FoxMenaces((0, 0), (10, 0)));
            Assert.False(DistractMenace.FoxMenaces((0, 0), (20, 0)));
            Assert.False(DistractMenace.FoxMenaces((0, 0), null));
        }
    }

    public class FarThreatPickTests
    {
        private static readonly ISet<string> NoNever = SlimeCombat.ParseNames("");
        private static readonly (float x, float z)[] Crew = { (0f, 0f) };
        private static DistractMonster Far(float x, bool chasing = false, bool menaces = false, int group = 0)
            => new DistractMonster { Name = "Baboon hawk", Alive = true, Outside = true, Pos = (x, 0f), Speed = 3f, Chasing = chasing, Menaces = menaces, Group = group };
        private static int Pick(DistractMonster[] ms, float reach, ISet<int>? led = null, DistractPeer[]? peers = null, List<(int, DistractSkip)>? skips = null, (float x, float z)[]? crew = null)
            => DistractRoute.PickTarget(ms, crew ?? Crew, null, (1000f, 0f), 0f, true, 40f, NoNever, skips, reach, led, peers);

        [Fact]
        public void MenacingMonsterWithinReachIsPickedAndBeyondIsTooFar()
        {
            Assert.Equal(0, Pick(new[] { Far(700f, menaces: true) }, 500f));
            var skips = new List<(int, DistractSkip)>();
            Assert.Equal(-1, Pick(new[] { Far(500f, menaces: true) }, 400f, skips: skips));
            Assert.Equal(DistractSkip.TooFar, skips[0].Item2);
        }

        [Fact]
        public void CalmMonsterFarAwayIsTooFar()
            => Assert.Equal(-1, Pick(new[] { Far(700f) }, 500f));

        [Fact]
        public void ChaseBeatsMenaceBeatsNothing()
            => Assert.Equal(1, Pick(new[] { Far(700f, menaces: true), Far(750f, chasing: true) }, 500f, crew: new[] { (740f, 0f) }));

        [Fact]
        public void LedGroupIsSkipped()
        {
            var skips = new List<(int, DistractSkip)>();
            Assert.Equal(-1, Pick(new[] { Far(700f, menaces: true, group: 3) }, 500f, led: new HashSet<int> { 3 }, skips: skips));
            Assert.Equal(DistractSkip.Led, skips[0].Item2);
        }

        [Fact]
        public void NearerFreeSlimeTakesTheFarThreat()
        {
            var skips = new List<(int, DistractSkip)>();
            var peer = new DistractPeer { Pos = (800f, 0f), Reach = 500f };
            Assert.Equal(-1, Pick(new[] { Far(700f, menaces: true) }, 500f, peers: new[] { peer }, skips: skips));
            Assert.Equal(DistractSkip.OtherSlime, skips[0].Item2);
            Assert.Equal(0, Pick(new[] { Far(700f, menaces: true) }, 500f, peers: new[] { new DistractPeer { Pos = (1000f, 0f), Reach = 500f } }));
            Assert.Equal(0, Pick(new[] { Far(700f, menaces: true) }, 500f, peers: new[] { new DistractPeer { Pos = (800f, 0f), Reach = 500f, Leading = true } }));
        }

        [Fact]
        public void SlimeGuardingAFiredTurretIsFreeForAChaseButNotAMenace()
        {
            var peer = new[] { new DistractPeer { Pos = (800f, 0f), Reach = 500f, GuardingFired = true } };
            Assert.Equal(0, Pick(new[] { Far(700f, menaces: true) }, 500f, peers: peer));
            Assert.Equal(-1, Pick(new[] { Far(700f, chasing: true) }, 500f, peers: peer, crew: new[] { (690f, 0f) }));
        }
    }
}
