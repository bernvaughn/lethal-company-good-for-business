using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        // A full ship, or a queue at the ramp, is a normal state. A slime that finds no place rests, and tries again later.
        private readonly CrowdBackoff _crowd = new CrowdBackoff();
        private int _crowdNeighbours;
        internal static readonly SearchTurns Turns = new SearchTurns();
        private int _aiWaited;
        private bool _aiPhased;
        private static int _aiFrame = -1;
        internal static double AiSpent;

        private static double AiSpentFor(int frame)
        {
            if (frame != _aiFrame) { _aiFrame = frame; AiSpent = 0.0; }
            return AiSpent;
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
        private bool CrowdEligible(StartOfRound round, HopRefusal refusal)
        {
            if (IsTooBig || InFacility) return false;
            bool aboard = IsAboard(round);
            bool returning = _mode == Mode.Returning;
            bool atRamp = returning && (Flat(transform.position, RampFoot(round)) < 4f || (ShipWalkMap.Ready && ShipWalkMap.OnMap(transform.position, out _)));
            bool wantsOut = _mode == Mode.Out || _mode == Mode.ToDoor || _mode == Mode.ToDeck;
            return CrowdRules.IsCrowdRefusal(aboard, IsTooBig, wantsOut, JobBusy || (Porter != null && Porter.Active), atRamp, returning, refusal);
        }

        private bool EligibleForCrowdRest(StartOfRound round) => CrowdEligible(round, HopRefusal.OtherSlime);

        /// <summary>True while a crowd back-off holds this slime at rest. A neighbour that left ends it.</summary>
        private bool CrowdResting(StartOfRound round)
        {
            if (_crowd.Streak == 0) return false;
            if (!CrowdEligible(round, HopRefusal.OtherSlime)) { _crowd.Success(); return false; }
            return _crowd.Blocks(Time.time, CrowdNeighbours());
        }

        private void CrowdFail()
        {
            _crowd.Fail(Time.time, _rng.NextDouble(), CrowdNeighbours());
            _stuck.Reset();
        }

        /// <summary>Runs a heavy search only when the shared per-frame budget has a turn. Charges the time to the frame.</summary>
        private bool SearchWithTurn(System.Func<bool> search)
        {
            int frame = Time.frameCount;
            if (!Turns.TryBegin(NetworkObjectId, frame)) return false;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try { return search(); }
            finally { Turns.End(frame, (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency); }
        }
    }
}
