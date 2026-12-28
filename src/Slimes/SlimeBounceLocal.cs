using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Runs on every peer for its own local player only. A player who falls onto the top of a grown or too-big slime bounces
    /// and takes no fall damage. Slime colliders are triggers, so the test is geometric: the feet path against the body.
    /// </summary>
    internal static class SlimeBounceLocal
    {
        /// <summary>Every spawned grown slime on this peer. The host-only Live list is no use on a client.</summary>
        internal static readonly List<BusinessGooAI> Targets = new List<BusinessGooAI>();
        internal static readonly BounceGrace Grace = new BounceGrace();

        private static float _lastFootY = float.NaN;
        private static float _lastBounce = -10f;
        private static float _pendingSpeed;
        private static float _pendingUntil;
        private static float _origJumpForce = float.NaN;
        private static float _ourJumpForce;

        internal static void Reset()
        {
            Targets.Clear();
            Grace.Clear();
            _lastFootY = float.NaN;
            _pendingSpeed = 0f;
            _origJumpForce = float.NaN;
        }

        private static bool Enabled => GoodForBusinessPlugin.ModConfig != null && GoodForBusinessPlugin.ModConfig.BounceOnSlimes.Value;

        internal static bool IsLocal(PlayerControllerB p)
        {
            var local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            return p != null && local != null && p == local && p.isPlayerControlled && !p.isPlayerDead;
        }

        /// <summary>True while fall damage must not happen for the local player.</summary>
        internal static bool GraceActive(PlayerControllerB p)
            => Enabled && IsLocal(p) && Grace.Active(Time.time, p.thisController != null && p.thisController.isGrounded);

        /// <summary>The Update postfix. Applies a waiting launch, restores the jump force, tests for a landing.</summary>
        internal static void Tick(PlayerControllerB p)
        {
            if (!IsLocal(p)) return;
            float footY = p.transform.position.y;
            try
            {
                RestoreJumpForce(p);
                if (!Enabled) return;
                if (_pendingSpeed > 0f)
                {
                    if (Time.time <= _pendingUntil) { Launch(p, _pendingSpeed); }
                    _pendingSpeed = 0f;
                }
                if (!float.IsNaN(_lastFootY)) Check(p, _lastFootY, footY);
            }
            finally { _lastFootY = footY; }
        }

        /// <summary>Called when vanilla is about to apply landing effects: a same-frame hit on the floor under a slime counts too.</summary>
        internal static void BeforeHitGround(PlayerControllerB p)
        {
            if (!Enabled || !IsLocal(p)) return;
            if (Grace.Active(Time.time, false)) { p.takingFallDamage = false; return; }
            if (!float.IsNaN(_lastFootY)) Check(p, _lastFootY, p.transform.position.y, deferLaunch: true);
            if (Grace.Active(Time.time, false)) p.takingFallDamage = false;
        }

        private static void Check(PlayerControllerB p, float prevFootY, float footY, bool deferLaunch = false)
        {
            if (Time.time - _lastBounce < SlimeBounce.RepeatSeconds) return;
            if (p.isClimbingLadder || p.jetpackControls || p.isUnderwater) return;
            float fall = -p.fallValueUncapped;
            if (!SlimeBounce.IsFalling(fall)) return;
            var pos = p.transform.position;
            var cc = p.thisController;
            float playerRadius = cc != null ? cc.radius : 0.4f;
            for (int i = Targets.Count - 1; i >= 0; i--)
            {
                var goo = Targets[i];
                if (goo == null) { Targets.RemoveAt(i); continue; }
                if (!goo.IsSpawned || goo.isEnemyDead || goo.Captured) continue;
                var baby = goo.GetComponent<BabySlime>();
                var rend = baby != null ? baby.BodyRenderer : null;
                if (rend == null || !rend.enabled || !rend.gameObject.activeInHierarchy) continue;
                var b = rend.bounds;
                float radius = Mathf.Max(b.extents.x, b.extents.z);
                float dx = pos.x - b.center.x, dz = pos.z - b.center.z;
                if (dx * dx + dz * dz > (radius + 2f) * (radius + 2f)) continue;
                float horiz = Mathf.Sqrt(dx * dx + dz * dz);
                if (!SlimeBounce.Touches(prevFootY, footY, horiz, b.min.y, b.size.y, radius, playerRadius)) continue;
                Hit(p, goo, fall, deferLaunch);
                return;
            }
        }

        private static void Hit(PlayerControllerB p, BusinessGooAI goo, float fall, bool deferLaunch)
        {
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool jumpHeld = JumpHeld();
            int stage = goo.SizeStage.Value;
            float speed = SlimeBounce.BounceSpeed(fall, cfg.BounceFactor.Value, cfg.BounceMinSpeed.Value, cfg.BounceMaxSpeed.Value,
                jumpHeld, cfg.JumpBoost.Value, stage, SizeConfig.MaxStage);
            _lastBounce = Time.time;
            Grace.Start(Time.time);
            p.takingFallDamage = false;
            if (deferLaunch) { _pendingSpeed = speed; _pendingUntil = Time.time + 0.2f; }
            else Launch(p, speed);
            try { goo.BounceServerRpc(SlimeBounce.Strength(fall)); }
            catch (Exception e) { GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Bounce message failed: {e.Message}"); }
            if (cfg.DebugLogging.Value)
                GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] " + SlimeBounce.LogLine(p.playerUsername,
                    goo.Sync != null ? SlimeKinds.Name(goo.Sync.SlimeKind) : "Equipment", stage, fall, speed));
        }

        private static bool JumpHeld()
        {
            try
            {
                var act = IngamePlayerSettings.Instance?.playerInput?.actions?.FindAction("Jump");
                return act != null && act.IsPressed();
            }
            catch { return false; }
        }

        /// <summary>Throw the player up. Vanilla clamps fallValue to jumpForce, so the clamp is lifted for the flight.</summary>
        private static void Launch(PlayerControllerB p, float speed)
        {
            if (float.IsNaN(_origJumpForce)) _origJumpForce = p.jumpForce;
            _ourJumpForce = Mathf.Max(_origJumpForce, speed);
            p.jumpForce = _ourJumpForce;
            p.isJumping = false;
            p.isFallingNoJump = false;
            p.isFallingFromJump = true;
            p.takingFallDamage = false;
            p.fallValue = speed;
            p.fallValueUncapped = speed;
        }

        private static void RestoreJumpForce(PlayerControllerB p)
        {
            if (float.IsNaN(_origJumpForce)) return;
            bool grounded = p.thisController != null && p.thisController.isGrounded;
            if (!grounded && Time.time - _lastBounce < SlimeBounce.GraceSeconds) return;
            if (Mathf.Approximately(p.jumpForce, _ourJumpForce)) p.jumpForce = _origJumpForce;
            _origJumpForce = float.NaN;
        }
    }
}
