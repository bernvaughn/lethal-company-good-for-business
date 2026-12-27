using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TooBigRoamTests
    {
        private static readonly float[] Table = TooBigRoam.ParseRange(TooBigRoam.DefaultRange);

        [Fact]
        public void DefaultTable() => Assert.Equal(new[] { 15f, 15f, 20f, 30f }, Table);

        [Fact]
        public void RangeFromStage()
        {
            Assert.Equal(20f, TooBigRoam.Range(Table, 2, 1f, false, 2f));
            Assert.Equal(30f, TooBigRoam.Range(Table, 3, 1f, false, 2f));
        }

        [Fact]
        public void BraverGoesFarther()
        {
            Assert.Equal(24f, TooBigRoam.Range(Table, 2, 1.2f, false, 2f), 3);
            Assert.Equal(15f, TooBigRoam.Range(Table, 2, 0.5f, false, 2f), 3);
        }

        [Fact]
        public void CompanyMoonMultiplies() => Assert.Equal(40f, TooBigRoam.Range(Table, 2, 1f, true, 2f));

        [Fact]
        public void ExtraMetersAdd() => Assert.Equal(25f, TooBigRoam.Range(Table, 2, 1f, false, 2f, 5f));

        [Fact]
        public void BadTableFallsBack()
        {
            Assert.Equal(Table, TooBigRoam.ParseRange("x,y"));
            Assert.Equal(Table, TooBigRoam.ParseRange(null));
            Assert.Equal(0f, TooBigRoam.Range(Array.Empty<float>(), 2, 1f, false, 2f));
        }

        private static RoamInput Landed(bool atDeck) => new RoamInput
        {
            Enabled = true, ShipLanded = true, DoorOpen = true, AtDeck = atDeck,
            Range = 20f, NearestMonsterDistance = 999f, TurnBackDistance = 10f, DistanceFromAnchor = 5f,
        };

        [Fact] public void LandedAtDeckGoesOut() => Assert.Equal(RoamAction.GoOut, TooBigRoam.Decide(Landed(true)));
        [Fact] public void RoamingKeepsRoaming() => Assert.Equal(RoamAction.KeepRoaming, TooBigRoam.Decide(Landed(false)));

        [Fact]
        public void InOrbitStaysOnDeck()
        {
            var i = Landed(true); i.ShipLanded = false;
            Assert.Equal(RoamAction.Stay, TooBigRoam.Decide(i));
            i.AtDeck = false;
            Assert.Equal(RoamAction.ToDeck, TooBigRoam.Decide(i));
        }

        [Fact]
        public void DisabledStaysOnDeck()
        {
            var i = Landed(true); i.Enabled = false;
            Assert.Equal(RoamAction.Stay, TooBigRoam.Decide(i));
        }

        [Fact]
        public void ClosedDoorSendsItBack()
        {
            var i = Landed(false); i.DoorOpen = false;
            Assert.Equal(RoamAction.ToDeck, TooBigRoam.Decide(i));
        }

        [Fact]
        public void RecallWalksThenTeleports()
        {
            var i = Landed(false); i.RecallActive = true; i.RecallSecondsLeft = 2f;
            Assert.Equal(RoamAction.ToDeck, TooBigRoam.Decide(i));
            i.RecallSecondsLeft = 0f;
            Assert.Equal(RoamAction.Teleport, TooBigRoam.Decide(i));
            i.AtDeck = true;
            Assert.Equal(RoamAction.Stay, TooBigRoam.Decide(i));
        }

        [Fact]
        public void MonsterNearTurnsBack()
        {
            var i = Landed(false); i.NearestMonsterDistance = 3f;
            Assert.Equal(RoamAction.ToDeck, TooBigRoam.Decide(i));
            i.AtDeck = true;
            Assert.Equal(RoamAction.Stay, TooBigRoam.Decide(i));
        }

        [Fact]
        public void TooFarSendsItBack()
        {
            var i = Landed(false); i.DistanceFromAnchor = 20f + SlimeWander.RangeSlack + 1f;
            Assert.Equal(RoamAction.ToDeck, TooBigRoam.Decide(i));
        }

        [Fact]
        public void CooldownOrNoRangeStays()
        {
            var i = Landed(true); i.CooldownActive = true;
            Assert.Equal(RoamAction.Stay, TooBigRoam.Decide(i));
            i = Landed(true); i.Range = 0f;
            Assert.Equal(RoamAction.Stay, TooBigRoam.Decide(i));
        }

        [Fact]
        public void PickSpotKeepsClear()
        {
            var rng = new Random(7);
            var others = new[] { (x: 10f, z: 0f, r: 1f) };
            int found = 0;
            for (int n = 0; n < 200; n++)
            {
                if (!TooBigRoam.PickSpot((0f, 0f), (3f, 0f), 20f, 5f, 5f, others, 1f, rng, out var s)) continue;
                found++;
                Assert.True(Math.Sqrt(s.x * s.x + s.z * s.z) >= 5f);
                Assert.True(Math.Sqrt((s.x - 3) * (s.x - 3) + s.z * s.z) >= 5f);
                Assert.True(Math.Sqrt((s.x - 10) * (s.x - 10) + s.z * s.z) >= 1f + 1f + TooBigRoam.ApartExtra);
            }
            Assert.True(found > 100);
        }

        [Fact]
        public void PickSpotFailsWhenRangeBelowKeepOut() =>
            Assert.False(TooBigRoam.PickSpot((0f, 0f), (1f, 0f), 4f, 5f, 5f, Array.Empty<(float, float, float)>(), 1f, new Random(1), out _));
    }
}
