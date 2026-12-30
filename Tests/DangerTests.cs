using System;
using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class DangerZonesTests
    {
        private static DangerZone Circle(float x, float z, float r, string name = "Hive") => new DangerZone { Name = name, Pos = (x, z), Range = r };
        private static DangerZone Turret(float x, float z, float fx, float fz) => new DangerZone { Name = "Turret", Pos = (x, z), Forward = (fx, fz), Range = 12f, HalfAngleDeg = 25f };

        [Fact]
        public void CircleHoldsPointsWithinRangeAndBody()
        {
            var z = Circle(0, 0, 12f);
            Assert.True(DangerZones.Inside(z, (11f, 0f), 0f));
            Assert.False(DangerZones.Inside(z, (13f, 0f), 0f));
            Assert.True(DangerZones.Inside(z, (13f, 0f), 1.5f));
        }

        [Fact]
        public void SectorHoldsOnlyThePointsInFront()
        {
            var z = Turret(0, 0, 1, 0);
            Assert.True(DangerZones.Inside(z, (8f, 0f), 0f));
            Assert.True(DangerZones.Inside(z, (8f, 2f), 0f));
            Assert.False(DangerZones.Inside(z, (0f, 8f), 0f));
            Assert.False(DangerZones.Inside(z, (-8f, 0f), 0f));
            Assert.False(DangerZones.Inside(z, (20f, 0f), 0f));
        }

        [Fact]
        public void NearestPicksTheClosestHoldingZone()
        {
            var zones = new List<DangerZone> { Circle(0, 0, 12f, "A"), Circle(5, 0, 12f, "B") };
            Assert.True(DangerZones.Nearest(zones, (6f, 0f), 0f, out int idx, out float d));
            Assert.Equal(1, idx);
            Assert.Equal(1f, d, 2);
            Assert.False(DangerZones.Nearest(zones, (60f, 0f), 0f, out idx, out _));
            Assert.Equal(-1, idx);
        }

        [Fact]
        public void PickNearestSafeSkipsZoneSpots()
        {
            var zones = new List<DangerZone> { Circle(0, 0, 12f) };
            var cands = new List<(float x, float z)> { (3f, 0f), (14f, 0f), (30f, 0f) };
            Assert.True(DangerZones.PickNearestSafe((0f, 0f), cands, zones, 1f, out var s));
            Assert.Equal((14f, 0f), s);
            Assert.False(DangerZones.PickNearestSafe((0f, 0f), new List<(float x, float z)> { (3f, 0f) }, zones, 1f, out _));
            Assert.Equal(new List<(float x, float z)> { (14f, 0f), (30f, 0f) }, DangerZones.SafeSpots(cands, zones, 1f));
        }

        [Fact]
        public void MoveOffLineFormat()
        {
            Assert.Equal("Slime moves off (Scout): Red Locust Bees 7.5 m", DangerZones.MoveOffLine("Scout", "Red Locust Bees", 7.5f));
            Assert.Equal("Slime moves off (Scout): Gorilla 3.0 m, hit twice", DangerZones.MoveOffLine("Scout", "Gorilla", 3f, "hit twice"));
        }

        [Fact]
        public void NamesAreDistinct()
            => Assert.Equal("Hive, Turret", DangerZones.Names(new List<DangerZone> { Circle(0, 0, 1), Circle(1, 1, 1), Turret(0, 0, 1, 0) }));
    }

    public class TurretFireTests
    {
        [Fact]
        public void FireCoversTheConeAheadOnly()
        {
            Assert.True(DangerZones.Covers((0, 0), (1, 0), 30f, 15f, (20f, 3f)));
            Assert.False(DangerZones.Covers((0, 0), (1, 0), 30f, 15f, (20f, 12f)));
            Assert.False(DangerZones.Covers((0, 0), (1, 0), 30f, 15f, (35f, 0f)));
            Assert.False(DangerZones.Covers((0, 0), (1, 0), 30f, 15f, (-10f, 0f)));
        }

        [Fact]
        public void BodyRadiusWidensTheCone()
        {
            Assert.False(DangerZones.Covers((0, 0), (1, 0), 30f, 15f, (10f, 3.2f)));
            Assert.True(DangerZones.Covers((0, 0), (1, 0), 30f, 15f, (10f, 3.2f), 2f));
        }
    }

    public class RepeatHitsTests
    {
        [Fact]
        public void SecondHitFromTheSameSourceWithinFiveSecondsRepeats()
        {
            var r = new RepeatHits();
            Assert.False(r.Note("Turret", 10f));
            Assert.True(r.Note("Turret", 14f));
        }

        [Fact]
        public void OtherSourceOrExpiredHitDoesNotRepeat()
        {
            var r = new RepeatHits();
            Assert.False(r.Note("Turret", 10f));
            Assert.False(r.Note("Gorilla", 11f));
            Assert.False(r.Note("Turret", 15.5f));
        }
    }

    public class HitSourceTests
    {
        [Fact]
        public void NameFormats()
        {
            Assert.Equal("TurretContainer (Turret)", HitSource.Name("TurretContainer(Clone)", "Turret"));
            Assert.Equal("Landmine", HitSource.Name(null, "Landmine"));
            Assert.Equal("Bees", HitSource.Name("Bees", null));
            Assert.Equal("unknown", HitSource.Name("", " "));
        }

        [Fact]
        public void StackSkipsOurOwnUnityNetcodeHarmonySystemAndBaseFrames()
        {
            var frames = new List<string> { "GoodForBusiness.Slimes.BusinessGooAI", "EnemyAI", "UnityEngine.Component", "Unity.Netcode.NetworkBehaviour", "HarmonyLib.Foo", "System.Threading.Bar", "SpikeRoofTrap", "RoundManager" };
            Assert.Equal("SpikeRoofTrap", HitSource.FromStack(frames));
            Assert.Null(HitSource.FromStack(new List<string> { "EnemyAI", "UnityEngine.Object", "RoundManager" }));
            Assert.Null(HitSource.FromStack(new List<string>()));
        }

        [Fact]
        public void FairAiTurretHitIsNamedTurret()
        {
            var frames = new List<string> { "FairAI.Plugin+<>c__DisplayClass12_0", "FairAI.Plugin", "FairAI.TurretAIPatch", "Turret" };
            Assert.Equal("Turret", HitSource.FromFairAi(frames));
            Assert.Equal("Turret", HitSource.FromFairAi(new List<string> { "FairAI.Plugin" }));
            Assert.Null(HitSource.FromStack(frames.GetRange(0, 3)));
        }

        [Fact]
        public void FairAiMineAndOtherPatches()
        {
            Assert.Equal("Landmine", HitSource.FromFairAi(new List<string> { "FairAI.Plugin", "FairAI.MineAIPatch" }));
            Assert.Equal("Seamine", HitSource.FromFairAi(new List<string> { "FairAI.SurfacedMinePatch", "FairAI.Plugin" }));
            Assert.Equal("Boomba", HitSource.FromFairAi(new List<string> { "BoombaPatch" }));
            Assert.Equal("Quicksand", HitSource.FromFairAi(new List<string> { "FairAI.QuickSandPatch" }));
            Assert.Null(HitSource.FromFairAi(new List<string> { "SpikeRoofTrap" }));
        }
    }

    public class LandingDangerTests
    {
        [Fact]
        public void NoLandingSpotLiesInsideAHiveCircle()
        {
            var hive = new DangerZone { Name = "Red Locust Bees", Pos = (-25f, 0f), Range = 12f };
            var zones = new List<DangerZone> { hive };
            var res = RingSpots.Plan(Enumerable.Repeat(1.5f, 12).ToArray(), (-12f, -11f), (11f, 10.7f), (1f, 0f), new List<(float x, float z, float r)>(),
                (p, r) => DangerZones.Safe(zones, p, r), 6f, 20f, 80f, 10f, 1f, 0.2f);
            Assert.All(res.Spots, s => Assert.NotNull(s));
            foreach (var s in res.Spots) Assert.True(DangerZones.Safe(zones, s!.Value, 1.5f));
        }
    }

    public class PorterTurretDeferTests
    {
        [Fact]
        public void DeferredUntilTheTimePasses()
        {
            Assert.True(PorterRules.Deferred(25f, 10f));
            Assert.False(PorterRules.Deferred(25f, 25f));
        }
    }

    public class GorillaAlreadyLineTests
    {
        [Fact]
        public void AlreadyLineNamesTheGorilla() => Assert.Contains("Gorilla", GorillaDraw.Already("Gorilla"));
    }

    public class NearestZoneTests
    {
        [Fact]
        public void ReturnsTheZoneThePointIsInNotTheFirst()
        {
            var far = new DangerZone { Name = "Turret", Pos = (188f, 0f), Forward = (1f, 0f), Range = 32f, HalfAngleDeg = 15f };
            var near = new DangerZone { Name = "Turret", Pos = (0f, 0f), Forward = (1f, 0f), Range = 32f, HalfAngleDeg = 15f };
            var zones = new List<DangerZone> { far, near };
            Assert.True(DangerZones.Nearest(zones, (10f, 0f), 1f, null, out int idx, out float dist));
            Assert.Equal(1, idx);
            Assert.Equal(10f, dist, 2);
        }

        [Fact]
        public void CoverBeyondCoverFromHidesTheZone()
        {
            var z = new DangerZone { Name = "Turret", Pos = (0f, 0f), Forward = (1f, 0f), Range = 32f, HalfAngleDeg = 15f, CoverFrom = 15f };
            Assert.False(DangerZones.Nearest(new[] { z }, (25f, 0f), 1f, (zz, p) => true, out _, out _));
            Assert.True(DangerZones.Nearest(new[] { z }, (25f, 0f), 1f, (zz, p) => false, out _, out _));
        }
    }
}
