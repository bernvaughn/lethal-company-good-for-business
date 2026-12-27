using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum TripHoldStep { BackOff, Wait, Retry, RetryOtherDoor, WaitAgain, GiveUp }

    public enum TripGiveUp { None, Hurt, Chased, MonsterClose, RetriesUsed, HeadHomeTime, Recall }

    public struct TripHoldInput
    {
        public bool Hurt;
        public bool Chased;
        public bool HeadHomeTime;
        public bool RecallActive;
        public float MonsterDistance;
        /// <summary>The monster is this close: the slime gives up the trip (FleeMeters for a travelling slime).</summary>
        public float GiveUpDistance;
        /// <summary>The slime backs off until the monster is this far plus the margin (KeepClearMeters for a travelling slime).</summary>
        public float BackOffDistance;
        public float SecondsWaiting;
        public float RetryAfterSeconds;
        /// <summary>Checks already made after the first wait.</summary>
        public int Retries;
        public int RetryMax;
        public bool RouteClear;
        public bool OtherDoorClear;
    }

    /// <summary>Rules for a trip slime that turned back for a monster: back off, wait, check again, or give up. The game code only reads the answer.</summary>
    public static class TripRetry
    {
        /// <summary>Metres past the turn-back distance the slime backs off to.</summary>
        public const float BackOffMargin = 5f;
        public const float RetryAfterDefault = 15f;
        public const int RetryMaxDefault = 4;

        public static string Text(this TripGiveUp why)
        {
            switch (why)
            {
                case TripGiveUp.Hurt: return "it was hurt";
                case TripGiveUp.Chased: return "a monster chases it";
                case TripGiveUp.MonsterClose: return "the monster came within the flee distance";
                case TripGiveUp.RetriesUsed: return "all retries used";
                case TripGiveUp.HeadHomeTime: return "head-home time";
                case TripGiveUp.Recall: return "ship recall";
                default: return "";
            }
        }

        public static TripHoldStep Decide(TripHoldInput i, out TripGiveUp why)
        {
            why = TripGiveUp.None;
            if (i.RecallActive) { why = TripGiveUp.Recall; return TripHoldStep.GiveUp; }
            if (i.Hurt) { why = TripGiveUp.Hurt; return TripHoldStep.GiveUp; }
            if (i.Chased) { why = TripGiveUp.Chased; return TripHoldStep.GiveUp; }
            if (i.HeadHomeTime) { why = TripGiveUp.HeadHomeTime; return TripHoldStep.GiveUp; }
            if (i.RetryMax <= 0) { why = TripGiveUp.RetriesUsed; return TripHoldStep.GiveUp; }
            if (i.MonsterDistance < i.GiveUpDistance) { why = TripGiveUp.MonsterClose; return TripHoldStep.GiveUp; }
            if (i.MonsterDistance < i.BackOffDistance + BackOffMargin) return TripHoldStep.BackOff;
            if (i.SecondsWaiting < i.RetryAfterSeconds) return TripHoldStep.Wait;
            if (i.RouteClear) return TripHoldStep.Retry;
            if (i.OtherDoorClear) return TripHoldStep.RetryOtherDoor;
            if (i.Retries + 1 >= i.RetryMax) { why = TripGiveUp.RetriesUsed; return TripHoldStep.GiveUp; }
            return TripHoldStep.WaitAgain;
        }

        /// <summary>True when no threat is within turnBack metres of any segment of the route.</summary>
        public static bool RouteClear(IReadOnlyList<(float x, float z)> route, IReadOnlyList<(float x, float z)> threats, float turnBack)
        {
            if (route == null || route.Count == 0 || threats == null) return true;
            foreach (var t in threats)
            {
                if (route.Count == 1)
                {
                    if (DistractRoute.SegmentDistance(t, route[0], route[0]) < turnBack) return false;
                    continue;
                }
                for (int k = 0; k + 1 < route.Count; k++)
                    if (DistractRoute.SegmentDistance(t, route[k], route[k + 1]) < turnBack) return false;
            }
            return true;
        }

        /// <summary>
        /// The spot to back off to: the farthest safe candidate that is farther from the monster than the slime.
        /// With no safe one, the farthest that still adds distance. Returns false when none adds distance.
        /// </summary>
        public static bool PickBackOff((float x, float z) slime, (float x, float z) monster, IReadOnlyList<(float x, float z)> players, IReadOnlyList<(float x, float z)> candidates, float safeMeters, out (float x, float z) spot)
        {
            spot = slime;
            float here = Dist(slime, monster);
            bool haveSafe = false, haveAny = false;
            float bestSafe = -1f, bestAny = -1f;
            (float x, float z) safeSpot = slime, anySpot = slime;
            foreach (var c in candidates)
            {
                float d = Dist(c, monster);
                if (d <= here) continue;
                if (d > bestAny) { bestAny = d; anySpot = c; haveAny = true; }
                if (d > bestSafe && DistractRoute.IsSafeHop(slime, monster, players, null, c, safeMeters)) { bestSafe = d; safeSpot = c; haveSafe = true; }
            }
            if (haveSafe) { spot = safeSpot; return true; }
            if (haveAny) { spot = anySpot; return true; }
            return false;
        }

        private static float Dist((float x, float z) a, (float x, float z) b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        public static string WaitLine(string kind, string monster, float d, int n, int max)
            => "Slime waits (Monster, " + kind + "): " + monster + " " + d.ToString("0.0", CultureInfo.InvariantCulture) + " m, retry " + n + " of " + max;

        public static string RetryLine(string kind, string otherDoor = "")
            => "Slime retries (" + kind + "): route clear" + (string.IsNullOrEmpty(otherDoor) ? "" : ", by the " + otherDoor);

        public static string GiveUpLine(string kind, TripGiveUp why, int retries = 0)
            => "Slime gives up (" + kind + "): " + (why == TripGiveUp.RetriesUsed && retries > 0 ? "retried " + retries + " times" : why.Text());
    }
}
