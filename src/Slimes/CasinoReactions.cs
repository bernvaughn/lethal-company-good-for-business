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
                // The same watchers as the pose and the charm: sent to this game, or near it with a clear line.
                var session = CasinoAudienceHost.SessionOf(e.Game);
                if (session == null) return;
                CasinoAudienceHost.Refresh(Time.time);
                foreach (var s in SlimeNetworkSync.All)
                {
                    if (!CasinoAudienceHost.Eligible(s)) continue;
                    float d = Vector3.Distance(s.transform.position, pos);
                    if (!CasinoAudienceHost.Watches(s.NetworkObjectId, session))
                    {
                        if (ModLog.DebugOn) ModLog.Debug($"Casino result {e.Game}: a slime {d:0} m away does not react: it does not watch this game.");
                        continue;
                    }
                    s.HostCasinoReact(react, pos, CasinoReaction.Delay(UnityEngine.Random.value), e.Step);
                    reacting.Add(new ReactingSlime(d, false, s.Goo != null && s.Goo.Casino != null && s.Goo.Casino.Resting));
                }
                if (e.Kind == CasinoEventKind.Result && ModLog.DebugOn)
                    ModLog.Debug($"Casino result {e.Game}: bet {e.Bet}, payout {e.Payout}, won flag {e.Won}, reaction {react}{(react == CasinoReact.None ? " (tie or refund)" : "")}, {CasinoReaction.ReactLine(reacting)}.");
            }
            catch (Exception ex)
            {
                ModLog.WarnEvery($"Casino reaction failed: {ex.Message}");
            }
        }

        /// <summary>Every 0.6 s: the audience is refreshed, and the watchers of every running game keep the watching pose.</summary>
        public static void Tick()
        {
            if (Time.time < _nextWatch) return;
            _nextWatch = Time.time + WatchTickSeconds;
            try
            {
                var cfg = GoodForBusinessPlugin.ModConfig;
                CasinoAudienceHost.Tick(Time.time, cfg.CasinoReactToGames.Value && OnCompany());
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
