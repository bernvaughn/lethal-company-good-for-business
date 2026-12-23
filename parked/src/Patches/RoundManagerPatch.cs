using HarmonyLib;
using GoodForBusiness.Stubs.Game;
using GoodForBusiness.Core;
using Unity.Netcode;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(RoundManager), "LoadNewLevel")]
    public class RoundManagerLoadLevelPatch
    {
        [HarmonyPostfix]
        public static void OnLoadNewLevelPatch()
        {
            // Restore slimes from save data after level loads
            // Only host spawns the network objects; clients receive them via NetworkObject.Spawn()
            SlimeManager.Instance?.RestoreSlimesFromSave();
        }
    }
}