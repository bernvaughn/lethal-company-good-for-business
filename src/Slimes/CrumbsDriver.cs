using System;
using GoodForBusiness.Logic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// Writes the 30 s heartbeat, dumps the crumbs on a scene unload, and turns an unhandled exception from
    /// mod code (logged by Unity) into a fault report. Does not depend on DebugLogging.
    /// </summary>
    internal sealed class CrumbsDriver : MonoBehaviour
    {
        private const float HeartbeatSeconds = 30f;
        private float _next;
        private string _phase = "";

        private void Awake()
        {
            _next = Time.realtimeSinceStartup + HeartbeatSeconds;
            Application.logMessageReceivedThreaded += OnUnityLog;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= OnUnityLog;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private void Update()
        {
            try
            {
                ModFault.SetFrame(Time.frameCount);
                var round = StartOfRound.Instance;
                if (round != null)
                {
                    string phase = Phase(round);
                    if (phase != _phase)
                    {
                        _phase = phase;
                        ModFault.Crumb(CrumbKind.Phase, phase);
                    }
                }
                if (Time.realtimeSinceStartup < _next) return;
                _next = Time.realtimeSinceStartup + HeartbeatSeconds;
                if (round != null) WriteHeartbeat(round);
            }
            catch (Exception e) { ModFault.Report("CrumbsDriver.Update", e); }
        }

        private static string Phase(StartOfRound round)
        {
            if (round.shipIsLeaving) return "leaving";
            if (round.inShipPhase) return "orbit";
            return round.shipHasLanded ? "landed" : "landing";
        }

        private void WriteHeartbeat(StartOfRound? round)
        {
            int players = 0;
            if (round != null && round.allPlayerScripts != null)
                foreach (var p in round.allPlayerScripts) if (p != null && p.isPlayerControlled) players++;
            int idle = 0, trip = 0, floating = 0, captured = 0, dead = 0, stacked = 0, napping = 0;
            foreach (var goo in GooSpawner.Live)
            {
                if (goo == null) continue;
                var jobs = SlimeStateKey.Jobs(goo.StateKey());
                bool rider = StackHost.IsRider(goo);
                if (goo.IsNapping || (rider && goo.Sync != null && goo.Sync.Napping.Value)) napping++;
                if (rider) { stacked++; continue; }
                if ((jobs & SlimeJobBits.Dead) != 0) dead++;
                else if ((jobs & SlimeJobBits.Captured) != 0) captured++;
                else if ((jobs & SlimeJobBits.Floating) != 0) floating++;
                else if (goo.OnTrip) trip++;
                else idle++;
            }
            string states = $"idle {idle}, trip {trip}, floating {floating}, captured {captured}, dead {dead}, stacked {stacked}, napping {napping}, parading {ParadeHost.MemberCount}, far {FarHost.FarCount}";
            SlimeLoopCost.TakeWindow(out double avg, out double max, out double crumbs);
            string moon = round != null && round.currentLevel != null ? round.currentLevel.PlanetName : "-";
            ModLog.Info(Heartbeat.Format(string.IsNullOrEmpty(_phase) ? "-" : _phase, moon, players, GooSpawner.Live.Count, states, avg, max, crumbs, ModFault.Summary()));
            ModLog.Flush();
        }

        private static void OnSceneUnloaded(Scene scene)
        {
            try
            {
                var level = CrumbDump.OnSceneUnload(ModFault.FaultsSinceDump, Crumbs.Ring.Count, ModLog.DebugOn);
                if (level == DumpLevel.None) return;
                ModFault.DumpCrumbs("scene unload " + scene.name, level == DumpLevel.Warn);
            }
            catch { }
        }

        private static void OnUnityLog(string message, string stack, LogType type)
        {
            try
            {
                if (type != LogType.Exception && !(type == LogType.Error && message.Contains("Exception"))) return;
                if (stack == null || !stack.Contains("GoodForBusiness.")) return;
                ModFault.ReportUnity(message, stack);
            }
            catch { }
        }
    }
}
