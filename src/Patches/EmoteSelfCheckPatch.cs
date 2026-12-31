using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>Runs the TooManyEmotes self-check once the local player exists, not in the menu.</summary>
    [HarmonyPatch(typeof(GameNetcodeStuff.PlayerControllerB), "ConnectClientToPlayerObject")]
    internal static class EmoteSelfCheckPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                var round = StartOfRound.Instance;
                if (round != null) Compat.SoftMods.SelfCheckPlayers(round);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("EmoteSelfCheckPatch.Postfix", faultEx);
            }
        }
    }
}
