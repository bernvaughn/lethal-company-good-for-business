using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class NapRulesTests
    {
        private static NapInput Calm() => new NapInput { GrownOrTooBig = true, Alive = true, PlanResting = true };

        [Fact]
        public void CalmGrownSlimeMayNap() => Assert.True(NapRules.MayNap(Calm()));

        [Fact]
        public void EachBlockerStopsTheNap()
        {
            var cases = new System.Func<NapInput, NapInput>[]
            {
                i => { i.GrownOrTooBig = false; return i; }, i => { i.Alive = false; return i; },
                i => { i.Captured = true; return i; }, i => { i.Held = true; return i; }, i => { i.SeatRider = true; return i; },
                i => { i.EatShow = true; return i; }, i => { i.FedRecently = true; return i; },
                i => { i.PlanResting = false; return i; }, i => { i.HopInFlight = true; return i; },
                i => { i.HasJobOrTrip = true; return i; }, i => { i.Fleeing = true; return i; }, i => { i.Launching = true; return i; },
                i => { i.InShaft = true; return i; }, i => { i.Recall = true; return i; }, i => { i.ShipInTransit = true; return i; },
                i => { i.Dancing = true; return i; }, i => { i.CasinoOrCookingBusy = true; return i; },
                i => { i.MonsterInside = true; return i; }, i => { i.PlayerInside = true; return i; },
                i => { i.OverlapsSlime = true; return i; }, i => { i.InKeepClear = true; return i; },
            };
            foreach (var c in cases) Assert.False(NapRules.MayNap(c(Calm())));
        }

        [Fact]
        public void OverlapsUsesTheSeparationTest()
        {
            Assert.True(NapRules.Overlaps(0f, 0f, 1f, 1f));
            Assert.True(NapRules.Overlaps(0.5f, 0f, 1f, 1f));
            Assert.False(NapRules.Overlaps(2f, 0f, 1f, 1f));
            Assert.False(NapRules.Overlaps(1.98f, 0f, 1f, 1f)); // inside the tolerance
            Assert.False(NapRules.Overlaps(0f, 0f, 0f, 0f));
            Assert.False(NapRules.Overlaps(0f, 0f, -1f, -1f));
        }

        [Fact]
        public void AnyPointInsideTheBodyBlocksAndWakes()
        {
            for (float d = 0f; d <= 2f; d += 0.25f)
            {
                Assert.True(NapRules.PlayerBlocksNap(d, 0f, 2f));
                Assert.True(NapRules.PlayerWakes(0f, d, 2f));
            }
        }

        [Fact]
        public void PlayerWakeUsesBodySurface()
        {
            Assert.True(NapRules.PlayerWakes(4f, 0f, 0f));
            Assert.False(NapRules.PlayerWakes(4.5f, 0f, 0f));
            Assert.True(NapRules.PlayerWakes(6f, 0f, 2f));
            Assert.False(NapRules.PlayerWakes(6.5f, 0f, 2f));
        }

        [Fact]
        public void NapStartBlockerIsWiderThanWake()
        {
            Assert.True(NapRules.PlayerBlocksNap(5f, 0f, 0f));
            Assert.False(NapRules.PlayerWakes(5f, 0f, 0f));
        }

        [Fact]
        public void LandedOnTestsFlatDiscs()
        {
            Assert.True(NapRules.LandedOn(1f, 1f, 1f, 1f));
            Assert.False(NapRules.LandedOn(3f, 0f, 1f, 1f));
        }

        [Fact]
        public void MonsterWakeAtTurnBackDistance()
        {
            Assert.True(NapRules.MonsterWakes(10f, 12f));
            Assert.False(NapRules.MonsterWakes(13f, 12f));
        }

        [Fact]
        public void RestSecondsStaysInRange()
        {
            Assert.Equal(NapRules.RestMin, NapRules.RestSeconds(-1f));
            Assert.Equal(NapRules.RestMax, NapRules.RestSeconds(2f));
        }

        [Fact]
        public void ClockThresholdIsPerSlimeAndInRange()
        {
            var set = new System.Collections.Generic.HashSet<float>();
            for (ulong id = 1; id <= 50; id++)
            {
                var c = new NapClock(id);
                Assert.InRange(c.Threshold, NapRules.IdleMin, NapRules.IdleMax);
                set.Add(c.Threshold);
            }
            Assert.True(set.Count > 40);
        }

        [Fact]
        public void ClockDueAfterThresholdAndResetByBusy()
        {
            var c = new NapClock(7);
            Assert.False(c.Due(1000f));
            c.NoteIdle(10f);
            c.NoteIdle(15f); // a repeat keeps the first time
            Assert.False(c.Due(10f + c.Threshold - 0.1f));
            Assert.True(c.Due(10f + c.Threshold + 0.1f));
            c.NoteBusy();
            Assert.False(c.Due(1000f));
        }

        [Fact]
        public void WakeReasonsHaveText()
        {
            foreach (WakeReason r in System.Enum.GetValues(typeof(WakeReason))) Assert.False(string.IsNullOrEmpty(NapRules.Text(r)));
        }
    }

    public class NapWheelTests
    {
        [Fact]
        public void EachNapperGetsOneCheckPerPeriod()
        {
            const float dt = 1f / 60f;
            for (ulong id = 1; id <= 20; id++)
            {
                int checks = 0;
                for (int f = 0; f < 600; f++) if (NapWheel.Due(id, f * dt, (f + 1) * dt, 0.5f)) checks++;
                Assert.InRange(checks, 19, 21); // 10 s at one per 0.5 s
            }
        }

        [Fact]
        public void ChecksPerFrameStayNearTheMean()
        {
            const float dt = 1f / 60f;
            int n = 48, worst = 0; long total = 0;
            for (int f = 0; f < 1200; f++)
            {
                int c = 0;
                for (ulong id = 100; id < 100 + (ulong)n; id++) if (NapWheel.Due(id, f * dt, (f + 1) * dt, 0.5f)) c++;
                total += c; worst = System.Math.Max(worst, c);
            }
            Assert.True(total / 1200.0 <= n / 30.0 + 0.2);
            Assert.True(worst <= 6);
        }
    }

    public class NapSignalsTests
    {
        [Fact]
        public void SameInputsSameVersion()
        {
            var s = new NapSignals { ItemGeneration = 3 };
            Assert.Equal(NapSignals.VersionFor(Core.SlimeType.Porter, false, s), NapSignals.VersionFor(Core.SlimeType.Porter, false, s));
        }

        [Fact]
        public void KindReadsItsOwnSignalsOnly()
        {
            var a = new NapSignals();
            var items = a; items.ItemGeneration = 1;
            Assert.NotEqual(NapSignals.VersionFor(Core.SlimeType.Porter, false, a), NapSignals.VersionFor(Core.SlimeType.Porter, false, items));
            Assert.Equal(NapSignals.VersionFor(Core.SlimeType.Rescue, false, a), NapSignals.VersionFor(Core.SlimeType.Rescue, false, items));
            var wrapped = a; wrapped.AnyWrapped = 1;
            Assert.NotEqual(NapSignals.VersionFor(Core.SlimeType.Rescue, false, a), NapSignals.VersionFor(Core.SlimeType.Rescue, false, wrapped));
            var hurt = a; hurt.AnyHurtPlayer = 1;
            Assert.NotEqual(NapSignals.VersionFor(Core.SlimeType.Medic, false, a), NapSignals.VersionFor(Core.SlimeType.Medic, false, hurt));
        }

        [Fact]
        public void TooBigReadsHomeAndLanding()
        {
            var a = new NapSignals();
            var b = a; b.Landed = 1;
            Assert.NotEqual(NapSignals.VersionFor(Core.SlimeType.Porter, true, a), NapSignals.VersionFor(Core.SlimeType.Porter, true, b));
            var c = a; c.ItemGeneration = 9;
            Assert.Equal(NapSignals.VersionFor(Core.SlimeType.Porter, true, a), NapSignals.VersionFor(Core.SlimeType.Porter, true, c));
        }

        [Fact]
        public void DoorAndLandedChangeEveryKindsVersion()
        {
            var a = new NapSignals();
            var door = a; door.DoorState = 1;
            var landed = a; landed.Landed = 1;
            foreach (bool big in new[] { false, true })
                foreach (Core.SlimeType k in System.Enum.GetValues(typeof(Core.SlimeType)))
                {
                    Assert.NotEqual(NapSignals.VersionFor(k, big, a), NapSignals.VersionFor(k, big, door));
                    Assert.NotEqual(NapSignals.VersionFor(k, big, a), NapSignals.VersionFor(k, big, landed));
                }
        }

        [Fact]
        public void MonsterBandWakesEveryKind()
        {
            var a = new NapSignals();
            var m = a; m.MonsterBand = 2;
            foreach (Core.SlimeType k in new[] { Core.SlimeType.Porter, Core.SlimeType.Scout, Core.SlimeType.Medic, Core.SlimeType.Casino, Core.SlimeType.Rescue })
                Assert.NotEqual(NapSignals.VersionFor(k, false, a), NapSignals.VersionFor(k, false, m));
        }
    }

    public class NapSnoreTests
    {
        [Fact]
        public void LengthEndsAndPeak()
        {
            for (int v = 0; v < NapSnore.Variants; v++)
            {
                var d = NapSnore.Samples(v);
                Assert.Equal((int)(NapSnore.SampleRate * NapSnore.Seconds), d.Length);
                Assert.Equal(0f, d[0]);
                Assert.Equal(0f, d[d.Length - 1]);
                float peak = 0f;
                foreach (var s in d) { Assert.False(float.IsNaN(s) || float.IsInfinity(s)); peak = System.Math.Max(peak, System.Math.Abs(s)); }
                Assert.InRange(peak, 0.5f, NapSnore.Peak);
                double sq = 0; foreach (var x in d) sq += x * x;
                Assert.True(System.Math.Sqrt(sq / d.Length) >= 0.10);
            }
        }

        [Fact]
        public void LoopSeamHasNoJump()
        {
            var d = NapSnore.Samples(1);
            Assert.True(System.Math.Abs(d[0] - d[d.Length - 1]) < 0.01f);
            Assert.True(System.Math.Abs(d[1] - d[0]) < 0.05f);
            Assert.True(System.Math.Abs(d[d.Length - 2] - d[d.Length - 1]) < 0.05f);
        }

        [Fact]
        public void PitchStaysInRangeAndVaries()
        {
            var set = new System.Collections.Generic.HashSet<float>();
            for (ulong id = 1; id < 100; id++) { float p = NapSnore.Pitch(id); Assert.InRange(p, 0.85f, 1.15f); set.Add(p); }
            Assert.True(set.Count > 50);
        }

        [Fact]
        public void VariantsDiffer()
        {
            Assert.NotEqual(NapSnore.Samples(0)[5000], NapSnore.Samples(1)[5000]);
        }
    }

    public class NapVoicesTests
    {
        [Fact]
        public void PicksNearestFourInRange()
        {
            var d = new[] { 7f, 1f, 3f, 20f, 2f, 5f, 4f };
            var pick = NapVoices.Pick(d, 4, 8f, null);
            Assert.Equal(new[] { 1, 4, 2, 6 }, pick);
        }

        [Fact]
        public void FifthNapperIsSilent()
        {
            var pick = NapVoices.Pick(new[] { 1f, 2f, 3f, 4f, 5f }, 4, 8f, null);
            Assert.Equal(4, pick.Length);
            Assert.DoesNotContain(4, pick);
        }

        [Fact]
        public void PlayingVoiceKeepsItsSlotUnlessOneMeterNearer()
        {
            var d = new[] { 1f, 2f, 3f, 4f, 4.5f };
            Assert.Contains(3, NapVoices.Pick(d, 4, 8f, new[] { 3 }));
            var d2 = new[] { 1f, 2f, 3f, 4.5f, 3.8f };
            Assert.Contains(3, NapVoices.Pick(d2, 4, 8f, new[] { 0, 1, 2, 3 }));
            var d3 = new[] { 1f, 2f, 3f, 6f, 3.8f };
            Assert.DoesNotContain(3, NapVoices.Pick(d3, 4, 8f, new[] { 0, 1, 2, 3 }));
        }

        [Fact]
        public void NothingInRangeIsEmpty() => Assert.Empty(NapVoices.Pick(new[] { 30f }, 4, 8f, null));
    }

    public class IdleSpotPoolTests
    {
        private static IdleSpotPool Pool()
        {
            var p = new IdleSpotPool();
            p.Reset(1, 1);
            for (int i = 0; i < 10; i++) p.Add(i * 3f, 0f, 0f, 0, 2f);
            p.Add(0f, 5f, 0f, 1, 1f);
            p.MarkReady();
            return p;
        }

        [Fact]
        public void NotReadyGivesNothing()
        {
            var p = new IdleSpotPool(); p.Reset(1, 1); p.Add(0, 0, 0, 0, 2f);
            Assert.False(p.TryTake(1, (0, 0), 0, 1f, 0f, 50f, new System.Random(1), out _));
        }

        [Fact]
        public void KeyedByBuildAndLanding()
        {
            var p = Pool();
            Assert.True(p.IsFor(1, 1));
            Assert.False(p.IsFor(2, 1));
            Assert.False(p.IsFor(1, 2));
            p.Reset(2, 2);
            Assert.False(p.IsFor(2, 2));
        }

        [Fact]
        public void OneClaimPerSpotAndClearOfOthers()
        {
            var p = Pool();
            var rng = new System.Random(3);
            var got = new System.Collections.Generic.List<IdleSpotPool.Spot>();
            for (ulong id = 1; id <= 10; id++) if (p.TryTake(id, (0, 0), 0, 1f, 0f, 100f, rng, out var s)) got.Add(s);
            Assert.True(got.Count >= 2);
            for (int i = 0; i < got.Count; i++)
                for (int j = i + 1; j < got.Count; j++)
                    Assert.True(System.Math.Abs(got[i].X - got[j].X) >= 2.5f);
        }

        [Fact]
        public void RegionAndRadiusAreHonoured()
        {
            var p = Pool();
            Assert.False(p.TryTake(1, (0, 0), 0, 3f, 0f, 100f, new System.Random(1), out _)); // too big for every spot
            Assert.True(p.TryTake(1, (0, 0), 1, 1f, 0f, 100f, new System.Random(1), out var s));
            Assert.Equal(1, s.Region);
            Assert.False(p.TryTake(2, (0, 0), 1, 1f, 0f, 100f, new System.Random(1), out _)); // claimed
        }

        [Fact]
        public void ReleaseFreesTheSpotAndANewTakeReleasesTheOld()
        {
            var p = Pool();
            Assert.True(p.TryTake(1, (0, 0), 1, 1f, 0f, 100f, new System.Random(1), out _));
            Assert.Equal(1, p.ClaimedBy(1));
            p.Release(1);
            Assert.Equal(0, p.ClaimedBy(1));
            Assert.True(p.TryTake(2, (0, 0), 1, 1f, 0f, 100f, new System.Random(1), out _));
            Assert.True(p.TryTake(2, (0, 0), 0, 1f, 0f, 100f, new System.Random(1), out _));
            Assert.Equal(1, p.ClaimedBy(2));
        }

        [Fact]
        public void DistanceWindow()
        {
            var p = Pool();
            Assert.True(p.TryTake(1, (0, 0), 0, 1f, 8f, 10f, new System.Random(1), out var s));
            Assert.InRange(s.X, 8f, 10f);
        }
    }

    public class FloorTryBackoffTests
    {
        [Fact]
        public void WaitsGrowAndCap()
        {
            Assert.Equal(1f, FloorTryBackoff.WaitFor(0));
            Assert.Equal(1f, FloorTryBackoff.WaitFor(1));
            Assert.Equal(2f, FloorTryBackoff.WaitFor(2));
            Assert.Equal(4f, FloorTryBackoff.WaitFor(3));
            Assert.Equal(8f, FloorTryBackoff.WaitFor(4));
            Assert.Equal(8f, FloorTryBackoff.WaitFor(9));
        }

        [Fact]
        public void RefusalsLengthenAndResetClears()
        {
            var b = new FloorTryBackoff();
            Assert.True(b.Allowed(0f));
            b.Refused(0f); Assert.False(b.Allowed(0.9f)); Assert.True(b.Allowed(1f));
            b.Refused(1f); Assert.False(b.Allowed(2.9f)); Assert.True(b.Allowed(3f));
            b.Reset(); Assert.True(b.Allowed(3f)); Assert.Equal(0, b.Refusals);
        }
    }
}

namespace GoodForBusiness.Tests
{
    public class NapPoseTests
    {
        [Fact]
        public void SettlesToAboutEightyPercent()
        {
            Assert.Equal(1f, GoodForBusiness.Logic.NapPose.Height(0f, 0f, 0f), 3);
            Assert.InRange(GoodForBusiness.Logic.NapPose.Height(5f, 0f, 0f), 0.78f, 0.82f);
        }

        [Fact]
        public void BreathSwingsSixToEightPercentSlowly()
        {
            float lo = 9f, hi = 0f;
            for (float t = 0; t < 8f; t += 0.1f)
            {
                float h = GoodForBusiness.Logic.NapPose.Height(10f, t, 1f);
                Assert.InRange(h, 0.80f - 0.071f, 0.80f + 0.071f);
                lo = System.Math.Min(lo, h); hi = System.Math.Max(hi, h);
            }
            Assert.True(hi - lo >= 0.12f);
            Assert.InRange(GoodForBusiness.Logic.NapPose.BreathHz, 0.2f, 0.25f);
        }

        [Fact]
        public void WakeStretchThenOneBlink()
        {
            Assert.Equal(1f, GoodForBusiness.Logic.NapPose.WakeHeight(0f));
            Assert.True(GoodForBusiness.Logic.NapPose.WakeHeight(0.15f) > 1.1f);
            Assert.Equal(1f, GoodForBusiness.Logic.NapPose.WakeHeight(0.4f));
            Assert.True(GoodForBusiness.Logic.NapPose.Blinking(0.35f));
            Assert.False(GoodForBusiness.Logic.NapPose.Blinking(0.5f));
            Assert.False(GoodForBusiness.Logic.NapPose.Blinking(0.1f));
            Assert.True(GoodForBusiness.Logic.NapPose.ShowAsleep(true, 99f));
        }
    }

    public class AsleepFaceTests
    {
        [Fact]
        public void AsleepHasEyesAndADotMouthAndIsNotTheDeadLine()
        {
            bool eye = false, mouth = false, differs = false;
            for (int i = 0; i < 100; i++)
                for (int j = 0; j < 100; j++)
                {
                    float u = i / 100f, v = j / 100f;
                    eye |= GoodForBusiness.Logic.SlimeShape.IsEye(u, v, GoodForBusiness.Logic.SlimeEmotion.Asleep);
                    mouth |= GoodForBusiness.Logic.SlimeShape.IsMouth(u, v, GoodForBusiness.Logic.SlimeEmotion.Asleep);
                    differs |= GoodForBusiness.Logic.SlimeShape.IsEye(u, v, GoodForBusiness.Logic.SlimeEmotion.Asleep) != GoodForBusiness.Logic.SlimeShape.IsEye(u, v, GoodForBusiness.Logic.SlimeEmotion.Dead);
                }
            Assert.True(eye && mouth && differs);
        }

        [Fact]
        public void AsleepDoesNotTint()
        {
            var c = (0.2f, 0.6f, 0.4f);
            Assert.Equal(c, GoodForBusiness.Logic.SlimeShape.EmotionTint(c, GoodForBusiness.Logic.SlimeEmotion.Asleep));
        }

        private static int Count(System.Func<float, float, bool> f)
        {
            int n = 0;
            for (int i = 0; i < 200; i++) for (int j = 0; j < 200; j++) if (f(i / 200f, j / 200f)) n++;
            return n;
        }

        [Fact]
        public void AsleepEyesAreBoldEnoughAndMouthIsASideDot()
        {
            var A = GoodForBusiness.Logic.SlimeEmotion.Asleep;
            int asleep = Count((u, v) => GoodForBusiness.Logic.SlimeShape.IsEye(u, v, A));
            int dead = Count((u, v) => GoodForBusiness.Logic.SlimeShape.IsEye(u, v, GoodForBusiness.Logic.SlimeEmotion.Dead));
            int happy = Count((u, v) => GoodForBusiness.Logic.SlimeShape.IsEye(u, v, GoodForBusiness.Logic.SlimeEmotion.Happy));
            Assert.True(asleep >= 1.3 * dead);
            Assert.True(asleep >= 0.10 * happy);
            Assert.True(GoodForBusiness.Logic.SlimeShape.IsMouth(0.62f, 0.50f, A));
            Assert.False(GoodForBusiness.Logic.SlimeShape.IsMouth(0.5f, 0.50f, A));
            Assert.False(GoodForBusiness.Logic.SlimeShape.IsMouth(0.5f, 0.55f, GoodForBusiness.Logic.SlimeEmotion.Dead) && GoodForBusiness.Logic.SlimeShape.IsMouth(0.62f, 0.50f, GoodForBusiness.Logic.SlimeEmotion.Dead));
        }
    }

    public class NapSoundLevelTests
    {
        [Fact]
        public void BreathIsAudibleAtFourMetersAndGoneAtTen()
        {
            Assert.True(NapVoices.Gain(4f) * NapVoices.Volume >= 0.30f);
            Assert.Equal(0f, NapVoices.Gain(10f));
            Assert.True(NapVoices.Gain(0f) * NapVoices.Volume <= 0.45f);
            Assert.Equal(4, NapVoices.Max);
        }

        [Fact]
        public void LogTextIsInvariant()
        {
            var old = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                var comma = (System.Globalization.CultureInfo)System.Globalization.CultureInfo.InvariantCulture.Clone();
                comma.NumberFormat.NumberDecimalSeparator = ",";
                System.Threading.Thread.CurrentThread.CurrentCulture = comma;
                Assert.Equal("Nap voice on #7, distance 3.5, volume 0.34", NapVoices.LogText(7, 3.5f, 0.3375f));
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = old; }
        }

        [Fact]
        public void BreathIsPitchedAboveRumble()
        {
            for (int v = 0; v < NapSnore.Variants; v++)
            {
                var d = NapSnore.Samples(v);
                int half = d.Length / 2;
                foreach (var (a, b) in new[] { (0, half), (half, half + (int)(half * 0.8)) })
                {
                    int zc = 0;
                    for (int k = a + 1; k < b; k++) if ((d[k - 1] < 0) != (d[k] < 0)) zc++;
                    float hz = zc / 2f / ((b - a) / (float)NapSnore.SampleRate);
                    Assert.InRange(hz, 200f, 1500f);
                }
            }
        }
    }

    public class NapZzzTests
    {
        private static double MeanInkColumn(bool[,] g, int y0, int y1)
        {
            double sum = 0; int n = 0;
            for (int y = y0; y < y1; y++)
                for (int x = 0; x < g.GetLength(1); x++)
                    if (g[y, x]) { sum += x; n++; }
            return n == 0 ? double.NaN : sum / n;
        }

        [Theory]
        [InlineData(16)]
        [InlineData(32)]
        public void GlyphDiagonalRunsTopRightToBottomLeft(int size)
        {
            var g = NapZzz.Glyph(size);
            int bar = System.Math.Max(2, size / 5), m = System.Math.Max(1, size / 8);
            int lo = m + bar, hi = size - m - bar, mid = (lo + hi) / 2;
            double upper = MeanInkColumn(g, lo, mid), lower = MeanInkColumn(g, mid, hi);
            Assert.True(upper > (size - 1) / 2.0);
            Assert.True(lower < (size - 1) / 2.0);
            Assert.True(upper > lower);
        }

        [Fact]
        public void GlyphIsNotItsOwnMirror()
        {
            foreach (int size in new[] { 16, 32 })
            {
                var g = NapZzz.Glyph(size);
                bool differs = false;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        if (g[y, x] != g[y, size - 1 - x]) differs = true;
                Assert.True(differs);
                int m = System.Math.Max(1, size / 8);
                for (int x = 0; x < size; x++)
                    Assert.Equal(g[m, x], g[size - 1 - m, x]);
            }
        }

        [Fact]
        public void GlyphTexelsKeepLeftRightAndPutRowZeroOnTop()
        {
            foreach (int n in new[] { 16, 32 })
            {
                var g = NapZzz.Glyph(n);
                var t = NapZzz.GlyphTexels(n);
                Assert.Equal(n * n, t.Length);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                        Assert.Equal(g[y, x], t[(n - 1 - y) * n + x]);
            }
        }

        [Fact]
        public void IntervalIsTwoToThreeSeconds()
        {
            for (ulong id = 1; id < 200; id++) Assert.InRange(NapZzz.Interval(id), 2f, 3f);
        }

        [Fact]
        public void AlphaAndRise()
        {
            Assert.Equal(0f, NapZzz.Alpha(0f));
            Assert.Equal(0f, NapZzz.Alpha(NapZzz.LifeSeconds));
            Assert.True(NapZzz.Alpha(1.5f) > 0.9f);
            Assert.True(NapZzz.Offset(2f, 1f, 0).Y > NapZzz.Offset(1f, 1f, 0).Y);
            Assert.True(NapZzz.Size(0f, 1f) >= 0.2f);
            Assert.Equal(2, NapZzz.MaxAlive);
            Assert.True(NapZzz.MaxAlive <= 3);
        }

        [Fact]
        public void PickIsNearestEightWithinForty()
        {
            var d = new float[20];
            for (int i = 0; i < d.Length; i++) d[i] = 5f + i * 3f;
            var pick = NapVoices.Pick(d, NapZzz.MaxSlimes, NapZzz.Range, null);
            Assert.Equal(8, pick.Length);
            foreach (int i in pick) Assert.True(d[i] <= 40f);
            Assert.Empty(NapVoices.Pick(new[] { 41f }, NapZzz.MaxSlimes, NapZzz.Range, null));
        }

        [Fact]
        public void ColourIsWhiteOrLightAccentForEveryKind()
        {
            foreach (GoodForBusiness.Core.SlimeType k in System.Enum.GetValues(typeof(GoodForBusiness.Core.SlimeType)))
            {
                var c = NapZzz.Color(k);
                Assert.InRange(c.R, 0.5f, 1f); Assert.InRange(c.G, 0.5f, 1f); Assert.InRange(c.B, 0.5f, 1f);
            }
        }

        [Fact]
        public void GlyphHasInkAndGaps()
        {
            var g = NapZzz.Glyph(32);
            int ink = 0;
            foreach (var b in g) if (b) ink++;
            Assert.InRange(ink, 100, 32 * 32 - 100);
        }
    }

    public class NapRefusalTests
    {
        private static NapInput Calm() => new NapInput { GrownOrTooBig = true, Alive = true, PlanResting = true };

        [Fact]
        public void RefusalNamesEachReason()
        {
            var cases = new (System.Func<NapInput, NapInput> set, NapRefusal want)[]
            {
                (i => { i.GrownOrTooBig = false; return i; }, NapRefusal.NotGrown), (i => { i.Captured = true; return i; }, NapRefusal.Held),
                (i => { i.SeatRider = true; return i; }, NapRefusal.Rider), (i => { i.FedRecently = true; return i; }, NapRefusal.Fed),
                (i => { i.HopInFlight = true; return i; }, NapRefusal.Moving), (i => { i.HasJobOrTrip = true; return i; }, NapRefusal.Job),
                (i => { i.Fleeing = true; return i; }, NapRefusal.Fleeing), (i => { i.Launching = true; return i; }, NapRefusal.Launching),
                (i => { i.InShaft = true; return i; }, NapRefusal.Shaft), (i => { i.Recall = true; return i; }, NapRefusal.Recall),
                (i => { i.ShipInTransit = true; return i; }, NapRefusal.ShipTransit), (i => { i.Dancing = true; return i; }, NapRefusal.Dancing),
                (i => { i.CasinoOrCookingBusy = true; return i; }, NapRefusal.Busy), (i => { i.MonsterInside = true; return i; }, NapRefusal.Monster),
                (i => { i.PlayerInside = true; return i; }, NapRefusal.Player), (i => { i.BadPlace = true; return i; }, NapRefusal.BadPlace),
            };
            foreach (var c in cases) Assert.Equal(c.want, NapRules.Refusal(c.set(Calm())));
            Assert.Equal(NapRefusal.None, NapRules.Refusal(Calm()));
        }

        [Fact]
        public void AHopKeepsARunningClockAndDoesNotStartOne()
        {
            var running = new NapClock(7);
            running.NoteIdle(0f);
            running.NoteHop();
            Assert.True(running.Due(NapRules.IdleMax));
            var stopped = new NapClock(7);
            stopped.NoteHop();
            Assert.False(stopped.Counting);
        }

        [Fact]
        public void HeadHomeAndWanderSwitchWakeEveryKind()
        {
            var a = new NapSignals();
            var b = a; b.HeadHome = 1;
            var c = a; c.WanderSwitch = 1;
            foreach (SlimeType k in System.Enum.GetValues(typeof(SlimeType)))
            {
                Assert.NotEqual(NapSignals.VersionFor(k, false, a), NapSignals.VersionFor(k, false, b));
                Assert.NotEqual(NapSignals.VersionFor(k, false, a), NapSignals.VersionFor(k, false, c));
            }
            Assert.NotEqual(NapSignals.VersionFor(SlimeType.Porter, true, a), NapSignals.VersionFor(SlimeType.Porter, true, b));
        }

        [Fact]
        public void FirstChangeNamesTheCounter()
        {
            var a = new NapSignals();
            var b = a; b.ItemGeneration = 3;
            Assert.Equal("items", NapSignals.FirstChange(SlimeType.Porter, false, a, b));
            Assert.Equal("none", NapSignals.FirstChange(SlimeType.Medic, false, a, b));
            var m = a; m.MonsterBand = 2;
            Assert.Equal("monsters", NapSignals.FirstChange(SlimeType.Medic, false, a, m));
        }
    }
}

namespace GoodForBusiness.Tests
{
    using System;
    using GoodForBusiness.Logic;
    using Xunit;

    public class NapWakeTests
    {
        [Fact]
        public void EveryReasonMapsToItsShow()
        {
            foreach (WakeReason r in Enum.GetValues(typeof(WakeReason)))
            {
                var want = WakeShow.Short;
                switch (r)
                {
                    case WakeReason.Job: case WakeReason.Backstop: case WakeReason.Rested: case WakeReason.Player: case WakeReason.Look: want = WakeShow.Full; break;
                    case WakeReason.Hit: case WakeReason.Hold: case WakeReason.Despawn: want = WakeShow.None; break;
                }
                Assert.Equal(want, NapWake.ShowFor(r));
            }
            Assert.Equal(WakeShow.Short, NapWake.ShowFor(WakeReason.Recall));
            Assert.Equal(WakeShow.Short, NapWake.ShowFor(WakeReason.TakeOff));
            Assert.Equal(WakeShow.Short, NapWake.ShowFor(WakeReason.Landing));
            Assert.Equal(WakeShow.Short, NapWake.ShowFor(WakeReason.Danger)); // the small wake-up, never a yawn
        }

        [Fact]
        public void FullTimelineIsYawnStretchOneBlink()
        {
            Assert.Equal(WakeFace.Asleep, NapWake.Face(WakeShow.Full, -0.1f));
            Assert.Equal(WakeFace.Yawn, NapWake.Face(WakeShow.Full, 0.3f));
            Assert.Equal(WakeFace.Own, NapWake.Face(WakeShow.Full, 0.8f));
            int blinks = 0; var last = WakeFace.Own;
            for (float t = 0f; t < 1.2f; t += 0.01f) { var f = NapWake.Face(WakeShow.Full, t); if (f == WakeFace.Asleep && last != WakeFace.Asleep) blinks++; last = f; }
            Assert.Equal(1, blinks);
            Assert.InRange(NapWake.FullSeconds, 0.9f, 1.1f);
            Assert.True(NapWake.Done(WakeShow.Full, NapWake.FullSeconds));
            Assert.False(NapWake.Done(WakeShow.Full, 0.5f));
            float peak = 0f;
            for (float t = 0f; t <= 1f; t += 0.005f) peak = Math.Max(peak, NapWake.Height(WakeShow.Full, t));
            Assert.InRange(peak, 1.119f, 1.121f);
            Assert.Equal(1f, NapWake.Height(WakeShow.Full, 0f));
            Assert.Equal(1f, NapWake.Height(WakeShow.Full, 0.9f));
        }

        [Fact]
        public void ShortAndNoneHaveNoYawnNoSound()
        {
            for (float t = -0.2f; t < 1f; t += 0.01f) Assert.NotEqual(WakeFace.Yawn, NapWake.Face(WakeShow.Short, t));
            Assert.Equal(WakeFace.Asleep, NapWake.Face(WakeShow.Short, 0.35f));
            Assert.Equal(WakeFace.Own, NapWake.Face(WakeShow.Short, 0.1f));
            Assert.Equal(WakeFace.Own, NapWake.Face(WakeShow.None, 0.1f));
            Assert.Equal(1f, NapWake.Height(WakeShow.None, 0.2f));
            Assert.False(NapWake.HasSound(WakeShow.Short));
            Assert.False(NapWake.HasSound(WakeShow.None));
            Assert.True(NapWake.HasSound(WakeShow.Full));
        }

        [Fact]
        public void DelayIsPerSlimeAndInRange()
        {
            var seen = new System.Collections.Generic.HashSet<float>();
            for (ulong id = 1; id < 60; id++)
            {
                float f = NapWake.DelaySeconds(id, WakeShow.Full), s = NapWake.DelaySeconds(id, WakeShow.Short);
                Assert.InRange(f, 0f, NapWake.FullDelayMax);
                Assert.InRange(s, 0f, NapWake.ShortDelayMax);
                Assert.Equal(f, NapWake.DelaySeconds(id, WakeShow.Full));
                seen.Add(f);
            }
            Assert.True(seen.Count > 20);
            Assert.Equal(0f, NapWake.DelaySeconds(5, WakeShow.None));
            Assert.Equal(0f, NapWake.DelaySeconds(5, WakeShow.Short, true));
        }

        [Fact]
        public void ScaredOrHurtCancelsAndFarSlimesSkip()
        {
            Assert.True(NapWake.Cancels(SlimeEmotion.Scared));
            Assert.True(NapWake.Cancels(SlimeEmotion.Hurt));
            Assert.False(NapWake.Cancels(SlimeEmotion.Happy));
            Assert.True(NapWake.IsDanger(WakeReason.Danger));
            Assert.True(NapWake.Shows(true, 10f));
            Assert.False(NapWake.Shows(false, 10f));
            Assert.False(NapWake.Shows(true, 41f));
        }

        [Fact]
        public void YawnSamplesAreSoftAndClickFree()
        {
            for (int v = 0; v < NapYawn.Variants; v++)
            {
                var d = NapYawn.Samples(v);
                Assert.Equal((int)(NapYawn.SampleRate * NapYawn.Seconds), d.Length);
                Assert.Equal(0f, d[0]); Assert.Equal(0f, d[d.Length - 1]);
                float max = 0f; foreach (var x in d) max = Math.Max(max, Math.Abs(x));
                Assert.InRange(max, NapYawn.Peak - 0.01f, NapYawn.Peak + 0.01f);
            }
        }

        [Fact]
        public void YawnFaceHasSleepEyesAndRoundCentredMouth()
        {
            for (float u = 0f; u <= 1f; u += 0.02f)
                for (float v = 0f; v <= 1f; v += 0.02f)
                    Assert.Equal(SlimeShape.IsEye(u, v, SlimeEmotion.Asleep), SlimeShape.IsEye(u, v, SlimeEmotion.Yawn));
            Assert.True(SlimeShape.IsMouth(0.5f, SlimeShape.YawnMouthV, SlimeEmotion.Yawn));
            Assert.False(SlimeShape.IsMouth(0.5f, 0.50f, SlimeEmotion.Asleep)); // no line mouth at the centre
            Assert.True(SlimeShape.IsMouth(SlimeShape.AsleepMouthU, SlimeShape.AsleepMouthV, SlimeEmotion.Asleep));
        }
    }
}
