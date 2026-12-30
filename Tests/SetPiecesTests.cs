using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SetPiecesTests
    {
        [Fact]
        public void CasinoBeerIsTheBar() => Assert.Equal("the Lethal Casino bar", SetPieces.Of("LethalCasino.Custom.CasinoBeer"));

        [Fact]
        public void OtherTypesAndNullAreNoSetPiece()
        {
            Assert.Null(SetPieces.Of("PhysicsProp"));
            Assert.Null(SetPieces.Of(null));
        }
    }
}
