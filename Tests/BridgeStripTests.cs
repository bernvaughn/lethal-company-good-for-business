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

        // The Rockwell deck: floor out to 2.0 m from the route, then nothing.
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
        }

        // Log numbers: a 1.2 m strip, slime radius 0.8 to 0.9, agent radius 0.5.
        [Fact]
        public void LeadInAndLeadOutComeFromTheRouteSamples()
        {
            var r = Route(Open(), Open(), Open(), Narrow(), Narrow(), Narrow(), Narrow(), Narrow(), Open(), Open());
            var strip = Assert.Single(BridgeStrip.Find(r, out _));
            Assert.Equal(3, strip.LeadIn.Count);
            Assert.Equal(2, strip.LeadOut.Count);
            Assert.True(strip.LeadIn[strip.LeadIn.Count - 1].z < strip.Start.z);
            Assert.True(strip.LeadOut[0].z > strip.End.z);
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

        [Fact]
        public void KeptLineHasTheAgreedFormat()
        {
            Assert.Equal("Walk map: 2 bridge strip(s) kept, narrowest 1.4 m", BridgeStrip.KeptLine(2, 1.4f, 0));
        }
    }
}
