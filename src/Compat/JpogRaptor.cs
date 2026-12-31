using System;
using System.Reflection;
using System.Collections.Generic;
using GoodForBusiness.Logic.SoftMods;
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
        private static readonly SoftLink Link = SoftMods.For(ModSpecs.Raptor);
        private static bool _resolved;
        private static Type? _type;
        private static FieldInfo? _responding, _noisePos, _moveStart;
        private static MethodInfo? _stateHelper;
        private static Type? _stateHelperParam;

        // Raptors held by a slime: the spot, and until when. The prefix on the raptor's own AI tick re-steers each one.
        private static readonly Dictionary<EnemyAI, (Transform slime, float until)> Held = new Dictionary<EnemyAI, (Transform, float)>();
        public const float HoldSeconds = 1.5f;

        /// <summary>True when JPOG Raptor is installed and every member this mod reads was found.</summary>
        public static bool Loaded => Link.Ready;

        /// <summary>Plugin Awake: resolve once and patch the raptor's AI tick. The link logs exactly one line.</summary>
        public static void Init(Harmony harmony)
        {
            Resolve();
            if (Link.Ready) TryPatch(harmony);
        }

        private static void TryPatch(Harmony harmony)
        {
            try
            {
                var m = Link.Member(ModSpecs.RaptorType, "DoAIInterval") as MethodInfo;
                if (m == null) { Link.Fail("DoAIInterval not found"); return; }
                harmony.Patch(m, prefix: new HarmonyMethod(typeof(JpogRaptor).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)));
            }
            catch (Exception e) { Link.Fail("patching DoAIInterval failed (" + (e.InnerException?.Message ?? e.Message) + ")"); }
        }

        private static void Resolve()
        {
            if (_resolved || !Link.Ready) return;
            _resolved = true;
            _type = Link.TypeOf(ModSpecs.RaptorType);
            _responding = Link.Member(ModSpecs.RaptorType, "respondingToHelpCall") as FieldInfo;
            _noisePos = Link.Member(ModSpecs.RaptorType, "noisePositionGuess") as FieldInfo;
            _moveStart = Link.Member(ModSpecs.RaptorType, "helpCallMoveStartTime") as FieldInfo;
            // Optional: sets previousBehaviourStateIndex and the search speed. Without it the index is set directly.
            _stateHelper = Link.Member(ModSpecs.RaptorType, "StateSwitchHelper") as MethodInfo;
            var ps = _stateHelper?.GetParameters();
            if (ps == null || ps.Length != 1 || !(ps[0].ParameterType.IsEnum || ps[0].ParameterType == typeof(int))) _stateHelper = null;
            else _stateHelperParam = ps[0].ParameterType;
        }

        public static bool IsRaptor(EnemyAI? m)
        {
            if (m == null || !Link.Ready) return false;
            Resolve();
            return _type != null && _type.IsInstanceOfType(m);
        }

        public static bool ChasesPlayer(EnemyAI r) => IsRaptor(r) && Logic.RaptorDraw.ChasesPlayer(r.currentBehaviourStateIndex);

        /// <summary>Null when the raptor takes the slime as target now. Otherwise why not.</summary>
        public static string? WhyNotTaken(EnemyAI r)
        {
            try
            {
                if (!IsRaptor(r)) return "not a raptor";
                return Logic.RaptorDraw.WhyNotTaken(r.currentBehaviourStateIndex, r.targetPlayer != null, _responding!.GetValue(r) is true, Held.ContainsKey(r));
            }
            catch (Exception e) { Link.Fail("reading raptor state failed (" + e.Message + ")"); return e.Message; }
        }

        /// <summary>Owner only. Holds the raptor on the slime: it answers a help call at the slime. Only a pounce in progress cannot be steered.</summary>
        public static bool TakeTarget(EnemyAI r, Transform slime, out string? why)
        {
            why = null;
            try
            {
                Resolve();
                if (!Link.Ready) { why = "JPOG Raptor link is off"; return false; }
                if (!r.IsOwner) { why = "the raptor is not owned by the host"; return false; }
                why = Logic.RaptorDraw.WhyNotSettable(r.currentBehaviourStateIndex);
                if (why != null) return false;
                Held[r] = (slime, Time.time + HoldSeconds);
                Steer(r, slime.position);
                return true;
            }
            catch (Exception e) { why = e.InnerException?.Message ?? e.Message; Link.Fail("steering a raptor failed (" + why + ")"); return false; }
        }

        /// <summary>Each lure tick: keep the hold alive.</summary>
        public static void KeepTarget(EnemyAI r, Transform slime)
        {
            if (IsRaptor(r) && Held.ContainsKey(r)) Held[r] = (slime, Time.time + HoldSeconds);
        }

        /// <summary>The lure ended: the raptor goes back to its own behavior at its next tick.</summary>
        public static void Release(EnemyAI r)
        {
            if (r != null && Held.ContainsKey(r)) Held[r] = (Held[r].slime, 0f);
        }

        // Runs before the raptor's own AI tick. Never throws.
        private static bool Prefix(EnemyAI __instance)
        {
            try
            {
                try
                {
                    if (!Link.Ready || !Held.TryGetValue(__instance, out var h)) return true;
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
                catch (Exception e) { Link.Fail("redirect failed (" + e.Message + ")"); }
                return true;
            }
            catch (System.Exception faultEx)
            {
                ModFault.Report("JpogRaptor.Prefix", faultEx);
                return true;
            }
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
            catch (Exception e)
            {
                _stateHelper = null;
                ModLog.Debug("JPOG Raptor state helper failed; using the previous-state field instead (" + (e.InnerException?.Message ?? e.Message) + ").");
            }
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
