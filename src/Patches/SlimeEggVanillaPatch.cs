using GoodForBusiness.Egg;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    [HarmonyPatch(typeof(StartOfRound), "Awake")]
    internal static class SlimeEggVanillaPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            if (!GoodForBusinessPlugin.ModConfig.EnableMod.Value) return;
            SlimeEggRegistration.CompleteFromVanilla();
        }
    }
}
