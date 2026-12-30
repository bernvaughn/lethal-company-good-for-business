using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ThreatPickTests
    {
        private static DistractThreat T(ulong id, float x, float z, ThreatKind k = ThreatKind.Turret) => new DistractThreat { Id = id, Kind = k, Name = k.ToString(), Pos = (x, z) };
        private static List<((float x, float z) pos, string name)> P(params (float, float, string)[] ps)
        {
            var l = new List<((float, float), string)>();
            foreach (var p in ps) l.Add(((p.Item1, p.Item2), p.Item3));
            return l;
        }

        [Fact]
        public void MovingPlayersDoNotPullAGuardOffAHeldTurretButAMonsterCan()
        {
            var guard = T(1, 20, 0);
            guard.Held = true;
            var player = P((0, 0, "Bo"));
            Assert.Equal(1UL, ThreatPick.Choose((0, 0), player, new[] { guard, T(2, 5, 0) }, guard, 30f).Threat.Id);
            var monster = T(3, 2, 0, ThreatKind.Monster);
            Assert.Equal(3UL, ThreatPick.Choose((0, 0), player, new[] { guard, monster }, guard, 30f).Threat.Id);
        }

        [Fact]
        public void WithoutPlayersKeepsGuardOrHelpsNearestWaitingJob()
        {
            var first = T(1, 20, 0);
            var second = T(2, 5, 0);
            first.Wanted = second.Wanted = true;
            var threats = new[] { first, second, T(3, 1, 0) };
            Assert.Equal(1UL, ThreatPick.Choose((0, 0), P(), threats, first, 30f).Threat.Id);
            Assert.Equal(2UL, ThreatPick.Choose((0, 0), P(), threats, null, 30f).Threat.Id);
            Assert.Equal(3UL, ThreatPick.Choose((0, 0), P((0, 0, "Bo")), threats, null, 30f).Threat.Id);
        }

        [Fact]
        public void PicksThreatClosestToClosestPlayer()
        {
            var players = P((0, 0, "near"), (100, 0, "far"));
            var threats = new List<DistractThreat> { T(1, 10, 0), T(2, 90, 0), T(3, 30, 0, ThreatKind.Monster) };
            var c = ThreatPick.Choose((5, 0), players, threats, null, 0f);
            Assert.True(c.Found);
            Assert.Equal("near", c.PlayerName);
            Assert.Equal(1UL, c.Threat.Id);
        }

        [Fact]
        public void ClosestPlayerIsMeasuredFromSlime_NotThreatNearestToSlime()
        {
            var players = P((0, 0, "a"), (50, 0, "b"));
            var threats = new List<DistractThreat> { T(1, 55, 0), T(2, -20, 0) };
            var c = ThreatPick.Choose((48, 0), players, threats, null, 0f);
            Assert.Equal("b", c.PlayerName);
            Assert.Equal(1UL, c.Threat.Id);
        }

        [Fact] public void MonsterWinsWhenNearer() => Assert.Equal(ThreatKind.Monster, ThreatPick.Choose((0, 0), P((0, 0, "a")), new List<DistractThreat> { T(1, 20, 0), T(2, 8, 0, ThreatKind.Monster) }, null, 0f).Threat.Kind);
        [Fact] public void NoPlayer_NothingFound() => Assert.False(ThreatPick.Choose((0, 0), P(), new List<DistractThreat> { T(1, 1, 0) }, null, 0f).Found);
        [Fact] public void NoThreat_NothingFound() => Assert.False(ThreatPick.Choose((0, 0), P((0, 0, "a")), new List<DistractThreat>(), null, 0f).Found);

        [Fact]
        public void Stickiness_KeepsCurrentWithinSeconds()
        {
            var threats = new List<DistractThreat> { T(1, 20, 0), T(2, 5, 0) };
            var c = ThreatPick.Choose((0, 0), P((0, 0, "a")), threats, T(1, 20, 0), 2f);
            Assert.Equal(1UL, c.Threat.Id);
        }

        [Fact]
        public void Stickiness_KeepsCurrentWhenNewIsNotMuchNearer()
        {
            var threats = new List<DistractThreat> { T(1, 20, 0), T(2, 17, 0) };
            var c = ThreatPick.Choose((0, 0), P((0, 0, "a")), threats, T(1, 20, 0), 30f);
            Assert.Equal(1UL, c.Threat.Id);
        }

        [Fact]
        public void Stickiness_SwitchesWhenMuchNearerAndOldEnough()
        {
            var threats = new List<DistractThreat> { T(1, 20, 0), T(2, 5, 0) };
            var c = ThreatPick.Choose((0, 0), P((0, 0, "a")), threats, T(1, 20, 0), 5f);
            Assert.Equal(2UL, c.Threat.Id);
        }

        [Fact]
        public void CurrentGone_PicksNew()
        {
            var threats = new List<DistractThreat> { T(2, 5, 0) };
            Assert.Equal(2UL, ThreatPick.Choose((0, 0), P((0, 0, "a")), threats, T(1, 20, 0), 1f).Threat.Id);
        }

        [Fact] public void Line_NamesPlayerAndTurret() => Assert.Equal("Distraction Slime target: player Bo, Turret #3, 4 m from them (nearest threat).", ThreatPick.Line(ThreatPick.Choose((0, 0), P((0, 0, "Bo")), new List<DistractThreat> { T(3, 4, 0) }, null, 0f)));
    }
}
