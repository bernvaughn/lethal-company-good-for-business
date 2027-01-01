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
    [BepInDependency(Compat.InteractiveTerminalBridge.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("imabatby.lethallevelloader", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.LethalCasino.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.LethalGorilla.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.JpogRaptor.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.LethalCasinoPlusGames.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    // Farm and Cook 1.6.0 indexes Craft Core's itemList in Awake before registering recipes.
    [BepInDependency(Compat.FarmAndCook.CraftCoreGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.FarmAndCook.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.RandomDelivery.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.SellBodies.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Compat.LethalThingsTeleporter.Guid, BepInDependency.DependencyFlags.SoftDependency)]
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
                ModLog.Info($"EnableMod is false. {PluginInfo.Name} is off: no patches, no network prefabs.");
                return;
            }

            if (ModConfig.EnableTestHotkeys.Value)
                ModLog.Warn($"Test hotkeys are ON ({ModConfig.HatchEggsKey.Value} hatch, {ModConfig.GrowSlimesKey.Value} grow, {ModConfig.SpawnBabyKey.Value} spawn baby, {ModConfig.ShowShipExitKey.Value} show ship exit, {ModConfig.SpawnAllKindsKey.Value} spawn all kinds). The hatch and grow keys ignore [General] WaitForFirstLanding. Turn off [Testing] EnableTestHotkeys for a normal game.");
            // Always added: LethalConfig can switch the flag at run time. The component reads the flag first.
            gameObject.AddComponent<Slimes.TestHotkeysBehaviour>();
            gameObject.AddComponent<Slimes.FrameWatchDriver>();
            gameObject.AddComponent<Slimes.SlimeEjection>();
            gameObject.AddComponent<Slimes.SlimeLaunch>();
            gameObject.AddComponent<Slimes.TurretAuraDriver>();
            gameObject.AddComponent<Slimes.CrumbsDriver>();
            gameObject.AddComponent<Slimes.NapTicker>();
            gameObject.AddComponent<Slimes.NapSoundHost>();
            gameObject.AddComponent<Slimes.NapZzzHost>();
            gameObject.AddComponent<Slimes.TeleporterPadBabies>(); // idle unless the LethalThings pad hooks are linked

            var harmony = new Harmony(PluginInfo.GUID);
            harmony.PatchAll();
            Compat.SoftMods.InitAll();
            Compat.FairAiQuicksand.TryPatch(harmony);
            Compat.LethalThingsTeleporter.TryPatch(harmony);
            Compat.LethalCasinoGames.TryPatch(harmony);
            Compat.LethalGorilla.Init();
            Compat.JpogRaptor.Init(harmony);
            if (Compat.LethalCasino.Loaded || Compat.LethalCasinoPlusGames.Loaded) gameObject.AddComponent<Slimes.CasinoWatchTicker>();
            if (Compat.LethalCasino.Loaded) gameObject.AddComponent<Slimes.LuckyCharmApplier>();
            TryRegisterInteractiveTerminal();

            var lethalLibVersion = typeof(LethalLib.Plugin).Assembly.GetName().Version;
            ModLog.Info($"{PluginInfo.Name} v{PluginInfo.Version} loaded (LethalLib {lethalLibVersion}).");
        }

        private static void TryRegisterInteractiveTerminal()
        {
#if GFB_ITAPI
            try
            {
                var link = Compat.SoftMods.For(Logic.SoftMods.ModSpecs.InteractiveTerminal);
                if (link.Ready) RegisterInteractiveTerminal();
            }
            catch (System.Exception e)
            {
                Compat.InteractiveTerminalBridge.AppRegistered = false;
                Compat.SoftMods.For(Logic.SoftMods.ModSpecs.InteractiveTerminal).Fail("registering the slime list failed (" + e.GetType().Name + ": " + e.Message + ")");
            }
#endif
        }

#if GFB_ITAPI
        // A separate method, so the runtime loads the other mod's types only when it is installed.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RegisterInteractiveTerminal() => Compat.InteractiveTerminal.InteractiveTerminalRegistration.Register();
#endif
    }
}
