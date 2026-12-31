using GoodForBusiness.Bees;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;

namespace GoodForBusiness.Patches
{
    /// <summary>One landing is one day. At the start of a round, every grown slime may use its daily ability again.</summary>
    [HarmonyPatch(typeof(StartOfRound), "StartGame")]
    internal static class DailyAbilityResetPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
                BeeLoverAbility.Claims.Reset();
                foreach (var goo in GooSpawner.Live)
                    if (goo != null) goo.AbilityUsedToday = false;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("DailyAbilityResetPatch.Postfix", faultEx);
            }
        }
    }
}
