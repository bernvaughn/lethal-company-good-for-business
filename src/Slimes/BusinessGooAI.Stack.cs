using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>The idle stack: what one slime tells the stack about itself, and its hooks into the tick.</summary>
    public partial class BusinessGooAI
    {
        private float _stackTryAt, _stackCooldownUntil, _stackLeaseEnd, _stackSeatedAt;
        private int _stackVersion;

        /// <summary>Metres from a threat that keeps a slime off a stack and knocks it off one.</summary>
        internal const float StackMonsterRange = 12f;

        internal float NearestMonsterDistance() => NearestMonster(out _);

        internal bool IsStackRider => StackHost.IsRider(this);
        internal bool HasStackRiders => StackHost.HasRiders(this);

        /// <summary>Dome height in metres at the draw scale. No hat, no other decor, no pose.</summary>
        internal float StackHeight() => FeedBox.BodyHeight(GetComponent<BabySlime>() is BabySlime b ? b.DrawScale : 1f);

        /// <summary>Live height of the top of the body dome above the feet. Every peer. Follows the squash of a nap.</summary>
        internal float StackSeatTopLive() => GetComponent<BabySlime>() is BabySlime b ? b.SeatTopAbove() : StackHeight();

        /// <summary>Host only. True while this slime runs a job of its own.</summary>
        private bool StackHasJob => OnTrip || _gh.Active || _jf.Active || FleaTarget != null || MedicTarget != null || _dTarget != null || DistractActive;

        /// <summary>Host only. The facts the stack rules need. <paramref name="monster"/> is the nearest threat in metres.</summary>
        internal StackFacts StackFactsNow(StartOfRound round, float monster, bool asRider)
        {
            bool own = _sync != null && StackHost.IsOwnHold(_sync);
            return new StackFacts
            {
                Grown = true,
                TooBig = IsTooBig,
                Dead = isEnemyDead,
                HasJob = !asRider && StackHasJob,
                MonsterNear = monster < StackMonsterRange,
                InFacility = InFacility || IsAway,
                InRoom = ShipRoomNow(round),
                Aboard = IsAboard(round),
                InHull = ShipHullBox.Distance(round, transform.position) < 1f,
                ShipLanded = round.shipHasLanded && !round.shipIsLeaving && !round.inShipPhase,
                Recall = ShipRecall.Active,
                Resting = asRider || _plan.Mode == TravelMode.Resting || IsNapping,
                Hopping = _hopper != null && _hopper.IsHopping,
                Floating = IsFloating,
                InChain = InChain || ShipChainHost.Holds(this),
                Launching = SlimeLaunch.IsLaunching(_sync) || SlimeEjection.IsEjecting(_sync),
                Held = Captured && !own,
                Scared = _sync != null && _sync.HostEmotion == SlimeEmotion.Scared,
                HurtRecent = Time.time - _lastHurtAt < 5f,
                Size = StackHeight(),
                Id = NetworkObjectId,
            };
        }

        /// <summary>
        /// Host only. The facts an invite reads about a guest: the stack facts with "resting or napping" as idle, the job and trip terms of the nap rules,
        /// and the busy facts a nap also refuses (dance, flight, super jump, a fed slime). A napping guest is a valid guest.
        /// </summary>
        internal StackFacts InviteFactsNow(StartOfRound round, float monster)
        {
            var f = StackFactsNow(round, monster, false);
            f.Resting = _plan.Mode == TravelMode.Resting || IsNapping;
            f.HasJob = NapJobTerm(round) != "none" || (Casino != null && Casino.Active) || (CookingPot.For(_sync) is { } pot && pot.Cooking);
            f.Dancing = (_sync != null && (_sync.EmoteDancing.Value || _sync.DistractDancing.Value)) || Time.time < _showUntil;
            f.Fleeing = _fleeUntil > 0f || _te.Active;
            f.SuperJump = _shaft.Phase != ShaftPhase.None || _travelJump;
            f.Fed = Time.time - _napFedAt < 5f;
            f.Riding = StackHost.IsRider(this);
            f.HasRiders = StackHost.HasRiders(this);
            f.CooldownOver = Time.time >= _stackCooldownUntil;
            return f;
        }

        /// <summary>Host only. The slime stands in the ship room: the walk map when it is ready, else the room bounds.</summary>
        private bool ShipRoomNow(StartOfRound round)
        {
            if (IsTooBig || InFacility || IsAway) return false;
            var p = transform.position;
            bool ready = ShipWalkMap.Ready;
            bool onShip = false, inShip = false, inBounds = false;
            if (ready) { onShip = ShipWalkMap.OnMap(p, out var kind) && kind == FloorKind.Ship; inShip = onShip && ShipClearance.InShip(p); }
            else inBounds = round.shipInnerRoomBounds != null && round.shipInnerRoomBounds.bounds.Contains(p);
            return StackRules.InShipRoom(IsTooBig, InFacility || IsAway, ready, onShip, inShip, inBounds);
        }

        /// <summary>Host only. Runs in the idle step of the tick, before the wander decision. True when this slime joined a stack.</summary>
        private bool StackIdleTick(in TickValues tick)
        {
            if (Time.time < _stackTryAt || Time.time < _stackCooldownUntil) return false;
            if (_mode != Mode.Out && _mode != Mode.Idle) return false;
            if (_plan.Mode != TravelMode.Resting || tick.TripGoal) return false;
            _stackTryAt = Time.time + StackRules.NextTry(Random.value);
            using (FrameWatch.Time("stack join"))
                return StackHost.TryJoin(this, tick.Round, tick.Monster);
        }

        /// <summary>Host only. While riders sit on this slime it stays put.</summary>
        private bool StackBaseStays()
        {
            if (!StackHost.HasRiders(this)) return false;
            _plan.Rest(1f);
            NapMarkIdle(); // a base with riders is idle: the whole stack may doze
            return true;
        }

        /// <summary>Host only. This slime moves, fights or leaves: every rider hops off.</summary>
        internal void DropRiders(string why)
        {
            if (IsServer && StackHost.HasRiders(this)) StackHost.DropAll(this, why);
        }

        internal void StackLease()
        {
            _stackLeaseEnd = Time.time + StackRules.Lease(Random.value);
            _stackSeatedAt = Time.time;
            _stackVersion = NapSignals.VersionFor(Kind, IsTooBig, NapHost.FreshSignals());
        }

        /// <summary>Host only. A seated rider probes for a job when its kind's signals changed, or after the ceiling.</summary>
        internal bool StackProbeDue(in NapSignals now, bool shipNoJobs = false) =>
            StackRules.ProbeDue(StackLeaseOver, NapSignals.VersionFor(Kind, IsTooBig, now) != _stackVersion, Time.time - _stackSeatedAt, shipNoJobs);

        /// <summary>
        /// Host only. Runs one AI interval for the seated rider (as a napper's backstop does). True when that interval found a job
        /// or a way home: the rider then leaves. The interval moves nothing: the chores that move the body are skipped.
        /// </summary>
        internal bool StackJobProbe(in NapSignals now)
        {
            _stackSeatedAt = Time.time;
            _stackVersion = NapSignals.VersionFor(Kind, IsTooBig, now);
            _stackProbe = true;
            try { DoAIInterval(); }
            finally { _stackProbe = false; }
            return !_napIdleMark;
        }

        /// <summary>True only inside <see cref="StackJobProbe"/>: the interval runs for a seated rider and stops at the idle step.</summary>
        private bool _stackProbe;

        /// <summary>Host only. True when this kind is launched out of the ship at touchdown.</summary>
        internal bool StackPopsAtLanding(StartOfRound round) =>
            LaunchEnabled && StackRules.LeavesAtLanding(LaunchRules.DoorSizePlan(Kind, OnCompany(round)) == DoorPlan.StayAboard);

        internal bool StackMayJoinBeforeNap(StartOfRound round) =>
            StackRules.JoinBeforeNap(ShipRoomNow(round), IsTooBig, StackHost.HasRiders(this), Time.time >= _stackCooldownUntil);

        internal void StackCooldownClear() => _stackCooldownUntil = 0f;

        /// <summary>Host only. A base with riders stays put, unless a job of its own starts: then the riders hop off first.</summary>
        private bool StackBaseHold()
        {
            if (!StackHost.HasRiders(this)) return false;
            if (StackHasJob) { DropRiders(StackLeave.BaseJob.ToString()); return false; }
            if (_plan.Mode != TravelMode.Resting) _plan.Rest(1f);
            return true;
        }
        internal bool StackLeaseOver => Time.time >= _stackLeaseEnd;
        internal void StackCooldown() => _stackCooldownUntil = Time.time + StackRules.LeaveCooldown;
    }
}
