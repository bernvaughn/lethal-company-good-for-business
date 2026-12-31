using System;
using System.Diagnostics;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        private static readonly FaultPark Parks = new FaultPark();
        private int _lastKey = -1;
        private bool _parkLogged;

        /// <summary>The slime's mode, travel mode and job flags in one int. A few field reads.</summary>
        internal int StateKey()
        {
            var jobs = SlimeJobBits.None;
            if (Porter != null && Porter.Active) jobs |= SlimeJobBits.Porter;
            bool trip = IsAway || InFacility;
            if (Kind == SlimeType.Scavenger && trip) jobs |= SlimeJobBits.Scavenger;
            if (Kind == SlimeType.Casino && trip) jobs |= SlimeJobBits.Casino;
            if (_pt.Active) jobs |= SlimeJobBits.PlayerTrip;
            if (_jf.Active) jobs |= SlimeJobBits.JobFlee;
            if (_gh.Active) jobs |= SlimeJobBits.GrownHome;
            if (IsFloating) jobs |= SlimeJobBits.Floating;
            if (Captured) jobs |= SlimeJobBits.Captured;
            if (isEnemyDead) jobs |= SlimeJobBits.Dead;
            if (InFacility) jobs |= SlimeJobBits.InFacility;
            if (SlimeLaunch.IsLaunching(_sync)) jobs |= SlimeJobBits.Launching;
            return SlimeStateKey.Pack((int)_mode, (int)_plan.Mode, jobs);
        }

        // Records a crumb when the state key changed since the last host tick. Nothing else.
        private void TrackState()
        {
            long t0 = Stopwatch.GetTimestamp();
            int key = StateKey();
            if (key != _lastKey)
            {
                int old = _lastKey < 0 ? key : _lastKey;
                _lastKey = key;
                ModFault.Crumb(CrumbKind.State, this, "state", key, old);
                SlimeStateKey.JobEdges(old, key, out var started, out var ended);
                if (started != SlimeJobBits.None) ModFault.Crumb(CrumbKind.JobStart, this, "job start", key, (int)started);
                if (ended != SlimeJobBits.None) ModFault.Crumb(CrumbKind.JobEnd, this, "job end", key, (int)ended);
            }
            SlimeLoopCost.AddCrumbs(t0);
        }

        /// <summary>True while the slime sits out after repeated faults. Logs the park end once.</summary>
        private bool ParkedAfterFaults()
        {
            double now = ModFault.Now();
            if (Parks.IsParked(NetworkObjectId, now)) return true;
            if (_parkLogged && Parks.TakeResumed(NetworkObjectId, now))
            {
                _parkLogged = false;
                ModLog.Warn($"slime #{NetworkObjectId} {Kind} resumed after a fault park");
            }
            return false;
        }

        // A faulting slime gives up its job and rests, so the same fault does not repeat every frame.
        private void FaultRecover(string site, Exception e)
        {
            ModFault.Report(site, e, this);
            try
            {
                if (Parks.Fault(NetworkObjectId, ModFault.Now()))
                {
                    _parkLogged = true;
                    ModLog.Warn($"slime #{NetworkObjectId} {Kind} parked for {FaultPark.ParkSeconds:0} s after repeated faults in {site}");
                }
            }
            catch { }
            RecoverAfterFault();
        }

        private void RecoverAfterFault()
        {
            try { _hopper?.CancelForCapture(); } catch { }
            try { Porter?.End("fault"); } catch { }
            try { ClearTripHold(true); } catch { }
            try { _fleeUntil = 0f; } catch { }
            try { _plan.Rest(2f); } catch { }
        }
    }
}
