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
            try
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
                bool all = keyboard[cfg.SpawnAllKindsKey.Value].wasPressedThisFrame;
                if (!hatch && !grow && !spawn && !all) return;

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

                if (all)
                {
                    StartCoroutine(SpawnAllKinds(player));
                    return;
                }

                if ((hatch || grow) && SessionGateHost.Closed)
                    ModLog.Debug(SessionGate.HotkeyLine(hatch ? "hatch" : "grow"));
                string msg;
                bool showTip = true;
                if (hatch)
                {
                    int hatched = EggHatcher.HatchAllOnShip(out bool hatchTipShown, ignoreGate: true);
                    msg = TestHotkeys.HatchMessage(hatched);
                    showTip = TestHotkeys.ShowsOwnHatchTip(hatched, hatchTipShown);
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
                    // Snapshot: a grow can replace a baby with a creature and change the registry.
                    foreach (var sync in SlimeNetworkSync.All.ToArray())
                    {
                        if (sync == null) continue;
                        found++;
                        var reason = sync.GrowSkipReason();
                        if (reason == TestHotkeys.GrowSkip.None && sync.GrowOneStage()) n++;
                        else ModLog.Debug($"Test hotkey: skipped {sync.SlimeKind} at {sync.transform.position}: {TestHotkeys.SkipText(reason)}.");
                    }
                    ModLog.Debug(TestHotkeys.FoundLog(found, n));
                    if (n == 0)
                        ModLog.Debug($"Test hotkey: registry has {SlimeNetworkSync.All.Count}, FindObjectsOfType has {FindObjectsOfType<SlimeNetworkSync>().Length}.");
                    msg = TestHotkeys.GrowMessage(n);
                }
                ModLog.Debug(msg);
                if (showTip) Tip(msg);
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("TestHotkeysBehaviour.Update", faultEx);
            }
        }

        private const int PerFrame = 5;

        private System.Collections.IEnumerator SpawnAllKinds(PlayerControllerB player)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            var stages = TestHotkeys.AllKindsStages(SizeConfig.DoorLimit, SizeConfig.MaxStage);
            bool hasGrown = stages.Length > 1 || !SizeConfig.IsTooBig(stages[0]);
            bool hasTooBig = SizeConfig.IsTooBig(stages[stages.Length - 1]);
            int spawned = 0, kinds = 0, calls = 0;
            foreach (var (kind, enabled, _) in cfg.EggKindTable())
            {
                if (!enabled)
                {
                    ModLog.Debug(TestHotkeys.AllKindsSkipLog(kind));
                    continue;
                }
                kinds++;
                var made = new System.Collections.Generic.List<int>();
                int failed = 0;
                foreach (var stage in stages)
                {
                    var round = StartOfRound.Instance;
                    var manager = NetworkManager.Singleton;
                    if (round == null || round.elevatorTransform == null || manager == null || !manager.IsServer || player == null)
                    {
                        ModLog.Debug("Test hotkey: stopped, the ship or the host role is gone.");
                        yield break;
                    }
                    var local = round.elevatorTransform.InverseTransformPoint(player.transform.position);
                    long fed = SizeStages.Threshold(stage, cfg.GrowthCostFor(kind), SizeConfig.CostsFor(kind));
                    int fedInt = (int)System.Math.Min(int.MaxValue, fed);
                    var record = new GrownSlimeRecord
                    {
                        Kind = SlimeKinds.Name(kind),
                        X = local.x, Y = local.y, Z = local.z,
                        Fed = fedInt,
                        LifetimeFed = fedInt,
                        SizeStage = stage,
                        SizeFactor = SlimeSize.Roll(cfg.SizeVariation.Value, Random.value),
                        Health = 0,
                    };
                    var go = GooSpawner.TrySpawnObject(record, null, false, out var err);
                    if (go != null) { spawned++; made.Add(stage); }
                    else
                    {
                        failed++;
                        ModLog.Debug($"Test hotkey: could not spawn {kind} at stage {stage}{(err != null ? ": " + err : "")}.");
                    }
                    if (++calls % PerFrame == 0) yield return null;
                }
                ModLog.Debug(TestHotkeys.AllKindsKindLog(kind, made, failed));
            }
            string msg = kinds == 0 ? TestHotkeys.NoKindMessage : TestHotkeys.AllKindsMessage(spawned, kinds, hasGrown, hasTooBig);
            ModLog.Debug(msg);
            Tip(msg);
        }

        private static void Tip(string text)
        {
            ModTips.Show("Test hotkeys", text);
        }
    }
}
