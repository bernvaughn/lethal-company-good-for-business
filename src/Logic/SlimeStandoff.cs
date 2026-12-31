using System;

namespace GoodForBusiness.Logic
{
    public enum StandoffStep { Retry, Wait, PassThrough }

    /// <summary>
    /// Two slimes that refuse each other's hop indoors. One has the right of way and passes through the other for a hop.
    /// The other yields: it backs off with a growing delay. Pure rules, no Unity.
    /// </summary>
    public static class SlimeStandoff
    {
        public const float FirstWait = 0.5f, MaxWait = 4f;
        /// <summary>Right of way: pass through after this many seconds or refusals against the same slime.</summary>
        public const float PassAfterSeconds = 2f;
        public const int PassAfterRefusals = 2;
        /// <summary>A yielder passes through when its waits would pass this long, so two yielders never deadlock.</summary>
        public const float YielderPassSeconds = 6f;
        /// <summary>Seconds of hop refusals by other slimes alone that count as one failed try for the indoor last resort.</summary>
        public const float OtherSlimeSeconds = 6f;

        /// <summary>A slime on a job wins. With equal business the lower id wins.</summary>
        public static bool HasRightOfWay(ulong me, ulong other, bool meBusy, bool otherBusy)
        {
            if (meBusy != otherBusy) return meBusy;
            return me <= other;
        }
    }

    /// <summary>One slime's view of its standoffs. Notes OtherSlime refusals; a hop or any other refusal clears it.</summary>
    public sealed class StandoffWatch
    {
        private ulong _blocker;
        private float _since = -1f;
        private int _refusals;
        private int _waits;
        private float _failedMark = -1f;

        public float WaitSeconds { get; private set; }
        public int Refusals => _refusals;

        /// <summary>Notes one OtherSlime refusal by this blocker at time now. Gives the step to take.</summary>
        public StandoffStep Note(float now, ulong blocker, bool rightOfWay)
        {
            if (_since < 0f || blocker != _blocker)
            {
                _blocker = blocker;
                _since = now;
                _refusals = 0;
                _waits = 0;
            }
            if (_failedMark < 0f) _failedMark = now;
            _refusals++;
            float elapsed = now - _since;
            if (rightOfWay)
            {
                if (elapsed >= SlimeStandoff.PassAfterSeconds || _refusals > SlimeStandoff.PassAfterRefusals) return Pass();
                WaitSeconds = 0f;
                return StandoffStep.Retry;
            }
            float next = Math.Min(SlimeStandoff.MaxWait, SlimeStandoff.FirstWait * (float)Math.Pow(2, _waits));
            if (elapsed >= SlimeStandoff.YielderPassSeconds || elapsed + next > SlimeStandoff.YielderPassSeconds) return Pass();
            WaitSeconds = next;
            _waits++;
            return StandoffStep.Wait;
        }

        private StandoffStep Pass()
        {
            // The pass is a fresh start against this slime: the next refusal counts from now.
            _since = -1f;
            _refusals = 0;
            _waits = 0;
            WaitSeconds = 0f;
            return StandoffStep.PassThrough;
        }

        /// <summary>True once per OtherSlimeSeconds of OtherSlime-only refusals with no hop between.</summary>
        public bool FailedTryDue(float now)
        {
            if (_failedMark < 0f || now - _failedMark < SlimeStandoff.OtherSlimeSeconds) return false;
            _failedMark = now;
            return true;
        }

        /// <summary>A hop or another kind of refusal ends the standoff.</summary>
        public void Hop() => Reset();

        public void Reset()
        {
            _since = -1f;
            _refusals = 0;
            _waits = 0;
            _failedMark = -1f;
            WaitSeconds = 0f;
        }
    }
}
