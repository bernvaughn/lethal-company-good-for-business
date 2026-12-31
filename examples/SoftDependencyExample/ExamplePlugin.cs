using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using UnityEngine.InputSystem;
using Unity.Netcode;
using UnityEngine;

namespace SoftDependencyExample
{
    /// <summary>Logs slime events when Good for Business is installed. Does nothing when it is not.</summary>
    [BepInPlugin(Guid, "Soft Dependency Example", "1.0.0")]
    [BepInDependency(GoodForBusinessGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class ExamplePlugin : BaseUnityPlugin
    {
        public const string Guid = "com.example.softdependency";
        public const string GoodForBusinessGuid = "com.bernvaughn.GoodForBusiness";

        public static bool HasGoodForBusiness => Chainloader.PluginInfos.ContainsKey(GoodForBusinessGuid);

        private void Start()
        {
            if (!HasGoodForBusiness) return;
            // The call is in a separate class so this one loads even without the other mod.
            GoodForBusinessLink.Hook(Logger);
            _linked = true;
        }

        private bool _linked;

        private void Update()
        {
            // F8 on the host holds the nearest slime in the air for 10 seconds, then lets it go.
            if (_linked) GoodForBusinessLink.Tick(Logger, Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame);
            // F9 on the host gives the nearest grown slime a ride on the local player for 10 seconds.
            if (_linked) GoodForBusinessLink.TickRider(Logger, Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame);
            // F7 on the host keeps the state of the nearest baby, then spawns it again in front of the player.
            if (_linked) GoodForBusinessLink.TickBaby(Logger, Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame);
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
            GoodForBusiness.GoodForBusinessAPI.OnReleased += (s, who) =>
            {
                log.LogInfo($"Released {Describe(s)} from {who}");
                if (s == _held) _held = null; // stop early: released by us, the round end or take-off
            };
            GoodForBusiness.GoodForBusinessAPI.OnHeld += (s, who, kind) => log.LogInfo($"Held {Describe(s)} by '{who}' ({kind})");
            GoodForBusiness.GoodForBusinessAPI.OnHoldReleased += (s, who, kind) =>
            {
                log.LogInfo($"Hold ended {Describe(s)} from '{who}' ({kind})");
                if (s == _rider) _rider = null; // stop early: a player took it, the round ended, or take-off
            };
            GoodForBusiness.GoodForBusinessAPI.OnBecameCreature += (baby, creature) => log.LogInfo($"{Describe(baby)} became {Describe(creature)}");
            // A hook that keeps slimes from eating one quest item.
            GoodForBusiness.GoodForBusinessAPI.AddNeverEatTest(item => item != null && item.name.Contains("QuestItem"));
        }

        private const float HoldSeconds = 10f;
        private static GameObject? _held;
        private static Vector3 _heldStart;
        private static float _heldUntil;

        /// <summary>The tiny captor. Call every frame. Only the host captures, because only the host can move a networked object.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Tick(BepInEx.Logging.ManualLogSource log, bool keyPressed)
        {
            if (_held != null)
            {
                if (Time.time >= _heldUntil)
                {
                    GoodForBusiness.GoodForBusinessAPI.Release(_held, ExamplePlugin.Guid);
                    _held = null;
                    return;
                }
                // Lift it by its own radius plus one metre, so it hangs clear of the floor.
                float lift = GoodForBusiness.GoodForBusinessAPI.GetRadius(_held) + 1f;
                _held.transform.position = _heldStart + Vector3.up * lift;
                return;
            }
            if (!keyPressed || !NetworkManager.Singleton.IsHost) return;
            var player = GameNetworkManager.Instance?.localPlayerController;
            if (player == null) return;
            GameObject? best = null;
            float bestDistance = float.MaxValue;
            foreach (var slime in GoodForBusiness.GoodForBusinessAPI.GetAllSlimes())
            {
                float d = (slime.transform.position - player.transform.position).sqrMagnitude;
                if (d < bestDistance && GoodForBusiness.GoodForBusinessAPI.CanCapture(slime)) { best = slime; bestDistance = d; }
            }
            if (best == null || !GoodForBusiness.GoodForBusinessAPI.Capture(best, ExamplePlugin.Guid)) return;
            _held = best;
            _heldStart = best.transform.position;
            _heldUntil = Time.time + HoldSeconds;
            log.LogInfo($"Holding {Describe(best)} for {HoldSeconds} s");
        }

        private static GameObject? _rider;
        private static float _riderUntil;

        /// <summary>The tiny friendly holder: the rider sits on the local player's network object (host only).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void TickRider(BepInEx.Logging.ManualLogSource log, bool keyPressed)
        {
            if (_rider != null)
            {
                if (Time.time >= _riderUntil)
                {
                    GoodForBusiness.GoodForBusinessAPI.ReleaseHold(_rider, ExamplePlugin.Guid);
                    _rider = null;
                }
                return;
            }
            if (!keyPressed || !NetworkManager.Singleton.IsHost) return;
            var player = GameNetworkManager.Instance?.localPlayerController;
            if (player == null) return;
            GameObject? best = null;
            float bestDistance = float.MaxValue;
            foreach (var slime in GoodForBusiness.GoodForBusinessAPI.GetAllSlimes())
            {
                if (slime.GetComponent<EnemyAI>() == null) continue; // a grown slime only; a baby is carried like an item
                float d = (slime.transform.position - player.transform.position).sqrMagnitude;
                if (d < bestDistance && GoodForBusiness.GoodForBusinessAPI.CanHold(slime, GoodForBusiness.GoodForBusinessAPI.SlimeHold.Friendly)) { best = slime; bestDistance = d; }
            }
            if (best == null) return;
            // The seat is in the space of the player's NetworkObject: 2 m up, so it rides above the head.
            if (!GoodForBusiness.GoodForBusinessAPI.HoldFriendly(best, ExamplePlugin.Guid, player.gameObject, Vector3.up * 2f)) return;
            GoodForBusiness.GoodForBusinessAPI.Wiggle(best);
            _rider = best;
            _riderUntil = Time.time + HoldSeconds;
            log.LogInfo($"Riding {Describe(best)} for {HoldSeconds} s");
        }

        private static int _babyState;

        /// <summary>A baby that waits: first press keeps GetBabyState, the next spawns it with SpawnBaby and holds it (host only).</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void TickBaby(BepInEx.Logging.ManualLogSource log, bool keyPressed)
        {
            if (!keyPressed || !NetworkManager.Singleton.IsHost) return;
            var player = GameNetworkManager.Instance?.localPlayerController;
            if (player == null) return;
            if (_babyState == 0)
            {
                float bestDistance = float.MaxValue;
                foreach (var slime in GoodForBusiness.GoodForBusinessAPI.GetAllSlimes())
                {
                    int state = GoodForBusiness.GoodForBusinessAPI.GetBabyState(slime);
                    float d = (slime.transform.position - player.transform.position).sqrMagnitude;
                    if (state != 0 && d < bestDistance) { _babyState = state; bestDistance = d; }
                }
                log.LogInfo(_babyState == 0 ? "No baby near" : $"Kept baby state {_babyState}");
                return;
            }
            var baby = GoodForBusiness.GoodForBusinessAPI.SpawnBaby(_babyState, player.transform.position + player.transform.forward * 1.5f);
            _babyState = 0;
            if (baby == null) { log.LogInfo("SpawnBaby was refused"); return; }
            GoodForBusiness.GoodForBusinessAPI.HoldFriendly(baby, ExamplePlugin.Guid);
            log.LogInfo($"Spawned {Describe(baby)} and held it");
        }

        private static string Describe(GameObject o) =>
            $"{GoodForBusiness.GoodForBusinessAPI.GetKind(o)} stage {GoodForBusiness.GoodForBusinessAPI.GetSizeStage(o)}";
    }
}
