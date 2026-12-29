using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class BodyClearTests
    {
        private const float R = 3f;
        private static ColliderFacts Solid(float extent = 6f) => new ColliderFacts { LargestExtent = extent };

        [Fact]
        public void ContainerBesideTheBodyBlocks()
        {
            // A container face 2.5 m from the axis at 1.0 m above the floor, inside the radius of 3 m.
            Assert.True(BodyClear.Blocks(Solid(), (2.5f, 1.0f, 0f), (0f, 0f), 0f, R, 0f));
        }

        [Fact]
        public void LayerDoesNotMatter()
        {
            // The facts carry no layer at all: a collider on Default counts the same as one on Room.
            Assert.True(BodyClear.Blocks(Solid(), (0f, 1.2f, 2.9f), (0f, 0f), 0f, R, 0f));
        }

        [Fact]
        public void MarginRefusesASpotThePlainTestAccepts()
        {
            Assert.False(BodyClear.Blocks(Solid(), (3.1f, 1.0f, 0f), (0f, 0f), 0f, R, 0f));
            Assert.True(BodyClear.Blocks(Solid(), (3.1f, 1.0f, 0f), (0f, 0f), 0f, R, BodyClear.PlanMargin));
        }

        [Fact]
        public void FloorSlabAndLowStepDoNotBlock()
        {
            Assert.False(BodyClear.Blocks(Solid(), (0f, 0f, 0f), (0f, 0f), 0f, R, BodyClear.PlanMargin));
            Assert.False(BodyClear.Blocks(Solid(), (1f, 0.3f, 0f), (0f, 0f), 0f, R, BodyClear.PlanMargin));
        }

        [Fact]
        public void TriggerItemAndSmallDebrisDoNotBlock()
        {
            var at = (1f, 1f, 0f);
            Assert.False(BodyClear.Blocks(new ColliderFacts { IsTrigger = true, LargestExtent = 6f }, at, (0f, 0f), 0f, R, 0f));
            Assert.False(BodyClear.Blocks(new ColliderFacts { IsItem = true, LargestExtent = 6f }, at, (0f, 0f), 0f, R, 0f));
            Assert.False(BodyClear.Blocks(Solid(0.3f), at, (0f, 0f), 0f, R, 0f));
        }

        [Fact]
        public void SomethingAboveTheBodyDoesNotBlock()
        {
            Assert.False(BodyClear.Blocks(Solid(), (0f, 6.5f, 0f), (0f, 0f), 0f, R, 0f));
        }

        [Fact]
        public void SampleHeightsStayInsideTheBody()
        {
            foreach (float h in BodyClear.SampleHeights(R)) Assert.InRange(h, BodyClear.StepMeters, 2f * R);
        }

        [Fact]
        public void RefusedLineNamesColliderAndLayer()
        {
            Assert.Equal("Slime launch spot refused (Forager): overlaps ShippingContainer (3) (layer Default)", BodyClear.RefusedLine("Forager", "ShippingContainer (3)", "Default"));
        }

        [Fact]
        public void TallySolidNamesTheCollider()
        {
            var t = new RoofTally();
            t.AddSolid("ShippingContainer (3) (layer Default)");
            t.AddSolid("ShippingContainer (3) (layer Default)");
            Assert.Equal(2, t.Get(SpotRefusal.Solid));
            Assert.Contains("ShippingContainer (3) (layer Default) x2", t.Format());
        }
    }
}
