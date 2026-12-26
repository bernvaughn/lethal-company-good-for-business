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

        [Fact] public void LongHopDownTheStair_DropsMoreThanOneEdge_AndIsRefused_ShortOnesPass()
        {
            // A 0.5 m hop drops 0.45 m. A 0.9 m hop reaches the second step, 0.9 m down: FloorStep. The search then tries a shorter candidate.
            Assert.Equal(Landing.Ok, Run(Now, 5f, 5f, Under(4.5f)));
            Assert.Equal(Landing.FloorStep, Run(Now, 5f, 5f, Under(4.1f)));
        }

        [Fact] public void OverTheStairwell_OrOntoARail_HasNoFloor()
        {
            Assert.Equal(Landing.NoFloor, Run(Now, 5f, 5f, Under()));
            Assert.Equal(Landing.NoFloor, Run(Now, 5f, 5f, Under(0f)));   // the lower deck is 5 m down
            Assert.Equal(Landing.NoFloor, Run(Now, 5f, 5f, Under(6f)));   // a rail top 1 m up is above the probe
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
    }
}
