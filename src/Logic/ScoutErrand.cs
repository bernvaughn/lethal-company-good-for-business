namespace GoodForBusiness.Logic
{
    public enum ErrandKind { None, Door, Key }

    public enum ErrandAction { None, Walk, Unlock, TakeKey, GiveUp }

    public struct ErrandCandidate
    {
        public bool Exists;
        /// <summary>Walking distance in meters to the door or key.</summary>
        public float PathMeters;
        /// <summary>Flat distance in meters.</summary>
        public float FlatMeters;
        /// <summary>Height difference in meters.</summary>
        public float Dy;
    }

    public struct ErrandInput
    {
        public bool UnlocksDoors;
        public bool CollectsKeys;
        /// <summary>The Scout is in a walking leg (to main or to start), not holding back, fleeing, going home or in recall.</summary>
        public bool FreeToRun;
        public ErrandKind Current;
        public float SecondsInErrand;
        public ErrandCandidate Door;
        public ErrandCandidate Key;
        /// <summary>The door is unlocked now (read after the unlock call).</summary>
        public bool DoorStillLocked;
        public float SecondsSinceUnlockCall;
        public bool UnlockCalled;
    }

    /// <summary>Side trips of a grown Scout: unlock a door near the route, or pick up a key near it. No Unity types.</summary>
    public static class ScoutErrand
    {
        public const float DoorSideTripMeters = 10f;
        public const float KeySideTripMeters = 8f;
        /// <summary>Flat distance at which the Scout is at the door or the key.</summary>
        public const float ReachMeters = 1.6f;
        public const float ErrandTimeoutSeconds = 15f;
        public const float UnlockCheckSeconds = 1.5f;
        /// <summary>The Scout looks for an errand this often.</summary>
        public const float CheckIntervalSeconds = 1f;
        /// <summary>The Scout may only reach for something on its own level.</summary>
        public const float SameLevelMeters = 2.5f;

        public static bool Near(ErrandCandidate c, float limit)
            => c.Exists && c.PathMeters <= limit && System.Math.Abs(c.Dy) <= SameLevelMeters;

        /// <summary>The kind of errand to start. A door comes before a key. None when nothing is near.</summary>
        public static ErrandKind Choose(ErrandInput i)
        {
            if (!i.FreeToRun) return ErrandKind.None;
            if (i.UnlocksDoors && Near(i.Door, DoorSideTripMeters)) return ErrandKind.Door;
            if (i.CollectsKeys && Near(i.Key, KeySideTripMeters)) return ErrandKind.Key;
            return ErrandKind.None;
        }

        /// <summary>One path search per check at most. With a door and a key both in range, the two take turns.</summary>
        public static ErrandKind WhichToMeasure(bool doorInRange, bool keyInRange, bool keysTurn)
        {
            if (doorInRange && keyInRange) return keysTurn ? ErrandKind.Key : ErrandKind.Door;
            return doorInRange ? ErrandKind.Door : keyInRange ? ErrandKind.Key : ErrandKind.None;
        }

        /// <summary>What to do this check while an errand runs.</summary>
        public static ErrandAction Step(ErrandInput i)
        {
            if (i.Current == ErrandKind.None) return ErrandAction.None;
            if (!i.FreeToRun || i.SecondsInErrand >= ErrandTimeoutSeconds) return ErrandAction.GiveUp;
            var c = i.Current == ErrandKind.Door ? i.Door : i.Key;
            if (i.Current == ErrandKind.Door && !i.UnlocksDoors) return ErrandAction.GiveUp;
            if (i.Current == ErrandKind.Key && !i.CollectsKeys) return ErrandAction.GiveUp;
            if (!c.Exists) return i.Current == ErrandKind.Door && i.UnlockCalled ? ErrandAction.None : ErrandAction.GiveUp;
            if (i.Current == ErrandKind.Door && i.UnlockCalled)
                return !i.DoorStillLocked ? ErrandAction.None : i.SecondsSinceUnlockCall >= UnlockCheckSeconds ? ErrandAction.GiveUp : ErrandAction.Walk;
            if (c.FlatMeters > ReachMeters || System.Math.Abs(c.Dy) > SameLevelMeters) return ErrandAction.Walk;
            return i.Current == ErrandKind.Door ? ErrandAction.Unlock : ErrandAction.TakeKey;
        }
    }
}
