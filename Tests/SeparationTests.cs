using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SeparationTests
    {
        [Fact]
        public void HigherIdYieldsOnOverlap() => Assert.True(Separation.ShouldYield(5, 2, 0.1f, 0.2f, 0.2f));

        [Fact]
        public void LowerIdStays() => Assert.False(Separation.ShouldYield(2, 5, 0.1f, 0.2f, 0.2f));

        [Fact]
        public void TouchingIsNotOverlap() => Assert.False(Separation.ShouldYield(5, 2, 0.38f, 0.2f, 0.2f));

        [Fact]
        public void FarApartStays() => Assert.False(Separation.ShouldYield(5, 2, 2f, 0.2f, 0.2f));
    }
}
