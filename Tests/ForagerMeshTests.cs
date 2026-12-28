using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ForagerMeshTests
    {
        [Fact]
        public void LeavesAndBerriesStayInsideTheBody()
        {
            Assert.NotEmpty(ForagerMesh.Leaves);
            Assert.NotEmpty(ForagerMesh.Berries);
            foreach (var l in ForagerMesh.Leaves) Assert.True(ForagerMesh.Reach(l) < 0.9f, "leaf " + ForagerMesh.Reach(l));
            foreach (var b in ForagerMesh.Berries) Assert.True(ForagerMesh.Reach(b) < 0.9f, "berry " + ForagerMesh.Reach(b));
        }

        [Fact]
        public void ThereAreAFewLeavesAndSmallBerries()
        {
            Assert.InRange(ForagerMesh.Leaves.Count, 3, 4);
            Assert.Equal(3, ForagerMesh.Berries.Count);
            foreach (var b in ForagerMesh.Berries) Assert.InRange(b.Radius, 0.04f, 0.1f);
        }
    }
}
