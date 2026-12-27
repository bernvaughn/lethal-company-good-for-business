using System;
using System.Reflection;
using BepInEx.Bootstrap;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// Soft link to JPOGRaptor 1.1.0 (JPOGRaptor.JPOGRaptorAI). Reflection only, so there is no hard dependency.
    /// A raptor targets players only, and its chase state resets the destination to the player each tick, so a pulled destination loses.
    /// The one way in is its own "answer a help call" mode in state 0: it skips the player search and walks to noisePositionGuess.
    /// Any missing member turns the redirect off with a reason.
    /// </summary>
    internal static class JpogRaptor
    {
        public const string Guid = "JPOGRaptor";
        private static bool? _loaded;
        private static bool _resolved;
        private static string? _broken;
        private static Type? _type;
        private static FieldInfo? _responding, _noisePos, _moveStart;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>Plugin Awake: resolve once and log exactly one line.</summary>
        public static void Init()
        {
            if (!Loaded) { GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] JPOG Raptor not installed; raptor redirect off."); return; }
            Resolve();
            if (_broken == null) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Distraction Slimes can redirect JPOG raptors.");
            else GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] JPOG raptor redirect off: " + _broken);
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;
            try
            {
                _type = Reflect.FindTypeAnywhere("JPOGRaptor.JPOGRaptorAI");
                if (_type == null) { _broken = "JPOGRaptor.JPOGRaptorAI not found"; return; }
                _responding = _type.GetField("respondingToHelpCall", Reflect.All);
                _noisePos = _type.GetField("noisePositionGuess", Reflect.All);
                _moveStart = _type.GetField("helpCallMoveStartTime", Reflect.All);
                string? missing = _responding == null ? "respondingToHelpCall" : _noisePos == null ? "noisePositionGuess" : _moveStart == null ? "helpCallMoveStartTime" : null;
                if (missing != null) _broken = missing + " not found";
            }
            catch (Exception e) { _broken = e.Message; }
        }

        public static bool IsRaptor(EnemyAI? m)
        {
            if (m == null || !Loaded) return false;
            Resolve();
            return _type != null && _type.IsInstanceOfType(m);
        }

        public static bool ChasesPlayer(EnemyAI r) => IsRaptor(r) && Logic.RaptorDraw.ChasesPlayer(r.currentBehaviourStateIndex);

        /// <summary>True when the raptor walks to the help-call spot near the slime and has no player target.</summary>
        public static bool TargetsSlime(EnemyAI r, Vector3 slimePos)
        {
            try
            {
                if (!IsRaptor(r) || _broken != null || r.currentBehaviourStateIndex != (int)Logic.RaptorState.Searching) return false;
                if (r.targetPlayer != null || _responding!.GetValue(r) is not true) return false;
                return _noisePos!.GetValue(r) is Vector3 p && Vector3.Distance(p, slimePos) < 1f;
            }
            catch { return false; }
        }

        /// <summary>Owner only. Puts the raptor into its help-call mode with the slime as the spot. Pouncing cannot be steered.</summary>
        public static bool TakeTarget(EnemyAI r, Vector3 slimePos, out string? why)
        {
            why = null;
            try
            {
                Resolve();
                if (_broken != null) { why = _broken; return false; }
                why = Logic.RaptorDraw.WhyNotSettable(r.currentBehaviourStateIndex);
                if (why != null) return false;
                if (r.currentBehaviourStateIndex != (int)Logic.RaptorState.Searching)
                {
                    // The host applies this at once. The raptor's reset block then runs on its next tick and clears our fields,
                    // so previousBehaviourStateIndex is set to 0 below to skip it.
                    r.SwitchToBehaviourClientRpc((int)Logic.RaptorState.Searching);
                    if (r.currentBehaviourStateIndex != (int)Logic.RaptorState.Searching) { why = "the state change is not applied yet, trying next tick"; return false; }
                }
                r.previousBehaviourStateIndex = (int)Logic.RaptorState.Searching;
                Apply(r, slimePos);
                return true;
            }
            catch (Exception e) { why = e.InnerException?.Message ?? e.Message; return false; }
        }

        /// <summary>Each lure tick: keep the spot on the slime so the 5 m / 30 s end of the help call does not drop it.</summary>
        public static void KeepTarget(EnemyAI r, Vector3 slimePos)
        {
            try { if (IsRaptor(r) && _broken == null && r.currentBehaviourStateIndex == (int)Logic.RaptorState.Searching) Apply(r, slimePos); }
            catch { }
        }

        private static void Apply(EnemyAI r, Vector3 slimePos)
        {
            r.targetPlayer = null;
            _responding!.SetValue(r, true);
            _noisePos!.SetValue(r, slimePos);
            _moveStart!.SetValue(r, Time.time);
            r.SetDestinationToPosition(slimePos, false);
        }
    }
}
