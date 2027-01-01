using GoodForBusiness.Logic;
using Xunit;

namespace GoodForBusiness.Tests
{
    public class HoldRulesTests
    {
        private const string Id = "com.example.spiders";
        private const HoldKind H = HoldKind.Hostile, F = HoldKind.Friendly, N = HoldKind.None;

        private static CaptureVerdict Hold(HoldKind asked = H, bool host = true, bool slime = true, bool baby = false,
            CaptureFacts facts = default, HoldKind cur = N, string? curId = "", string? id = Id)
            => HoldRules.CheckHold(host, slime, asked, baby, facts, cur, curId, id);

        [Fact] public void Ok_on_a_free_slime_in_both_kinds() { Assert.Equal(CaptureVerdict.Ok, Hold(H)); Assert.Equal(CaptureVerdict.Ok, Hold(F)); }
        [Fact] public void Client_is_refused() => Assert.Equal(CaptureVerdict.NotHost, Hold(host: false));
        [Fact] public void Non_slime_is_refused() => Assert.Equal(CaptureVerdict.NotSlime, Hold(slime: false));
        [Fact] public void Kind_none_is_refused() => Assert.Equal(CaptureVerdict.BadKind, Hold(N));
        [Theory] [InlineData(null)] [InlineData("")] [InlineData("  ")]
        public void Bad_id_is_refused(string? id) => Assert.Equal(CaptureVerdict.BadCaptorId, Hold(id: id));
        [Fact] public void Long_id_is_refused() => Assert.Equal(CaptureVerdict.BadCaptorId, Hold(id: new string('a', 101)));
        [Fact] public void Dead_is_refused() => Assert.Equal(CaptureVerdict.Dead, Hold(facts: new CaptureFacts { Dead = true }));
        [Fact] public void Too_big_is_refused() => Assert.Equal(CaptureVerdict.TooBig, Hold(F, facts: new CaptureFacts { TooBig = true }));
        [Fact] public void Held_by_player_is_refused() => Assert.Equal(CaptureVerdict.Busy, Hold(F, baby: true, facts: new CaptureFacts { HeldByPlayer = true }));
        [Fact] public void Away_is_refused() => Assert.Equal(CaptureVerdict.Busy, Hold(facts: new CaptureFacts { Away = true }));
        [Fact] public void Flight_is_refused() => Assert.Equal(CaptureVerdict.InFlight, Hold(facts: new CaptureFacts { Launching = true }));
        [Fact] public void Recall_is_refused() => Assert.Equal(CaptureVerdict.Recall, Hold(facts: new CaptureFacts { Recall = true }));
        [Fact] public void Chain_is_refused() => Assert.Equal(CaptureVerdict.OnChain, Hold(F, facts: new CaptureFacts { OnChain = true }));

        [Fact]
        public void A_stack_rider_may_be_taken_by_another_holder()
        {
            const string own = "com.bernvaughn.GoodForBusiness";
            Assert.Equal(CaptureVerdict.Ok, HoldRules.CheckHold(true, true, H, false, default, F, own, Id, own));
            Assert.Equal(CaptureVerdict.Ok, HoldRules.CheckHold(true, true, F, false, default, F, own, Id, own));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, HoldRules.CheckHold(true, true, F, false, default, F, own, own, own));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, HoldRules.CheckHold(true, true, H, false, default, F, Id, "com.other", own));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, HoldRules.CheckHold(true, true, H, false, default, H, own, Id, own));
            Assert.Equal(CaptureVerdict.TooBig, HoldRules.CheckHold(true, true, H, false, new CaptureFacts { TooBig = true }, F, own, Id, own));
        }

        [Fact]
        public void Second_hold_is_refused_in_every_mix()
        {
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Hold(H, cur: H, curId: Id));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Hold(F, cur: H, curId: Id, baby: true));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Hold(H, cur: F, curId: Id, baby: true));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Hold(F, cur: F, curId: Id));
            Assert.Equal(CaptureVerdict.AlreadyCaptured, Hold(H, cur: H, curId: "", baby: true));
        }

        [Fact]
        public void Baby_carried_by_a_creature_may_be_held_but_a_grown_one_may_not()
        {
            var carried = new CaptureFacts { HeldByEnemy = true };
            Assert.Equal(CaptureVerdict.Ok, Hold(F, baby: true, facts: carried));
            Assert.Equal(CaptureVerdict.Ok, Hold(H, baby: true, facts: carried));
            Assert.Equal(CaptureVerdict.Busy, Hold(F, baby: false, facts: carried));
        }

        [Fact]
        public void Friendly_mark_takes_over_the_unannounced_carry()
        {
            var carried = new CaptureFacts { HeldByEnemy = true };
            Assert.Equal(CaptureVerdict.Ok, Hold(F, baby: true, facts: carried, cur: H, curId: ""));
        }

        [Fact]
        public void Can_hold_follows_the_check()
        {
            Assert.True(HoldRules.CanHold(true, F, false, default, N, ""));
            Assert.False(HoldRules.CanHold(false, F, false, default, N, ""));
            Assert.False(HoldRules.CanHold(true, H, false, default, H, Id));
            Assert.False(HoldRules.CanHold(true, N, false, default, N, ""));
            Assert.False(HoldRules.CanHold(true, H, false, new CaptureFacts { TooBig = true }, N, ""));
        }

        [Fact] public void Release_by_the_right_id() => Assert.Equal(CaptureVerdict.Ok, HoldRules.CheckRelease(true, F, Id, Id, false));
        [Fact] public void Release_by_client_is_refused() => Assert.Equal(CaptureVerdict.NotHost, HoldRules.CheckRelease(false, F, Id, Id, false));
        [Fact] public void Release_of_free_slime_is_refused() => Assert.Equal(CaptureVerdict.NotCaptured, HoldRules.CheckRelease(true, N, "", Id, false));
        [Fact] public void Release_by_wrong_id_is_refused() => Assert.Equal(CaptureVerdict.WrongCaptor, HoldRules.CheckRelease(true, H, Id, "other", false));
        [Fact] public void Release_ignores_case_differences_no() => Assert.Equal(CaptureVerdict.WrongCaptor, HoldRules.CheckRelease(true, H, Id, Id.ToUpperInvariant(), false));
        [Fact] public void Implicit_hold_cannot_be_released_by_id() => Assert.Equal(CaptureVerdict.NotCaptured, HoldRules.CheckRelease(true, H, "", Id, false));
        [Fact] public void Old_release_name_does_not_free_a_friendly_hold() => Assert.Equal(CaptureVerdict.NotCaptured, HoldRules.CheckRelease(true, F, Id, Id, true));
        [Fact] public void Old_release_name_frees_a_hostile_hold() => Assert.Equal(CaptureVerdict.Ok, HoldRules.CheckRelease(true, H, Id, Id, true));

        [Fact]
        public void Implicit_hold_starts_and_ends_with_the_carry()
        {
            Assert.Equal(ImplicitAction.Start, HoldRules.ImplicitStep(true, true, N, ""));
            Assert.Equal(ImplicitAction.None, HoldRules.ImplicitStep(false, true, N, ""));
            Assert.Equal(ImplicitAction.None, HoldRules.ImplicitStep(true, true, H, ""));
            Assert.Equal(ImplicitAction.None, HoldRules.ImplicitStep(true, true, F, Id));
            Assert.Equal(ImplicitAction.End, HoldRules.ImplicitStep(true, false, H, ""));
            Assert.Equal(ImplicitAction.None, HoldRules.ImplicitStep(true, false, H, Id));
            Assert.Equal(ImplicitAction.None, HoldRules.ImplicitStep(true, false, N, ""));
        }

        private static HoldEnd End(HoldKind k, bool baby = true, bool grown = false, bool dead = false, bool round = false,
            bool gone = false, bool player = false, bool carry = false, bool seen = false)
            => HoldRules.ShouldEnd(new HoldFacts { Kind = k, IsBaby = baby, Grown = grown, SlimeDead = dead, RoundEnded = round,
                HolderGone = gone, HeldByPlayer = player, CarriedByEnemy = carry, CarrySeen = seen, Explicit = true });

        [Theory] [InlineData(HoldKind.Hostile)] [InlineData(HoldKind.Friendly)]
        public void Automatic_endings_in_both_holds(HoldKind k)
        {
            Assert.Equal(HoldEnd.None, End(k, carry: true, seen: true));
            Assert.Equal(HoldEnd.SlimeDied, End(k, dead: true, round: true));
            Assert.Equal(HoldEnd.RoundEnd, End(k, round: true, gone: true));
            Assert.Equal(HoldEnd.HolderGone, End(k, gone: true));
            Assert.Equal(HoldEnd.SlimeDied, End(k, baby: false, dead: true));
            Assert.Equal(HoldEnd.RoundEnd, End(k, baby: false, round: true));
            Assert.Equal(HoldEnd.HolderGone, End(k, baby: false, gone: true));
        }

        [Fact] public void No_hold_never_ends() => Assert.Equal(HoldEnd.None, End(N, dead: true, round: true, gone: true));

        [Fact]
        public void Friendly_baby_endings()
        {
            Assert.Equal(HoldEnd.PlayerPickup, End(F, player: true));
            Assert.Equal(HoldEnd.GrewUp, End(F, grown: true, carry: true, seen: true));
            Assert.Equal(HoldEnd.CarryEnded, End(F, seen: true));
            Assert.Equal(HoldEnd.None, End(F, seen: false));
        }

        [Fact]
        public void Hostile_and_grown_holds_ignore_baby_only_endings()
        {
            Assert.Equal(HoldEnd.None, End(H, player: true, grown: true, seen: true));
            Assert.Equal(HoldEnd.None, End(F, baby: false, player: true, grown: true, seen: true));
        }

        [Fact]
        public void Takeoff_outcomes_of_each_hold()
        {
            Assert.Equal(HoldTakeoff.Release, HoldRules.AtTakeoff(H, true, false));
            Assert.Equal(HoldTakeoff.LeaveBehind, HoldRules.AtTakeoff(H, false, false));
            Assert.Equal(HoldTakeoff.None, HoldRules.AtTakeoff(F, true, false));
            Assert.Equal(HoldTakeoff.ReleaseAndRecall, HoldRules.AtTakeoff(F, false, false));
            Assert.Equal(HoldTakeoff.None, HoldRules.AtTakeoff(N, false, false));
        }

        [Fact]
        public void Babies_never_produce_a_lost_notice()
        {
            foreach (var k in new[] { N, H, F })
            {
                Assert.Equal(HoldTakeoff.None, HoldRules.AtTakeoff(k, false, true));
                Assert.NotEqual(HoldTakeoff.LeaveBehind, HoldRules.AtTakeoff(k, true, true));
            }
            Assert.Equal(HoldTakeoff.Release, HoldRules.AtTakeoff(H, true, true));
            Assert.Equal(HoldTakeoff.LeaveBehind, HoldRules.AtTakeoff(H, false, false));
        }

        [Fact]
        public void Spawn_baby_refusals_in_order()
        {
            Assert.Equal(SpawnBabyVerdict.NotHost, HoldRules.CheckSpawnBaby(false, false, true, false, float.NaN, 0, 0));
            Assert.Equal(SpawnBabyVerdict.NoRound, HoldRules.CheckSpawnBaby(true, false, false, true, 0, 0, 0));
            Assert.Equal(SpawnBabyVerdict.NoRound, HoldRules.CheckSpawnBaby(true, true, true, true, 0, 0, 0));
            Assert.Equal(SpawnBabyVerdict.NoPrefab, HoldRules.CheckSpawnBaby(true, true, false, false, 0, 0, 0));
            Assert.Equal(SpawnBabyVerdict.BadPosition, HoldRules.CheckSpawnBaby(true, true, false, true, float.NaN, 0, 0));
            Assert.Equal(SpawnBabyVerdict.BadPosition, HoldRules.CheckSpawnBaby(true, true, false, true, 0, float.PositiveInfinity, 0));
            Assert.Equal(SpawnBabyVerdict.BadPosition, HoldRules.CheckSpawnBaby(true, true, false, true, 0, 0, float.NegativeInfinity));
            Assert.Equal(SpawnBabyVerdict.Ok, HoldRules.CheckSpawnBaby(true, true, false, true, 1, 2, 3));
        }

        [Fact]
        public void Grab_feed_and_face()
        {
            Assert.True(HoldRules.Grabbable(false, N, false));
            Assert.True(HoldRules.Grabbable(false, H, false));
            Assert.False(HoldRules.Grabbable(false, H, true));
            Assert.True(HoldRules.Grabbable(false, F, true));
            Assert.False(HoldRules.Grabbable(true, N, false));
            Assert.True(HoldRules.FeedAllowed(F, true));
            Assert.True(HoldRules.FeedAllowed(H, false));
            Assert.False(HoldRules.FeedAllowed(H, true));
            Assert.Equal(SlimeEmotion.Scared, HoldRules.Face(H));
            Assert.Equal(SlimeEmotion.Happy, HoldRules.Face(F));
            Assert.Null(HoldRules.Face(N));
        }

        [Fact]
        public void Leap_landing()
        {
            Assert.True(HoldRules.LandedFromLeap(6f, 0.2f));
            Assert.False(HoldRules.LandedFromLeap(6f, 3f));
            Assert.False(HoldRules.LandedFromLeap(1f, 0f));
        }

        [Fact]
        public void Encode_round_trip_with_the_longest_id()
        {
            var id = new string('a', 100);
            Assert.Equal(HoldKind.Friendly, HoldRules.Decode(HoldRules.Encode(F, id), out var back));
            Assert.Equal(id, back);
            Assert.Equal(HoldKind.Hostile, HoldRules.Decode(HoldRules.Encode(H, ""), out back));
            Assert.Equal("", back);
            Assert.Equal(N, HoldRules.Decode("", out _));
            Assert.Equal(N, HoldRules.Decode("Xabc", out _));
            Assert.Equal("", HoldRules.Encode(N, Id));
            var bytes = System.Text.Encoding.UTF8.GetByteCount(HoldRules.Encode(F, new string('é', 60)));
            Assert.True(bytes <= 121);
        }

        [Fact]
        public void Explicit_means_non_empty_id()
        {
            Assert.True(HoldRules.IsExplicit(H, Id));
            Assert.False(HoldRules.IsExplicit(H, ""));
            Assert.False(HoldRules.IsExplicit(N, Id));
        }
    }
}
