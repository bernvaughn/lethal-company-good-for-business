using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;

namespace GoodForBusiness.Patches
{
    /// <summary>
    /// A dog that touches a Distraction Slime it distracts does not run the vanilla bite. A too-big slime is held in the mouth
    /// and let go. A grown one is hurt by the danger scan, as for any slime.
    /// </summary>
    [HarmonyPatch]
    internal static class DogBiteSlimePatch
    {
        [HarmonyPrepare]
        private static bool Prepare() => AccessTools.DeclaredMethod(typeof(MouthDogAI), "OnCollideWithEnemy") != null;

        [HarmonyTargetMethod]
        private static System.Reflection.MethodBase Target() => AccessTools.DeclaredMethod(typeof(MouthDogAI), "OnCollideWithEnemy");

        [HarmonyPrefix]
        private static bool Prefix(MouthDogAI __instance, EnemyAI collidedEnemy)
        {
            try
            {
                var goo = collidedEnemy as BusinessGooAI;
                if (goo == null || goo.Kind != SlimeType.Distraction) return true;
                var cfg = GoodForBusinessPlugin.ModConfig;
                if (!DistractRoute.Draws(__instance.enemyType != null ? __instance.enemyType.enemyName : null, SlimeCombat.ParseNames(cfg.MonstersThatIgnoreSlimes.Value), SlimeCombat.Merge(SlimeCombat.ParseNames(cfg.DistractionNeverDistracts.Value), SlimeCombat.ParseNames(cfg.HarmlessCreatures.Value)), goo.IsTooBig, SlimeCombat.ParseNames(cfg.MonstersThatIgnoreTooBigSlimes.Value))) return true;
                var net = NetworkManager.Singleton;
                if (goo.IsTooBig && net != null && net.IsServer) goo.BeginHold(__instance);
                return false;
            }
            catch (System.Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Dog bite patch failed: {e.Message}");
                return true;
            }
        }
    }
}
