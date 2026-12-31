using GoodForBusiness.Logic;
using GoodForBusiness.Patches;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        // A full ship, or a queue at the ramp, is a normal state. A slime that finds no place rests, and tries again later.
        private readonly CrowdBackoff _crowd = new CrowdBackoff();
        // One cap per frame for everything that may wait: searches, AI intervals, danger scans and timed checks.
        internal static readonly ThinkBudget Think = new ThinkBudget();
        internal static readonly SearchTurns Turns = new SearchTurns(ThinkBudget.ThinkMs, Think.Budget);
        private bool _aiPhased;

        /// <summary>The kinds of waiting work. Part of the think queue key.</summary>
        internal static class ThinkKind
        {
            public const int AiInterval = 0, DangerScan = 1, Separate = 2, UnderMap = 3, UnderHull = 4, OutsideShutDoor = 5, BuildingClear = 6;
        }

        internal static string CrowdCounts()
        {
            int idle = 0, returning = 0, outside = 0, bigOutside = 0;
            var round = StartOfRound.Instance;
            foreach (var slime in GooSpawner.Live)
            {
                if (slime == null || round == null) continue;
                if (slime._mode == Mode.Returning) returning++;
                if (slime._mode == Mode.Out) outside++;
                if (slime.IsAboard(round))
                {
                    if (slime._mode == Mode.Idle) idle++;
                }
                else if (slime.IsTooBig) bigOutside++;
            }
            return $"slimes {GooSpawner.Live.Count}, idle aboard {idle}, returning {returning}, out {outside}, too big outside {bigOutside}";
        }

        /// <summary>Slimes within one body width and a metre of this one, on the same floor.</summary>
        private int CrowdNeighbours()
        {
            if (_hopper == null) return 0;
            var p = transform.position;
            float reach = 2f * TargetRadius + 1f;
            int n = 0;
            foreach (var h in SlimeHopper.All)
            {
                if (h == null || h.transform == transform) continue;
                var q = h.transform.position;
                if (FloorJump.OtherFloor(p.y, q.y)) continue;
                float dx = p.x - q.x, dz = p.z - q.z;
                if (dx * dx + dz * dz <= reach * reach) n++;
            }
            return n;
        }

        /// <summary>The slime that waits its turn: idle and aboard with no job, or door-size and Returning at the ramp.</summary>
        private bool IdleAboard(StartOfRound round) =>
            CrowdRules.IdleAboard(_mode == Mode.Idle, IsAboard(round), HasTravelJob(),
                BusyNow || _pt.Active || _gh.Active || _rGoal.HasValue || _jf.Active);

        private bool CrowdEligible(StartOfRound round, HopRefusal refusal)
        {
            if (InFacility) return false;
            if (IdleAboard(round))
                return CrowdRules.IsCrowdRefusal(true, false, false, false, false, false, refusal);
            if (IsTooBig) return false;
            bool aboard = IsAboard(round);
            bool returning = _mode == Mode.Returning || ShipRecall.Active;
            bool atRamp = returning && (aboard || Flat(transform.position, RampFoot(round)) < 4f
                || (ShipWalkMap.Ready && ShipWalkMap.OnMap(transform.position, out var floor) && floor != FloorKind.Ground));
            bool wantsOut = _mode == Mode.Out || _mode == Mode.ToDoor || _mode == Mode.ToDeck;
            bool working = BusyNow || HasTravelJob();
            return CrowdRules.IsCrowdRefusal(aboard, IsTooBig, wantsOut, working, atRamp, returning, refusal);
        }

        private bool EligibleForCrowdRest(StartOfRound round) => CrowdEligible(round, HopRefusal.OtherSlime);

        /// <summary>True while a crowd back-off holds this slime at rest. A neighbour that left ends it.</summary>
        private bool CrowdResting(StartOfRound round)
        {
            if (_crowd.Streak == 0) return false;
            if (!EligibleForCrowdRest(round))
            {
                _crowd.Success();
                return false;
            }
            return _crowd.Blocks(Time.time, CrowdNeighbours());
        }

        private void CrowdFail()
        {
            _crowd.Fail(Time.time, _rng.NextDouble(), CrowdNeighbours());
            _stuck.Reset();
            _stall.Reset();
            _gate.Reset();
            _ladderStall.Reset();
            _wrongFloor.Reset();
            _plan.Rest(0f);
        }

        // Nested floor and super jump searches belong to the drive turn that started them.
        private bool _searchActive;
        private bool _roomPending;

        internal bool BeginSearch(out SearchScope scope)
        {
            scope = default;
            if (_searchActive) return true;
            if (!Turns.TryBegin(NetworkObjectId, Time.frameCount)) return false;
            _searchActive = true;
            scope = new SearchScope(this);
            return true;
        }

        /// <summary>Asks the think budget for a turn of this kind. The turn gets the 4 ms deadline. Nested searches share it.</summary>
        internal bool BeginThink(int kind, int maxWaitFrames, out SearchScope scope)
        {
            scope = default;
            if (_searchActive) return true;
            if (!Think.TryBegin(ThinkBudget.Key(NetworkObjectId, kind), Time.frameCount, maxWaitFrames)) return false;
            _searchActive = true;
            scope = new SearchScope(this);
            return true;
        }

        /// <summary>A timed check that is due asks for a turn. A refused check keeps its due time and asks again next frame.</summary>
        private bool ThinkCheck(int kind, float dueAt, out SearchScope scope)
        {
            scope = default;
            return Time.time >= dueAt && BeginThink(kind, ThinkBudget.TimedCheckWait, out scope);
        }

        internal readonly struct SearchScope : System.IDisposable
        {
            private readonly BusinessGooAI _owner;
            private readonly long _start;
            private readonly DriveDeadline _previous;

            public SearchScope(BusinessGooAI owner)
            {
                _owner = owner;
                _start = System.Diagnostics.Stopwatch.GetTimestamp();
                _previous = DriveDeadline.Current;
                DriveDeadline.Current = new DriveDeadline(_start, System.Diagnostics.Stopwatch.Frequency);
            }

            public void Dispose()
            {
                if (_owner == null) return;
                DriveDeadline.Current = _previous;
                _owner._searchActive = false;
                long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - _start;
                Turns.End(Time.frameCount, elapsed * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            }
        }
    }
}
