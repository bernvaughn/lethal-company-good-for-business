using System.Collections;
using System.Linq;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Egg
{
    /// <summary>Shows the new-kind tips one after another on this peer.</summary>
    internal static class NewKindTips
    {
        public static void Show(int[] kinds)
        {
            var host = GoodForBusinessPlugin.Instance;
            if (host == null || kinds == null || kinds.Length == 0) return;
            host.StartCoroutine(Run(kinds.Select(k => (SlimeType)k).ToList()));
        }

        private static IEnumerator Run(System.Collections.Generic.List<SlimeType> kinds)
        {
            for (int i = 0; i < 60 && HUDManager.Instance == null; i++) yield return new WaitForSeconds(1f);
            if (HUDManager.Instance == null) yield break;
            var tips = HatchNotice.Tips(kinds);
            for (int i = 0; i < tips.Count; i++)
            {
                if (i > 0) yield return new WaitForSeconds(HatchNotice.GapSeconds);
                if (HUDManager.Instance == null) yield break;
                HUDManager.Instance.DisplayTip(tips[i].Header, tips[i].Body);
            }
        }
    }
}
