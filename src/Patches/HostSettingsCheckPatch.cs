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
            HostSettingsCheck.Register();
            HostSettingsCheck.StartAsClient();
        }
    }

    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.OnClientConnect))]
    internal static class HostSettingsCheckConnectPatch
    {
        [HarmonyPostfix]
        private static void Postfix(ulong clientId) => HostSettingsCheck.OnPlayerConnected(clientId);
    }

    [HarmonyPatch(typeof(GameNetworkManager), "Disconnect")]
    internal static class HostSettingsCheckDisconnectPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            HostSettingsCheck.Unregister();
            SessionSettings.Clear();
        }
    }
}
