using System;
using GoodForBusiness.Logic.SoftMods;
using System.Reflection;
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
        private static readonly SoftLink Link = SoftMods.For(ModSpecs.FairAi);
        private const string Fallback = "[Mobs] BusinessGoo.Quicksand Kill = false in BepInEx/config/GoldenKitten.FairAI.cfg";

        internal static bool Patched { get; private set; }

        public static void TryPatch(Harmony harmony)
        {
            if (!Link.Ready) return;
            try
            {
                var method = Link.Member("FairAI.Patches.QuickSandPatch", "SetSinking") as MethodInfo;
                if (method == null) throw new MissingMethodException("FairAI.Patches.QuickSandPatch.SetSinking");
                var prefix = typeof(FairAiQuicksand).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic);
                Patched = harmony.Patch(method, prefix: new HarmonyMethod(prefix)) != null;
            }
            catch (Exception e)
            {
                Link.Fail($"hooking quicksand failed ({e.GetType().Name}: {e.Message}). Slimes can sink in quicksand. Set {Fallback}");
            }
        }

        // False skips FairAI's SetSinking.
        private static bool Prefix(object __0)
        {
            try
            {
                var detect = __0 as EnemyAICollisionDetect;
                return !(detect != null && detect.mainScript is BusinessGooAI);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("FairAiQuicksand.Prefix", faultEx);
                return true;
            }
        }
    }
}
