using GoodForBusiness.Patches;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Host only. The walking half of a hurt slime eating from a giant Medic. <see cref="MedicMealHost"/> decides and bites.</summary>
    public partial class BusinessGooAI
    {
        /// <summary>The giant Medic this slime walks to. Set and cleared by <see cref="MedicMealHost"/>.</summary>
        internal BusinessGooAI? MedicTarget;
        /// <summary>True while another slime holds the Medic: this one waits at the ring.</summary>
        internal bool MedicWait;

        internal float BodyRadiusPublic => BodyRadius;

        /// <summary>No job, no flight, no recall: the slime has nothing else to do.</summary>
        internal bool HurtIdle()
            => _fleeUntil <= 0f && !_jf.Active && Errand == null && !JobBusy && !(Porter != null && Porter.Active)
               && !ShipRecall.Active && !_gh.Active && _dTarget == null && !_holdHost && !OnTrip;

        /// <summary>Host only. The Medic holds still while it is eaten, so the eater can reach it.</summary>
        internal void HoldStill(float seconds) => _showUntil = Mathf.Max(_showUntil, Celebration.Until(Time.time, seconds));

        /// <summary>Sets the walk goal to the Medic's edge, or to the wait ring. Returns false when there is no target.</summary>
        private bool MedicMealGoal()
        {
            var m = MedicTarget;
            if (m == null || m.isEnemyDead || !m.IsSpawned) { MedicTarget = null; return false; }
            var mp = m.transform.position;
            var pos = transform.position;
            var away = new Vector3(pos.x - mp.x, 0f, pos.z - mp.z);
            float dist = away.magnitude;
            away = dist > 0.01f ? away / dist : Vector3.forward;
            float want = MedicWait ? MedicMeal.WaitRing(m.BodyRadius) : m.BodyRadius + BodyRadius + 0.5f;
            if (dist <= want + 0.7f) { _plan.Rest(1f); return true; }
            var goal = mp + away * want;
            _plan.SetGoal((goal.x, goal.z), false);
            return true;
        }

        private bool MedicMealTick() => MedicTarget != null && MedicMealGoal();
    }
}
