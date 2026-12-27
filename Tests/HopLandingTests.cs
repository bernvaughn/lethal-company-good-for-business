using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HopLandingTests
    {
        private static readonly LandingRules Now = new LandingRules { StepLimit = HopLanding.LegStep, MapGate = true, SkipSweepOnMapStep = true };
        // The rule of build 823cf26: the step limit is the rise to the far next point, and a stair step gets the wide sweep.
        private static LandingRules Before(float riseToFarPoint) => new LandingRules { StepLimit = riseToFarPoint + 0.2f, MapGate = true, SkipSweepOnMapStep = false };

        private static List<(float y, bool ship)> Under(params float[] ys)
        {
            var l = new List<(float, bool)>();
            foreach (var y in ys) l.Add((y, true));
            return l;
        }

        private static Landing Run(LandingRules rules, float start, float expected, List<(float y, bool ship)> surfaces,
            bool onMap = true, bool sweepBlocked = false, bool wideBodyBlocked = false, bool narrowBodyBlocked = false) =>
            HopLanding.Decide(start, expected, rules, surfaces, _ => onMap, _ => sweepBlocked,
                (_, factor) => factor < 1f ? narrowBodyBlocked : wideBodyBlocked, out _);

        [Fact] public void StairStepDown_PassesEvenWhenTheStairModelBlocksTheWideChecks_ButFailedBefore()
        {
            // Upper deck at 5.0, first step 0.5 m ahead at 4.5. The stair model (Detail) blocks the wide sweep and the full body.
            var step = Under(4.5f);
            Assert.Equal(Landing.PathBlocked, Run(Before(2.57f), 5f, 5f, step, sweepBlocked: true, wideBodyBlocked: true));
            Assert.Equal(Landing.Ok, Run(Now, 5f, 5f, step, sweepBlocked: true, wideBodyBlocked: true));
        }

        [Fact] public void OutLeg_PastTheThreshold_TheMapGateDoesNotRefuseASillWithoutMapNode()
        {
            var gate = new LandingRules { StepLimit = HopLanding.LegStep, MapGate = true, MapGateInside = true, SkipSweepOnMapStep = true };
            Landing At(bool outside) => HopLanding.Decide(0f, 0f, gate, Under(0f), _ => false, _ => false, (_, _) => false, out _, outside);
            Assert.Equal(Landing.OffMap, At(false));
            Assert.Equal(Landing.Ok, At(true));
        }

        [Fact] public void NonOutLeg_PastTheThreshold_TheMapGateDoesNotRefuse()
        {
            // The logged hop: KeepFromDoor leg, Outside false. MapGateInside follows Leg, not Outside.
            var gate = new LandingRules { StepLimit = HopLanding.LegStep, MapGate = true, MapGateInside = true, SkipSweepOnMapStep = true };
            Assert.Equal(Landing.Ok, HopLanding.Decide(0f, 0f, gate, Under(0f), _ => false, _ => false, (_, _) => false, out _, true));
        }

        [Fact] public void StairStepUp_Passes()
        {
            Assert.Equal(Landing.Ok, Run(Now, 0f, 0f, Under(0.45f), sweepBlocked: true, wideBodyBlocked: true));
            Assert.Equal(Landing.Ok, Run(Now, 4.5f, 4.5f, Under(4.95f), sweepBlocked: true, wideBodyBlocked: true));
        }

        [Fact] public void LevelHop_StillGetsTheFullChecks()
        {
            Assert.Equal(Landing.PathBlocked, Run(Now, 5f, 5f, Under(5f), sweepBlocked: true));
            Assert.Equal(Landing.BodyBlocked, Run(Now, 5f, 5f, Under(5f), wideBodyBlocked: true));
            Assert.Equal(Landing.Ok, Run(Now, 5f, 5f, Under(5f)));
        }

        [Fact] public void StairStep_StillRefusedWhenEvenTheNarrowBodyIsBlocked()
        {
            Assert.Equal(Landing.BodyBlocked, Run(Now, 5f, 5f, Under(4.5f), narrowBodyBlocked: true));
        }

        [Fact] public void ScaleOneHops_DownTheStair_TheLimitGrowsWithTheHop()
        {
            // A 0.5 m hop drops 0.45 m, a 0.9 m hop drops 0.9 m. Both pass; the limit is 0.7 m at 0.5 m and 1.1 m at 0.9 m.
            var short5 = new LandingRules { StepLimit = HopLanding.LegStepLimit(0.5f), MapGate = true, SkipSweepOnMapStep = true };
            var long9 = new LandingRules { StepLimit = HopLanding.LegStepLimit(0.9f), MapGate = true, SkipSweepOnMapStep = true };
            Assert.Equal(Landing.Ok, Run(short5, 5f, 5f, Under(4.55f)));
            Assert.NotEqual(Landing.Ok, Run(short5, 5f, 5f, Under(4.1f)));
            Assert.Equal(Landing.Ok, Run(long9, 5f, 5f, Under(4.1f)));
        }

        [Fact] public void OverTheStairwell_OrOntoARail_HasNoFloor()
        {
            Assert.Equal(Landing.NoFloor, Run(Now, 5f, 5f, Under()));
            Assert.Equal(Landing.NoFloor, Run(Now, 5f, 5f, Under(0f)));   // the lower deck is 5 m down
            Assert.NotEqual(Landing.Ok, Run(Now, 5f, 5f, Under(6f)));   // a rail top 1 m up is a step too big
        }

        [Fact] public void RailBesideTheFloor_IsNotPicked()
        {
            Assert.Equal(5f, HopLanding.PickFloor(5f, 5f, Under(5f, 5.5f))!.Value.y);
        }

        [Fact] public void ShipSurfaceThatIsNotAMapFloor_IsOffMap_AGroundHitIsNotGated()
        {
            Assert.Equal(Landing.OffMap, Run(Now, 5f, 5f, Under(5.3f), onMap: false));
            var ground = new List<(float y, bool ship)> { (5f, false) };
            Assert.Equal(Landing.Ok, Run(Now, 5f, 5f, ground, onMap: false));
        }

        // Stair: 0.45 m rise per 0.5 m run. The upper deck is at 5.0, the lower deck at 0.
        private static float StairY(float topY, float run) => topY - 0.9f * run;

        [Theory]
        [InlineData(2.0f)] [InlineData(2.8f)] [InlineData(3.6f)]
        public void Scale4Slime_HopsDownTheStairOverItsWholeHopLength(float hop)
        {
            // A stage-0 slime has scale 4, so its hops are 2.0 to 3.6 m. The rise to the far next point does not matter now.
            var rules = new LandingRules { StepLimit = HopLanding.LegStepLimit(hop), MapGate = true, SkipSweepOnMapStep = true };
            var step = Under(StairY(5f, hop));
            Assert.Equal(Landing.Ok, Run(rules, 5f, 5f, step, sweepBlocked: true, wideBodyBlocked: true));
            // The rule of the first stairs fix, a flat 0.7 m limit, refuses the same hop.
            var flat = new LandingRules { StepLimit = HopLanding.LegStep, MapGate = true, SkipSweepOnMapStep = true };
            Assert.NotEqual(Landing.Ok, Run(flat, 5f, 5f, step)); // out of reach: no floor in its window, or too big a step
        }

        [Fact] public void Scale4Slime_HopsUpTheStair_AndNotAcrossTheFiveMetreVoid()
        {
            float hop = 3.6f;
            var rules = new LandingRules { StepLimit = HopLanding.LegStepLimit(hop), MapGate = true, SkipSweepOnMapStep = true };
            Assert.Equal(Landing.Ok, Run(rules, 1.8f, 1.8f, Under(1.8f + 0.9f * hop)));
            Assert.NotEqual(Landing.Ok, Run(rules, 5f, 5f, Under(0f)));   // the lower deck, 5 m down, is not one hop
        }
    
        [Fact] public void OutsideBodyLift_ClearsA30DegreeSlope()
        {
            float r = 0.48f, lift = HopLanding.OutsideBodyLift(r);
            // The distance from the sphere centre to a plane through the foot point on a 30 degree slope.
            float distance = lift * (float)System.Math.Cos(30d * System.Math.PI / 180d);
            Assert.True(distance >= r);
            Assert.True(lift >= 0.05f);
        }
    }
}
