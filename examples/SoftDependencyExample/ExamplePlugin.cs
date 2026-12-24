using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine;

namespace SoftDependencyExample
{
    /// <summary>Logs slime events when Good for Business is installed. Does nothing when it is not.</summary>
    [BepInPlugin("com.example.softdependency", "Soft Dependency Example", "1.0.0")]
    [BepInDependency(GoodForBusinessGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class ExamplePlugin : BaseUnityPlugin
    {
        public const string GoodForBusinessGuid = "com.bernvaughn.GoodForBusiness";

        public static bool HasGoodForBusiness => Chainloader.PluginInfos.ContainsKey(GoodForBusinessGuid);

        private void Start()
        {
            if (!HasGoodForBusiness) return;
            // The call is in a separate class so this one loads even without the other mod.
            GoodForBusinessLink.Hook(Logger);
        }
    }

    /// <summary>Only touch GoodForBusinessAPI from here. NoInlining stops the JIT pulling it into the caller.</summary>
    internal static class GoodForBusinessLink
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Hook(BepInEx.Logging.ManualLogSource log)
        {
            log.LogInfo($"Good for Business API version {GoodForBusiness.GoodForBusinessAPI.ApiVersion}");
            GoodForBusiness.GoodForBusinessAPI.OnHatched += s => log.LogInfo($"Hatched {Describe(s)}");
            GoodForBusiness.GoodForBusinessAPI.OnFed += (s, item, amount) => log.LogInfo($"Fed {Describe(s)} {item} {amount}");
            GoodForBusiness.GoodForBusinessAPI.OnGrew += (s, stage) => log.LogInfo($"Grew {Describe(s)} to stage {stage}");
            GoodForBusiness.GoodForBusinessAPI.OnHurt += (s, damage) => log.LogInfo($"Hurt {Describe(s)} by {damage}");
            GoodForBusiness.GoodForBusinessAPI.OnDied += (s, kind) => log.LogInfo($"Died {kind}");
            GoodForBusiness.GoodForBusinessAPI.OnEmotionChanged += (s, e) => log.LogInfo($"Emotion {Describe(s)} {e}");
            GoodForBusiness.GoodForBusinessAPI.OnCaptured += (s, who) => log.LogInfo($"Captured {Describe(s)} by {who}");
            GoodForBusiness.GoodForBusinessAPI.OnReleased += (s, who) => log.LogInfo($"Released {Describe(s)} from {who}");
            GoodForBusiness.GoodForBusinessAPI.OnBecameCreature += (baby, creature) => log.LogInfo($"{Describe(baby)} became {Describe(creature)}");
            // A hook that keeps slimes from eating one quest item.
            GoodForBusiness.GoodForBusinessAPI.AddNeverEatTest(item => item != null && item.name.Contains("QuestItem"));
        }

        private static string Describe(GameObject o) =>
            $"{GoodForBusiness.GoodForBusinessAPI.GetKind(o)} stage {GoodForBusiness.GoodForBusinessAPI.GetSizeStage(o)}";
    }
}
