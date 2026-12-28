using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BridgeStripTests
    {
        // A route along +Z, one sample per metre. Right is +X.
        private static StripSample S(float z, float left, float right, bool dropL = true, bool dropR = true) =>
            new StripSample { X = 0f, Y = 0f, Z = z, Left = left, Right = right, NX = 1f, NZ = 0f, DropLeft = dropL, DropRight = dropR };

        private static List<StripSample> Route(params (float l, float r, bool dl, bool dr)[] w)
        {
            var list = new List<StripSample>();
            for (int i = 0; i < w.Length; i++) list.Add(S(i, w[i].l, w[i].r, w[i].dl, w[i].dr));
            return list;
        }

        private static (float, float, bool, bool) Open() => (3f, 3f, false, false);
        private static (float, float, bool, bool) Narrow(float l = 0.7f, float r = 0.7f) => (l, r, true, true);

        [Fact]
        public void NarrowRunBetweenOpenEndsIsKept()
        {
            var r = Route(Open(), Open(), Narrow(), Narrow(), Narrow(), Narrow(), Narrow(), Open(), Open());
            var strips = BridgeStrip.Find(r, out int dropped);
            Assert.Single(strips);
            Assert.Equal(0, dropped);
            Assert.Equal(1.4f, strips[0].Narrowest, 3);
        }

        [Fact]
        public void NarrowRunAtTheRouteEndIsADeadEnd()
        {
            var r = Route(Open(), Open(), Narrow(), Narrow(), Narrow(), Narrow(), Narrow());
            var strips = BridgeStrip.Find(r, out int dropped);
            Assert.Empty(strips);
            Assert.Equal(1, dropped);
        }

        [Fact]
        public void RouteStartingOnTheStripIsKeptWhenOpenGroundFollows()
        {
            var r = Route(Narrow(), Narrow(), Narrow(), Narrow(), Open(), Open());
            Assert.Single(BridgeStrip.Find(r, out _));
        }

        [Fact]
        public void WideRouteHasNoStrip()
        {
            var r = Route(Open(), Open(), Open(), Open());
            Assert.Empty(BridgeStrip.Find(r, out int dropped));
            Assert.Equal(0, dropped);
        }

        [Fact]
        public void LedgeWithADropOnOneSideOnlyIsNotAStrip()
        {
            var n = (0.7f, 0.7f, true, false);
            var r = Route(Open(), Open(), n, n, n, n, n, Open(), Open());
            Assert.Empty(BridgeStrip.Find(r, out _));
        }

        [Fact]
        public void ShortNarrowGapIsNotAStrip()
        {
            var r = Route(Open(), Narrow(), Narrow(), Open(), Open());
            Assert.Empty(BridgeStrip.Find(r, out _));
        }

        [Fact]
        public void NarrowestWidthIsReported()
        {
            var r = Route(Open(), Narrow(1f, 1f), Narrow(0.4f, 0.5f), Narrow(1f, 1f), Narrow(1f, 1f), Narrow(1f, 1f), Open(), Open());
            Assert.Equal(0.9f, BridgeStrip.Find(r, out _)[0].Narrowest, 3);
        }

        [Fact]
        public void CentreLineShiftsTowardTheWiderSide()
        {
            var r = Route(Open(), Open(), Narrow(0.2f, 1.2f), Narrow(0.2f, 1.2f), Narrow(0.2f, 1.2f), Narrow(0.2f, 1.2f), Open(), Open());
            var s = BridgeStrip.Find(r, out _)[0];
            Assert.All(s.Centre, c => Assert.Equal(0.5f, c.x, 3));
        }

        [Fact]
        public void FitChecks()
        {
            Assert.Equal(StripResult.Ok, BridgeStrip.Check(0.3f, 1.4f, 0.5f, false, false, false));
            Assert.Equal(StripResult.TooBig, BridgeStrip.Check(0.3f, 1.4f, 0.5f, true, false, false));
            Assert.Equal(StripResult.Fallen, BridgeStrip.Check(0.3f, 1.4f, 0.5f, false, true, false));
            Assert.Equal(StripResult.DeadEnd, BridgeStrip.Check(0.3f, 1.4f, 0.5f, false, false, true));
            // half width 0.2 + agent 0.5 = 0.7: a body of 0.6 + 0.1 margin just does not fit
            Assert.Equal(StripResult.TooWide, BridgeStrip.Check(0.61f, 0.4f, 0.5f, false, false, false));
            Assert.Equal(StripResult.Ok, BridgeStrip.Check(0.55f, 0.4f, 0.5f, false, false, false));
        }

        private static List<(float x, float y, float z)> Line(params (float x, float z)[] p)
        {
            var l = new List<(float x, float y, float z)>();
            foreach (var q in p) l.Add((q.x, 0f, q.z));
            return l;
        }

        [Fact]
        public void SpotsAreOnTheCentreLineAheadAndShort()
        {
            var line = Line((0.5f, 0f), (0.5f, 10f));
            var spots = StripHop.Spots((0.2f, 2f), line, 0.9f);
            Assert.NotEmpty(spots);
            foreach (var s in spots)
            {
                Assert.Equal(0f, StripHop.Offset(s, line), 3);
                Assert.True(s.z > 2f);
                Assert.True(s.z - 2f <= 0.9f * 0.6f + 0.001f);
            }
            Assert.True(StripHop.OnStrip((0.9f, 4f), line, 0.5f));
            Assert.False(StripHop.OnStrip((1.5f, 4f), line, 0.5f));
        }

        [Fact]
        public void SpotsBendAlongACorner()
        {
            var line = Line((0f, 0f), (0f, 1f), (1f, 1f), (3f, 1f));
            var spots = StripHop.Spots((0f, 0.8f), line, 2f);
            Assert.All(spots, s => Assert.Equal(0f, StripHop.Offset(s, line), 3));
            Assert.Contains(spots, s => s.x > 0.1f); // around the corner
        }

        [Fact]
        public void LogLinesHaveTheAgreedFormat()
        {
            Assert.Equal("Walk map: 2 bridge strip(s) kept, narrowest 1.4 m", BridgeStrip.KeptLine(2, 1.4f, 0));
            Assert.Equal("Slime route uses a bridge (fixed) (Scout)", BridgeStrip.UsesLine("fixed", "Scout"));
            Assert.Equal("Slime refuses a bridge (collapsing): the bridge has fallen (Scout)", BridgeStrip.RefusesLine("collapsing", "Scout", BridgeStrip.Reason(StripResult.Fallen)));
        }

        [Fact]
        public void StallFiresAfterThreeRefusals()
        {
            var s = new StripStall();
            s.Refused(); s.Refused();
            Assert.False(s.Due);
            s.Refused();
            Assert.True(s.Due);
            s.Reset();
            Assert.False(s.Due);
        }

        // Rockwell: deck top spans lateral -2.0..2.0, nav corridor half width 1.15, agent radius 0.35.
        private static float? RockwellDeck(float lateral) => lateral <= 2.0f ? 0f : (float?)null;

        [Fact]
        public void RockwellCrossSectionDropsOnBothSides()
        {
            Assert.True(SideProbe.Drops(1.15f, 0.35f, RockwellDeck, 0f, out float at));
            Assert.True(at > 2.0f);
            // The PR 189 single probe at edge + 0.5 found the deck.
            Assert.NotNull(RockwellDeck(1.65f));
        }

        [Fact]
        public void WideGroundAndShallowStepAreNoDrop()
        {
            Assert.False(SideProbe.Drops(1.15f, 0.35f, _ => 0f, 0f, out _));
            Assert.False(SideProbe.Drops(1.15f, 0.35f, _ => -1f, 0f, out _));
            Assert.True(SideProbe.Drops(1.15f, 0.35f, _ => -3f, 0f, out _));
        }

        private static StripSample Rk(float z, float half, bool drop, float width = -1f)
        {
            float h = width > 0 ? width / 2f : half;
            return new StripSample { X = z, Z = 0f, NZ = 1f, Left = h, Right = h, DropLeft = drop, DropRight = drop };
        }

        [Fact]
        public void FullRockwellRouteKeepsOneStrip()
        {
            var r = new List<StripSample>();
            float x = 0f;
            void Add(float len, float width, bool drop, float step = 0.5f)
            {
                for (float t = 0; t < len - 1e-4f; t += step) { r.Add(Rk(x, 0, drop, width)); x += step; }
            }
            Add(10f, 8f, false);   // ship side ground
            Add(4f, 3.5f, false);  // approach
            Add(2f, 3.5f, false);  // abutment
            Add(55f, 2.3f, true);
            Add(0.5f, 2.3f, false); // one probe gap mid span
            Add(56f, 2.3f, true);
            Add(2f, 3.5f, false);
            Add(10f, 8f, false);
            var strips = BridgeStrip.Find(r, out int dropped);
            Assert.Single(strips);
            Assert.Equal(0, dropped);
            Assert.InRange(strips[0].Length, 110f, 113f);
            Assert.Equal(2.3f, strips[0].Narrowest, 2);
            Assert.Equal(StripResult.Ok, BridgeStrip.Check(0.22f * 1.5f, 2.3f, 0.35f, false, false, false));
        }

        // Log numbers: a 1.2 m strip, slime radius 0.8 to 0.9, agent radius 0.5.
        [Theory]
        [InlineData(0.8f)]
        [InlineData(0.9f)]
        public void DoorSizeSlimeFitsA1p2Strip(float radius)
        {
            Assert.Equal(StripResult.Ok, BridgeStrip.Check(radius, 1.2f, 0.5f, false, false, false));
            Assert.True(StripHop.BodyRadiusOnStrip(radius, 1.2f, 0.5f) <= 1.2f / 2f + 0.5f - BridgeStrip.BodyMargin + 1e-4f);
            Assert.True(StripHop.BodyRadiusOnStrip(radius, 1.2f, 0.5f) >= 0.2f);
        }

        [Fact]
        public void TooBigSlimeRefusesABridgeFirst()
        {
            Assert.Equal(StripResult.TooBig, BridgeStrip.Check(0.8f, 1.2f, 0.5f, true, true, true));
            Assert.Equal(BridgeLegAction.Normal, BridgeLeg.Decide(HopRefusal.NoFloor, true, true));
        }

        [Fact]
        public void NoFloorOnABridgeLegRetriesShorterNeverAFallback()
        {
            Assert.Equal(BridgeLegAction.RetryShorter, BridgeLeg.Decide(HopRefusal.NoFloor, true, false));
            Assert.Equal(BridgeLegAction.RetryShorter, BridgeLeg.Decide(HopRefusal.PathBlocked, true, false));
            Assert.Equal(BridgeLegAction.Wait, BridgeLeg.Decide(HopRefusal.OtherSlime, true, false));
            Assert.Equal(BridgeLegAction.Normal, BridgeLeg.Decide(HopRefusal.NoFloor, false, false));
        }

        [Fact]
        public void SpotsAndChordsStayOnABentStrip()
        {
            var line = Line((0f, 0f), (0f, 10f), (3f, 13f), (10f, 13f));
            foreach (int tier in new[] { 0, 2, 4 })
            {
                var spots = StripHop.Spots((0f, 9f), line, 8f, 0f, 0.6f, tier);
                Assert.NotEmpty(spots);
                foreach (var sp in spots)
                {
                    Assert.True(StripHop.Offset(sp, line) <= 0.6f);
                    Assert.True(StripHop.ChordOnStrip((0f, 9f), sp, line, 0.6f));
                }
            }
        }

        [Fact]
        public void RetryTiersGetShorterAndNeverUnderTheFloor()
        {
            var line = Line((0f, 0f), (0f, 30f));
            float prev = float.MaxValue;
            for (int t = 0; t < StripHop.Tiers.Length; t++)
            {
                var spots = StripHop.Spots((0f, 1f), line, 6f, 0f, 0.6f, t);
                Assert.NotEmpty(spots);
                float first = spots[0].z - 1f;
                Assert.True(first <= prev + 1e-4f);
                Assert.True(first >= StripHop.MinStripHop - 1e-4f);
                prev = first;
            }
        }

        [Fact]
        public void StallTierAdvancesWithRefusals()
        {
            var s = new StripStall();
            Assert.Equal(0, s.StartTier);
            s.Refused();
            Assert.Equal(1, s.StartTier);
            s.Reset();
            Assert.Equal(0, s.StartTier);
        }

        [Fact]
        public void LeadInAndLeadOutComeFromTheRouteSamples()
        {
            var r = Route(Open(), Open(), Open(), Narrow(), Narrow(), Narrow(), Narrow(), Narrow(), Open(), Open());
            var strip = Assert.Single(BridgeStrip.Find(r, out _));
            Assert.Equal(3, strip.LeadIn.Count);
            Assert.Equal(2, strip.LeadOut.Count);
            var g = strip.Guide;
            Assert.Equal(strip.LeadIn.Count + strip.Centre.Count + strip.LeadOut.Count, g.Count);
            for (int i = 1; i < g.Count; i++) Assert.True(g[i].z > g[i - 1].z);
        }

        [Fact]
        public void BridgeLogLinesHaveTheAgreedFormat()
        {
            Assert.Equal("Slime on a bridge (Scout): hop 3 of 9, strip width 1.2 m", BridgeStrip.OnBridgeLine("Scout", 3, 9, 1.2f));
            Assert.Equal("Slime bridge hop refused (Scout): NoFloor", BridgeStrip.HopRefusedLine("Scout", "NoFloor"));
            Assert.Equal((3, 9), StripHop.HopCount(2f, 7f, 1f));
        }

        [Fact]
        public void LeadOutRunsPastTheFirstOpenGroundOfA2p5mStrip()
        {
            var narrow = (1.25f, 1.25f, true, true); // 2.5 m strip
            var r = Route(Open(), Open(), narrow, narrow, narrow, narrow, narrow, Open(), Open(), Open(), Open(), Open(), Open());
            var strip = Assert.Single(BridgeStrip.Find(r, out _));
            // First open sample is 1 m after the strip; the lead-out goes LeadOutPast (3 m) past it.
            Assert.Equal(4, strip.LeadOut.Count);
            Assert.Equal(2.5f, strip.Narrowest, 3);
        }

        [Theory]
        [InlineData(2.5f)]
        [InlineData(1.2f)]
        public void StripBodyNeverExceedsTheAgentRadiusPlusMargin(float width)
        {
            Assert.True(StripHop.BodyRadiusOnStrip(0.9f, width, 0.5f) <= 0.5f + BridgeStrip.BodyMargin + 1e-4f);
        }
    }
}
