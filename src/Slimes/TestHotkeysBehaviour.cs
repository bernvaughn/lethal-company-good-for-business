using GameNetcodeStuff;
using GoodForBusiness.Egg;
using GoodForBusiness.Logic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoodForBusiness.Slimes
{
    /// <summary>Polls the two testing keys. Does nothing, and reads no key, unless [Testing] EnableTestHotkeys is on.</summary>
    public class TestHotkeysBehaviour : MonoBehaviour
    {
        private void Update()
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            if (cfg == null || !cfg.EnableTestHotkeys.Value || !cfg.EnableMod.Value) return;
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool hatch = keyboard[cfg.HatchEggsKey.Value].wasPressedThisFrame;
            bool grow = keyboard[cfg.GrowSlimesKey.Value].wasPressedThisFrame;
            if (!hatch && !grow) return;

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
            else
            {
                int n = 0;
                foreach (var sync in FindObjectsOfType<SlimeNetworkSync>())
                    if (sync.GrowOneStage()) n++;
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
