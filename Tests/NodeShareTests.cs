using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class NodeShareTests
    {
        private static readonly (float x, float z) From = (0f, 0f);
        private static readonly (float x, float z) Next = (2f, 0f);
        private static List<(float, float, float)> At(float x, float z) => new List<(float, float, float)> { (x, z, 1f) };

        [Fact] public void FreeNode_Go() =>
            Assert.Equal(NodeChoice.Go, NodeShare.Choose(From, Next, new List<(float, float)>(), At(9f, 9f), 1f).kind);

        [Fact] public void TakenNode_PicksTheFreeAlternateNearestIt()
        {
            var alts = new List<(float, float)> { (0f, 3f), (1.5f, 1.5f) };
            var (kind, i) = NodeShare.Choose(From, Next, alts, new List<(float, float, float)> { (2f, 0.2f, 0.3f) }, 0.3f);
            Assert.Equal(NodeChoice.Alternate, kind);
            Assert.Equal(1, i);
        }

        [Fact] public void ReservedLandingCountsAsTaken() =>
            Assert.NotEqual(NodeChoice.Go, NodeShare.Choose(From, Next, new List<(float, float)>(), At(2f, 0f), 1f).kind);

        [Fact] public void TakenAndNoAlternate_NearSlime_BacksOffWhenAFarSpotExists()
        {
            var alts = new List<(float, float)> { (-3f, 0f) };
            var (kind, i) = NodeShare.Choose(From, Next, alts, At(2f, 0f), 1f);
            Assert.Equal(NodeChoice.BackOff, kind);
            Assert.Equal(0, i);
        }

        [Fact] public void TakenAndFarAway_Waits() =>
            Assert.Equal(NodeChoice.Wait, NodeShare.Choose((-20f, 0f), Next, new List<(float, float)>(), At(2f, 0f), 1f).kind);
    }
}
