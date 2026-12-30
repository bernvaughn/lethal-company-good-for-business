using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Egg
{
    /// <summary>Shows the new-kind tips one after another on this peer.</summary>
    internal static class NewKindTips
    {
        public static void Show(int[] kinds)
        {
            var host = GoodForBusinessPlugin.Instance;
            if (host == null || kinds == null || kinds.Length == 0) return;
            foreach (var tip in HatchNotice.Tips(kinds.Select(k => (SlimeType)k).ToList())) ModTips.Show(tip.Header, tip.Body);
        }
    }
}
