using System.Collections;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Core
{
    /// <summary>Every mod HUD tip goes through here, so two tips never replace each other.</summary>
    internal static class ModTips
    {
        private static readonly TipSchedule Schedule = new TipSchedule();
        private static bool _running;

        public static void Show(string header, string body, bool warning = false)
        {
            var host = GoodForBusinessPlugin.Instance;
            if (host == null) return;
            Schedule.Enqueue(new ModTip(header, body, warning));
            if (_running) return;
            _running = true;
            host.StartCoroutine(Run());
        }

        private static IEnumerator Run()
        {
            try
            {
                for (int i = 0; i < 60 && HUDManager.Instance == null; i++) yield return new WaitForSecondsRealtime(1f);
                if (HUDManager.Instance == null) { Schedule.Clear(); yield break; }
                while (Schedule.Count > 0)
                {
                    if (HUDManager.Instance == null) { Schedule.Clear(); yield break; }
                    if (Schedule.TryNext(Time.realtimeSinceStartup, out var tip))
                        HUDManager.Instance.DisplayTip(tip.Header, tip.Body, tip.Warning);
                    else yield return null;
                }
            }
            finally { _running = false; }
        }
    }
}
