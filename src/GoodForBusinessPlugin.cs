using BepInEx;
using HarmonyLib;
using GoodForBusiness.Configuration;

namespace GoodForBusiness
{
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    [BepInDependency(LethalLib.Plugin.ModGUID)]
    [BepInDependency("com.github.teamxiaolan.dawnlib", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("GoldenKitten.FairAI", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("Militus.HungToDry", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("FlipMods.TooManyEmotes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.LethalGorilla.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("zigzag.SelfSortingStorage", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("imabatby.lethallevelloader", BepInDependency.DependencyFlags.SoftDependency)]
    public class GoodForBusinessPlugin : BaseUnityPlugin
    {
        public static GoodForBusinessPlugin Instance { get; private set; } = null!;

        public static BepInEx.Logging.ManualLogSource Log { get; private set; } = null!;

        public static PluginConfig ModConfig { get; private set; } = null!;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            ModConfig = new PluginConfig(Config);

            if (!ModConfig.EnableMod.Value)
            {
                Log.LogInfo($"[GoodForBusiness] EnableMod is false. {PluginInfo.Name} is off: no patches, no network prefabs.");
                return;
            }

            if (ModConfig.EnableTestHotkeys.Value)
                Log.LogWarning($"[GoodForBusiness] Test hotkeys are ON ({ModConfig.HatchEggsKey.Value} hatch, {ModConfig.GrowSlimesKey.Value} grow, {ModConfig.SpawnBabyKey.Value} spawn baby). Turn off [Testing] EnableTestHotkeys for a normal game.");
            // Always added: LethalConfig can switch the flag at run time. The component reads the flag first.
            gameObject.AddComponent<Slimes.TestHotkeysBehaviour>();
            gameObject.AddComponent<Slimes.SlimeEjection>();
            gameObject.AddComponent<Slimes.GorillaCalm>();

            var harmony = new Harmony(PluginInfo.GUID);
            harmony.PatchAll();
            Compat.FairAiQuicksand.TryPatch(harmony);
            Compat.LethalGorilla.TryPatch(harmony);

            var lethalLibVersion = typeof(LethalLib.Plugin).Assembly.GetName().Version;
            Log.LogInfo($"[GoodForBusiness] {PluginInfo.Name} v{PluginInfo.Version} loaded (LethalLib {lethalLibVersion}).");
        }
    }
}
