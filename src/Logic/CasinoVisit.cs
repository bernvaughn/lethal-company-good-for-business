namespace GoodForBusiness.Logic
{
    public enum CasinoVisitPhase { Idle = 0, ToCasino = 1, Inside = 2, AtEntrance = 3 }

    public enum CasinoVisitAction
    {
        /// <summary>No visit. The normal wander runs.</summary>
        None = 0,
        /// <summary>Walk or hop to the casino, then go inside.</summary>
        GoInside = 1,
        /// <summary>Go to the casino entrance and wait there.</summary>
        GoToEntrance = 2,
        /// <summary>Keep the visit going. Pick the spot near the game.</summary>
        Stay = 3,
        /// <summary>The visit stops now (take-off, picked up, dead). Nothing else ends it.</summary>
        Abort = 5
    }

    /// <summary>Why a slime cannot get inside. None means it can try.</summary>
    public enum CasinoBlock { None = 0, NoDoor = 1, NoRoute = 2, DoorUnreachable = 3, DoorBlocked = 4 }

    public struct CasinoVisitInput
    {
        public CasinoVisitPhase Phase;
        public bool CasinoPresent;
        public bool VisitEnabled;
        public bool TooBig;
        public int FailedHops;
        /// <summary>The runner found that the slime cannot get in (no door, no route, door not reached, door blocked).</summary>
        public CasinoBlock Block;
        /// <summary>Take-off, or the ship is not landed.</summary>
        public bool Recall;
        /// <summary>A player holds the slime, or it is dead.</summary>
        public bool Held;
    }

    /// <summary>Why a visit ends. The only reasons are take-off, a pick-up, death and a new landing (plus faults).</summary>
    public enum CasinoVisitEnd { TakeOff, PickedUp, Died, NewLanding, Unreachable, Error }

    /// <summary>Pure rules for a Casino Slime visit. The runner reads the game, asks here, and carries out the answer.</summary>
    public static class CasinoVisit
    {
        public const int MaxFailedHops = 3;
        /// <summary>Seconds before a slime that was picked up and put down goes back in.</summary>
        public const float PutDownRetrySeconds = 2f;

        /// <summary>Maps the reason text of a recall to an end. A landing launch is not an end: it returns false.</summary>
        public static bool EndsVisit(string? reason)
        {
            switch (reason)
            {
                case "landing launch":
                case "late landing launch":
                case "leftover at landing start":
                    return false;
                default:
                    return true;
            }
        }

        public static string EndText(CasinoVisitEnd why)
        {
            switch (why)
            {
                case CasinoVisitEnd.TakeOff: return "ship taking off";
                case CasinoVisitEnd.PickedUp: return "picked up";
                case CasinoVisitEnd.Died: return "slime died";
                case CasinoVisitEnd.NewLanding: return "new landing";
                case CasinoVisitEnd.Unreachable: return "no entrance";
                default: return "error";
            }
        }

        /// <summary>Seconds before a new visit may start after an end. Negative: no new visit this landing.</summary>
        public static float RetryAfter(CasinoVisitEnd why)
        {
            switch (why)
            {
                case CasinoVisitEnd.TakeOff:
                case CasinoVisitEnd.Died:
                case CasinoVisitEnd.NewLanding:
                    return -1f;
                case CasinoVisitEnd.PickedUp: return PutDownRetrySeconds;
                default: return 30f;
            }
        }

        /// <summary>The words for the log when a slime waits at the entrance.</summary>
        public static string Why(bool tooBig, CasinoBlock block)
        {
            if (tooBig) return "too big to fit";
            switch (block)
            {
                case CasinoBlock.NoDoor: return "no door found";
                case CasinoBlock.NoRoute: return "no route to the casino door";
                case CasinoBlock.DoorUnreachable: return "could not reach the door";
                case CasinoBlock.DoorBlocked: return "door blocked";
                default: return "no way in";
            }
        }

        public static CasinoVisitAction Decide(CasinoVisitInput i)
        {
            bool active = i.Phase != CasinoVisitPhase.Idle;
            if (i.Recall || i.Held || !i.CasinoPresent || !i.VisitEnabled)
                return active ? CasinoVisitAction.Abort : CasinoVisitAction.None;
            bool blocked = i.TooBig || i.FailedHops >= MaxFailedHops || i.Block != CasinoBlock.None;
            switch (i.Phase)
            {
                case CasinoVisitPhase.Idle:
                case CasinoVisitPhase.ToCasino:
                    return blocked ? CasinoVisitAction.GoToEntrance : CasinoVisitAction.GoInside;
                default:
                    return CasinoVisitAction.Stay;
            }
        }
    }
}
