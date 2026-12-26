using System;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Runs on every peer. Counts an item that a Porter dropped inside the ship, as a player does when they set it down there.
    /// It mirrors the vanilla "item in the ship room" step, without a per-player stat.
    /// </summary>
    internal static class PorterShipCredit
    {
        public static void Credit(GrabbableObject item)
        {
            foreach (var g in item.GetComponentsInChildren<GrabbableObject>()) CreditOne(g);
        }

        private static void CreditOne(GrabbableObject g)
        {
            try
            {
                bool already = g.isInShipRoom;
                g.isInElevator = true;
                g.isInShipRoom = true;
                if (already || g.itemProperties == null || !g.itemProperties.isScrap) return;
                var rm = RoundManager.Instance;
                if (rm == null) return;
                if (!g.scrapPersistedThroughRounds)
                {
                    rm.scrapCollectedInLevel += g.scrapValue;
                    rm.CollectNewScrapForThisRound(g);
                }
                g.OnBroughtToShip();
            }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] Porter ship credit failed: " + e.Message); }
        }
    }
}
