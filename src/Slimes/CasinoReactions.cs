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
                if (react == CasinoReact.None || (react == CasinoReact.Watch && e.Kind == CasinoEventKind.Running)) return;
                var pos = new Vector3(e.X, e.Y, e.Z);
                float meters = cfg.CasinoWatchMeters.Value;
                foreach (var s in SlimeNetworkSync.All)
                {
                    if (!Eligible(s)) continue;
                    float d = Vector3.Distance(s.transform.position, pos);
                    if (d > meters) continue;
                    // The nearest game that runs, counting this one.
                    float nearest = CasinoWatch.NearestActive(s.transform.position, out _, out float nd) ? nd : -1f;
                    if (!CasinoReaction.IsNearestGame(d, nearest, meters)) continue;
                    s.HostCasinoReact(react, pos, CasinoReaction.Delay(UnityEngine.Random.value));
                }
            }
            catch (Exception ex)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino reaction failed: {ex.Message}");
            }
        }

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
                    if (!CasinoWatch.NearestActive(s.transform.position, out var game, out float d) || game == null || d > meters) continue;
                    s.HostCasinoReact(CasinoReact.Watch, game.Pos, 0f);
                }
            }
            catch (Exception ex)
            {
                GoodForBusinessPlugin.Log.LogWarning($"[GoodForBusiness] Casino watch failed: {ex.Message}");
            }
        }
    }

    /// <summary>Ticks the casino hub on the host. The plugin adds it when Lethal Casino is installed.</summary>
    internal sealed class CasinoWatchTicker : MonoBehaviour
    {
        private void Awake() => CasinoReactions.Hook();

        private void Update()
        {
            if (!CasinoWatch.IsHost) return;
            CasinoWatch.Tick();
            CasinoReactions.Tick();
        }
    }
}
