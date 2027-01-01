using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A LethalThings teleporter pad moves the slime. The pad picks the spot and plays its sounds (see Compat/LethalThingsTeleporter).
    /// The slime drives its own body, so the pad's plain move would be undone by the next hop. The host places the slime
    /// through the normal teleport instead, and the slime goes on with the same job from the new place.
    /// </summary>
    public partial class BusinessGooAI
    {
        private readonly PadRepeat _padRepeat = new PadRepeat();

        internal PadFacts PadFacts() => new PadFacts
        {
            TooBig = IsTooBig,
            Spawned = IsSpawned && _sync != null,
            Alive = !isEnemyDead,
            InFacility = InFacility,
            Held = _sync != null && _sync.IsHeldAny,
            Captured = Captured,
            SeatedRider = StackHost.IsRider(this),
            Launching = _sync != null && SlimeLaunch.IsLaunching(_sync),
            Floating = IsFloating || _wasFloating,
        };

        /// <summary>Host only. False when the pad must not take this slime.</summary>
        internal bool PadAllows(out string reason) => PadRules.CanGo(PadFacts(), out reason);

        /// <summary>Host only. The pad's move at a world spot. Returns false when nothing was done.</summary>
        internal bool PadMoved(Vector3 spot, Vector3 from)
        {
            if (!IsServer) return false;
            var round = StartOfRound.Instance;
            if (round == null || round.elevatorTransform == null) return false;
            // The trap wrote the position before this call: "from" was taken before that write.
            if (_padRepeat.Seen(spot.x, spot.y, spot.z, Time.time)) return false;
            if (!PadAllows(out var why))
            {
                ModLog.DebugEvery($"Teleporter pad left a slime ({Kind}) where it is: {why}.");
                return false;
            }
            _hopper?.CancelForCapture();
            DropRiders("base on teleporter pad");
            var mode = _mode;
            var hold = _hold;
            Teleport(round.elevatorTransform.InverseTransformPoint(spot), true);
            // The normal teleport resets the mode and the hold. The job stays where it was.
            _mode = mode;
            _hold = hold;
            PadResetCounters(transform.position);
            PadLandedClientRpc();
            ModLog.Debug(PadLines.Teleported(Kind.ToString(), from.ToString("F1"), transform.position.ToString("F1")));
            return true;
        }

        /// <summary>Host only. The move is no stall: every stuck, stall and last-resort count starts again from the new place.</summary>
        private void PadResetCounters(Vector3 here)
        {
            float now = Time.time;
            _stuck.Reset();
            _stall.Reset();
            _gate.Reset();
            _wrongFloor.Reset();
            _pickProgress.Next = 0;
            _search.Reset();
            _ladderStall.Reset();
            _ladderTries.Reset();
            _stallBackoffUntil = 0f;
            _stallRepeats = 0;
            _indoorFailures = 0;
            _indoorRetries = 0;
            _lastIndoorMove = now;
            _lastResorts.Clear();
            _narrowCount = 0;
            _backoff.Hopped();
            _standoff.Reset();
            _crowd.Success();
            _noFloor.Reset();
            _movePos = here;
            _moveAt = now;
            _legSince = now;
            _goal3 = null;
            _ladderGoal = here;
            _gh.Waypoint = null;
            _gh.Watch.Seed(now, 1e9f);
            Scav?.OnPadMoved();
            // The job picks its goal again at its next interval, from here.
            _plan.SetGoal(Flat2(here), false);
            _plan.Rest(0.5f);
        }

        [ClientRpc]
        private void PadLandedClientRpc()
        {
            try
            {
                _hopper?.CancelForPad();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BusinessGooAI.PadLandedClientRpc", faultEx, this);
            }
        }
    }
}
