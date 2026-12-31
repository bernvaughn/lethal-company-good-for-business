using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PlayerInsideTripTests
    {
        private static PlayerTripDoor Door(int id, float? walk, float straight, float? inside) =>
            new PlayerTripDoor { Id = id, OutsideWalk = walk, OutsideStraight = straight, InsideRoute = inside };

        private static TripCandidate Slime(float leg, bool doorSize = true, bool free = true, bool alive = true, bool gaveUp = false, int door = 0) =>
            new TripCandidate { DoorSize = doorSize, Free = free, Alive = alive, GaveUp = gaveUp, Leg = leg, Door = door };

        // ---- door choice ----

        [Fact]
        public void Door_NearestByInsideRouteWinsOverStraightLine()
        {
            var doors = new[] { Door(0, 50f, 40f, 200f), Door(1, 120f, 100f, 30f) };
            Assert.Equal(1, PlayerInsideTrip.PickDoor(doors, 350f, 80f));
        }

        [Fact]
        public void Door_FireExitWinsWhenNearerByRoute()
        {
            var doors = new[] { Door(0, 10f, 10f, 90f), Door(2, 60f, 55f, 20f) };
            Assert.Equal(2, PlayerInsideTrip.PickDoor(doors, 350f, 80f));
        }

        [Fact]
        public void Door_OutOfReachIsSkipped()
        {
            var doors = new[] { Door(0, null, 200f, 10f), Door(1, 50f, 50f, 80f) };
            Assert.Equal(1, PlayerInsideTrip.PickDoor(doors, 150f, 80f));
        }

        [Fact]
        public void Door_PastJumpLimitButInWalkRange_IsChosenForAStagedJump()
        {
            var doors = new[] { Door(0, 200f, 190f, 10f) };
            Assert.Equal(0, PlayerInsideTrip.PickDoor(doors, 350f, 80f));
        }

        [Fact]
        public void Door_NoInsideRoute_IsNoDoor()
        {
            var doors = new[] { Door(0, 10f, 10f, null) };
            Assert.Equal(-1, PlayerInsideTrip.PickDoor(doors, 350f, 80f));
        }

        [Fact]
        public void Door_ExcludeSkipsTriedDoors()
        {
            var doors = new[] { Door(0, 10f, 10f, 5f), Door(1, 20f, 20f, 50f) };
            Assert.Equal(1, PlayerInsideTrip.PickDoor(doors, 350f, 80f, new HashSet<int> { 0 }));
            Assert.Equal(-1, PlayerInsideTrip.PickDoor(doors, 350f, 80f, new HashSet<int> { 0, 1 }));
        }

        [Fact]
        public void Door_EqualInsideRoute_ShorterOutsideLegWins()
        {
            var doors = new[] { Door(0, 90f, 80f, 30f), Door(1, 40f, 40f, 30f) };
            Assert.Equal(1, PlayerInsideTrip.PickDoor(doors, 350f, 80f));
        }

        // ---- who goes ----

        [Fact]
        public void Slime_NearestFreeDoorSizeWins() =>
            Assert.Equal(1, PlayerInsideTrip.PickSlime(new[] { Slime(90f), Slime(20f), Slime(50f) }));

        [Fact]
        public void Slime_TooBigNeverGoes() =>
            Assert.Equal(-1, PlayerInsideTrip.PickSlime(new[] { Slime(5f, doorSize: false) }));

        [Fact]
        public void Slime_BusyDeadOrGaveUpIsSkipped()
        {
            var list = new[] { Slime(1f, free: false), Slime(2f, alive: false), Slime(3f, gaveUp: true), Slime(40f) };
            Assert.Equal(3, PlayerInsideTrip.PickSlime(list));
        }

        [Fact]
        public void Slime_NoDoorForIt_Skipped() =>
            Assert.Equal(-1, PlayerInsideTrip.PickSlime(new[] { Slime(5f, door: -1) }));

        private static TripPlayer Player(int health, bool claimed = false, float straight = 10f) =>
            new TripPlayer { Health = health, Claimed = claimed, Straight = straight };

        [Fact]
        public void Assign_ClaimedPlayerGetsNoSecondSlime()
        {
            var r = PlayerInsideTrip.Assign(new[] { Player(20, claimed: true) }, 2, 50, (p, s) => Slime(10f * (s + 1)));
            Assert.Empty(r);
        }

        [Fact]
        public void Assign_32Players_EachHurtPlayerGetsOneSlime()
        {
            var players = new List<TripPlayer>();
            for (int i = 0; i < 32; i++) players.Add(Player(i < 6 ? 10 + i : 100, straight: 5f + i));
            var r = PlayerInsideTrip.Assign(players, 4, 50, (p, s) => Slime(10f + s));
            Assert.Equal(4, r.Count);
            Assert.Equal(4, new HashSet<int>(r.ConvertAll(x => x.slime)).Count);
            Assert.Equal(4, new HashSet<int>(r.ConvertAll(x => x.player)).Count);
            Assert.All(r, x => Assert.InRange(x.player, 0, 5));
        }

        [Fact]
        public void Assign_HealthyPlayerGetsNobody()
        {
            var r = PlayerInsideTrip.Assign(new[] { Player(50) }, 1, 50, (p, s) => Slime(10f));
            Assert.Empty(r);
        }

        [Fact]
        public void Assign_SecondHurtPlayerGetsSecondSlime()
        {
            var r = PlayerInsideTrip.Assign(new[] { Player(30), Player(10) }, 2, 50, (p, s) => Slime(s == 0 ? 5f : 50f, door: s));
            Assert.Equal(2, r.Count);
            Assert.Equal((1, 0, 0), r[0]);   // the most hurt gets the nearest slime
            Assert.Equal((0, 1, 1), r[1]);
        }

        [Fact]
        public void Assign_OneHurtPlayer_OneSlime()
        {
            var r = PlayerInsideTrip.Assign(new[] { Player(10) }, 3, 50, (p, s) => Slime(10f + s));
            Assert.Single(r);
            Assert.Equal(0, r[0].slime);
        }

        [Fact]
        public void Assign_SlimeThatGaveUpOnThePlayerIsSkipped_OtherGoes()
        {
            var r = PlayerInsideTrip.Assign(new[] { Player(10) }, 2, 50, (p, s) => Slime(s == 0 ? 5f : 80f, gaveUp: s == 0));
            Assert.Equal(1, r[0].slime);
        }

        [Fact]
        public void Assign_TooBigOnly_NoTrip()
        {
            var r = PlayerInsideTrip.Assign(new[] { Player(10) }, 1, 50, (p, s) => Slime(5f, doorSize: false));
            Assert.Empty(r);
        }

        [Fact]
        public void PickPlayer_MostHurtThenNearest()
        {
            var list = new[] { Player(30, straight: 5f), Player(10, straight: 90f), Player(10, straight: 40f) };
            Assert.Equal(2, PlayerInsideTrip.PickPlayer(list, 50));
        }

        // ---- decide ----

        private static TripInput Base() => new TripInput
        {
            SettingOn = true, PlayerAlive = true, PlayerInside = true, NeedsHelp = true, StaySeconds = 30f, TripLimitSeconds = 240f,
        };

        [Fact] public void Outside_GoesToDoor() => Assert.Equal((TripStep.ToDoor, TripStop.None), PlayerInsideTrip.Decide(Base()));

        [Fact]
        public void AtDoor_Enters()
        {
            var i = Base(); i.AtDoor = true;
            Assert.Equal(TripStep.Enter, PlayerInsideTrip.Decide(i).step);
        }

        [Fact]
        public void Inside_WalksToPlayer_ThenWaitsThenDone()
        {
            var i = Base(); i.SlimeInside = true;
            Assert.Equal(TripStep.ToPlayer, PlayerInsideTrip.Decide(i).step);
            i.AtPlayer = true; i.SecondsAtPlayer = 5f;
            Assert.Equal(TripStep.AtPlayer, PlayerInsideTrip.Decide(i).step);
            i.SecondsAtPlayer = 30f;
            Assert.Equal((TripStep.Stop, TripStop.JobDone), PlayerInsideTrip.Decide(i));
        }

        [Fact] public void Stop_SettingOff() { var i = Base(); i.SettingOn = false; Assert.Equal(TripStop.SettingOff, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_Recall() { var i = Base(); i.Recall = true; Assert.Equal(TripStop.Recall, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_PlayerDead() { var i = Base(); i.PlayerAlive = false; Assert.Equal(TripStop.PlayerDead, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_PlayerOut() { var i = Base(); i.PlayerInside = false; Assert.Equal(TripStop.PlayerOut, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_PlayerFine() { var i = Base(); i.NeedsHelp = false; Assert.Equal(TripStop.PlayerFine, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_TooSmall_IsJobDone() { var i = Base(); i.TooSmall = true; Assert.Equal(TripStop.JobDone, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_TripTime() { var i = Base(); i.TripSeconds = 240f; Assert.Equal(TripStop.TripTime, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_NoDoorLeft_Outside() { var i = Base(); i.NoDoorLeft = true; Assert.Equal(TripStop.NoDoor, PlayerInsideTrip.Decide(i).stop); }
        [Fact] public void Stop_NoRoute_Inside() { var i = Base(); i.SlimeInside = true; i.NoRouteInside = true; Assert.Equal(TripStop.NoRoute, PlayerInsideTrip.Decide(i).stop); }

        [Fact]
        public void NoDoorLeft_DoesNotStopASlimeAlreadyInside()
        {
            var i = Base(); i.SlimeInside = true; i.NoDoorLeft = true;
            Assert.Equal(TripStep.ToPlayer, PlayerInsideTrip.Decide(i).step);
        }

        [Fact]
        public void Order_SettingBeatsPlayerGoneBeatsFine()
        {
            var i = Base(); i.SettingOn = false; i.PlayerAlive = false; i.PlayerInside = false; i.NeedsHelp = false;
            Assert.Equal(TripStop.SettingOff, PlayerInsideTrip.Decide(i).stop);
            i.SettingOn = true;
            Assert.Equal(TripStop.PlayerDead, PlayerInsideTrip.Decide(i).stop);
            i.PlayerAlive = true;
            Assert.Equal(TripStop.PlayerOut, PlayerInsideTrip.Decide(i).stop);
            i.PlayerInside = true;
            Assert.Equal(TripStop.PlayerFine, PlayerInsideTrip.Decide(i).stop);
        }

        [Fact]
        public void GiveUp_IsNotJobDone()
        {
            Assert.True(PlayerInsideTrip.IsGiveUp(TripStop.NoRoute));
            Assert.True(PlayerInsideTrip.IsGiveUp(TripStop.PlayerOut));
            Assert.False(PlayerInsideTrip.IsGiveUp(TripStop.PlayerFine));
            Assert.False(PlayerInsideTrip.IsGiveUp(TripStop.JobDone));
        }

        // ---- too-big wait ----

        private static TooBigWaitInput Wait() => new TooBigWaitInput
        {
            SettingOn = true, PlayerAlive = true, PlayerInside = true, NeedsHelp = true, DoorInReach = true,
        };

        [Fact] public void TooBig_GoesToTheDoorThenWaits()
        {
            var i = Wait();
            Assert.Equal(WaitStep.Go, PlayerInsideTrip.DoorWait(i).step);
            i.AtDoor = true;
            Assert.Equal(WaitStep.Wait, PlayerInsideTrip.DoorWait(i).step);
        }

        [Fact] public void TooBig_StopsWhenPlayerFine() { var i = Wait(); i.NeedsHelp = false; Assert.Equal((WaitStep.Stop, TripStop.PlayerFine), PlayerInsideTrip.DoorWait(i)); }
        [Fact] public void TooBig_StopsWhenPlayerDead() { var i = Wait(); i.PlayerAlive = false; Assert.Equal((WaitStep.Stop, TripStop.PlayerDead), PlayerInsideTrip.DoorWait(i)); }
        [Fact] public void TooBig_StopsWhenPlayerOut() { var i = Wait(); i.PlayerInside = false; Assert.Equal((WaitStep.Stop, TripStop.PlayerOut), PlayerInsideTrip.DoorWait(i)); }
        [Fact] public void TooBig_StopsWithNoDoorInReach() { var i = Wait(); i.DoorInReach = false; Assert.Equal((WaitStep.Stop, TripStop.NoDoor), PlayerInsideTrip.DoorWait(i)); }
        [Fact] public void TooBig_StopsWhenSettingOff() { var i = Wait(); i.SettingOn = false; Assert.Equal((WaitStep.Stop, TripStop.SettingOff), PlayerInsideTrip.DoorWait(i)); }

        // ---- log lines ----

        [Fact]
        public void SetsOffLine_HoldsPlayerHealthDistancesAndDoor()
        {
            string l = PlayerInsideTrip.SetsOffLine("Medic", "Ann", 23, 120f, "fire exit", 90f, 35f);
            Assert.Contains("Ann", l);
            Assert.Contains("23 health", l);
            Assert.Contains("120 m", l);
            Assert.Contains("fire exit", l);
            Assert.Contains("90 m", l);
            Assert.Contains("35 m", l);
        }

        [Fact]
        public void StopLine_NamesTheReason()
        {
            Assert.Contains("gave up", PlayerInsideTrip.StopLine("Medic", "Ann", TripStop.NoRoute));
            Assert.Contains("no route", PlayerInsideTrip.StopLine("Medic", "Ann", TripStop.NoRoute));
            Assert.DoesNotContain("gave up", PlayerInsideTrip.StopLine("Medic", "Ann", TripStop.PlayerFine));
        }

        [Fact] public void HealedLine_HoldsAmount() => Assert.Contains("by 3", PlayerInsideTrip.HealedLine("Ann", 3, 20, 23));
        [Fact] public void WaitLine_HoldsDoor() => Assert.Contains("main entrance", PlayerInsideTrip.WaitsAtDoorLine("Medic", "Ann", "main entrance"));
    }
}
