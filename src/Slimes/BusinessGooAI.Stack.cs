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
        private float _stackShapeScale = -1f, _stackHeight = 1f, _stackTop, _stackExtentX;

        /// <summary>Metres from a threat that keeps a slime off a stack and knocks it off one.</summary>
        internal const float StackMonsterRange = 12f;

        internal float NearestMonsterDistance() => NearestMonster(out _);

        internal bool IsStackRider => StackHost.IsRider(this);
        internal bool HasStackRiders => StackHost.HasRiders(this);

        /// <summary>Host only. Body height in metres, from the renderers. A slime with none counts as one metre. Cached per size.</summary>
        internal float StackHeight() => StackShape().height;

        /// <summary>
        /// Host only. Height of the body, the top of it above the slime's feet, and the half width, in metres. Measured from the
        /// renderers once per size: the slime rests when it joins or carries a stack, so the value does not move with the hop squash.
        /// </summary>
        internal (float height, float top, float extentX) StackShape()
        {
            float scale = transform.lossyScale.y;
            if (Mathf.Abs(scale - _stackShapeScale) > 0.001f)
            {
                StackHost.CountMeasure();
                _stackShapeScale = scale;
                bool any = false;
                var b = new Bounds();
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    if (r == null || !r.enabled) continue;
                    if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                }
                _stackHeight = any ? Mathf.Max(0.2f, b.size.y) : 1f;
                _stackTop = any ? b.max.y - transform.position.y : 1f;
                _stackExtentX = any ? b.extents.x : 0.5f;
            }
            return (_stackHeight, _stackTop, _stackExtentX);
        }

        /// <summary>Host only. True while this slime runs a job of its own.</summary>
        private bool StackHasJob => ParadeHost.IsMember(this) || OnTrip || _gh.Active || _jf.Active || FleaTarget != null || MedicTarget != null || _dTarget != null || DistractActive;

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
                Aboard = IsAboard(round),
                InHull = ShipHullBox.Distance(round, transform.position) < 1f,
                ShipLanded = round.shipHasLanded && !round.shipIsLeaving && !round.inShipPhase,
                Recall = ShipRecall.Active,
                Resting = asRider || _plan.Mode == TravelMode.Resting,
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

        /// <summary>Host only. Runs in the idle step of the tick, before the wander decision. True when this slime joined a stack.</summary>
        private bool StackIdleTick(in TickValues tick)
        {
            if (tick.InShip || Time.time < _stackTryAt || Time.time < _stackCooldownUntil) return false;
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
            // Every reason but the plain hop (a leader hops all the time) also takes the slime out of a parade.
            if (IsServer && ParadeRules.LeavesParade(why)) ParadeHost.Leave(this, ParadeLeave.Job);
        }

        internal void StackLease()
        {
            _stackLeaseEnd = Time.time + StackRules.Lease(Random.value);
            _stackSeatedAt = Time.time;
            _stackVersion = NapSignals.VersionFor(Kind, IsTooBig, NapHost.FreshSignals());
        }

        /// <summary>Host only. A rider whose lease is over leaves only when its kind's signals changed since it sat, or after the ceiling.</summary>
        internal bool StackLeaseLeave(in NapSignals now) =>
            StackRules.LeaseLeave(StackLeaseOver, NapSignals.VersionFor(Kind, IsTooBig, now) != _stackVersion, Time.time - _stackSeatedAt);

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
