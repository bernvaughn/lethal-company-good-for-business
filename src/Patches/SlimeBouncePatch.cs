using GameNetcodeStuff;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Patches
{
    /// <summary>The local player's fall onto a slime: bounce and no fall damage. Each patch does nothing with BounceOnSlimes false.</summary>
    [HarmonyPatch(typeof(PlayerControllerB), "Update")]
    internal static class SlimeBounceUpdatePatch
    {
        [HarmonyPostfix]
        private static void Postfix(PlayerControllerB __instance)
        {
            try
            {
                try { SlimeBounceLocal.Tick(__instance); }
                catch (System.Exception e) { ModLog.WarnEvery($"Slime bounce check failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeBounceUpdatePatch.Postfix", faultEx);
            }
        }
    }

    [HarmonyPatch(typeof(PlayerControllerB), "PlayerHitGroundEffects")]
    internal static class SlimeBounceHitGroundPatch
    {
        [HarmonyPrefix]
        private static void Prefix(PlayerControllerB __instance)
        {
            try
            {
                try { SlimeBounceLocal.BeforeHitGround(__instance); }
                catch (System.Exception e) { ModLog.WarnEvery($"Slime bounce landing failed: {e.Message}"); }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeBounceHitGroundPatch.Prefix", faultEx);
            }
        }
    }

    /// <summary>Belt and braces: while the grace runs, fall damage to the local player is skipped, so a bounce never kills.</summary>
    [HarmonyPatch(typeof(PlayerControllerB), "DamagePlayer")]
    internal static class SlimeBounceDamagePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(PlayerControllerB __instance, bool fallDamage, CauseOfDeath causeOfDeath)
        {
            try
            {
                try
                {
                    if (!fallDamage && causeOfDeath != CauseOfDeath.Gravity) return true;
                    return !SlimeBounceLocal.GraceActive(__instance);
                }
                catch { return true; }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("SlimeBounceDamagePatch.Prefix", faultEx);
                return true;
            }
        }
    }
}
