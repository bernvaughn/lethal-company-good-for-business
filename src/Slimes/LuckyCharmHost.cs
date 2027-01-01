using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Decides which grown Casino Slime charms which player and how much, and writes it to the slime's two network variables
    /// (CharmTarget, CharmLevel). Every peer then raises its own copy of the player's luck (LuckyCharmApplier).
    /// </summary>
    internal static class LuckyCharmHost
    {
        private const float TickSeconds = 0.5f;
        private static float _next;
        /// <summary>Set while a slime still has a charm target or level, so the tick runs once more to clear it.</summary>
        public static bool AnyCharm { get; private set; }
        private static readonly Dictionary<ulong, ulong> Logged = new Dictionary<ulong, ulong>();

        public static void Tick()
        {
            if (Time.time < _next) return;
            _next = Time.time + TickSeconds;
            if (!LuckyCharm.TickNeeded(CasinoWatch.Present, AnyCharm)) return;
            var cfg = GoodForBusinessPlugin.ModConfig;
            bool on = cfg.CasinoLuckyCharm.Value && LethalCasino.LuckReady;
            var byPlayer = new Dictionary<ulong, List<float>>();
            var who = new Dictionary<SlimeNetworkSync, ulong>();
            if (on)
            {
                foreach (var s in SlimeNetworkSync.All)
                {
                    if (s == null || !s.IsSpawned || !s.IsServer || s.SlimeKind != SlimeType.Casino) continue;
                    var goo = s.Goo;
                    if (goo == null || goo.Casino == null) continue;
                    var player = goo.Casino.CharmedPlayer(s.transform.position, out float meters);
                    var input = new CharmInput(true, s.Grown.Value, goo.IsTooBig, !goo.isEnemyDead, s.IsHeldAny, CasinoWatch.Inside(s.transform.position),
                        player != null, player != null, player != null, meters);
                    if (player == null || !LuckyCharm.Charms(input)) continue;
                    ulong id = player.actualClientId + 1UL;
                    if (!byPlayer.TryGetValue(id, out var list)) byPlayer[id] = list = new List<float>();
                    list.Add(LuckyCharm.Share(goo.SizeStage.Value));
                    who[s] = id;
                }
            }
            float strength = cfg.CasinoLuckyCharmStrength.Value;
            bool any = false;
            foreach (var s in SlimeNetworkSync.All)
            {
                if (s == null || !s.IsSpawned || !s.IsServer || s.SlimeKind != SlimeType.Casino) continue;
                ulong target = 0UL;
                float level = 0f;
                if (who.TryGetValue(s, out var id))
                {
                    level = LuckyCharm.Total(byPlayer[id], strength);
                    if (level > 0f) target = id;
                    else level = 0f;
                }
                if (s.CharmTarget.Value != target) s.CharmTarget.Value = target;
                if (!Mathf.Approximately(s.CharmLevel.Value, level)) s.CharmLevel.Value = level;
                Note(s, target, level);
                if (target != 0UL) any = true;
            }
            AnyCharm = any;
        }

        private static void Note(SlimeNetworkSync s, ulong target, float level)
        {
            if (!ModLog.DebugOn) return;
            Logged.TryGetValue(s.NetworkObjectId, out var before);
            if (before == target) return;
            Logged[s.NetworkObjectId] = target;
            string stage = s.Goo != null ? s.Goo.SizeStage.Value.ToString() : "?";
            ModLog.Debug(target != 0UL
                ? $"Lucky charm: a Casino Slime (stage {stage}) starts to charm player {target - 1UL}, level {level:0.00}."
                : "Lucky charm: a Casino Slime stops charming.");
        }
    }

    /// <summary>
    /// Every peer. Raises this peer's copy of a charmed player's luck toward the level the host sent, and shows a gold sparkle on each
    /// charming slime. The casino fades the luck by its own rule. The plugin adds it when Lethal Casino is installed.
    /// </summary>
    internal sealed class LuckyCharmApplier : MonoBehaviour
    {
        private const string SparkleName = "GfbCharmSparkle";
        private static Material? _mat;
        private readonly Dictionary<ulong, float> _levels = new Dictionary<ulong, float>();
        private readonly Dictionary<SlimeNetworkSync, ParticleSystem> _sparkles = new Dictionary<SlimeNetworkSync, ParticleSystem>();
        private readonly List<SlimeNetworkSync> _gone = new List<SlimeNetworkSync>();

        private void Update()
        {
            // With no casino on this moon and no charm or sparkle running, there is nothing to do: no timer, no loop.
            if (!LuckyCharm.TickNeeded(CasinoWatch.Present, LuckyCharmHost.AnyCharm || _sparkles.Count > 0 || _levels.Count > 0)) return;
            using var frameTimer = FrameWatch.Time("lucky charm");
            try
            {
                if (CasinoWatch.IsHost) LuckyCharmHost.Tick();
                _levels.Clear();
                foreach (var s in SlimeNetworkSync.All)
                {
                    if (s == null || !s.IsSpawned) continue;
                    ulong t = s.CharmTarget.Value;
                    bool on = t != 0UL && s.CharmLevel.Value > 0f;
                    Sparkle(s, on);
                    if (!on) continue;
                    _levels.TryGetValue(t, out var best);
                    if (s.CharmLevel.Value > best) _levels[t] = s.CharmLevel.Value;
                }
                if (_sparkles.Count > 0) Sweep();
                if (_levels.Count == 0 || !LethalCasino.LuckReady) return;
                var round = StartOfRound.Instance;
                if (round == null || round.allPlayerScripts == null) return;
                foreach (var kv in _levels)
                {
                    PlayerControllerB? p = null;
                    foreach (var q in round.allPlayerScripts) if (q != null && q.actualClientId + 1UL == kv.Key) { p = q; break; }
                    if (p == null || !LethalCasino.TryGetLuck(p, out float luck)) continue;
                    float next = LuckyCharm.Step(luck, kv.Value, Time.deltaTime);
                    if (next != luck) LethalCasino.TrySetLuck(p, next);
                }
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("LuckyCharmApplier.Update", faultEx);
            }
        }

        private void Sweep()
        {
            _gone.Clear();
            foreach (var kv in _sparkles) if (kv.Key == null || !kv.Key.IsSpawned) _gone.Add(kv.Key!);
            foreach (var k in _gone) _sparkles.Remove(k);
        }

        private void Sparkle(SlimeNetworkSync s, bool on)
        {
            if (!_sparkles.TryGetValue(s, out var ps) || ps == null)
            {
                if (!on) return;
                ps = Build(s);
                if (ps == null) return;
                _sparkles[s] = ps;
            }
            if (on && !ps.isPlaying) ps.Play();
            else if (!on && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private static ParticleSystem? Build(SlimeNetworkSync s)
        {
            try
            {
                var go = new GameObject(SparkleName);
                go.transform.SetParent(s.transform, false);
                go.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = 1.2f;
                main.startSpeed = 0.5f;
                main.startSize = 0.12f;
                main.startColor = new Color(1f, 0.85f, 0.25f, 0.9f);
                main.gravityModifier = -0.05f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.rateOverTime = 3f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.3f;
                var rend = go.GetComponent<ParticleSystemRenderer>();
                if (_mat == null)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (shader != null) _mat = new Material(shader);
                }
                if (_mat != null) rend.sharedMaterial = _mat;
                return ps;
            }
            catch (System.Exception)
            {
                return null; // a missing shader or module must never break the charm
            }
        }
    }
}
