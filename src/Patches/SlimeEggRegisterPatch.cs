using GoodForBusiness.Egg;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>Vanilla prefabs are loaded once the game network manager has started. Build the egg then.</summary>
    [HarmonyPatch(typeof(GameNetworkManager), "Start")]
    internal static class SlimeEggRegisterPatch
    {
        [HarmonyPostfix]
        private static void Postfix()
        {
            try
            {
                if (!GoodForBusinessPlugin.ModConfig.EnableMod.Value) return;
                SlimeEggRegistration.Register();
                GoodForBusiness.Slimes.BabySlimeRegistration.Register();
                GoodForBusiness.Slimes.DeadSlimeRegistration.Register();
                if (GoodForBusiness.Compat.HungToDry.Loaded) GoodForBusiness.Slimes.SilkBundleRegistration.Register();
                if (GoodForBusiness.Compat.LethalCasino.Loaded) GoodForBusiness.Slimes.LuckyChipRegistration.Register();
                GoodForBusiness.Slimes.GooRegistration.Register();
                GoodForBusiness.Bees.SlimedBeehiveRegistration.Register();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeEggRegisterPatch.Postfix", faultEx);
            }
        }
    }
}
