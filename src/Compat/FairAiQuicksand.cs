using System;
using System.Reflection;
using BepInEx.Bootstrap;
using GoodForBusiness.Slimes;
using HarmonyLib;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// FairAI sinks and kills enemies in quicksand through QuickSandPatch.SetSinking. This skips that call for slimes.
    /// A prefix on OnTriggerStay would not work: Harmony runs every prefix, so FairAI's would still run.
    /// </summary>
    internal static class FairAiQuicksand
    {
        private const string Guid = "GoldenKitten.FairAI";
        private const string Fallback = "[Mobs] BusinessGoo.Quicksand Kill = false in BepInEx/config/GoldenKitten.FairAI.cfg";

        public static void TryPatch(Harmony harmony)
        {
            if (!Chainloader.PluginInfos.ContainsKey(Guid)) return;
            try
            {
                var type = Reflect.FindType("FairAI", "FairAI.Patches.QuickSandPatch");
                var method = type?.GetMethod("SetSinking", Reflect.All);
                if (method == null) throw new MissingMethodException("FairAI.Patches.QuickSandPatch.SetSinking");
                var prefix = typeof(FairAiQuicksand).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic);
                harmony.Patch(method, prefix: new HarmonyMethod(prefix));
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Slimes ignore FairAI quicksand.");
            }
            catch (Exception e)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Could not hook FairAI quicksand ({e.GetType().Name}: {e.Message}). Slimes can sink in quicksand. Set {Fallback}.");
            }
        }

        // False skips FairAI's SetSinking.
        private static bool Prefix(object __0)
        {
            var detect = __0 as EnemyAICollisionDetect;
            return !(detect != null && detect.mainScript is BusinessGooAI);
        }
    }
}
