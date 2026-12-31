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
        public void AFarMonsterAttackingAPlayerBeatsAFiredTurretButAMenaceDoesNot()
        {
            var turret = T(1, 20, 0);
            turret.FiredRecently = true;
            var player = P((0, 0, "Bo"));
            var attacker = T(2, 400, 0, ThreatKind.Monster);
            attacker.ChasesPlayer = true; attacker.HasVictim = true; attacker.Victim = (390, 0); attacker.VictimName = "Vahn";
            var c = ThreatPick.Choose((0, 0), player, new[] { turret, attacker }, turret, 30f);
            Assert.Equal(2UL, c.Threat.Id);
            Assert.Equal("Vahn", c.PlayerName);
            var menace = T(3, 400, 0, ThreatKind.Monster);
            Assert.Equal(1UL, ThreatPick.Choose((0, 0), player, new[] { turret, menace }, turret, 30f).Threat.Id);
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

        [Fact]
        public void QuietMonsterDoesNotPullAGuardOffARecentlyFiringTurret()
        {
            var guard = T(1, 20, 0); guard.FiredRecently = true;
            var player = P((0, 0, "Bo"));
            var calm = T(3, 2, 0, ThreatKind.Monster);
            var c = ThreatPick.Choose((0, 0), player, new[] { guard, calm }, guard, 30f);
            Assert.Equal(1UL, c.Threat.Id);
            var chasing = calm; chasing.ChasesPlayer = true;
            Assert.Equal(3UL, ThreatPick.Choose((0, 0), player, new[] { guard, chasing }, guard, 30f).Threat.Id);
            var worker = calm; worker.NearWorker = true;
            Assert.Equal(3UL, ThreatPick.Choose((0, 0), player, new[] { guard, worker }, guard, 30f).Threat.Id);
        }

        [Fact]
        public void TakenTurretIsSkipped()
        {
            var a = T(1, 5, 0); a.Taken = true;
            Assert.Equal(2UL, ThreatPick.Choose((0, 0), P((0, 0, "Bo")), new[] { a, T(2, 30, 0) }, null, 0f).Threat.Id);
        }

        [Fact]
        public void ShotTurretGoesToItsRescuerWhenNoPlayerIsNear()
        {
            var shot = T(1, 100, 0); shot.ShotSlime = true; shot.Rescuer = true;
            var near = T(2, 80, 0);
            var players = P((0, 0, "Bo"));
            var c = ThreatPick.Choose((0, 0), players, new[] { near, shot }, null, 0f);
            Assert.Equal(1UL, c.Threat.Id);
            Assert.Equal("a slime is being shot", c.Reason);
            Assert.Equal(1UL, ThreatPick.Choose((0, 0), P(), new[] { near, shot }, null, 0f).Threat.Id);
            // A player within the turret's reach: the usual rule.
            var near2 = T(2, 85, 0);
            Assert.Equal(2UL, ThreatPick.Choose((0, 0), P((90, 0, "Bo")), new[] { near2, shot }, null, 0f).Threat.Id);
            var chaser = T(3, 40, 0, ThreatKind.Monster); chaser.ChasesPlayer = true;
            Assert.Equal(3UL, ThreatPick.Choose((0, 0), players, new[] { near, shot, chaser }, null, 0f).Threat.Id);
        }
    
        [Fact]
        public void AProtectingTurretIsKeptAgainstANearerMonsterAndTurret()
        {
            var cur = T(1, 20, 0); cur.Held = true; cur.Protects = true;
            var other = T(2, 3, 0);
            var monster = T(3, 2, 0, ThreatKind.Monster);
            var player = P((0, 0, "Bo"));
            var c = ThreatPick.Choose((0, 0), player, new[] { cur, other, monster }, cur, 60f);
            Assert.Equal(1UL, c.Threat.Id);
        }

        [Fact]
        public void AMonsterWithAVictimStillBeatsAProtectingTurret()
        {
            var cur = T(1, 20, 0); cur.Held = true; cur.Protects = true;
            var attacker = T(2, 400, 0, ThreatKind.Monster);
            attacker.ChasesPlayer = true; attacker.HasVictim = true; attacker.Victim = (390, 0); attacker.VictimName = "Vahn";
            Assert.Equal(2UL, ThreatPick.Choose((0, 0), P((0, 0, "Bo")), new[] { cur, attacker }, cur, 60f).Threat.Id);
        }
    }
}
