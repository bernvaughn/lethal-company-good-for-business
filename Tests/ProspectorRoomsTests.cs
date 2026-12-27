using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ProspectorRoomsTests
    {
        private static RoomInfo R(float x, int scrap) => new RoomInfo(x, 0, 0, scrap);

        [Fact]
        public void StartRoomWithScrapWins()
            => Assert.Equal(0, ProspectorRooms.Pick(new[] { R(0, 1), R(5, 3) }, new[] { new RoomLink(0, 1, 5) }, 0));

        [Fact]
        public void NearestByWalkingBeatsNearestByStraightLine()
        {
            // Room 1 is 2 m away in a straight line but 100 m of corridor. Room 2 is 30 m by road.
            var rooms = new[] { R(0, 0), R(2, 1), R(30, 1) };
            var links = new[] { new RoomLink(0, 1, 100), new RoomLink(0, 2, 30) };
            Assert.Equal(2, ProspectorRooms.Pick(rooms, links, 0, out var d));
            Assert.Equal(30f, d);
        }

        [Fact]
        public void EmptiedRoomMakesItPickTheNext()
        {
            var links = new[] { new RoomLink(0, 1, 10), new RoomLink(1, 2, 10) };
            Assert.Equal(1, ProspectorRooms.Pick(new[] { R(0, 0), R(1, 2), R(2, 2) }, links, 0));
            Assert.Equal(2, ProspectorRooms.Pick(new[] { R(0, 0), R(1, 0), R(2, 2) }, links, 0));
        }

        [Fact]
        public void BlockedLinkHidesRoomsBehindIt()
        {
            var rooms = new[] { R(0, 0), R(1, 5), R(2, 1) };
            var links = new[] { new RoomLink(0, 1, 5, true), new RoomLink(0, 2, 80) };
            Assert.Equal(2, ProspectorRooms.Pick(rooms, links, 0));
            links[1].Blocked = true;
            Assert.Equal(-1, ProspectorRooms.Pick(rooms, links, 0));
        }

        [Fact]
        public void LinkCanBeWalkedBothWays()
            => Assert.Equal(0, ProspectorRooms.Pick(new[] { R(0, 1), R(1, 0) }, new[] { new RoomLink(0, 1, 3) }, 1));

        [Fact]
        public void NothingLeftGivesMinusOne()
            => Assert.Equal(-1, ProspectorRooms.Pick(new[] { R(0, 0), R(1, 0) }, new[] { new RoomLink(0, 1, 3) }, 0));

        [Fact]
        public void BadStartGivesMinusOne()
        {
            var rooms = new[] { R(0, 1) };
            Assert.Equal(-1, ProspectorRooms.Pick(rooms, new RoomLink[0], -1));
            Assert.Equal(-1, ProspectorRooms.Pick(rooms, new RoomLink[0], 1));
        }

        [Fact]
        public void TiesGoToTheLowerIndex()
            => Assert.Equal(1, ProspectorRooms.Pick(new[] { R(0, 0), R(1, 1), R(2, 1) }, new[] { new RoomLink(0, 1, 5), new RoomLink(0, 2, 5) }, 0));

        [Fact]
        public void LinkWeightIsTwoLegs()
            => Assert.Equal(10f, ProspectorRooms.LinkWeight((0, 0, 0), (3, 0, 4), (6, 0, 8)), 3);

        [Theory]
        [InlineData(true, false, false, false, false, true)]
        [InlineData(false, false, false, false, false, false)]
        [InlineData(true, true, false, false, false, false)]
        [InlineData(true, false, true, false, false, false)]
        [InlineData(true, false, false, true, false, false)]
        [InlineData(true, false, false, false, true, false)]
        public void IsUntouched(bool scrap, bool been, bool held, bool off, bool ship, bool want)
            => Assert.Equal(want, ProspectorRooms.IsUntouched(scrap, been, held, off, ship));

        private static ProspectorInput Base() => new ProspectorInput
        {
            IsProspector = true,
            DistanceToGoal = 50f,
            DistanceToExit = 50f,
            Trip = new LanternInput { GoesInside = true, SlimesWander = true, ShipLanded = true, DoorOpen = true, DoorsFound = true, DistanceToDoor = 30f, NearestMonsterDistance = 100f, TurnBackDistance = 10f },
        };
        private static ProspectorInput Inside() { var i = Base(); i.Trip.InFacility = true; return i; }

        [Fact] public void Outside_GoesToDoor() => Assert.Equal(ProspectorAction.GoToDoor, ProspectorRoute.Decide(Base()));
        [Fact] public void AtDoor_Enters() { var i = Base(); i.Trip.DistanceToDoor = 1f; Assert.Equal(ProspectorAction.Enter, ProspectorRoute.Decide(i)); }
        [Fact] public void DoneToday_StaysOut() { var i = Base(); i.DoneToday = true; Assert.Equal(ProspectorAction.None, ProspectorRoute.Decide(i)); }
        [Fact] public void NotProspector_Nothing() { var i = Base(); i.IsProspector = false; Assert.Equal(ProspectorAction.None, ProspectorRoute.Decide(i)); }
        [Fact] public void Monster_HoldsBackInside() { var i = Inside(); i.Trip.NearestMonsterDistance = 3f; Assert.Equal(ProspectorAction.HoldBack, ProspectorRoute.Decide(i)); }
        [Fact] public void Monster_GaveUp_FleesInside() { var i = Inside(); i.Trip.NearestMonsterDistance = 3f; i.Trip.GaveUp = true; Assert.Equal(ProspectorAction.FleeInside, ProspectorRoute.Decide(i)); }
        [Fact] public void Monster_OnTheWayOut_NotDelayed() { var i = Inside(); i.NothingLeft = true; i.LeavingNow = true; i.Trip.NearestMonsterDistance = 3f; Assert.Equal(ProspectorAction.GoToExit, ProspectorRoute.Decide(i)); }
        [Fact] public void Monster_OutsideHoldsBack() { var i = Base(); i.Trip.NearestMonsterDistance = 3f; Assert.Equal(ProspectorAction.HoldBack, ProspectorRoute.Decide(i)); i.Trip.GaveUp = true; Assert.Equal(ProspectorAction.None, ProspectorRoute.Decide(i)); }
        [Fact] public void Inside_NoTarget_PicksRoom() => Assert.Equal(ProspectorAction.GoToRoom, ProspectorRoute.Decide(Inside()));
        [Fact] public void Inside_Walking() { var i = Inside(); i.HasTarget = true; Assert.Equal(ProspectorAction.GoToRoom, ProspectorRoute.Decide(i)); }
        [Fact] public void Inside_Arrived_Waits() { var i = Inside(); i.HasTarget = true; i.DistanceToGoal = 1f; Assert.Equal(ProspectorAction.Wait, ProspectorRoute.Decide(i)); }
        [Fact] public void Inside_Stuck_Unwatched_Jumps() { var i = Inside(); i.HasTarget = true; i.SecondsInLeg = 241f; Assert.Equal(ProspectorAction.TeleportToGoal, ProspectorRoute.Decide(i)); }
        [Fact] public void Inside_Stuck_Watched_Keeps() { var i = Inside(); i.HasTarget = true; i.SecondsInLeg = 241f; i.PlayerNearby = true; Assert.Equal(ProspectorAction.GoToRoom, ProspectorRoute.Decide(i)); }
        [Fact] public void NothingLeft_Dances_Then_WalksOut() { var i = Inside(); i.NothingLeft = true; Assert.Equal(ProspectorAction.Done, ProspectorRoute.Decide(i)); i.LeavingNow = true; Assert.Equal(ProspectorAction.GoToExit, ProspectorRoute.Decide(i)); }
        [Fact] public void NothingLeft_AtExit_Exits() { var i = Inside(); i.NothingLeft = true; i.LeavingNow = true; i.DistanceToExit = 1f; Assert.Equal(ProspectorAction.Exit, ProspectorRoute.Decide(i)); }
    }
}
