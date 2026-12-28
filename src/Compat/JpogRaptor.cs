using System;
using System.Reflection;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using HarmonyLib;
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
        private static MethodInfo? _stateHelper;
        private static Type? _stateHelperParam;

        // Raptors held by a slime: the spot, and until when. The prefix on the raptor's own AI tick re-steers each one.
        private static readonly Dictionary<EnemyAI, (Transform slime, float until)> Held = new Dictionary<EnemyAI, (Transform, float)>();
        public const float HoldSeconds = 1.5f;

        public static bool Loaded => _loaded ??= Chainloader.PluginInfos.ContainsKey(Guid);

        /// <summary>Plugin Awake: resolve once, patch the raptor's AI tick, and log exactly one line.</summary>
        public static void Init(Harmony harmony)
        {
            if (!Loaded) { GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] JPOG Raptor not installed; raptor redirect off."); return; }
            Resolve();
            if (_broken == null) TryPatch(harmony);
            if (_broken == null) GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] Distraction Slimes can redirect JPOG raptors.");
            else GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] JPOG raptor redirect off: " + _broken);
        }

        private static void TryPatch(Harmony harmony)
        {
            try
            {
                var m = _type!.GetMethod("DoAIInterval", Reflect.All | BindingFlags.DeclaredOnly);
                if (m == null) { _broken = "DoAIInterval not found"; return; }
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(JpogRaptor).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)));
            }
            catch (Exception e) { _broken = "patch failed: " + (e.InnerException?.Message ?? e.Message); }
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
                if (missing != null) { _broken = missing + " not found"; return; }
                // Optional: sets previousBehaviourStateIndex and the search speed. Without it the index is set directly.
                _stateHelper = _type.GetMethod("StateSwitchHelper", Reflect.All);
                var ps = _stateHelper?.GetParameters();
                if (ps == null || ps.Length != 1 || !(ps[0].ParameterType.IsEnum || ps[0].ParameterType == typeof(int))) _stateHelper = null;
                else _stateHelperParam = ps[0].ParameterType;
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

        /// <summary>Null when the raptor takes the slime as target now. Otherwise why not.</summary>
        public static string? WhyNotTaken(EnemyAI r)
        {
            try
            {
                if (!IsRaptor(r) || _broken != null) return _broken ?? "not a raptor";
                return Logic.RaptorDraw.WhyNotTaken(r.currentBehaviourStateIndex, r.targetPlayer != null, _responding!.GetValue(r) is true, Held.ContainsKey(r));
            }
            catch (Exception e) { return e.Message; }
        }

        /// <summary>Owner only. Holds the raptor on the slime: it answers a help call at the slime. Only a pounce in progress cannot be steered.</summary>
        public static bool TakeTarget(EnemyAI r, Transform slime, out string? why)
        {
            why = null;
            try
            {
                Resolve();
                if (_broken != null) { why = _broken; return false; }
                if (!r.IsOwner) { why = "the raptor is not owned by the host"; return false; }
                why = Logic.RaptorDraw.WhyNotSettable(r.currentBehaviourStateIndex);
                if (why != null) return false;
                Held[r] = (slime, Time.time + HoldSeconds);
                Steer(r, slime.position);
                return true;
            }
            catch (Exception e) { why = e.InnerException?.Message ?? e.Message; return false; }
        }

        /// <summary>Each lure tick: keep the hold alive.</summary>
        public static void KeepTarget(EnemyAI r, Transform slime)
        {
            try { if (IsRaptor(r) && _broken == null && Held.ContainsKey(r)) Held[r] = (slime, Time.time + HoldSeconds); }
            catch { }
        }

        /// <summary>The lure ended: the raptor goes back to its own behavior at its next tick.</summary>
        public static void Release(EnemyAI r)
        {
            try { if (r != null && Held.ContainsKey(r)) Held[r] = (Held[r].slime, 0f); }
            catch { }
        }

        // Runs before the raptor's own AI tick. Never throws.
        private static bool Prefix(EnemyAI __instance)
        {
            try
            {
                if (_broken != null || !Held.TryGetValue(__instance, out var h)) return true;
                if (__instance == null || __instance.isEnemyDead || h.slime == null || Time.time >= h.until)
                {
                    Held.Remove(__instance!);
                    if (__instance != null && !__instance.isEnemyDead && __instance.IsOwner) _responding!.SetValue(__instance, false);
                    return true;
                }
                if (!__instance.IsOwner) return true;
                if (Logic.RaptorDraw.WhyNotSettable(__instance.currentBehaviourStateIndex) != null) return true;
                Steer(__instance, h.slime.position);
            }
            catch (Exception e) { _broken = "redirect failed: " + e.Message; GoodForBusinessPlugin.Log.LogWarning("[GoodForBusiness] JPOG raptor redirect off: " + _broken); }
            return true;
        }

        private static void Steer(EnemyAI r, Vector3 pos)
        {
            if (r.currentBehaviourStateIndex != (int)Logic.RaptorState.Searching)
            {
                r.SwitchToBehaviourStateOnLocalClient((int)Logic.RaptorState.Searching);
                SetPrevious(r);
                r.SwitchToBehaviourClientRpc((int)Logic.RaptorState.Searching);
            }
            else if (r.previousBehaviourStateIndex != (int)Logic.RaptorState.Searching) SetPrevious(r);
            Apply(r, pos);
        }

        private static void SetPrevious(EnemyAI r)
        {
            try
            {
                if (_stateHelper != null)
                {
                    object arg = _stateHelperParam == typeof(int) ? 0 : Enum.ToObject(_stateHelperParam!, 0);
                    _stateHelper.Invoke(r, new[] { arg });
                    return;
                }
            }
            catch { }
            r.previousBehaviourStateIndex = (int)Logic.RaptorState.Searching;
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
