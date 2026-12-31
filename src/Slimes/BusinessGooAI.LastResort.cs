using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>An indoor last resort that puts the slime back where the same refusal will happen again is no last resort: two per goal, then the goal is dropped.</summary>
    public partial class BusinessGooAI
    {
        private readonly LastResortRepeat _lastResorts = new LastResortRepeat();
        private bool _scoutOwnLevel;
        private Vector3? _ownLevelGoal;
        private int _ownLevelLanding = int.MinValue;

        private string LastResortKey()
        {
            var g = _ladderGoal;
            return LastResortRepeat.Key(LadderGoalName(), g.x, g.y, g.z);
        }

        /// <summary>
        /// Host only. Asks for one last resort for the current goal. True when it may go on (and is counted).
        /// False when two were used already: the goal is dropped and the slime does something useful here.
        /// </summary>
        private bool LastResortAllowed(StartOfRound round)
        {
            string key = LastResortKey();
            int landing = SlimeLaunch.LandingId;
            if (_lastResorts.Allowed(key, landing)) { _lastResorts.Note(key, landing); return true; }
            DropIndoorGoal(round);
            return false;
        }

        private void DropIndoorGoal(StartOfRound round)
        {
            var pos = transform.position;
            string goalName = LadderGoalName();
            string next = "wandering on this level";
            _lastIndoorMove = Time.time;
            _indoorFailures = 0;
            _ladderStall.Reset();
            _ladderTries.Reset();
            _stallBackoffUntil = 0f;
            _lastResorts.Clear();
            if (CasinoExitOnStall(pos)) return;
            if (GrownHomeInside)
            {
                ModLog.Debug(LastResortRepeat.DropLine(Kind.ToString(), goalName, "going home by the last way"));
                GrownHomeTeleport("last resort repeated for " + goalName, Flat(pos, _ladderGoal));
                return;
            }
            if (Casino != null && Casino.Active)
            {
                ModLog.Debug(LastResortRepeat.DropLine(Kind.ToString(), goalName, "picking another casino spot"));
                Casino.OnStalled(pos);
                return;
            }
            if (Kind == SlimeType.Scout && _mode == Mode.Inside && (_leg == ScoutLeg.ToMain || _leg == ScoutLeg.ToStart))
            {
                _scoutOwnLevel = true;
                _ownLevelGoal = null;
                _ownLevelLanding = SlimeLaunch.LandingId;
                next = "scouting this level";
            }
            else if (_pt.Active) { next = "ending the trip"; ModLog.Debug(LastResortRepeat.DropLine(Kind.ToString(), goalName, next)); EndPlayerTrip(round, TripStop.NoRoute); return; }
            else if (_medicPlayer != null) { next = "ending the call"; ClearMedicCall("last resort repeated"); }
            else if (Kind == SlimeType.Rescue && _rGoal.HasValue) { next = "picking another rescue"; _rGoal = null; _rTarget = -1; _rNextPick = Time.time + 2f; }
            else if (Scav != null && Scav.Active) { next = "ending the trip"; Scav.OnRecall(round, "last resort repeated"); }
            ModLog.Debug(LastResortRepeat.DropLine(Kind.ToString(), goalName, next));
            var node = OwnLevelNode(pos);
            if (node.HasValue) SetGoal3(node.Value, false);
            else _plan.Rest(RestSeconds());
        }

        /// <summary>An inside node on this level: 4 m or more away, with a full nav path from here.</summary>
        private Vector3? OwnLevelNode(Vector3 pos)
        {
            for (int i = 0; i < 12; i++)
            {
                if (!TryPickInsideNode(out var n)) return null;
                if (Flat(pos, n) < 4f || Mathf.Abs(n.y - pos.y) > 2f) continue;
                if (NavLength(pos, n, out _)) return n;
            }
            return null;
        }

        /// <summary>The Scout's goal on its own level, after the far goal was dropped. Kept for the leg.</summary>
        private Vector3? ScoutOwnLevelGoal()
        {
            if (_ownLevelLanding != SlimeLaunch.LandingId) { _scoutOwnLevel = false; _ownLevelGoal = null; return null; }
            if (!_ownLevelGoal.HasValue) _ownLevelGoal = OwnLevelNode(transform.position);
            return _ownLevelGoal;
        }
    }
}
