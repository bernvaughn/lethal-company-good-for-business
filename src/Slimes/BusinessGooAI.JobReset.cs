using System.Collections.Generic;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        /// <summary>
        /// Host only. Ends every job, trip and run this slime still holds, with a named reason. Used at take-off and as a backstop at the
        /// landing start, so a leftover job never keeps a too-big slime out of the landing launch. Returns the names of what it ended.
        /// </summary>
        internal IReadOnlyList<string> EndLeftoverJobs(StartOfRound round, string reason)
        {
            var ended = new List<string>();
            if (Errand != null) { Errand.Abort(reason); ended.Add("errand"); }
            if (Porter != null && Porter.Active) { Porter.End(reason); ended.Add("Porter run"); }
            if (Scav != null && Scav.Active) { Scav.OnRecall(round, reason); ended.Add("Scavenger trip"); }
            if (Casino != null && Casino.Active) { Casino.OnRecall(round, reason); ended.Add("Casino visit"); }
            if (DistractActive) { EndDistraction(reason); ended.Add("distraction"); }
            if (_hold.Active) { ClearTripHold(true); ended.Add("trip hold"); }
            if (_jf.Active) { _jf.Active = false; ended.Add("job flee"); }
            if (_tallyOpen) { _tallyOpen = false; JobCourage.Tally.Abandon(Kind.ToString(), reason); ended.Add("open trip"); }
            if (_mode == Mode.Out || _mode == Mode.ToDoor || _mode == Mode.Returning || _leg != ScoutLeg.None || _pRoom >= 0 || _pLeaving)
            {
                _mode = Mode.Idle;
                _leg = ScoutLeg.None;
                _pRoom = -1;
                _pLeaving = false;
                ended.Add("trip");
            }
            if (ended.Count > 0)
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + LandingLaunchLines.Leftover(Kind.ToString(), SizeText(), ended, reason));
            return ended;
        }
    }
}
