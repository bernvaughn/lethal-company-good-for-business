using System;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>A fault in the clinger code must never cut a slime's Update short. One warning per place per session.</summary>
    internal static class ClingerSafe
    {
        public static void Run(Action action, string where)
        {
            try { action(); }
            catch (Exception e) { Warn(where, e); }
        }

        public static void Warn(string where, Exception e)
        {
            if (WarnOnce.First(where))
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Clinger code failed in {where}: {e}");
        }
    }
}
