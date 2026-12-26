using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeWanderTests
    {
        private static readonly float[] Range = WanderTable.ParseRange(null);
        private static readonly float[] Turn = WanderTable.ParseTurnBack(null);

        private static WanderInput Outside() => new WanderInput
        {
            Enabled = true, ShipLanded = true, DoorOpen = true, IsAboard = false,
            Range = 10f, DistanceFromRamp = 5f, NearestMonsterDistance = float.PositiveInfinity,
            TurnBackDistance = 10f, OutsideSecondsLeft = 30f, RecallSecondsLeft = 4f,
        };
        private static WanderInput Aboard() { var i = Outside(); i.IsAboard = true; i.DistanceFromRamp = 0f; i.RollDue = true; return i; }

        [Fact] public void Aboard_WithRoll_GoesOut() => Assert.Equal(WanderAction.GoOut, SlimeWander.Decide(Aboard()));
        [Fact] public void Aboard_NoRouteOut_Stays() { var i = Aboard(); i.NoRouteOut = true; Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i)); }

        [Fact] public void DefaultTables_Parse()
        {
            Assert.Equal(new[] { 3f, 12f, 24f, 40f }, Range);
            Assert.Equal(new[] { 25f, 18f, 12f, 8f }, Turn);
        }
        [Fact] public void BadEntries_AreSkipped() => Assert.Equal(new[] { 2.5f, 7f }, WanderTable.ParseRange("2.5, x, -1, 7"));
        [Theory] [InlineData("")] [InlineData("a")] [InlineData("-1")] [InlineData(null)]
        public void AllBad_FallsBack(string? t) => Assert.Equal(Range, WanderTable.ParseRange(t));
        [Fact] public void IsValid_Works()
        {
            Assert.True(WanderTable.IsValid("0,5.5"));
            Assert.False(WanderTable.IsValid("1,x"));
            Assert.False(WanderTable.IsValid(null));
        }

        [Fact] public void Range_PerStage() => Assert.Equal(12f, SlimeWander.RangeFor(Range, 1, 1f));
        [Fact] public void Range_StageClamps()
        {
            Assert.Equal(40f, SlimeWander.RangeFor(Range, 99, 1f));
            Assert.Equal(3f, SlimeWander.RangeFor(Range, -2, 1f));
        }
        [Fact] public void Range_Stage0_StaysAtRamp() => Assert.Equal(3f, SlimeWander.RangeFor(Range, 0, 1.5f));
        [Fact] public void Range_FactorScalesWithinNeighbours()
        {
            Assert.Equal(14.4f, SlimeWander.RangeFor(Range, 1, 1.2f), 3);
            Assert.Equal(18f, SlimeWander.RangeFor(Range, 1, 1.5f));
            Assert.Equal(5f, SlimeWander.RangeFor(new[] { 3f, 4f, 5f }, 1, 1.5f)); // capped by next stage
            Assert.Equal(6f, SlimeWander.RangeFor(Range, 1, 0.5f));
            Assert.Equal(3f, SlimeWander.RangeFor(new[] { 3f, 4f }, 1, 0.5f));
        }

        [Fact] public void TurnBack_BiggerStageIsCloser()
        {
            Assert.True(SlimeWander.TurnBackDistanceFor(Turn, 3, 1f) < SlimeWander.TurnBackDistanceFor(Turn, 0, 1f));
        }
        [Fact] public void TurnBack_FactorDivides() => Assert.Equal(12f, SlimeWander.TurnBackDistanceFor(Turn, 1, 1.5f));
        [Fact] public void TurnBack_Clamped()
        {
            Assert.Equal(25f, SlimeWander.TurnBackDistanceFor(Turn, 1, 0.5f)); // 36 clamped to 25
            Assert.Equal(12f, SlimeWander.TurnBackDistanceFor(Turn, 1, 1.5f)); // 12 is the lower neighbour
        }

        [Fact] public void Recall_BeatsEverything()
        {
            var i = Aboard(); i.RecallActive = true;
            Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i));
            i = Outside(); i.RecallActive = true; i.NearestMonsterDistance = 0f;
            Assert.Equal(WanderAction.Return, SlimeWander.Decide(i));
        }
        [Fact] public void Teleport_OnlyAfterGrace()
        {
            var i = Outside(); i.RecallActive = true; i.RecallSecondsLeft = 0.1f;
            Assert.Equal(WanderAction.Return, SlimeWander.Decide(i));
            i.RecallSecondsLeft = 0f;
            Assert.Equal(WanderAction.Teleport, SlimeWander.Decide(i));
        }
        [Fact] public void Company_GoesOut() => Assert.Equal(WanderAction.GoOut, SlimeWander.Decide(Aboard()));
        [Fact] public void EffectiveRange_OffCompany_Keeps() => Assert.Equal(12f, SlimeWander.EffectiveRange(12f, false, 2f));
        [Fact] public void EffectiveRange_Company_Doubles() => Assert.Equal(24f, SlimeWander.EffectiveRange(12f, true, 2f));
        [Fact] public void EffectiveRange_Company_ClampsLow()
        {
            Assert.Equal(12f, SlimeWander.EffectiveRange(12f, true, 0.2f));
            Assert.Equal(12f, SlimeWander.EffectiveRange(12f, true, float.NaN));
        }
        [Fact] public void EffectiveRange_Company_ClampsHigh() => Assert.Equal(120f, SlimeWander.EffectiveRange(12f, true, 99f));
        [Fact] public void Company_FarSlimeKeepsWandering()
        {
            var i = Outside(); i.DistanceFromRamp = 20f; i.Range = 12f;
            Assert.Equal(WanderAction.Return, SlimeWander.Decide(i));
            i.Range = SlimeWander.EffectiveRange(12f, true, 2f);
            Assert.Equal(WanderAction.KeepWandering, SlimeWander.Decide(i));
        }
        [Fact] public void DoorClosed_Stays_OrReturns()
        {
            var i = Aboard(); i.DoorOpen = false;
            Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i));
            i = Outside(); i.DoorOpen = false;
            Assert.Equal(WanderAction.Return, SlimeWander.Decide(i));
        }
        [Fact] public void Disabled_Stays() { var i = Aboard(); i.Enabled = false; Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i)); }
        [Fact] public void Aboard_RollDue_GoesOut() => Assert.Equal(WanderAction.GoOut, SlimeWander.Decide(Aboard()));
        [Fact] public void Aboard_NoRoll_Stays() { var i = Aboard(); i.RollDue = false; Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i)); }
        [Fact] public void Aboard_Cooldown_Stays() { var i = Aboard(); i.CooldownActive = true; Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i)); }
        [Fact] public void Aboard_ZeroRange_Stays() { var i = Aboard(); i.Range = 0f; Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i)); }
        [Fact] public void MonsterNear_Returns_OrKeepsAboard()
        {
            var i = Outside(); i.NearestMonsterDistance = 5f;
            Assert.Equal(WanderAction.Return, SlimeWander.Decide(i));
            i = Aboard(); i.NearestMonsterDistance = 5f;
            Assert.Equal(WanderAction.Stay, SlimeWander.Decide(i));
        }
        [Fact] public void BiggerStage_ToleratesCloserMonster()
        {
            var small = Outside(); small.NearestMonsterDistance = 15f; small.TurnBackDistance = SlimeWander.TurnBackDistanceFor(Turn, 0, 1f);
            var big = small; big.TurnBackDistance = SlimeWander.TurnBackDistanceFor(Turn, 3, 1f);
            Assert.Equal(WanderAction.Return, SlimeWander.Decide(small));
            Assert.Equal(WanderAction.KeepWandering, SlimeWander.Decide(big));
        }
        [Fact] public void OutOfRange_Returns() { var i = Outside(); i.DistanceFromRamp = 20f; Assert.Equal(WanderAction.Return, SlimeWander.Decide(i)); }
        [Fact] public void WanderTimeOver_Returns() { var i = Outside(); i.OutsideSecondsLeft = 0f; Assert.Equal(WanderAction.Return, SlimeWander.Decide(i)); }
        [Fact] public void Outside_InRange_KeepsWandering() => Assert.Equal(WanderAction.KeepWandering, SlimeWander.Decide(Outside()));

        [Fact] public void PickTarget_StaysInDisc()
        {
            var rng = new Random(1);
            for (int n = 0; n < 200; n++)
            {
                var (x, z) = SlimeWander.PickTarget((10f, -5f), 6f, rng);
                Assert.True(Math.Sqrt((x - 10f) * (x - 10f) + (z + 5f) * (z + 5f)) <= 6.001);
            }
        }
    }
}
