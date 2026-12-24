using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class SlimeSizeTests
    {
        [Theory]
        [InlineData(0.0, 0.80f)]
        [InlineData(0.5, 1.00f)]
        [InlineData(1.0, 1.20f)]
        public void RollRange(double r, float expected) => Assert.Equal(expected, SlimeSize.Roll(20, r), 3);

        [Theory]
        [InlineData(0.0)]
        [InlineData(0.7)]
        [InlineData(1.0)]
        public void ZeroVariationGivesOne(double r) => Assert.Equal(1f, SlimeSize.Roll(0, r));

        [Fact]
        public void VariationClamps()
        {
            Assert.Equal(1f, SlimeSize.Roll(-10, 0.0));
            Assert.Equal(0.5f, SlimeSize.Roll(500, 0.0), 3);
            Assert.Equal(1.5f, SlimeSize.Roll(500, 1.0), 3);
        }

        [Theory]
        [InlineData(0.5f)]
        [InlineData(0.8f)]
        [InlineData(1.0f)]
        [InlineData(1.2f)]
        [InlineData(1.5f)]
        public void EncodeDecodeRoundTrip(float f) => Assert.Equal(f, SlimeSize.Decode(SlimeSize.Encode(f)), 3);

        [Fact]
        public void RolledValuesSurviveEncoding()
        {
            for (int i = 0; i <= 100; i++)
            {
                float f = SlimeSize.Roll(20, i / 100.0);
                Assert.Equal(f, SlimeSize.Decode(SlimeSize.Encode(f)));
            }
        }

        [Fact]
        public void CodeZeroIsOne() => Assert.Equal(1f, SlimeSize.Decode(0));

        [Fact]
        public void EncodeFitsSevenBits()
        {
            Assert.InRange(SlimeSize.Encode(100f), 1, 127);
            Assert.InRange(SlimeSize.Encode(0.01f), 1, 127);
        }

        [Theory]
        [InlineData(float.NaN, 1f)]
        [InlineData(0f, 1f)]
        [InlineData(-1f, 1f)]
        [InlineData(2f, 1.5f)]
        [InlineData(0.1f, 0.5f)]
        [InlineData(1.1f, 1.1f)]
        public void Sanitize(float input, float expected) => Assert.Equal(expected, SlimeSize.Sanitize(input), 3);

        private static readonly float[] Stages = { 1f, 2f, 4f };

        [Fact]
        public void BraveryCappedAtNextStage() => Assert.Equal(2.5f, SlimeSize.Bravery(new[] { 1f, 2f, 2.5f }, 1, 1.5f));

        [Fact]
        public void BraveryFlooredAtStageBelow() => Assert.Equal(1f, SlimeSize.Bravery(Stages, 1, 0.5f));

        [Fact]
        public void BraveryScalesInside() => Assert.Equal(2.4f, SlimeSize.Bravery(Stages, 1, 1.2f), 3);

        [Fact]
        public void BraveryOpenEnds()
        {
            Assert.Equal(0.5f, SlimeSize.Bravery(Stages, 0, 0.5f), 3);
            Assert.Equal(6f, SlimeSize.Bravery(Stages, 2, 1.5f), 3);
            Assert.Equal(6f, SlimeSize.Bravery(Stages, 9, 1.5f), 3);
        }

        [Fact]
        public void DoorClamp()
        {
            Assert.Equal(1.9f, SlimeSize.ClampForDoor(3f, true, 2f), 3);
            Assert.Equal(1f, SlimeSize.ClampForDoor(1f, true, 2f), 3);
            Assert.Equal(2.1f, SlimeSize.ClampForDoor(1f, false, 2f), 3);
            Assert.Equal(5f, SlimeSize.ClampForDoor(5f, false, 2f), 3);
            Assert.Equal(3f, SlimeSize.ClampForDoor(3f, true, 0f), 3);
        }
    }
}
