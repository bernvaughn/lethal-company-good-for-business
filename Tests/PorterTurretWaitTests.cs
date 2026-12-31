using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class PorterTurretWaitTests
    {
        private static readonly DangerZone North = TurretCone.Zone((0f, 0f), (0f, 1f), 45f, TurretState.Detection);

        [Fact]
        public void WaitBehindAndMoveWhenTheTurretTurns()
        {
            var spots = new[] { (0f, 6f), (4f, 0f), (0f, -6f) };
            Assert.True(PorterTurretWait.PickSpot(North, (10f, -6f), spots, new[] { North }, 1f, (_, _) => false, out var first));
            Assert.Equal((0f, -6f), first);
            var south = TurretCone.Zone((0f, 0f), (0f, -1f), 45f, TurretState.Firing);
            Assert.True(DangerZones.Inside(south, first, 1f));
            Assert.True(PorterTurretWait.PickSpot(south, first, spots, new[] { south }, 1f, (_, _) => false, out var next));
            Assert.False(DangerZones.Inside(south, next, 1f));
        }

        [Fact]
        public void CoverOnlyWorksBeyondDetection()
        {
            var fire = TurretCone.Zone((0f, 0f), (0f, 1f), 45f, TurretState.Firing);
            var spots = new[] { (0f, 5f), (0f, 22f) };
            Assert.True(PorterTurretWait.PickSpot(fire, (0f, 25f), spots, new[] { fire }, 1f, (_, _) => true, out var spot));
            Assert.Equal((0f, 22f), spot);
        }

        [Fact]
        public void ApproachFromOutsideTheArcKeepsTheBodyClearUntilEating()
        {
            Assert.True(PorterTurretWait.CanWalkIn(North, (0f, -10f), 1f));
            Assert.True(PorterTurretWait.CanWalkIn(North, (10f, -5f), 1f));
            Assert.False(PorterTurretWait.CanWalkIn(North, (0f, 40f), 1f));
            Assert.False(PorterTurretWait.CanWalkIn(North, (10f, 0f), 1f));
        }

        [Fact]
        public void WalkAroundTheEndOfTheArcInsteadOfCuttingAcrossIt()
        {
            var here = (0f, 25f);
            var spots = new[] { (0f, -8f), (0f, 24f), (16f, 18f) };
            Assert.True(PorterTurretWait.PickSpot(North, here, spots, new[] { North }, 1f, (_, _) => false, out var next));
            Assert.Equal((16f, 18f), next);
            Assert.Equal(0, TurretCone.SamplesInside(here, next, new[] { North }, 1f));
        }

        [Fact]
        public void ASecondTurretCanRuleOutThePreferredRearSpot()
        {
            var other = TurretCone.Zone((-8f, -6f), (1f, 0f), 20f, TurretState.Firing);
            var spots = new[] { (0f, -6f), (-7f, 0f) };
            Assert.True(PorterTurretWait.PickSpot(North, (-9f, 0f), spots, new[] { North, other }, 1f, (_, _) => false, out var spot));
            Assert.Equal((-7f, 0f), spot);
        }

        [Fact]
        public void ShotWhileWaitingEscapesEvenAtEatingDistanceThenRetriesWhenClear()
        {
            Assert.False(PorterTurretWait.Finish(false, false, 0f, 8f));
            Assert.False(PorterTurretWait.Finish(true, false, 0f, 8f));
            Assert.False(PorterTurretWait.CanApproach(false, false, true));
            Assert.False(PorterTurretWait.CanApproach(true, true, true));
            Assert.False(PorterTurretWait.CanApproach(true, false, false));
            Assert.True(PorterTurretWait.CanApproach(true, false, true));
        }

        [Fact]
        public void ShotOnApproachFinishesOnlyWhenEatingIsNoFarther()
        {
            Assert.True(PorterTurretWait.Finish(true, true, 4f, 4f));
            Assert.False(PorterTurretWait.Finish(true, true, 5f, 4f));
            Assert.False(PorterTurretWait.Finish(false, true, 1f, 4f));
        }

        [Fact]
        public void WaitStep_WaitsWhileTheTurretIsActive_WithNoTimeInput()
        {
            Assert.Equal(TurretWaitStep.Wait, PorterTurretWait.WaitStep(settled: true, ready: false, turretActive: true));
            Assert.Equal(TurretWaitStep.Wait, PorterTurretWait.WaitStep(settled: false, ready: true, turretActive: true));
            Assert.Equal(TurretWaitStep.Approach, PorterTurretWait.WaitStep(settled: true, ready: true, turretActive: true));
        }

        [Fact]
        public void WaitStep_DropsOnlyWhenTheTurretIsOffOrGone()
        {
            Assert.Equal(TurretWaitStep.Drop, PorterTurretWait.WaitStep(settled: true, ready: false, turretActive: false));
            Assert.Equal(TurretWaitStep.Drop, PorterTurretWait.WaitStep(settled: false, ready: false, turretActive: false));
        }
    
        [Fact]
        public void CanWalkIn_IsFalseWhenTheLegCrossesAnotherTurretsArc()
        {
            var a = TurretCone.Zone((0f, 0f), (0f, 1f), 45f, TurretState.Firing);
            var b = TurretCone.Zone((0f, -20f), (0f, 1f), 45f, TurretState.Firing); // fires north over the walk-in leg to a
            Assert.True(PorterTurretWait.CanWalkIn(a, (0f, -10f), 1f, null) == PorterTurretWait.CanWalkIn(a, (0f, -10f), 1f));
            Assert.False(PorterTurretWait.CanWalkIn(a, (0f, -10f), 1f, new[] { b }));
            var far = TurretCone.Zone((100f, 100f), (0f, 1f), 45f, TurretState.Firing);
            Assert.True(PorterTurretWait.CanWalkIn(a, (0f, -10f), 1f, new[] { far }));
        }
    }
}
