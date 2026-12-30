using System;
using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;
using static GoodForBusiness.Logic.SlimeShape;

namespace GoodForBusiness.Tests
{
    /// <summary>The owner's looks: band and pattern functions, and that no band crosses the eye rows.</summary>
    public class SlimeLookTests
    {
        private static readonly SlimeType[] Kinds = Enum.GetValues(typeof(SlimeType)).Cast<SlimeType>().Where(k => k != SlimeType.None).ToArray();

        private static (float, float, float) Col(SlimeType k, float v, float u) => SlimeShape.BodyColor(k, v, u);

        [Fact]
        public void EquipmentHasOneThinWhiteStripeLow()
        {
            int white = 0;
            for (int i = 0; i <= 100; i++)
            {
                var c = Col(SlimeType.Equipment, i / 100f, 0.3f);
                if (c.Item1 > 0.9f) { white++; Assert.InRange(i / 100f, SlimeShape.LowV0, SlimeShape.LowV1); }
            }
            Assert.InRange(white, 1, 3);
            Assert.Equal((0.25f, 0.5f, 1f), Col(SlimeType.Equipment, 0.9f, 0.3f));
        }

        [Fact]
        public void BeeStripesAreTwoOnTheBrowAndOneLowAndNoneAcrossTheEyes()
        {
            int bands = 0; bool prev = false;
            for (int i = 0; i <= 1000; i++)
            {
                float v = i / 1000f;
                bool on = SlimeShape.BeeStripe(v);
                if (on && !prev) bands++;
                prev = on;
                if (on) Assert.False(v >= SlimeShape.EyeV0 && v <= SlimeShape.EyeV1, "stripe at " + v);
            }
            Assert.Equal(3, bands);
            Assert.Equal((0.05f, 0.05f, 0.05f), Col(SlimeType.BeeLover, 0.82f, 0.3f));
            Assert.Equal((1f, 0.85f, 0.1f), Col(SlimeType.BeeLover, 0.6f, 0.3f));
        }

        [Fact]
        public void MedicFrostingDripsLowerAndUnevenButStaysAboveTheEyes()
        {
            float min = 9f, max = -9f;
            for (int i = 0; i < 2000; i++)
            {
                float e = SlimeShape.DrippyFrostingEdge(i / 2000f);
                min = Math.Min(min, e); max = Math.Max(max, e);
            }
            Assert.True(min >= SlimeShape.EyeV1 + 0.01f, "drips reach " + min);
            Assert.True(max - min > 0.08f, "uneven");
            Assert.True(min < SlimeShape.FrostingEdge(0.25f) - 0.05f, "lower than the old edge");
        }

        [Fact]
        public void MedicHasFiveOrSixSprinklesOnTheFrostingAndACreamLine()
        {
            var found = new System.Collections.Generic.HashSet<int>();
            for (int y = 0; y < 512; y++)
                for (int x = 0; x < 1024; x++)
                {
                    float u = (x + 0.5f) / 1024f, v = (y + 0.5f) / 512f;
                    int s = SlimeShape.Sprinkle(u, v);
                    if (s < 0) continue;
                    found.Add(s);
                    Assert.True(v >= SlimeShape.DrippyFrostingEdge(u), "sprinkle off the frosting at " + u + "," + v);
                    Assert.Equal(SlimeShape.SprinkleColor(s), Col(SlimeType.Medic, v, u));
                }
            Assert.InRange(found.Count, 5, 6);
            Assert.True(found.Select(SlimeShape.SprinkleColor).Distinct().Count() >= 5);
            Assert.Equal((1f, 0.96f, 0.82f), Col(SlimeType.Medic, 0.43f, 0.5f));
        }

        [Fact]
        public void OlivePorterHasTwoShoulderStrapsClearOfEveryExpression()
        {
            Assert.Equal((0.54f, 0.60f, 0.36f), Col(SlimeType.Porter, 0.43f, 0f));
            Assert.Equal((0.29f, 0.33f, 0.19f), Col(SlimeType.Porter, 0.5f, 0.157f));
            var emotions = Enum.GetValues<SlimeEmotion>();
            for (float v = 0.38f; v < 0.81f; v += 0.01f)
            {
                double width = 0;
                for (int i = 0; i < 512; i++)
                {
                    float u = (i + 0.5f) / 1024f;
                    bool strap = SlimeShape.ShoulderStrap(u, v);
                    Assert.Equal(strap, SlimeShape.ShoulderStrap(1f - u, v));
                    if (!strap) continue;
                    // Front projection x = sin(pi v) sin(2 pi u), as a fraction of diameter.
                    width += Math.Sin(Math.PI * v) * Math.Cos(2 * Math.PI * u) * Math.PI / 1024;
                    float x = 0.5f - u / SlimeShape.FaceWidth;
                    float y = (v - SlimeShape.FaceV0) / (SlimeShape.FaceV1 - SlimeShape.FaceV0);
                    Assert.False(SlimeShape.IsOpenMouth(x, y));
                    foreach (var emotion in emotions)
                        Assert.False(SlimeShape.IsFaceFeature(x, y, emotion, highlight: false));
                }
                Assert.InRange(width, 0.05, 0.075);
            }
        }

        [Fact]
        public void OnlyClassicBodiesCanBeTransparent()
        {
            foreach (var k in Kinds)
            {
                Assert.False(SlimeShape.IsSeeThrough(k));
                Assert.Equal(1f, SlimeShape.Opacity(k, 0.3f, 0.7f, 0f));
            }
            Assert.True(SlimeShape.IsSeeThrough(SlimeType.Porter, classic: true));
        }

        [Fact]
        public void ScavengerIsSolidGreyGreenWithADarkerBandAndAZipper()
        {
            var body = Col(SlimeType.Scavenger, 0.6f, 0.4f);
            var band = Col(SlimeType.Scavenger, 0.43f, 0.4f);
            Assert.True(band.Item1 < body.Item1 && band.Item2 < body.Item2);
            Assert.True(body.Item2 > body.Item1 && body.Item2 > body.Item3, "grey-green");
            Assert.True(SlimeShape.ZipperLine(0f, 0.9f));
            Assert.False(SlimeShape.ZipperLine(0f, 0.7f), "the zipper stops at the brow");
            Assert.False(SlimeShape.ZipperLine(0.3f, 0.9f));
            Assert.Equal(1f, SlimeShape.Opacity(SlimeType.Scavenger, 0.4f, 0.6f, 0f));
        }

        [Fact]
        public void CasinoJacketWrapsTheLowestFifthOfTheVisibleBody()
        {
            Assert.InRange(TuxTopV, 0.46f, 0.48f);
            for (int x = 0; x < 1024; x++)
            {
                float u = (x + 0.5f) / 1024;
                Assert.Equal(TuxPart.None, TuxAt(u, TuxTopV));
                if (FrontDistance(u) < 0.06f) continue;
                for (float v = LowV0; v < TuxTopV; v += 1f / 512)
                    Assert.Equal(TuxPart.Jacket, TuxAt(u, v));
            }
        }

        [Fact]
        public void CasinoShirtNarrowsBetweenTwoLapelsOnlyAtTheFront()
        {
            Assert.InRange(2 * ShirtHalfU, 0.6f * 0.11f * FaceWidth, 1.6f * 0.11f * FaceWidth);
            for (int y = 0; y < 512; y++)
            {
                float v = (y + 0.5f) / 512;
                float width = ShirtHalfU * (v - ShirtPointV) / (TuxTopV - ShirtPointV);
                for (int x = 0; x < 1024; x++)
                {
                    float u = (x + 0.5f) / 1024;
                    var part = TuxAt(u, v);
                    if (part == TuxPart.Shirt || part == TuxPart.Stud)
                    {
                        Assert.InRange(v, ShirtPointV, TuxTopV);
                        Assert.True(FrontDistance(u) < width);
                    }
                }
                if (v < 0.405f || v >= 0.43f) continue;
                foreach (float side in new[] { -1f, 1f })
                {
                    Assert.Equal(TuxPart.Shirt, TuxAt(side * (width - 0.0005f), v));
                    Assert.Equal(TuxPart.Lapel, TuxAt(side * (width + 0.001f), v));
                }
            }
        }

        [Fact]
        public void CasinoBowAndTwoStudsShowAgainstTheShirt()
        {
            Assert.Equal(TuxPart.BowTie, TuxAt(0f, 0.45f));
            Assert.Equal(TuxPart.BowEdge, TuxAt(0f, 0.459f));
            Assert.Equal(TuxPart.BowEdge, TuxAt(0f, 0.441f));
            foreach (float side in new[] { -1f, 1f })
            {
                Assert.Equal(TuxPart.BowTie, TuxAt(side * 0.025f, 0.46f));
                Assert.Equal(TuxPart.BowEdge, TuxAt(side * 0.03f, 0.45f));
            }
            foreach (float v in new[] { 0.412f, 0.425f })
            {
                Assert.Equal(TuxPart.Stud, TuxAt(0f, v));
                Assert.Equal(SlimeDecor.Rgb(DecorColor.Gold), Col(SlimeType.Casino, v, 0f));
                Assert.Equal((0.96f, 0.95f, 0.92f), Col(SlimeType.Casino, v, 0.004f));
            }
        }

        [Fact]
        public void CasinoLeavesEveryEyeAndMouthTexelRed()
        {
            const float height = FaceV1 - FaceV0;
            foreach (var emotion in Enum.GetValues<SlimeEmotion>())
            foreach (bool open in new[] { false, true })
            for (int y = 0; y < 512; y++)
            for (int x = -154; x < 154; x++)
            {
                float u = (x + 0.5f) / 1024, v = (y + 0.5f) / 512;
                float coverage = FaceCoverage(u / FaceWidth + 0.5f, (v - FaceV0) / height,
                    0.5f / 1024 / FaceWidth, 0.5f / 512 / height, emotion, open);
                if (coverage > 0f)
                    Assert.Equal((0.62f, 0.06f, 0.1f), Col(SlimeType.Casino, v, u < 0f ? u + 1f : u));
            }
        }

        [Fact]
        public void CasinoHasSevenWhiteDiamondsAboveTheJacketClearOfTheFace()
        {
            int diamonds = 0;
            for (int x = 0; x < 1024; x++)
            {
                float u = (x + 0.5f) / 1024;
                if (DiamondPip(u, PipRowV) && !DiamondPip(u - 1f / 1024, PipRowV)) diamonds++;
                for (int y = 0; y < 512; y++)
                {
                    float v = (y + 0.5f) / 512;
                    if (!DiamondPip(u, v)) continue;
                    Assert.InRange(v, TuxTopV, TuxTopV + 0.09f);
                    Assert.True(FrontDistance(u) >= EyeHalfU);
                    Assert.Equal((0.96f, 0.95f, 0.92f), Col(SlimeType.Casino, v, u));
                }
            }
            Assert.Equal(7, diamonds);
            Assert.True(DiamondPip(0.522f, PipRowV));
            Assert.True(DiamondPip(0.5f, PipRowV - 0.03f));
            Assert.False(DiamondPip(0.522f, PipRowV - 0.03f));
        }

        [Theory]
        [InlineData(0.5f, 0.43f)]
        [InlineData(0f, 0.45f)]
        [InlineData(0.004f, 0.425f)]
        [InlineData(0f, 0.412f)]
        [InlineData(0.5f, PipRowV)]
        public void DeadCasinoKeepsTheTintedTuxAndDiamonds(float u, float v)
        {
            Assert.Equal(DeadTint(Col(SlimeType.Casino, v, u)), BodyColor(SlimeType.Casino, v, u, SlimeEmotion.Dead));
        }

        [Fact]
        public void HazardBandAlternatesYellowAndBlackDiagonals()
        {
            Assert.False(SlimeShape.HazardBand(0.7f));
            Assert.Equal((1f, 0.45f, 0.05f), Col(SlimeType.Distraction, 0.7f, 0.3f));
            int black = 0, yellow = 0;
            for (int i = 0; i < 200; i++)
            {
                var c = Col(SlimeType.Distraction, 0.43f, i / 200f);
                if (c.Item1 < 0.1f) black++; else { yellow++; Assert.Equal((1f, 0.85f, 0.1f), c); }
            }
            Assert.InRange(black, 70, 130); Assert.InRange(yellow, 70, 130);
            // Diagonal: the stripe moves with height.
            Assert.NotEqual(SlimeShape.HazardBlack(0.3f, 0.41f), SlimeShape.HazardBlack(0.3f, 0.41f + 0.5f / 6f));
            for (int i = 0; i <= 100; i++) Assert.NotEqual((0.2f, 0.95f, 1f), Col(SlimeType.Distraction, i / 100f, 0.3f));
        }

        [Fact]
        public void ForagerWeaveHasLevelLinesAndStaggeredUprights()
        {
            Assert.Equal(SlimeShape.WeaveKind.Level, SlimeShape.Weave(0.31f, 0.02f / SlimeShape.WeaveRows));
            float rowA = 0.5f / SlimeShape.WeaveRows, rowB = 1.5f / SlimeShape.WeaveRows; // the middle of two neighbouring rows
            var uprightsA = Enumerable.Range(0, 1000).Where(i => SlimeShape.Weave(i / 1000f, rowA) == SlimeShape.WeaveKind.Upright).Select(i => i / 1000f).ToList();
            var uprightsB = Enumerable.Range(0, 1000).Where(i => SlimeShape.Weave(i / 1000f, rowB) == SlimeShape.WeaveKind.Upright).Select(i => i / 1000f).ToList();
            Assert.NotEmpty(uprightsA); Assert.NotEmpty(uprightsB);
            Assert.DoesNotContain(uprightsA.First(), uprightsB);
            Assert.InRange(Math.Abs(uprightsB.First() - uprightsA.First()), 0.01f, 0.03f); // half a cell of 1/24
            Assert.Equal(1f, SlimeShape.Opacity(SlimeType.Forager, 0.3f, 0.5f, 0f));
        }

        [Fact]
        public void ForagerRimIsDarkerAndAboveTheEyes()
        {
            Assert.True(SlimeShape.BasketRim(0.83f));
            Assert.True(0.80f > SlimeShape.EyeV1);
            var rim = Col(SlimeType.Forager, 0.83f, 0.3f);
            var body = Col(SlimeType.Forager, 0.6f, 0.3f);
            Assert.True(rim.Item1 < body.Item1);
        }

        private static (float, float, float) Base(SlimeType k) => Col(k, 0.6f, 0.5f);

        [Fact]
        public void NoBandCrossesTheEyeRowsInTheFaceColumns()
        {
            // Rescue keeps its diagonal silk stripe and the Forager its weave, as the table says. Porter straps have their own face test above.
            foreach (var k in Kinds.Where(k => k != SlimeType.Rescue && k != SlimeType.Forager && k != SlimeType.Porter))
            {
                // Sample at the front. A Casino diamond sits on the back at this height.
                var baseColor = Col(k, SlimeShape.EyeV0 + 0.01f, 0f);
                for (float v = SlimeShape.EyeV0; v <= SlimeShape.EyeV1; v += 0.005f)
                    for (float du = -SlimeShape.EyeHalfU; du <= SlimeShape.EyeHalfU; du += 0.01f)
                        Assert.True(baseColor.Equals(Col(k, v, du < 0f ? 1f + du : du)), k + " has a band at v " + v + " u " + du);
            }
        }

        [Fact]
        public void LowBandsStayBetweenTheFlatBottomAndTheMouth()
        {
            Assert.True(SlimeShape.LowV0 > 0.387f, "above the flat bottom");
            Assert.True(SlimeShape.LowV1 < 0.484f, "below the open mouth");
            for (float v = 0f; v < 1f; v += 0.002f)
            {
                if (SlimeShape.ScavengerBand(v) || SlimeShape.HazardBand(v))
                    Assert.InRange(v, SlimeShape.LowV0 - 0.011f, SlimeShape.LowV1 + 0.001f);
            }
        }

        [Fact]
        public void ClassicLooksAreTheOldLooks()
        {
            Assert.Equal((0.96f, 0.95f, 0.92f), BodyColor(SlimeType.Casino, 0.25f, 0f, classic: true));
            Assert.Equal((0.62f, 0.06f, 0.1f), BodyColor(SlimeType.Casino, 0.43f, 0f, classic: true));
            Assert.Equal((0.62f, 0.06f, 0.1f), BodyColor(SlimeType.Casino, 0.6f, 0f, classic: true));
            Assert.Equal((0.2f, 0.95f, 1f), SlimeShape.BodyColor(SlimeType.Distraction, 0.33f, 0.3f, classic: true));
            Assert.Equal((0.78f, 0.82f, 0.72f), SlimeShape.BodyColor(SlimeType.Scavenger, 0.5f, 0.3f, classic: true));
            Assert.Equal((0.36f, 0.48f, 0.2f), SlimeShape.BodyColor(SlimeType.Forager, 0.5f, 0.3f, classic: true));
            Assert.Equal(SlimeShape.PorterBodyAlpha, SlimeShape.Opacity(SlimeType.Forager, 0.3f, 0.5f, 0f, classic: true));
            Assert.Equal(SlimeShape.PorterBodyAlpha, SlimeShape.Opacity(SlimeType.Scavenger, 0.3f, 0.5f, 0f, classic: true));
            Assert.True(SlimeShape.IsSeeThrough(SlimeType.Forager, classic: true));
            Assert.Equal(SlimeShape.ClassicBodyColor(SlimeType.BeeLover, 0.05f), SlimeShape.BodyColor(SlimeType.BeeLover, 0.05f, 0f, classic: true));
        }

        [Fact]
        public void EveryKindLooksDifferentFromEveryOther()
        {
            foreach (var a in Kinds)
                foreach (var b in Kinds.Where(b => b > a))
                    Assert.NotEqual(Base(a), Base(b));
        }

        [Fact]
        public void DeadTintGreysAndDarkens()
        {
            var c = SlimeShape.BodyColor(SlimeType.Casino, 0.6f, 0.5f, SlimeEmotion.Happy);
            var d = SlimeShape.BodyColor(SlimeType.Casino, 0.6f, 0.5f, SlimeEmotion.Dead);
            Assert.Equal(SlimeShape.DeadTint(c), d);
            Assert.True(d.Item1 < c.Item1);
        }
    }
}
