using System.Collections.Generic;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;
using UnityEngine.AI;

namespace GoodForBusiness.Slimes
{
    /// <summary>The idle parade: what one slime tells the parade about itself, its hooks into the tick, and the leader's goal and route.</summary>
    public partial class BusinessGooAI
    {
        private float _paradeTryAt, _paradeCooldownUntil;
        private bool _paradeSeen, _paradeGate;

        /// <summary>Host only. The facts the parade rules need. Size is the drawn body scale: cheap, and the same order as the body height.</summary>
        internal ParadeFacts ParadeFactsNow(StartOfRound round, float monster)
        {
            return new ParadeFacts
            {
                Grown = _sync != null,
                TooBig = IsTooBig,
                Dead = isEnemyDead,
                HasJob = OnTrip || IsTravelPace() || FleaTarget != null || MedicTarget != null || _jf.Active || _gh.Active || _hold.Active || _dTarget != null
                    || (_mode != Mode.Idle && _mode != Mode.Out),
                MonsterNear = monster < StackMonsterRange,
                InFacility = InFacility || IsAway,
                Aboard = IsAboard(round),
                InHull = ShipHullBox.Distance(round, transform.position) < 1f,
                ShipLanded = round.shipHasLanded && !round.shipIsLeaving && !round.inShipPhase,
                Recall = ShipRecall.Active || HeadHomeNow(),
                Resting = _plan.Mode == TravelMode.Resting,
                Hopping = _hopper != null && _hopper.IsHopping,
                Floating = IsFloating,
                InChain = InChain || ShipChainHost.Holds(this),
                Launching = SlimeLaunch.IsLaunching(_sync) || SlimeEjection.IsEjecting(_sync),
                Held = Captured || _holdHost,
                Scared = _sync != null && _sync.HostEmotion == SlimeEmotion.Scared,
                HurtRecent = Time.time - _lastHurtAt < 5f,
                Fed = Time.time - _napFedAt < 5f,
                Napping = _napping,
                Stacked = IsStackRider || HasStackRiders,
                Size = _hopper != null ? _hopper.BodyScale : 1f,
                Radius = _hopper != null ? _hopper.Radius : 0.5f,
                Id = NetworkObjectId,
            };
        }

        /// <summary>
        /// Host only. Runs in the idle step of the tick. A member of a parade marks the tick idle and ends it (no wander decision, no search).
        /// Any other slime rolls now and then whether to form a parade with idle slimes near it. True when this slime is in a parade.
        /// </summary>
        private bool ParadeIdleTick(StartOfRound round, float monster, bool inShip, bool tripGoal)
        {
            if (ParadeHost.IsMember(this)) { _paradeSeen = true; NapMarkIdle(); return true; }
            if (inShip || Time.time < _paradeTryAt || Time.time < _paradeCooldownUntil) return false;
            if (_mode != Mode.Out && _mode != Mode.Idle) return false;
            if (_plan.Mode != TravelMode.Resting || tripGoal) return false;
            _paradeTryAt = Time.time + ParadeRules.NextTry(Random.value);
            if (!ParadeRules.Forms(Random.value)) return false;
            bool formed;
            using (FrameWatch.Time("parade form")) formed = ParadeHost.TryForm(this, round, monster);
            if (!formed) return false;
            _paradeSeen = true;
            NapMarkIdle();
            return true;
        }

        /// <summary>
        /// End of every AI interval. A member whose interval got to the job steps but never to the idle step has a job, danger or another
        /// business: it leaves in this same tick. An interval that ended early (hopping, fleeing) says nothing, and the 0.5 s check covers it.
        /// </summary>
        private void ParadeAfterInterval()
        {
            bool reached = _paradeGate, seen = _paradeSeen;
            _paradeGate = _paradeSeen = false;
            if (reached && !seen && ParadeHost.IsMember(this)) ParadeHost.Leave(this, ParadeLeave.Job);
        }

        /// <summary>Host only. This slime's wander circle: the place it wanders from and how far.</summary>
        private bool ParadeCircle(StartOfRound round, out float x, out float z, out float range)
        {
            x = z = range = 0f;
            if (!ShipExit.TryOutsideWorld(round, out var ramp)) return false;
            var center = LaunchEnabled && _launchAnchor.HasValue ? _launchAnchor.Value : ramp;
            x = center.x; z = center.z;
            var cfg = GoodForBusinessPlugin.ModConfig;
            range = IsTooBig ? RoamRange(round)
                : WanderRange(round, WanderTable.ParseRange(cfg.WanderRangePerSizeStage.Value), SizeStage.Value, _sync != null ? _sync.PersonalSize : 1f);
            return true;
        }

        /// <summary>Host only. The leader picks the goal for the whole line: 12 to 30 m away, inside every member's wander circle. Up to three picks.</summary>
        internal bool ParadePickGoal(List<BusinessGooAI> line, out Vector3 goal)
        {
            goal = default;
            var round = StartOfRound.Instance;
            if (round == null) return false;
            var anchors = new List<(float x, float z)>();
            var ranges = new List<float>();
            foreach (var g in line)
            {
                if (!g.ParadeCircle(round, out float ax, out float az, out float r)) return false;
                anchors.Add((ax, az));
                ranges.Add(r);
            }
            for (int i = 0; i < 3; i++)
            {
                if (DriveDeadline.Expired) return false;
                if (!(IsTooBig ? TryPickRoamSpot(out var spot) : TryPickMoonSpot(out spot))) return false;
                float dx = spot.x - transform.position.x, dz = spot.z - transform.position.z;
                if (ParadeRules.GoalBand(Mathf.Sqrt(dx * dx + dz * dz)) && ParadeRules.InsideAll((spot.x, spot.z), anchors, ranges)) { goal = spot; return true; }
                IdleSpotHost.Release(NetworkObjectId);
            }
            return false;
        }

        /// <summary>Host only. One nav mesh path from here to the goal. A complete path only: a straight line is no route for a line of slimes.</summary>
        internal bool ParadeRoute(StartOfRound round, Vector3 goal, List<(float x, float z)> corners)
        {
            var path = new NavMeshPath();
            if (!NavMesh.SamplePosition(transform.position, out var a, 2f, NavMesh.AllAreas)
                || !NavMesh.SamplePosition(goal, out var b, 2f, NavMesh.AllAreas)
                || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete) return false;
            var list = new List<(float x, float z)>();
            foreach (var c in path.corners) list.Add((c.x, c.z));
            list.Add((goal.x, goal.z));
            list = KeepOffHull(round, list);
            corners.Clear();
            corners.AddRange(list);
            return corners.Count > 0;
        }

        /// <summary>Host only. One route sample: room for the largest member, and no bridge, ship, doorway or keep-clear circle.</summary>
        internal bool ParadeSampleOk(StartOfRound round, Vector3 p, float largestRadius, List<Vector3> doors)
        {
            if (!NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas)) return false;
            float edge = NavMesh.FindClosestEdge(hit.position, out var eh, NavMesh.AllAreas) ? eh.distance : 99f;
            float door = float.MaxValue;
            foreach (var d in doors)
            {
                float dx = d.x - hit.position.x, dz = d.z - hit.position.z;
                float m = Mathf.Sqrt(dx * dx + dz * dz);
                if (m < door) door = m;
            }
            return ParadeRules.RoomOk(edge, largestRadius, BridgeStrips.IsOnAny(hit.position), ShipHullBox.Distance(round, hit.position), door,
                IsShipBelow(round, hit.position), InKeepClearCircle(hit.position), GoodForBusinessAPI.IsWanderBlocked(hit.position));
        }

        /// <summary>Host only. This slime leads: it walks the stored route to the goal with its normal hop drive.</summary>
        internal void ParadeLead((float x, float z) goal)
        {
            if (_mode != Mode.Out) _mode = Mode.Out;
            _plan.SetGoal(goal, false);
            _goal3 = null;
            _idleGoal = false;
        }

        /// <summary>Host only. This slime left its parade. A leader that leaves without a job of its own stops walking the parade route.</summary>
        internal void ParadeLeft(bool restPlan)
        {
            _paradeCooldownUntil = Time.time + ParadeRules.Cooldown;
            if (restPlan) _plan.Rest(RestSeconds());
        }

        internal bool ParadePlanResting => _plan.Mode == TravelMode.Resting;
        internal void ParadeDelay(float seconds) => _plan.Delay(seconds);
        internal bool ParadeHopping => _hopper != null && _hopper.IsHopping;
        internal float ParadeSecondsSinceLanding => _hopper != null ? _hopper.SecondsSinceLanding : 99f;
        internal float ParadeMaxHop => _hopper != null ? _hopper.MaxHopMeters : 1f;
        internal bool ParadeStep(Vector3 world) => _hopper != null && _hopper.StepTo(world);
    }
}
