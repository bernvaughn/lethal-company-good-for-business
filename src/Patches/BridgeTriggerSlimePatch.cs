using GoodForBusiness.Slimes;
using HarmonyLib;
using UnityEngine;

namespace GoodForBusiness.Patches
{
    /// <summary>A slime adds no weight to a collapsing bridge, even when another mod lists its type as a giant one.</summary>
    [HarmonyPatch(typeof(BridgeTrigger), "OnTriggerStay")]
    internal static class BridgeTriggerSlimePatch
    {
        [HarmonyPrepare]
        private static bool Prepare() => AccessTools.Method(typeof(BridgeTrigger), "OnTriggerStay", new[] { typeof(Collider) }) != null;

        [HarmonyPrefix]
        private static bool Prefix(Collider other)
        {
            try
            {
                try
                {
                    if (other == null) return true;
                    return other.GetComponentInParent<BusinessGooAI>() == null && other.GetComponentInParent<SlimeHopper>() == null;
                }
                catch { return true; }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("BridgeTriggerSlimePatch.Prefix", faultEx);
                return true;
            }
        }
    }
}
