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
        /// <summary>The visit is over. The slime goes back to the normal wander.</summary>
        Leave = 4,
        /// <summary>The visit stops now (recall, flee, monster). The slime goes home.</summary>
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
        public int PlayersInside;
        /// <summary>A player walks toward the casino or stands at its entrance.</summary>
        public bool PlayerGoing;
        public float SecondsSinceLanding;
        /// <summary>The wait before a slime goes alone, 30 to 60 s. The caller rolls it once per landing.</summary>
        public float AloneDelaySeconds;
        /// <summary>This slime already visited on this landing.</summary>
        public bool VisitedThisLanding;
        /// <summary>A player was inside at some time during this visit.</summary>
        public bool SawPlayerInside;
        /// <summary>Seconds this visit went on with no player inside.</summary>
        public float EmptySeconds;
        public int FailedHops;
        /// <summary>The runner found that the slime cannot get in (no door, no route, door not reached, door blocked).</summary>
        public CasinoBlock Block;
        public bool Recall;
        public bool Fleeing;
        public bool MonsterNear;
        /// <summary>The setting StaysInCasino. False keeps the old rule: the visit ends when the last player leaves.</summary>
        public bool StaysInCasino;
    }

    /// <summary>Why a visit ends or pauses. Every end is logged with its reason.</summary>
    public enum CasinoVisitEnd { LastPlayerLeft, AloneTimeout, TakeOff, Danger, PickedUp, LandingLaunch, Unreachable, NewLanding, Died, Error, Other }

    /// <summary>What the runner does after a visit ended.</summary>
    public struct CasinoEndPlan
    {
        /// <summary>The slime heads home at once. False: it halts, or the flee code moves it.</summary>
        public bool HeadHome;
        /// <summary>Seconds before a new visit may start. Negative: no new visit this landing.</summary>
        public float RetrySeconds;
        /// <summary>The visit is only paused. It goes back in after the pause.</summary>
        public bool Paused;
    }

    /// <summary>Pure rules for a Casino Slime visit. The runner reads the game, asks here, and carries out the answer.</summary>
    public static class CasinoVisit
    {
        public const float AloneMinSeconds = 30f;
        public const float AloneMaxSeconds = 60f;
        public const float AloneTimeoutSeconds = 120f;
        public const int MaxFailedHops = 3;

        /// <summary>The wait before a slime goes alone. The roll is 0..1.</summary>
        public static float AloneDelay(double roll)
        {
            if (double.IsNaN(roll) || roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            return AloneMinSeconds + (float)roll * (AloneMaxSeconds - AloneMinSeconds);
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

        public const float StayRetrySeconds = 20f;
        public const float OldRetrySeconds = 30f;
        public const float LaunchRetrySeconds = 2f;

        /// <summary>Maps the reason text of a recall to the end kind.</summary>
        public static CasinoVisitEnd EndFor(string? reason)
        {
            switch (reason)
            {
                case "landing launch":
                case "late landing launch":
                case "leftover at landing start":
                    return CasinoVisitEnd.LandingLaunch;
                case null:
                case "":
                case "ship taking off":
                case "ship left":
                    return CasinoVisitEnd.TakeOff;
                default:
                    return CasinoVisitEnd.Other;
            }
        }

        public static string EndText(CasinoVisitEnd why)
        {
            switch (why)
            {
                case CasinoVisitEnd.LastPlayerLeft: return "the last player left";
                case CasinoVisitEnd.AloneTimeout: return "no player came for 120 s";
                case CasinoVisitEnd.TakeOff: return "ship taking off";
                case CasinoVisitEnd.Danger: return "danger (fled or turned back)";
                case CasinoVisitEnd.PickedUp: return "picked up";
                case CasinoVisitEnd.LandingLaunch: return "landing launch";
                case CasinoVisitEnd.Unreachable: return "casino unreachable";
                case CasinoVisitEnd.NewLanding: return "new landing";
                case CasinoVisitEnd.Died: return "slime died";
                case CasinoVisitEnd.Error: return "error";
                default: return "other job";
            }
        }

        /// <summary>The follow-up of an end. With the setting on, only take-off, death and a new landing are final.</summary>
        public static CasinoEndPlan AfterEnd(CasinoVisitEnd why, bool stays)
        {
            switch (why)
            {
                case CasinoVisitEnd.TakeOff:
                case CasinoVisitEnd.Died:
                case CasinoVisitEnd.NewLanding:
                    return new CasinoEndPlan { HeadHome = why == CasinoVisitEnd.TakeOff, RetrySeconds = -1f };
                case CasinoVisitEnd.Danger:
                    return stays ? new CasinoEndPlan { HeadHome = false, RetrySeconds = StayRetrySeconds }
                                 : new CasinoEndPlan { HeadHome = true, RetrySeconds = OldRetrySeconds };
                case CasinoVisitEnd.PickedUp:
                    return new CasinoEndPlan { HeadHome = false, RetrySeconds = stays ? StayRetrySeconds : OldRetrySeconds };
                case CasinoVisitEnd.LandingLaunch:
                    return stays ? new CasinoEndPlan { HeadHome = false, RetrySeconds = LaunchRetrySeconds, Paused = true }
                                 : new CasinoEndPlan { HeadHome = true, RetrySeconds = OldRetrySeconds };
                case CasinoVisitEnd.LastPlayerLeft:
                case CasinoVisitEnd.AloneTimeout:
                    return new CasinoEndPlan { HeadHome = false, RetrySeconds = 5f };
                default:
                    return new CasinoEndPlan { HeadHome = true, RetrySeconds = OldRetrySeconds };
            }
        }

        public static CasinoVisitAction Decide(CasinoVisitInput i)
        {
            bool active = i.Phase != CasinoVisitPhase.Idle;
            if (i.Recall || i.Fleeing || !i.CasinoPresent || !i.VisitEnabled)
                return active ? CasinoVisitAction.Abort : CasinoVisitAction.None;
            switch (i.Phase)
            {
                case CasinoVisitPhase.Idle:
                {
                    if (i.MonsterNear) return CasinoVisitAction.None;
                    bool players = i.PlayerGoing || i.PlayersInside > 0;
                    if (i.StaysInCasino)
                        return (i.TooBig || i.FailedHops >= MaxFailedHops || i.Block != CasinoBlock.None) ? CasinoVisitAction.GoToEntrance : CasinoVisitAction.GoInside;
                    bool alone = !i.VisitedThisLanding && i.SecondsSinceLanding >= i.AloneDelaySeconds;
                    if (!players && !alone) return CasinoVisitAction.None;
                    return (i.TooBig || i.FailedHops >= MaxFailedHops || i.Block != CasinoBlock.None) ? CasinoVisitAction.GoToEntrance : CasinoVisitAction.GoInside;
                }
                case CasinoVisitPhase.ToCasino:
                    if (i.MonsterNear) return CasinoVisitAction.Abort;
                    if (i.TooBig || i.FailedHops >= MaxFailedHops || i.Block != CasinoBlock.None) return CasinoVisitAction.GoToEntrance;
                    return CasinoVisitAction.GoInside;
                default:
                    if (i.StaysInCasino) return CasinoVisitAction.Stay;
                    if (i.SawPlayerInside && i.PlayersInside == 0) return CasinoVisitAction.Leave;
                    if (!i.SawPlayerInside && i.PlayersInside == 0 && !i.PlayerGoing && i.EmptySeconds >= AloneTimeoutSeconds) return CasinoVisitAction.Leave;
                    return CasinoVisitAction.Stay;
            }
        }
    }
}
