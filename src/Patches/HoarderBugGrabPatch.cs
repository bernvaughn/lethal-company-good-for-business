using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;

namespace GoodForBusiness.Patches
{
    /// <summary>Runs on every peer when a hoarding bug grabs an item. A baby slime plays its alarm.</summary>
    [HarmonyPatch(typeof(HoarderBugAI), nameof(HoarderBugAI.GrabItem))]
    internal static class HoarderBugGrabPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NetworkObject item)
        {
            try
            {
                if (item == null) return;
                var baby = item.GetComponent<BabySlime>();
                if (baby == null) return;
                if (GoodForBusinessPlugin.ModConfig.DebugLogging.Value)
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] A hoarding bug took a baby slime.");
                baby.PlayAlarm();
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Bug grab alarm failed: {e.Message}");
            }
        }
    }
}
