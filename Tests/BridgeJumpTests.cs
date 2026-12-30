using System.Collections.Generic;
using System.Linq;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BridgeJumpTests
    {
        private const float R = 0.8f;

        // A route along +Z, one sample per metre. Right is +X.
        private static StripSample S(float z, bool narrow) =>
            new StripSample { X = 0f, Y = 0f, Z = z, Left = narrow ? 0.7f : 3f, Right = narrow ? 0.7f : 3f, NX = 1f, NZ = 0f, DropLeft = narrow, DropRight = narrow };

        private static List<StripSample> Route(int before, int deck, int after)
        {
            var l = new List<StripSample>();
            int z = 0;
            for (int i = 0; i < before; i++) l.Add(S(z++, false));
            for (int i = 0; i < deck; i++) l.Add(S(z++, true));
            for (int i = 0; i < after; i++) l.Add(S(z++, false));
            return l;
        }

        private static Strip One(List<StripSample> r) => Assert.Single(BridgeStrip.Find(r, out _));

        private static List<StripSample> Reverse(List<StripSample> r)
        {
            var l = new List<StripSample>();
            for (int i = r.Count - 1; i >= 0; i--)
            {
                var s = r[i];
                l.Add(new StripSample { X = s.X, Y = s.Y, Z = s.Z, Left = s.Right, Right = s.Left, NX = -s.NX, NZ = -s.NZ, DropLeft = s.DropRight, DropRight = s.DropLeft });
            }
            return l;
        }

        [Fact]
        public void LaunchPointIsOpenGroundBeforeTheStripAndLandingIsPastTheEnd()
        {
            var s = One(Route(12, 40, 12));
            var launch = BridgeJump.LaunchPoint(s, R);
            Assert.True(launch.z <= s.Start.z - (BridgeJump.Setback + R) + 1e-3f);
            Assert.Contains(launch, s.LeadIn);
            var land = BridgeJump.LandingCentre(s, R);
            Assert.True(land.z > s.End.z);
            Assert.True(BridgeJump.Span(s, R) > BridgeJump.Deck(s));
        }

        [Fact]
        public void SpanOnABentStripFollowsTheLaunchAndLandingPoints()
        {
            var s = new Strip { Narrowest = 1.4f };
            s.Centre.AddRange(new[] { (0f, 0f, 0f), (0f, 0f, 20f), (20f, 0f, 20f) });
            s.LeadIn.Add((0f, 0f, -6f));
            s.LeadIn.Add((0f, 0f, -2f));
            s.LeadOut.Add((24f, 0f, 20f));
            Assert.Equal(40f, BridgeJump.Deck(s), 2);
            // Launch is the lead-in point far enough back (-6), landing is (24, 20).
            Assert.Equal(-6f, BridgeJump.LaunchPoint(s, R).z, 2);
            Assert.Equal(System.MathF.Sqrt(24f * 24f + 26f * 26f), BridgeJump.Span(s, R), 2);
        }

        [Fact]
        public void CrossingInRangeWalksToTheLaunchPointThenJumps()
        {
            var s = One(Route(12, 40, 12));
            float span = BridgeJump.Span(s, R);
            Assert.True(span < 80f);
            Assert.Equal(BridgeAction.WalkToLaunch, BridgeJump.Decide(span, 80f, false));
            Assert.Equal(BridgeAction.Jump, BridgeJump.Decide(span, 80f, true));
            var launch = BridgeJump.LaunchPoint(s, R);
            Assert.True(BridgeJump.AtLaunch(launch, s, R));
            Assert.False(BridgeJump.AtLaunch((0f, 0f, launch.z - 20f), s, R));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void GrownSlimeCanJump131MetersOutAndHome(bool home)
        {
            var route = Route(12, 125, 12);
            var strip = One(home ? Reverse(route) : route);
            float span = BridgeJump.Span(strip, R);
            float reach = BridgeJump.Reach(SuperJumpSize.Grown, 80f, 150f);
            Assert.Equal(131f, span);
            Assert.Equal(150f, reach);
            Assert.Equal(BridgeAction.Jump, BridgeJump.Decide(span, reach, true));
            var jump = new SuperJumpInput
            {
                Enabled = true, Size = SuperJumpSize.Grown, RouteBlocked = true,
                StraightMeters = span, MaxMeters = reach, MinMeters = 25f,
            };
            Assert.Equal(SuperJumpGo.Go, SuperJumpRules.Decide(jump));
            Assert.InRange(SuperJumpArc.Duration(span), 4.3f, 4.5f);
            var peaks = SuperJumpArc.Peaks(span, 0f, 0f);
            int samples = SuperJumpArc.Samples(span);
            Assert.Equal(SuperJumpArc.Peak(span, 0f, 0f), peaks[0], 3);
            Assert.True(peaks[0] > 30f);
            Assert.Equal(66, samples);
            var from = BridgeJump.LaunchPoint(strip, R);
            var to = BridgeJump.LandingCentre(strip, R);
            Assert.Equal(0, LadderJump.FirstClearPeak(from, to, peaks, p => p.y <= 0f, samples));
            float middle = (from.z + to.z) / 2f;
            Assert.Equal(-1, LadderJump.FirstClearPeak(from, to, peaks, p => System.Math.Abs(p.z - middle) < 2f, samples));
        }

        [Theory]
        [InlineData(SuperJumpSize.Baby, 80f, 0f)]
        [InlineData(SuperJumpSize.Grown, 0f, 0f)]
        [InlineData(SuperJumpSize.Grown, 200f, 120f)]
        [InlineData(SuperJumpSize.TooBig, 200f, 200f)]
        [InlineData(SuperJumpSize.TooBig, 100f, 120f)]
        public void BridgeReachRespectsSizeAndEligibility(SuperJumpSize size, float ordinary, float expected)
            => Assert.Equal(expected, BridgeJump.Reach(size, ordinary, 120f));

        [Fact]
        public void CrossingBeyondRangeIsNotTriedAndTheLogGivesTheDistanceAndTheLimit()
        {
            float reach = BridgeJump.Reach(SuperJumpSize.Grown, 80f, 150f);
            float span = BridgeJump.Span(One(Route(12, 154, 12)), R);
            Assert.Equal(160f, span);
            Assert.Equal(BridgeAction.OutOfRange, BridgeJump.Decide(span, reach, true));
            string line = BridgeJump.OutOfRangeLine("Scout", "fixed", 1, span, reach, "it picks another goal on its own side");
            Assert.Equal("Slime cannot cross a bridge (fixed #1) (Scout): 160.0 m, limit 150.0 m, it picks another goal on its own side", line);
        }

        [Fact]
        public void ABabyOrASlimeWithNoReachNeverCrosses()
        {
            Assert.Equal(BridgeAction.OutOfRange, BridgeJump.Decide(10f, 0f, true));
        }

        [Fact]
        public void LandingRingHasNoPointOnTheStripOrBesideIt()
        {
            var s = One(Route(12, 40, 12));
            var ring = BridgeJump.LandingRing(s, R);
            Assert.NotEmpty(ring);
            float keep = s.Narrowest * 0.5f + R + BridgeJump.LandingMargin;
            Assert.All(ring, p => Assert.True(BridgeJump.Offset(p, s.Centre) > keep));
            var launchRing = BridgeJump.LaunchRing(s, R);
            Assert.NotEmpty(launchRing);
            Assert.All(launchRing, p => Assert.True(BridgeJump.Offset(p, s.Centre) > keep));
        }

        [Fact]
        public void ReturnTripUsesTheFarSideAsLaunchAndTheHomeSideAsLanding()
        {
            var fwd = Route(12, 40, 12);
            var a = One(fwd);
            var b = One(Reverse(fwd));
            var launchB = BridgeJump.LaunchPoint(b, R);
            var landB = BridgeJump.LandingCentre(b, R);
            // Reversed, the route runs toward -Z: launch is past the old end, landing is before the old start.
            Assert.True(launchB.z > a.End.z);
            Assert.True(landB.z < a.Start.z);
            Assert.Equal(BridgeJump.Span(a, R), BridgeJump.Span(b, R), 1);
            Assert.Equal(BridgeAction.Jump, BridgeJump.Decide(BridgeJump.Span(b, R), 80f, true));
        }

        [Fact]
        public void NearerEndFollowsTheProgressAlongTheCentreLine()
        {
            var s = One(Route(12, 40, 12));
            float len = BridgeJump.Deck(s);
            Assert.Equal(BridgeEnd.Launch, BridgeJump.NearerEnd((0f, s.Start.z + len * 0.3f), s));
            Assert.Equal(BridgeEnd.Landing, BridgeJump.NearerEnd((0f, s.Start.z + len * 0.7f), s));
        }

        [Fact]
        public void ASlimePlacedOnTheBridgeIsOnTheStripAndOneBesideIsNot()
        {
            var s = One(Route(12, 40, 12));
            float mid = s.Start.z + 20f;
            Assert.True(BridgeJump.OnStrip((0f, mid), s, 0.5f));
            Assert.True(BridgeJump.OnStrip((1.0f, mid), s, 0.5f));
            Assert.False(BridgeJump.OnStrip((6f, mid), s, 0.5f));
            Assert.False(BridgeJump.OnStrip((0f, BridgeJump.LaunchPoint(s, R).z), s, 0.5f));
        }

        [Fact]
        public void RetryWaitsFiveSecondsAndGivesUpAfterThreeTriesWithOneGiveUp()
        {
            var r = new BridgeRetry();
            var key = (3, 4);
            Assert.True(r.Ready(key, 0f));
            Assert.False(r.Failed(key, 0f));
            Assert.False(r.Ready(key, 4.9f));
            Assert.True(r.Ready(key, 5f));
            Assert.False(r.Failed(key, 5f));
            Assert.False(r.Ready(key, 9f));
            Assert.True(r.Ready(key, 10f));
            Assert.True(r.Failed(key, 10f)); // the third failure gives up: the one log line
            Assert.True(r.GaveUp(key));
            Assert.False(r.Ready(key, 1000f));
            Assert.False(r.Ready(key, 2000f));
        }

        [Fact]
        public void NoClearArcGivesUpAfterTheCapWithOneLogLine()
        {
            // A probe that blocks every peak: the slime tries once per RetrySeconds, never per frame.
            var r = new BridgeRetry();
            var key = (1, 1);
            int tries = 0, lines = 0;
            for (float t = 0f; t < 600f; t += 1f / 60f) // ten minutes of frames
            {
                if (!r.Ready(key, t)) continue;
                tries++; // the arc probe blocks every peak
                if (r.Failed(key, t)) lines++;
            }
            Assert.Equal(BridgeRetry.MaxTries, tries);
            Assert.Equal(1, lines);
        }

        [Fact]
        public void CrossingAndBridgeLogLinesHaveTheAgreedFormat()
        {
            Assert.Equal("Slime crosses a bridge (fixed #2) (Scout, stage 2): 46.3 m, landed at (1.0, 2.0, 3.0)",
                BridgeJump.CrossLine("Scout", 2, "fixed", 2, 46.3f, (1f, 2f, 3f)));
            Assert.Equal("Slime found on a bridge (fixed #1) (Scout): jumping to the near end", BridgeJump.OffBridgeLine("Scout", "fixed", 1, BridgeEnd.Launch));
            Assert.Contains("deck 40.0 m", BridgeJump.BridgeFoundLine("fixed", 1, 40f, 46f, 1.4f));
            Assert.DoesNotContain("hop", BridgeJump.CrossLine("Scout", 2, "fixed", 2, 46.3f, (1f, 2f, 3f)));
        }
    }
}
