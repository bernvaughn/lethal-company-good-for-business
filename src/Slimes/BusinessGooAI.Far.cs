using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The far think rate (host). A slime over 60 m from every living player, whose last AI interval found nothing to do, runs one interval in three.
    /// A job signal change or a monster in the band runs it at once. Jobs, trips, flee, the danger scan, hits, holds and every per-frame check are unchanged.
    /// </summary>
    public partial class BusinessGooAI
    {
        private bool _far, _farLastIdle, _farRegistered;
        private int _farSkipped, _farVersion;
        private float _farPrevAt = -1f, _farMonster = float.PositiveInfinity;

        internal bool IsFar => _far;

        /// <summary>True when the due AI interval is skipped. Host, from UpdateBody.</summary>
        private bool FarSkipInterval(StartOfRound round)
        {
            FarCheck(round);
            if (!_far || Time.time - _lastHurtAt < 5f || _fleeUntil > 0f || _jf.Active || _te.Active) { _farSkipped = 0; return false; } // hit, fleeing or in danger: every interval
            var signals = NapHost.SharedSignals();
            int version = NapSignals.VersionFor(Kind, IsTooBig, signals);
            bool skip = FarRules.SkipInterval(true, _farLastIdle, version != _farVersion, _farMonster, _napTurnBack, _farSkipped);
            if (skip) { _farSkipped++; FarHost.Skipped++; return true; }
            _farSkipped = 0;
            _farVersion = version;
            return false;
        }

        /// <summary>Twice a second per slime, on the wheel: the distance to the nearest living player, with hysteresis.</summary>
        private void FarCheck(StartOfRound round)
        {
            float now = Time.time;
            float prev = _farPrevAt < 0f ? now - Time.deltaTime : _farPrevAt;
            _farPrevAt = now;
            if (!NapWheel.Due(NetworkObjectId, prev, now, FarRules.CheckSeconds)) return;
            using (FrameWatch.Time("far check"))
            {
                FarHost.Checks++;
                float d = FarHost.NearestMeters(transform.position);
                bool was = _far;
                _far = FarRules.IsFar(_far, d, IsAboard(round) && FarHost.AnyPlayerAboard);
                _farMonster = _far ? NapMonsterDistance() : float.PositiveInfinity;
                if (was == _far) return;
                FarHost.FarCount += _far ? 1 : -1;
                _farRegistered = _far;
                if (ModLog.DebugOn) ModLog.DebugRepeat("far|count", $"Slime far {FarHost.FarCount}, near {GooSpawner.Live.Count - FarHost.FarCount} (host).", 10);
            }
        }

        private void FarForget()
        {
            if (_farRegistered) { _farRegistered = false; FarHost.FarCount--; }
            _far = false;
        }
    }
}
