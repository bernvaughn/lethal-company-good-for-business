using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Who may run a hop test. A rider, a sleeper and a held slime never test: they do not hop, so a test is wasted work.
    /// </summary>
    public static class HopTestGate
    {
        public static bool Allowed(bool rider, bool napping, bool held) => !rider && !napping && !held;
    }

    /// <summary>
    /// The wait after a refused hop (PathBlocked, OtherSlime, NoFloor, BodyBlocked): 0.5, 1, 2, then 4 s (the cap). The wait ends at once
    /// when the slime, the goal or the blocker moves, and a hop that lands resets it. While it holds, the same test is not run again.
    /// </summary>
    public sealed class HopRetry
    {
        public const float StartMove = 0.2f, GoalMove = 0.5f, BlockerMove = 0.2f;
        private int _refusals;
        private float _until;
        private (float x, float z) _start, _goal, _blocker;

        public int Refusals => _refusals;

        /// <summary>True for a refusal that backs off.</summary>
        public static bool Backs(HopRefusal why) =>
            why == HopRefusal.PathBlocked || why == HopRefusal.OtherSlime || why == HopRefusal.NoFloor || why == HopRefusal.BodyBlocked;

        private static bool Moved((float x, float z) a, (float x, float z) b, float limit)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return dx * dx + dz * dz > limit * limit;
        }

        private bool Changed((float x, float z) start, (float x, float z) goal, (float x, float z) blocker) =>
            Moved(_start, start, StartMove) || Moved(_goal, goal, GoalMove) || Moved(_blocker, blocker, BlockerMove);

        /// <summary>A refusal. The wait grows while the start, the goal and the blocker stay where they were.</summary>
        public void Refused(float now, (float x, float z) start, (float x, float z) goal, (float x, float z) blocker)
        {
            if (_refusals > 0 && Changed(start, goal, blocker)) _refusals = 0;
            _start = start; _goal = goal; _blocker = blocker;
            _refusals++;
            _until = now + HopBackoff.WaitFor(_refusals);
        }

        public void Reset() { _refusals = 0; _until = 0f; }

        /// <summary>True while the wait holds and nothing moved. A move resets it.</summary>
        public bool Waiting(float now, (float x, float z) start, (float x, float z) goal)
        {
            if (_refusals == 0 || now >= _until) return false;
            if (Moved(_start, start, StartMove) || Moved(_goal, goal, GoalMove)) { Reset(); return false; }
            return true;
        }

        /// <summary>True when the blocker moved since the refusal. The caller resets the wait then.</summary>
        public bool BlockerMoved((float x, float z) blocker) => _refusals > 0 && Moved(_blocker, blocker, BlockerMove);

        public float Left(float now) => Math.Max(0f, _until - now);
    }

    /// <summary>What a too-big slime does at an opening it can never fit (opening smaller than it needs).</summary>
    public enum GapChoice { Retry, Detour, SuperJump, Wait }

    public static class GapRoute
    {
        /// <summary>The gap never fits: an opening was measured, and it is smaller than the body needs.</summary>
        public static bool Impassable(float opening, float needed) => opening > 0f && opening < needed;

        /// <summary>Another route first, then the super jump, else wait. Never the same test again.</summary>
        public static GapChoice Decide(float opening, float needed, bool tooBig, bool superJumpReady, bool detourFound)
        {
            if (!tooBig || !Impassable(opening, needed)) return GapChoice.Retry;
            if (detourFound) return GapChoice.Detour;
            if (superJumpReady) return GapChoice.SuperJump;
            return GapChoice.Wait;
        }
    }

    /// <summary>A held nap (it overlaps a slime, or stands in a keep-clear spot) is checked again after 1, 2, then 4 s. A move resets it.</summary>
    public sealed class NapHoldBackoff
    {
        public const float MoveReset = 0.2f, Cap = 4f;
        private int _holds;
        private float _until;
        private (float x, float z) _at;

        public int Holds => _holds;

        public static float WaitFor(int holds) => holds <= 0 ? 0f : Math.Min(Cap, (float)Math.Pow(2, holds - 1));

        public void Held(float now, (float x, float z) at)
        {
            if (_holds > 0 && Moved(at)) _holds = 0;
            _at = at;
            _holds++;
            _until = now + WaitFor(_holds);
        }

        public void Reset() { _holds = 0; _until = 0f; }

        /// <summary>True when the nap check is skipped now. A move of the slime ends the wait.</summary>
        public bool Waiting(float now, (float x, float z) at)
        {
            if (_holds == 0 || now >= _until) return false;
            if (Moved(at)) { Reset(); return false; }
            return true;
        }

        private bool Moved((float x, float z) at)
        {
            float dx = at.x - _at.x, dz = at.z - _at.z;
            return dx * dx + dz * dz > MoveReset * MoveReset;
        }
    }
}
