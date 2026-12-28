using System;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class OrbitTumbleTests
    {
        [Fact]
        public void SameIdSameSpecAndRotation()
        {
            var a = OrbitTumble.For(42); var b = OrbitTumble.For(42);
            Assert.Equal(a.Axis, b.Axis);
            Assert.Equal(OrbitTumble.Rotation(a, 12.5, 1f), OrbitTumble.Rotation(b, 12.5, 1f));
        }

        [Fact]
        public void DifferentIdsDiffer()
        {
            var a = OrbitTumble.For(1); var b = OrbitTumble.For(2);
            Assert.NotEqual(a.Axis, b.Axis);
            Assert.NotEqual(a.PeriodSeconds, b.PeriodSeconds);
            Assert.NotEqual(a.Phase, b.Phase);
        }

        [Fact]
        public void SpecIsInRange()
        {
            for (ulong id = 0; id < 500; id++)
            {
                var s = OrbitTumble.For(id);
                Assert.InRange(s.PeriodSeconds, 10f, 40f);
                Assert.True(Math.Abs(s.Axis.y) <= 0.8f + 1e-4f);
                var r = OrbitTumble.Rotation(s, id * 3.7, 1f);
                Assert.Equal(1f, r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w, 4);
            }
        }

        [Fact]
        public void SpeedScalesAngle()
        {
            var s = OrbitTumble.For(7);
            float one = OrbitTumble.Angle(s, 1.0, 1f), two = OrbitTumble.Angle(s, 1.0, 2f);
            float d1 = one - s.Phase, d2 = two - s.Phase;
            Assert.Equal(d1 * 2f, d2, 3);
        }

        [Fact]
        public void WantedNeedsEnabledSpeedAndSettled()
        {
            Assert.True(OrbitTumble.Wanted(true, 1f, true));
            Assert.False(OrbitTumble.Wanted(false, 1f, true));
            Assert.False(OrbitTumble.Wanted(true, 0f, true));
            Assert.False(OrbitTumble.Wanted(true, 1f, false));
        }

        [Fact]
        public void DriftedAxisStaysNearBase()
        {
            var s = OrbitTumble.For(9);
            for (double t = 0; t < 300; t += 1.3)
            {
                var a = OrbitTumble.AxisAt(s, t);
                float dot = a.x * s.Axis.x + a.y * s.Axis.y + a.z * s.Axis.z;
                Assert.True(dot > Math.Cos(25 * Math.PI / 180));
            }
        }

        [Fact]
        public void WeightEasesOutInOneSecondWithoutJumps()
        {
            float w = 1f; float dt = 1f / 60f; float t = 0;
            while (w > 0f)
            {
                float n = OrbitTumble.Step(w, false, dt);
                Assert.True(w - n <= dt / OrbitTumble.EaseOutSeconds + 1e-5f);
                w = n; t += dt;
            }
            Assert.InRange(t, 0.9f, OrbitTumble.EaseOutSeconds + 0.05f);
        }

        [Fact]
        public void OrbitMathIsUnchangedByTumble()
        {
            var o = new OrbitSlot(1f, 30f, 0.5f, 3f, 0.7f);
            var before = OrbitFloat.Position(o, 10.0f);
            OrbitTumble.Rotation(OrbitTumble.For(3), 10.0, 1f);
            Assert.Equal(before, OrbitFloat.Position(o, 10.0f));
        }
    }
}
