using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class MonsterDetourTests
    {
        private static readonly (float x, float z) Slime = (0f, 0f), Goal = (60f, 0f);
        private static List<(float x, float z)> Straight() => new List<(float x, float z)> { Slime, Goal };

        private static TravelThreat Mon(float x, float z, bool stationary = false, bool chasing = false)
            => new TravelThreat { Pos = (x, z), Stationary = stationary, Chasing = chasing, Name = "Stegosaurus" };

        private static DetourVerdict Run(List<(float x, float z)> route, TravelThreat[] threats, out List<(float x, float z)>? detour,
            System.Func<(float x, float z), bool>? walk = null, float keep = 10f, float flee = 6f)
            => MonsterDetour.Assess(route, threats, keep, flee, walk ?? (_ => true), (a, b) => true, out detour, out _, out _);

        [Fact]
        public void MonsterOnRoute_GoesAround_KeepsClear_ReachesGoal()
        {
            var v = Run(Straight(), new[] { Mon(30f, 2f) }, out var d);
            Assert.Equal(DetourVerdict.GoAround, v);
            Assert.NotNull(d);
            Assert.Equal(Goal, d![d.Count - 1]);
            Assert.True(d.Count > 2);
            for (int i = 0; i + 1 < d.Count; i++)
                Assert.True(DistractRoute.SegmentDistance((30f, 2f), d[i], d[i + 1]) >= 10f - 0.05f);
        }

        [Fact]
        public void BothSidesBlocked_Holds()
        {
            var v = Run(Straight(), new[] { Mon(30f, 0f) }, out var d, p => System.Math.Abs(p.z) < 1f);
            Assert.Equal(DetourVerdict.Hold, v);
            Assert.Null(d);
        }

        [Fact]
        public void OneSideBlocked_UsesTheOther()
        {
            var v = Run(Straight(), new[] { Mon(30f, 0f) }, out var d, p => p.z <= 0f);
            Assert.Equal(DetourVerdict.GoAround, v);
            foreach (var p in d!) Assert.True(p.z <= 0.001f);
        }

        [Fact]
        public void MonsterFarFromRoute_Clear() => Assert.Equal(DetourVerdict.Clear, Run(Straight(), new[] { Mon(30f, 25f) }, out _));

        [Fact]
        public void MonsterBehind_Ignored() => Assert.Equal(DetourVerdict.Clear, Run(Straight(), new[] { Mon(-8f, 0f) }, out _));

        [Fact]
        public void MonsterWithinFleeMeters_Flees() => Assert.Equal(DetourVerdict.Flee, Run(Straight(), new[] { Mon(-4f, 3f) }, out _));

        [Fact]
        public void MonsterChasing_Flees() => Assert.Equal(DetourVerdict.Flee, Run(Straight(), new[] { Mon(-7f, 0f, chasing: true) }, out _));

        [Fact]
        public void StationaryMonsterWithNoRoute_CarriesOn_NeverHolds()
        {
            var v = Run(Straight(), new[] { Mon(30f, 0f, stationary: true) }, out var d, p => System.Math.Abs(p.z) < 1f);
            Assert.Equal(DetourVerdict.Clear, v);
            Assert.Null(d);
        }

        [Fact]
        public void StationaryMonster_WideCircleBlocked_NarrowWorks()
        {
            // Only a ring of 7 m is walkable: the 11.5 m ring fails, the 7 m circle (flee + 1) works.
            var v = Run(Straight(), new[] { Mon(30f, 0f, stationary: true) }, out var d, p => System.Math.Sqrt((p.x - 30f) * (p.x - 30f) + p.z * p.z) < 9f ? false : true, keep: 10f);
            Assert.Equal(DetourVerdict.GoAround, v);
        }

        [Fact]
        public void StationaryMonsterWithinFlee_StillFlees() => Assert.Equal(DetourVerdict.Flee, Run(Straight(), new[] { Mon(3f, 2f, stationary: true) }, out _));

        [Fact]
        public void TwoMonsters_BothAvoided()
        {
            var ts = new[] { Mon(20f, 1f), Mon(45f, -1f) };
            var v = Run(Straight(), ts, out var d);
            Assert.Equal(DetourVerdict.GoAround, v);
            foreach (var t in ts)
                for (int i = 0; i + 1 < d!.Count; i++)
                    Assert.True(DistractRoute.SegmentDistance(t.Pos, d[i], d[i + 1]) >= 9.9f);
        }

        [Fact]
        public void GoalInsideCircle_MobileMonster_Holds()
            => Assert.Equal(DetourVerdict.Hold, Run(Straight(), new[] { Mon(55f, 0f) }, out _));

        [Fact]
        public void GoalInsideCircle_StationaryMonster_CarriesOn()
            => Assert.Equal(DetourVerdict.Clear, Run(Straight(), new[] { Mon(62f, 0f, stationary: true) }, out _));

        [Fact]
        public void NoThreats_Clear() => Assert.Equal(DetourVerdict.Clear, Run(Straight(), new TravelThreat[0], out _));

        [Fact]
        public void Line_Format() => Assert.Equal("Slime goes around (Stegosaurus, Scout): 12.3 m, detour +4.5 m", MonsterDetour.GoAroundLine("Scout", "Stegosaurus", 12.3f, 4.5f));

        [Fact]
        public void Track_NewMonster_IsMobile()
        {
            var t = new MonsterTrack();
            t.Sample(1, 0f, (5f, 5f));
            Assert.False(t.Stationary(1, 0.1f));
        }

        [Fact]
        public void Track_StillMonster_BecomesStationary()
        {
            var t = new MonsterTrack();
            for (float s = 0f; s <= 8f; s += 0.5f) t.Sample(1, s, (5f, 5f));
            Assert.True(t.Stationary(1, 8f));
        }

        [Fact]
        public void Track_MovingMonster_NotStationary()
        {
            var t = new MonsterTrack();
            for (float s = 0f; s <= 8f; s += 0.5f) t.Sample(1, s, (s, 0f));
            Assert.False(t.Stationary(1, 8f));
        }

        [Fact]
        public void Track_Closing()
        {
            var t = new MonsterTrack();
            for (float s = 0f; s <= 3f; s += 0.5f) t.Sample(1, s, (12f - s * 2f, 0f));
            Assert.True(t.Closing(1, 3f, (0f, 0f)));
            Assert.False(t.Closing(1, 3f, (-40f, 0f)));
        }

        private static DetourVerdict Brave(List<(float x, float z)> route, TravelThreat[] threats, out List<(float x, float z)>? detour, System.Func<(float x, float z), bool>? walk = null)
            => MonsterDetour.Assess(route, threats, 10f, 6f, walk ?? (_ => true), (a, b) => true, out detour, out _, out _, brave: true);

        [Fact]
        public void Brave_ChasingOrCloseMonster_IsNotFlee()
        {
            var v = Brave(Straight(), new[] { Mon(3f, 1f, chasing: true) }, out _);
            Assert.NotEqual(DetourVerdict.Flee, v);
            Assert.NotEqual(DetourVerdict.Hold, v);
        }

        [Fact]
        public void Brave_StillBendsRound_WhenARouteExists()
        {
            var v = Brave(Straight(), new[] { Mon(30f, 2f) }, out var d);
            Assert.Equal(DetourVerdict.GoAround, v);
            Assert.NotNull(d);
        }

        [Fact]
        public void Brave_NoRoundRoute_PassesInsteadOfHolding()
        {
            var v = Brave(Straight(), new[] { Mon(30f, 0f) }, out _, p => System.Math.Abs(p.z) < 1f);
            Assert.Equal(DetourVerdict.Clear, v);
        }
    
        private static TravelThreat Keep(float x, float z, bool chasing = false)
            => new TravelThreat { Pos = (x, z), Chasing = chasing, Name = "Stegosaurus", KeepClear = true };

        private static DetourVerdict RunKeep(List<(float x, float z)> route, TravelThreat[] threats, out List<(float x, float z)>? detour,
            System.Func<(float x, float z), bool>? walk = null, bool brave = true)
            => MonsterDetour.Assess(route, threats, 10f, 6f, walk ?? (_ => true), (a, b) => true, out detour, out _, out _, brave, 12f);

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void KeepClear_ListedNotTargeted_GoesAroundAtTwelveMetres(bool brave)
        {
            var v = RunKeep(Straight(), new[] { Keep(30f, 8f) }, out var detour, brave: brave);
            Assert.Equal(DetourVerdict.GoAround, v);
            foreach (var p in detour!) Assert.True(System.Math.Sqrt((p.x - 30f) * (p.x - 30f) + (p.z - 8f) * (p.z - 8f)) >= 12f - 0.01f || (p == Slime || p == Goal));
        }

        [Fact]
        public void KeepClear_NeverFlees_EvenChasingOrClose()
        {
            Assert.NotEqual(DetourVerdict.Flee, RunKeep(Straight(), new[] { Keep(3f, 0f, chasing: true) }, out _, brave: false));
            Assert.NotEqual(DetourVerdict.Flee, RunKeep(Straight(), new[] { Keep(30f, 0f, chasing: true) }, out _, brave: false));
        }

        [Fact]
        public void KeepClear_GoalInsideCircle_Holds()
            => Assert.Equal(DetourVerdict.Hold, RunKeep(Straight(), new[] { Keep(55f, 3f) }, out _));

        [Fact]
        public void KeepClear_NoWayRound_HoldsNeverClear()
            => Assert.Equal(DetourVerdict.Hold, RunKeep(Straight(), new[] { Keep(30f, 0f) }, out _, walk: p => System.Math.Abs(p.z) < 1f));

        [Fact]
        public void KeepClearLine_Text()
            => Assert.Equal("Slime keeps clear (Stegosaurus, Porter): 9.5 m, detour +4.0 m", MonsterDetour.KeepClearLine("Porter", "Stegosaurus", 9.5f, 4f));
    }
}
