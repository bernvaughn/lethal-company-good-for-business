using BepInEx;
using HarmonyLib;
using GoodForBusiness.Configuration;

namespace GoodForBusiness
{
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    [BepInDependency(LethalLib.Plugin.ModGUID)]
    [BepInDependency("com.github.teamxiaolan.dawnlib", BepInDependency.DependencyFlags.SoftDependency)]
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

            new Harmony(PluginInfo.GUID).PatchAll();

            var lethalLibVersion = typeof(LethalLib.Plugin).Assembly.GetName().Version;
            Log.LogInfo($"[GoodForBusiness] {PluginInfo.Name} v{PluginInfo.Version} loaded (LethalLib {lethalLibVersion}).");
        }
    }
}
