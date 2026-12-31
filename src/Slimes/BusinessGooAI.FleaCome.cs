using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GameNetcodeStuff;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. The walking half of a slime that comes for a Snare Flea. <see cref="FleaComeHost"/> decides.</summary>
    public partial class BusinessGooAI
    {
        /// <summary>The player with a Snare Flea this slime walks to. Set and cleared by <see cref="FleaComeHost"/>.</summary>
        internal PlayerControllerB? FleaTarget;
        private bool _fleaArrived;

        private bool FleaComeTick()
        {
            var p = FleaTarget;
            if (p == null) { _fleaArrived = false; return false; }
            if (p.isPlayerDead || _sync == null) { FleaTarget = null; _fleaArrived = false; return false; }
            if (_sync.ClingerReach(p, true, out _, out _))
            {
                _plan.Rest(1f);
                if (!_fleaArrived)
                {
                    _fleaArrived = true;
                    _sync.FleaCall();
                    if (FleaTripArrivedInside) ModLog.Debug(FleaInsideTrip.AtPlayerLine(p.playerUsername ?? "?"));
                }
                return true;
            }
            _fleaArrived = false;
            var pos = transform.position;
            var pp = p.transform.position;
            var toward = new Vector3(pp.x - pos.x, 0f, pp.z - pos.z);
            float dist = toward.magnitude;
            var goal = pp;
            float stop = BodyRadius + 1f;
            if (dist > stop + 0.5f) goal = pp - toward / dist * stop; // stop short, so the hop does not land on the player
            _plan.SetGoal((goal.x, goal.z), false);
            return true;
        }
    }
}
