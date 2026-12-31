using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>When the player leaves a save for the main menu, the mod forgets the slimes of that save.</summary>
    [HarmonyPatch(typeof(GameNetworkManager), "Disconnect")]
    internal static class LeaveSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                SessionGateHost.StartSession();
                GooSpawner.ResetForLeave();
                GooRoundEnd.Reset();
                // Per-session statics that held slime or casino objects. A rejoin must start clean.
                SlimeEjection.Clear();
                SlimeLaunch.Clear();
                ScavengerDeaths.Clear();
                LandingLaunchHost.Reset();
                GrownSlimeStore.Clear(false);
                Compat.CasinoWatch.Reset();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LeaveSavePatch.Postfix", faultEx);
            }
        }
    }
}
