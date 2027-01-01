using System;
using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class CaptureRulesTests
    {
        private const string Id = "com.example.spiders";

        private static CaptureVerdict Capture(bool host = true, bool slime = true, bool dead = false, bool busy = false,
            bool tooBig = false, string? current = "", string? id = Id)
            => CaptureRules.CheckCapture(host, slime, dead, busy, tooBig, current, id);

        [Fact] public void Ok_on_a_free_slime() => Assert.Equal(CaptureVerdict.Ok, Capture());
        [Fact] public void Client_is_refused() => Assert.Equal(CaptureVerdict.NotHost, Capture(host: false));
        [Fact] public void Non_slime_is_refused() => Assert.Equal(CaptureVerdict.NotSlime, Capture(slime: false));
        [Fact] public void Dead_is_refused() => Assert.Equal(CaptureVerdict.Dead, Capture(dead: true));
        [Fact] public void Busy_is_refused() => Assert.Equal(CaptureVerdict.Busy, Capture(busy: true));
        [Fact] public void Too_big_is_refused() => Assert.Equal(CaptureVerdict.TooBig, Capture(tooBig: true));

        [Fact]
        public void Double_capture_is_refused_even_by_the_same_captor()
        {
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Capture(current: "other.mod"));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Capture(current: Id));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Null_empty_and_blank_ids_are_refused(string? id) =>
            Assert.Equal(CaptureVerdict.BadCaptorId, Capture(id: id));

        [Fact]
        public void Long_id_is_refused()
        {
            Assert.Equal(CaptureVerdict.BadCaptorId, Capture(id: new string('a', CaptureRules.MaxCaptorIdLength + 1)));
            Assert.Equal(CaptureVerdict.Ok, Capture(id: new string('a', CaptureRules.MaxCaptorIdLength)));
        }

        [Fact] public void Same_id_releases() => Assert.Equal(CaptureVerdict.Ok, CaptureRules.CheckRelease(true, Id, Id));
        [Fact] public void Wrong_id_cannot_release() => Assert.Equal(CaptureVerdict.WrongCaptor, CaptureRules.CheckRelease(true, Id, "other.mod"));
        [Fact] public void Id_compare_is_case_sensitive() => Assert.Equal(CaptureVerdict.WrongCaptor, CaptureRules.CheckRelease(true, Id, Id.ToUpperInvariant()));
        [Fact] public void Release_on_a_client_is_refused() => Assert.Equal(CaptureVerdict.NotHost, CaptureRules.CheckRelease(false, Id, Id));
        [Fact] public void Release_of_a_free_slime_is_refused() => Assert.Equal(CaptureVerdict.NotCaptured, CaptureRules.CheckRelease(true, "", Id));
        [Fact] public void Release_with_null_id_is_refused() => Assert.Equal(CaptureVerdict.WrongCaptor, CaptureRules.CheckRelease(true, Id, null));

        // ---- State rule (API version 2) ----

        public static IEnumerable<object[]> Single()
        {
            yield return new object[] { new CaptureFacts { Dead = true }, CaptureVerdict.Dead };
            yield return new object[] { new CaptureFacts { Dying = true }, CaptureVerdict.Dying };
            yield return new object[] { new CaptureFacts { TooBig = true }, CaptureVerdict.TooBig };
            yield return new object[] { new CaptureFacts { HeldByPlayer = true }, CaptureVerdict.Busy };
            yield return new object[] { new CaptureFacts { HeldByEnemy = true }, CaptureVerdict.Busy };
            yield return new object[] { new CaptureFacts { Away = true }, CaptureVerdict.Busy };
            yield return new object[] { new CaptureFacts { Launching = true }, CaptureVerdict.InFlight };
            yield return new object[] { new CaptureFacts { Ejecting = true }, CaptureVerdict.InFlight };
            yield return new object[] { new CaptureFacts { LandingDescent = true }, CaptureVerdict.LandingDescent };
            yield return new object[] { new CaptureFacts { ShaftCrossing = true }, CaptureVerdict.ShaftCrossing };
            yield return new object[] { new CaptureFacts { Floating = true }, CaptureVerdict.Floating };
            yield return new object[] { new CaptureFacts { OnChain = true }, CaptureVerdict.OnChain };
            yield return new object[] { new CaptureFacts { Recall = true }, CaptureVerdict.Recall };
        }

        [Fact] public void No_facts_is_ok() => Assert.Equal(CaptureVerdict.Ok, CaptureRules.StateVerdict(default));

        [Theory, MemberData(nameof(Single))]
        public void Each_fact_refuses_with_its_own_verdict(CaptureFacts facts, CaptureVerdict expected)
        {
            Assert.Equal(expected, CaptureRules.StateVerdict(facts));
            Assert.Equal(expected, CaptureRules.CheckCapture(true, true, facts, "", Id));
        }

        [Theory, MemberData(nameof(Single))]
        public void CanCapture_mirrors_the_state_verdict(CaptureFacts facts, CaptureVerdict expected)
        {
            Assert.False(CaptureRules.CanCapture(true, false, CaptureRules.StateVerdict(facts)));
            Assert.True(CaptureRules.CanCapture(true, false, CaptureRules.StateVerdict(default)));
            Assert.NotEqual(CaptureVerdict.Ok, expected);
        }

        [Fact]
        public void CanCapture_is_false_for_a_captured_or_non_slime()
        {
            Assert.False(CaptureRules.CanCapture(true, true, CaptureVerdict.Ok));
            Assert.False(CaptureRules.CanCapture(false, false, CaptureVerdict.Ok));
        }

        [Fact]
        public void Refusal_order_is_fixed()
        {
            Assert.Equal(CaptureVerdict.Dead, CaptureRules.StateVerdict(new CaptureFacts { Dead = true, Dying = true, TooBig = true, Recall = true }));
            Assert.Equal(CaptureVerdict.Dying, CaptureRules.StateVerdict(new CaptureFacts { Dying = true, TooBig = true }));
            Assert.Equal(CaptureVerdict.TooBig, CaptureRules.StateVerdict(new CaptureFacts { TooBig = true, HeldByPlayer = true }));
            Assert.Equal(CaptureVerdict.Busy, CaptureRules.StateVerdict(new CaptureFacts { Away = true, Launching = true }));
            Assert.Equal(CaptureVerdict.InFlight, CaptureRules.StateVerdict(new CaptureFacts { Launching = true, Floating = true }));
        }

        [Fact]
        public void Old_verdict_values_keep_their_numbers()
        {
            Assert.Equal(0, (int)CaptureVerdict.Ok);
            Assert.Equal(7, (int)CaptureVerdict.Busy);
            Assert.Equal(9, (int)CaptureVerdict.WrongCaptor);
            Assert.Equal(10, (int)CaptureVerdict.InFlight);
        }

        [Fact]
        public void Takeoff_releases_inside_and_leaves_outside_behind()
        {
            Assert.Equal(TakeoffOutcome.Release, CaptureRules.AtTakeoff(true, true));
            Assert.Equal(TakeoffOutcome.LeaveBehind, CaptureRules.AtTakeoff(true, false));
            Assert.Equal(TakeoffOutcome.None, CaptureRules.AtTakeoff(false, true));
            Assert.Equal(TakeoffOutcome.None, CaptureRules.AtTakeoff(false, false));
        }

        [Theory]
        [InlineData(SlimeType.Porter, CaptureJobAction.PutLoadDown)]
        [InlineData(SlimeType.Forager, CaptureJobAction.PutLoadDown)]
        [InlineData(SlimeType.Scavenger, CaptureJobAction.PutLoadDown)]
        [InlineData(SlimeType.Cooking, CaptureJobAction.KeepContents)]
        [InlineData(SlimeType.Distraction, CaptureJobAction.ReleaseMonster)]
        [InlineData(SlimeType.Lantern, CaptureJobAction.KeepLight)]
        [InlineData(SlimeType.Medic, CaptureJobAction.None)]
        [InlineData(SlimeType.Scout, CaptureJobAction.PutLoadDown)]
        [InlineData(SlimeType.Casino, CaptureJobAction.None)]
        [InlineData(SlimeType.Equipment, CaptureJobAction.None)]
        public void Job_action_per_kind(SlimeType kind, CaptureJobAction expected) => Assert.Equal(expected, CaptureRules.JobAction(kind));
    }
}
