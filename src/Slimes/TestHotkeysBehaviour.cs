using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoodForBusiness.Slimes
{
    /// <summary>Polls the three testing keys. Does nothing, and reads no key, unless [Testing] EnableTestHotkeys is on.</summary>
    public class TestHotkeysBehaviour : MonoBehaviour
    {
        private void Update()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (cfg == null || !cfg.EnableTestHotkeys.Value || !cfg.EnableMod.Value) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard[cfg.ShowShipExitKey.Value].wasPressedThisFrame)
            {
                var r = StartOfRound.Instance;
                var pl = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (r != null && pl != null && !pl.isTypingChat && !pl.inTerminalMenu) ShipExitMarkers.Show(r, 20f, pl.transform);
            }
            bool hatch = keyboard[cfg.HatchEggsKey.Value].wasPressedThisFrame;
            bool grow = keyboard[cfg.GrowSlimesKey.Value].wasPressedThisFrame;
            bool spawn = keyboard[cfg.SpawnBabyKey.Value].wasPressedThisFrame;
            if (!hatch && !grow && !spawn) return;

            var manager = NetworkManager.Singleton;
            var player = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (manager == null || player == null) return;
            var menu = player.quickMenuManager;
            if (!TestHotkeys.CanAct(true, player.isTypingChat, player.inTerminalMenu, menu != null && menu.isMenuOpen)) return;

            if (!manager.IsServer)
            {
                Tip(TestHotkeys.ClientRefusedMessage);
                return;
            }

            string msg;
            if (hatch)
            {
                msg = TestHotkeys.HatchMessage(EggHatcher.HatchAllOnShip());
            }
            else if (!grow)
            {
                bool spawned = EggHatcher.SpawnTestBaby(player, out var kind, out var factor);
                msg = spawned ? TestHotkeys.SpawnMessage(kind, factor)
                    : kind == SlimeType.None && EggKinds.Hatchable(GoodForBusinessPlugin.ModConfig.EggKindTable()).Count == 0
                        ? TestHotkeys.NoKindMessage
                        : "Test hotkey: could not spawn a baby slime.";
            }
            else
            {
                int n = 0, found = 0;
                var log = GoodForBusinessPlugin.Log;
                // Snapshot: a grow can replace a baby with a creature and change the registry.
                foreach (var sync in SlimeNetworkSync.All.ToArray())
                {
                    if (sync == null) continue;
                    found++;
                    var reason = sync.GrowSkipReason();
                    if (reason == TestHotkeys.GrowSkip.None && sync.GrowOneStage()) n++;
                    else log.LogInfo($"[GoodForBusiness] Test hotkey: skipped {sync.SlimeKind} at {sync.transform.position}: {TestHotkeys.SkipText(reason)}.");
                }
                log.LogInfo("[GoodForBusiness] " + TestHotkeys.FoundLog(found, n));
                if (n == 0)
                    log.LogInfo($"[GoodForBusiness] Test hotkey: registry has {SlimeNetworkSync.All.Count}, FindObjectsOfType has {FindObjectsOfType<SlimeNetworkSync>().Length}.");
                msg = TestHotkeys.GrowMessage(n);
            }
            GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + msg);
            Tip(msg);
        }

        private static void Tip(string text)
        {
            if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip("Test hotkeys", text);
        }
    }
}
