using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// When a Distraction Slime starts a draw, and how it reports it. Pure rules, no game types.
    /// A draw starts when a monster chases a player, or comes within StartMeters of one. The reach is how far the slime is from the monster.
    /// </summary>
    public static class DistractStart
    {
        /// <summary>A calm monster starts a draw when it is this many seconds of its own walking from a player.</summary>
        public const float LeadSeconds = 6f;
        /// <summary>The start distance never falls below this.</summary>
        public const float MinStartMeters = 12f;

        /// <summary>Speed x LeadSeconds, at least MinStartMeters, at most the reach.</summary>
        public static float StartMeters(float speed, float reach)
        {
            float m = Math.Max(MinStartMeters, Math.Max(0f, speed) * LeadSeconds);
            return Math.Min(m, Math.Max(0f, reach));
        }

        /// <summary>True when a chase is on, or the monster is within StartMeters of the nearest player.</summary>
        public static bool Triggers(bool chasing, float distToNearestPlayer, float speed, float reach)
            => chasing || distToNearestPlayer <= StartMeters(speed, reach);

        /// <summary>A chase-only monster farther than this many seconds of its own walk from every player is not worth a super jump.</summary>
        public const float FarChaseSeconds = 12f;

        /// <summary>True when the monster is far from every player: beyond the notice distance and beyond FarChaseSeconds of its walk. No player means far.</summary>
        public static bool FarFromCrew(float distToNearestPlayer, float speed, float noticeMeters)
            => distToNearestPlayer > Math.Max(noticeMeters, Math.Max(0f, speed) * FarChaseSeconds);

        /// <summary>True when the monster is outside the reach of every slime, so no slime can help.</summary>
        public static bool OutOfReach(float distToNearestSlime, float reach) => distToNearestSlime > reach;

        /// <summary>One line when a far threat is picked: the player, the monster, the distance from the slime, and the jump.</summary>
        public static string FarLine(string size, string monster, string player, float meters, bool superJump, bool urgent)
            => $"Distraction Slime ({size}) goes to far threat: {monster} on {player}, {meters:0} m from the slime, {(superJump ? (urgent ? "super jump (urgent)" : "super jump") : "walk")}.";

        public static string TooFar(float meters) => $"Distraction Slime: too far to help ({meters:0} m)";
        public static string Takes(string monster, int? state = null) => $"Distraction Slime: {monster}{StateText(state)} takes the slime as target";
        public static string Keeps(string monster, string? player, string reason, int? state = null) => $"Distraction Slime: {monster} keeps {player ?? "its own path"}: {reason}{StateText(state)}";
        private static string StateText(int? state) => state.HasValue ? $" (state {state})" : "";
    }

    /// <summary>Per monster: finds the moment a chase starts, and lets "too far" be logged once per chase.</summary>
    public class ChaseTracker
    {
        private readonly Dictionary<ulong, bool> _chasing = new Dictionary<ulong, bool>();
        private readonly HashSet<ulong> _tooFar = new HashSet<ulong>();

        /// <summary>Feed the state each tick. Returns true on the tick a chase starts. A chase end clears the too-far mark.</summary>
        public bool Update(ulong id, bool chasing)
        {
            _chasing.TryGetValue(id, out bool was);
            _chasing[id] = chasing;
            if (!chasing) _tooFar.Remove(id);
            return chasing && !was;
        }

        /// <summary>True the first time for this chase. Later calls return false until the chase ends.</summary>
        public bool TryMarkTooFar(ulong id) => _tooFar.Add(id);

        public void Reset() { _chasing.Clear(); _tooFar.Clear(); }
    }

    /// <summary>The verdict of one draw, a few seconds after it started.</summary>
    public struct DrawVerdict
    {
        public bool Takes;
        public string? Reason;
    }

    public static class DrawOutcome
    {
        /// <summary>Seconds after a draw starts that the verdict is made.</summary>
        public const float CheckSeconds = RedirectWatch.WatchSeconds;
        /// <summary>A monster with no kind rule has taken the slime when it came this much nearer to it.</summary>
        public const float ApproachMeters = 2f;

        /// <summary>
        /// kindTargetsSlime: the answer of a kind rule (gorilla, raptor), or null for a monster without one.
        /// blockedBy: why the slime did not send the pull (kind refusal, or the slime stayed quiet), or null.
        /// replaced: the monster's own AI replaced our destination in most frames.
        /// playerTarget: its player target now, or null. slimeDistDelta: slime distance now minus at the start (negative = nearer).
        /// </summary>
        public static DrawVerdict Judge(bool? kindTargetsSlime, string? blockedBy, bool replaced, string? playerTarget, float slimeDistDelta, string? kindWhy = null)
        {
            if (kindTargetsSlime == true) return new DrawVerdict { Takes = true };
            if (blockedBy != null) return new DrawVerdict { Reason = blockedBy };
            if (kindTargetsSlime == false) return new DrawVerdict { Reason = kindWhy ?? "it is not in a state that takes a target" };
            if (replaced) return new DrawVerdict { Reason = "its own AI keeps replacing the destination" };
            if (playerTarget != null) return new DrawVerdict { Reason = "it still has a player target" };
            if (slimeDistDelta <= -ApproachMeters) return new DrawVerdict { Takes = true };
            return new DrawVerdict { Reason = "it did not come nearer the slime" };
        }
    }

    /// <summary>States of a JPOG Raptor (JPOGRaptorAI.currentBehaviourStateIndex). Values match the mod.</summary>
    public enum RaptorState { Searching = 0, Stalking = 1, Chasing = 2, RespondingToCall = 3, Attacking = 4, Fleeing = 5, Hiding = 6 }

    public static class RaptorDraw
    {
        /// <summary>The raptor has a player in its sights: stalking, chasing, answering a call on a player, or pouncing.</summary>
        public static bool ChasesPlayer(int state) => state >= (int)RaptorState.Stalking && state <= (int)RaptorState.Attacking;

        /// <summary>Null when the slime can steer the raptor in this state. Otherwise why not. It only walks to a help call from state 0.</summary>
        public static string? WhyNotSettable(int state) => state == (int)RaptorState.Attacking ? "pouncing" : null;

        /// <summary>
        /// Null when the raptor has taken the slime: held, in state 0, answering the help call, no player target.
        /// Otherwise the first reason it has not.
        /// </summary>
        public static string? WhyNotTaken(int state, bool playerTarget, bool responding, bool held)
        {
            if (state == (int)RaptorState.Attacking) return "pouncing";
            if (!held) return "the lure hold ended";
            if (state != (int)RaptorState.Searching) return "not in help-call mode";
            if (playerTarget) return "has a player target";
            if (!responding) return "not answering the call";
            return null;
        }
    }
}
