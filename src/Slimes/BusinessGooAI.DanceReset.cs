namespace GoodForBusiness.Slimes
{
    public partial class BusinessGooAI
    {
        /// <summary>Host only. Ends the distraction dance and clears every dance and face state, with a named reason. Not saved.</summary>
        internal void EndDanceStates(string why)
        {
            if (!IsServer) return;
            if (DistractActive) EndDistraction(why); else DanceEnd(why);
            _sync?.ClearVisualStates();
        }
    }
}
