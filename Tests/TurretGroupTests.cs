using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class TurretGroupTests
    {
        private static GuardTurret G(ulong id, float x, float z, TurretState s = TurretState.Firing)
            => new GuardTurret { Id = id, Pos = (x, z), Facing = (0f, 1f), Fire = (0f, 1f), RotationRange = 45f, State = s };

        private static float D((float x, float z) a, (float x, float z) b) => System.MathF.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        [Fact]
        public void TwoNearTurretsGetOneSpotInsideBothRangesAndOutsideBothFires()
        {
            var a = G(1, 0, 0);
            var b = G(2, 15, 0);
            var group = TurretGuardSpot.Group(new[] { a, b }, a, 20f, 1f);
            Assert.Equal(2, group.Count);
            Assert.True(TurretGuardSpot.PickGroup(group, (0f, -10f), 20f, 1f, out var spot, out var held, out _));
            Assert.Equal(2, held.Count);
            foreach (var t in group)
            {
                Assert.True(D(spot, t.Pos) <= 18.5f);
                Assert.True(D(spot, t.Pos) >= TurretGuardSpot.MinMeters);
                Assert.False(TurretCone.Targeted(t.Pos, t.Facing, t.Fire, t.RotationRange, spot, 1f, false));
            }
        }

        [Fact]
        public void FarTurretsStaySeparate()
        {
            var a = G(1, 0, 0);
            var b = G(2, 45, 0);
            var group = TurretGuardSpot.Group(new[] { a, b }, a, 20f, 1f);
            Assert.Single(group);
            Assert.False(TurretGuardSpot.PickGroup(group, (0f, 0f), 20f, 1f, out _, out _, out _));
        }

        [Fact]
        public void BerserkTurretNeverJoins()
        {
            var a = G(1, 0, 0);
            var b = G(2, 10, 0, TurretState.Berserk);
            Assert.Single(TurretGuardSpot.Group(new[] { a, b }, a, 20f, 1f));
        }

        [Fact]
        public void ThirdTurretThatIsTooFarFromOneMemberIsLeftOut()
        {
            var a = G(1, 0, 0);
            var b = G(2, 20, 0);
            var c = G(3, -20, 0);
            var group = TurretGuardSpot.Group(new[] { a, b, c }, a, 20f, 1f);
            Assert.Equal(2, group.Count);
            Assert.Equal(1UL, group[0].Id);
        }

        [Fact]
        public void NoSpotInsideBothRangesDropsTheFarthestMember()
        {
            // A group built by hand with two turrets 40 m apart: no point is inside both 18.5 m ranges.
            var a = G(1, 0, 0);
            var b = G(2, 40, 0);
            var group = new List<GuardTurret> { a, b };
            Assert.False(TurretGuardSpot.PickGroup(group, (0f, 0f), 20f, 1f, out _, out _, out var why));
            Assert.NotEmpty(why);
        }
    }

    public class GuardLeaveTests
    {
        [Fact]
        public void ReturnsAfterTheLureEnds()
        {
            Assert.False(GuardLeave.ReturnNow(false, false, true, 10f));
            Assert.False(GuardLeave.ReturnNow(true, true, true, 10f));
            Assert.True(GuardLeave.ReturnNow(true, false, true, 0.5f));
            Assert.False(GuardLeave.ReturnNow(true, false, false, 1f));
            Assert.True(GuardLeave.ReturnNow(true, false, false, 2f));
        }

        [Fact]
        public void LinesNameTheTurrets()
        {
            Assert.Equal("Distraction Slime leaves Turret #383, #382: Raptor chases a player.", GuardLeave.LeaveLine(new ulong[] { 383, 382 }, "Raptor chases a player"));
            Assert.Contains("#383", GuardLeave.ReturnLine(new ulong[] { 383 }));
        }
    }

    public class GuardSplitTests
    {
        private static DistractThreat T(ulong id, float x, float z) => new DistractThreat { Id = id, Kind = ThreatKind.Turret, Name = "Turret", Pos = (x, z) };
        private static readonly List<((float x, float z) pos, string name)> Players = new List<((float x, float z) pos, string name)> { ((0f, 0f), "Bo") };

        [Fact]
        public void TwoSlimesTakeDifferentTurrets()
        {
            var first = ThreatPick.Choose((0, 0), Players, new[] { T(1, 10, 0), T(2, 40, 0) }, null, 0f);
            Assert.Equal(1UL, first.Threat.Id);
            var a = T(1, 10, 0); a.Taken = true;
            var second = ThreatPick.Choose((0, 0), Players, new[] { a, T(2, 40, 0) }, null, 0f);
            Assert.Equal(2UL, second.Threat.Id);
        }

        [Fact]
        public void NearestFreeSkipsBusySlimes()
        {
            var slimes = new[]
            {
                new GuardSlime { Id = 5, Pos = (1, 0), Free = false },
                new GuardSlime { Id = 6, Pos = (30, 0), Free = true },
                new GuardSlime { Id = 7, Pos = (10, 0), Free = true },
            };
            Assert.Equal(7UL, GuardSplit.NearestFree((0, 0), slimes));
            Assert.Equal(0UL, GuardSplit.NearestFree((0, 0), new[] { new GuardSlime { Id = 1, Free = false } }));
        }
    }

    public class TurretFireBookTests
    {
        [Fact]
        public void FiringThenQuietBecomesOldAfterThirtySeconds()
        {
            var b = new TurretFireBook();
            b.Update(1, 0f, true, false);
            Assert.True(b.FiredRecently(1));
            b.Update(1, 15f, false, false);
            Assert.True(b.FiredRecently(1));
            b.Update(1, 31f, false, false);
            Assert.False(b.FiredRecently(1));
            Assert.False(b.FiredRecently(2));
        }

        [Fact]
        public void HeldTimeDoesNotAge()
        {
            var b = new TurretFireBook();
            b.Update(1, 0f, true, false);
            b.Update(1, 5f, false, true);
            b.Update(1, 65f, false, true);
            Assert.True(b.FiredRecently(1));
        }

        [Fact]
        public void SlimeShotWindowIsFiveSeconds()
        {
            var b = new TurretFireBook();
            b.NoteSlimeShot(1, 10f);
            Assert.True(b.ShootsSlime(1, 14f));
            Assert.False(b.ShootsSlime(1, 16f));
            b.Clear();
            Assert.False(b.ShootsSlime(1, 11f));
        }
    }
}
