using System;
using GoodForBusiness.Compat;
using GoodForBusiness.Core;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Host only. Turns a casino game event into a reaction for every Casino Slime in range, grown or baby. A slime reacts to the nearest game
    /// that is played, within WatchMeters. Each slime has its own small random delay. The rules are in CasinoReaction.
    /// </summary>
    internal static class CasinoReactions
    {
        private const float WatchTickSeconds = 0.6f;
        private static float _nextWatch;
        private static bool _hooked;

        public static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            CasinoWatch.OnEvent += Handle;
        }

        private static bool OnCompany()
        {
            var round = StartOfRound.Instance;
            return round != null && round.currentLevel != null && round.currentLevel.sceneName == SlimeWander.CompanySceneName;
        }

        private static bool Eligible(SlimeNetworkSync s)
            => s != null && s.IsSpawned && s.IsServer && s.SlimeKind == SlimeType.Casino && !(s.Goo != null && s.Goo.isEnemyDead);

        /// <summary>One event from a game. Start refreshes the watch. A result reacts. The rest is the watch tick.</summary>
        public static void Handle(CasinoGameEvent e)
        {
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                if (!cfg.CasinoReactToGames.Value || !OnCompany()) return;
                var react = CasinoReaction.Decide(e);
                var reacting = new System.Collections.Generic.List<ReactingSlime>();
                if (react == CasinoReact.None && e.Kind == CasinoEventKind.Result && ModLog.DebugOn)
                    ModLog.Debug($"Casino result {e.Game}: bet {e.Bet}, payout {e.Payout}, won flag {e.Won}, no reaction (tie or refund).");
                if (react == CasinoReact.None || (react == CasinoReact.Watch && e.Kind == CasinoEventKind.Running)) return;
                var pos = new Vector3(e.X, e.Y, e.Z);
                float meters = cfg.CasinoWatchMeters.Value;
                foreach (var s in SlimeNetworkSync.All)
                {
                    if (!Eligible(s)) continue;
                    float d = Vector3.Distance(s.transform.position, pos);
                    bool watched = s.Goo != null && s.Goo.Casino != null && s.Goo.Casino.Watches(pos);
                    bool seen = !watched && d > meters && SeesEvent(s.transform.position, pos, e.Player);
                    if (d > meters && !watched && !seen)
                    {
                        if (ModLog.DebugOn) ModLog.Debug($"Casino result {e.Game}: a slime {d:0} m away does not react: too far and no clear line.");
                        continue;
                    }
                    // The nearest game that runs, counting this one.
                    float nearest = CasinoWatch.NearestActive(s.transform.position, out _, out float nd) ? nd : -1f;
                    if (!CasinoReaction.IsNearestGame(d, nearest, meters, watched, seen))
                    {
                        if (ModLog.DebugOn) ModLog.Debug($"Casino result {e.Game}: a slime does not react: a nearer game runs.");
                        continue;
                    }
                    s.HostCasinoReact(react, pos, CasinoReaction.Delay(UnityEngine.Random.value), e.Step);
                    reacting.Add(new ReactingSlime(d, seen, s.Goo != null && s.Goo.Casino != null && s.Goo.Casino.Resting));
                }
                if (e.Kind == CasinoEventKind.Result && ModLog.DebugOn)
                    ModLog.Debug($"Casino result {e.Game}: bet {e.Bet}, payout {e.Payout}, won flag {e.Won}, reaction {react}{(react == CasinoReact.None ? " (tie or refund)" : "")}, {CasinoReaction.ReactLine(reacting)}.");
            }
            catch (Exception ex)
            {
                ModLog.WarnEvery($"Casino reaction failed: {ex.Message}");
            }
        }

        /// <summary>True when a slime inside the casino has a clear line from its top to the game or to the playing player.</summary>
        private static bool SeesEvent(Vector3 slime, Vector3 game, ulong? player)
        {
            if (!CasinoWatch.Inside(slime)) return false;
            var from = slime + Vector3.up * 1.2f;
            if (Clear(from, game + Vector3.up * 1.2f)) return true;
            if (player.HasValue)
                foreach (var p in CasinoWatch.PlayersInside())
                    if (p.actualClientId == player.Value && Clear(from, p.transform.position + Vector3.up * 1.5f)) return true;
            return false;
        }

        private static bool Clear(Vector3 a, Vector3 b)
            => !Physics.Linecast(a, b, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider == null || hit.collider.GetComponentInParent<SlimeNetworkSync>() != null;

        /// <summary>Every 0.6 s while a game runs: slimes near the nearest running game keep watching it.</summary>
        public static void Tick()
        {
            if (Time.time < _nextWatch) return;
            _nextWatch = Time.time + WatchTickSeconds;
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                if (!cfg.CasinoReactToGames.Value || !OnCompany()) return;
                float meters = cfg.CasinoWatchMeters.Value;
                foreach (var s in SlimeNetworkSync.All)
                {
                    if (!Eligible(s)) continue;
                    if (!CasinoWatch.NearestActive(s.transform.position, out var game, out float d) || game == null) continue;
                    if (d > meters && !(s.Goo != null && s.Goo.Casino != null && s.Goo.Casino.Watches(game.Pos))) continue;
                    s.HostCasinoReact(CasinoReact.Watch, game.Pos, 0f, game.Step);
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnEvery($"Casino watch failed: {ex.Message}");
            }
        }
    }

    /// <summary>Ticks the casino hub on the host. The plugin adds it when Lethal Casino is installed.</summary>
    internal sealed class CasinoWatchTicker : MonoBehaviour
    {
        private void Awake() => CasinoReactions.Hook();

        private void Update()
        {
            using var frameTimer = FrameWatch.Time("casino react");
            try
            {
                if (!CasinoWatch.IsHost) return;
                CasinoWatch.Tick();
                CasinoReactions.Tick();
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("CasinoWatchTicker.Update", faultEx);
            }
        }
    }
}
