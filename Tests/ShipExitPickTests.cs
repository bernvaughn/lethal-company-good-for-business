using System.Collections.Generic;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class ShipExitPickTests
    {
        private static ExitCandidate Good(string source, float x = -7.5f, float z = -5f, float nx = -1f, float nz = 0f, float door = 0f) => new ExitCandidate
        {
            Source = source, Threshold = new P3(x, 0f, z), NormalX = nx, NormalZ = nz,
            JambLeft = 0.8f, JambRight = 0.8f, Floor = 0f, Top = 2.5f, DoorDistance = door,
        };

        [Fact]
        public void GoodCandidatePasses()
        {
            var c = Good("a");
            Assert.Null(ExitPick.Check(c));
            Assert.Equal(ExitPick.RuleCount, c.Passed);
        }

        [Fact]
        public void PointInWallIsRejected()
        {
            var c = Good("a");
            c.InWall = true;
            Assert.Equal("inside a wall", ExitPick.Check(c));
        }

        [Fact]
        public void BlockedLineIsNoOpening()
        {
            var c = Good("a");
            c.Blocker = "WallIn";
            Assert.StartsWith("no opening", ExitPick.Check(c));
        }

        [Fact]
        public void MissingJambIsRejected()
        {
            var l = Good("a"); l.JambLeft = null;
            Assert.Equal("no jamb on the left", ExitPick.Check(l));
            var r = Good("b"); r.JambRight = 5f;
            Assert.Equal("no jamb on the right", ExitPick.Check(r));
        }

        [Fact]
        public void WidthOutOfRangeIsRejected()
        {
            var c = Good("a"); c.JambLeft = 0.2f; c.JambRight = 0.2f;
            Assert.StartsWith("width", ExitPick.Check(c));
        }

        [Fact]
        public void NormalWithinFifteenDegreesPasses()
        {
            Assert.Null(ExitPick.Check(Good("a", nx: -1f, nz: 0.25f)));   // 14.0 deg
            Assert.NotNull(ExitPick.Check(Good("b", nx: -1f, nz: 0.29f)));  // 16.2 deg
        }

        [Fact]
        public void DiagonalNormalIsRejected()
        {
            var c = Good("a", nx: -0.83f, nz: -0.55f);
            Assert.StartsWith("normal", ExitPick.Check(c));
        }

        [Fact]
        public void TwoValidOpeningsTheOneMostAgreeWithWins()
        {
            var list = new List<ExitCandidate>
            {
                Good("far", x: 4f, z: 8f, door: 0f),
                Good("a", x: -7.5f, z: -5f, door: 3f),
                Good("b", x: -7.6f, z: -5.2f, door: 3f),
            };
            int i = ExitPick.Choose(list, out var warn);
            Assert.Null(warn);
            Assert.NotEqual(0, i);
        }

        [Fact]
        public void TieGoesToTheOneNearerTheDoorObject()
        {
            var list = new List<ExitCandidate>
            {
                Good("a", x: 4f, z: 8f, door: 9f),
                Good("b", x: -7.5f, z: -5f, door: 1f),
            };
            Assert.Equal(1, ExitPick.Choose(list, out _));
        }

        [Fact]
        public void BadCandidatesAreSkippedWhenAGoodOneExists()
        {
            var bad = Good("bad", door: 0f); bad.InWall = true;
            var list = new List<ExitCandidate> { bad, Good("ok", x: 1f, door: 5f) };
            Assert.Equal(1, ExitPick.Choose(list, out var warn));
            Assert.Null(warn);
        }

        [Fact]
        public void NonePassesReturnsMinusOneAndWarns()
        {
            var a = Good("a"); a.InWall = true;
            var b = Good("b", nx: -0.83f, nz: -0.55f);
            var list = new List<ExitCandidate> { a, b };
            Assert.Equal(-1, ExitPick.Choose(list, out var warn));
            Assert.NotNull(warn);
        }

        [Fact]
        public void PassingOutsideDoorPointWinsFirst()
        {
            var list = new List<ExitCandidate>
            {
                Good("a", x: 4f, z: 8f, door: 0f),
                Good("b", x: 4.1f, z: 8f, door: 0f),
                Good("outside door point", x: -7f, z: -6.6f, door: 9f),
            };
            Assert.Equal(2, ExitPick.Choose(list, out _));
        }

        [Fact]
        public void RawDiagonalNormalIsRejectedEvenWhenSnapped()
        {
            var c = Good("a");
            c.RawNormalX = -0.79f; c.RawNormalZ = -0.62f;
            Assert.StartsWith("normal", ExitPick.Check(c));
        }

        [Fact]
        public void EmptyListChoosesNothing() => Assert.Equal(-1, ExitPick.Choose(new List<ExitCandidate>(), out _));
    }
}
