using GoodForBusiness.Configuration;
using GoodForBusiness.Core;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>Starts the join check when a game starts, and ends it when the player leaves.</summary>
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class HostSettingsCheckStartPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                HostSettingsCheck.Register();
                HostSettingsCheck.StartAsClient();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("HostSettingsCheckStartPatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.OnClientConnect))]
    internal static class HostSettingsCheckConnectPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ulong clientId)
        {
            try
            {
                HostSettingsCheck.OnPlayerConnected(clientId);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("HostSettingsCheckConnectPatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(GameNetworkManager), "Disconnect")]
    internal static class HostSettingsCheckDisconnectPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                HostSettingsCheck.Unregister();
                SessionSettings.Clear();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("HostSettingsCheckDisconnectPatch.Postfix", faultEx);
            }
        }
    }
}
