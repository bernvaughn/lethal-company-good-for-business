using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    public enum CaptureVerdict
    {
        Ok,
        NotHost,
        NotSlime,
        Dead,
        AlreadyCaptured,
        TooBig,
        BadCaptorId,
        Busy,
        NotCaptured,
        WrongCaptor,
        InFlight,
        LandingDescent,
        ShaftCrossing,
        Floating,
        OnChain,
        Recall,
        Dying,
        BadKind
    }

    /// <summary>One flag per state that stops a capture. The host reads them from the game.</summary>
    public struct CaptureFacts
    {
        public bool Dead, Dying, HeldByPlayer, HeldByEnemy, Away, TooBig;
        /// <summary>Super jump wind-up or flight, a plain launch, or a shaft flight.</summary>
        public bool Launching;
        public bool Ejecting, LandingDescent, ShaftCrossing, Floating, OnChain, Recall;
    }

    public enum TakeoffOutcome { None, Release, LeaveBehind }

    public enum CaptureJobAction { None, PutLoadDown, KeepContents, ReleaseMonster, KeepLight }

    /// <summary>Pure rules for the capture API. No game types. An empty current captor means not captured.</summary>
    public static class CaptureRules
    {
        public const int MaxCaptorIdLength = 100;

        /// <summary>The id is stored in a 128 byte network string, so cap the UTF-8 size too.</summary>
        public const int MaxCaptorIdBytes = 120;

        public static bool ValidCaptorId(string? id) =>
            !string.IsNullOrWhiteSpace(id) && id!.Length <= MaxCaptorIdLength
            && System.Text.Encoding.UTF8.GetByteCount(id) <= MaxCaptorIdBytes;

        /// <summary>The only refusal order for the state of a free slime.</summary>
        public static CaptureVerdict StateVerdict(in CaptureFacts f)
        {
            if (f.Dead) return CaptureVerdict.Dead;
            if (f.Dying) return CaptureVerdict.Dying;
            if (f.TooBig) return CaptureVerdict.TooBig;
            if (f.HeldByPlayer || f.HeldByEnemy || f.Away) return CaptureVerdict.Busy;
            if (f.Launching || f.Ejecting) return CaptureVerdict.InFlight;
            if (f.LandingDescent) return CaptureVerdict.LandingDescent;
            if (f.ShaftCrossing) return CaptureVerdict.ShaftCrossing;
            if (f.Floating) return CaptureVerdict.Floating;
            if (f.OnChain) return CaptureVerdict.OnChain;
            if (f.Recall) return CaptureVerdict.Recall;
            return CaptureVerdict.Ok;
        }

        public static CaptureVerdict CheckCapture(bool isHost, bool isSlime, in CaptureFacts facts, string? currentCaptor, string? captorId)
        {
            if (!isHost) return CaptureVerdict.NotHost;
            if (!isSlime) return CaptureVerdict.NotSlime;
            if (!ValidCaptorId(captorId)) return CaptureVerdict.BadCaptorId;
            if (facts.Dead) return CaptureVerdict.Dead;
            if (!string.IsNullOrEmpty(currentCaptor)) return CaptureVerdict.AlreadyCaptured;
            return StateVerdict(facts);
        }

        /// <summary>True only for a free slime whose state verdict is Ok. The same answer on every peer.</summary>
        public static bool CanCapture(bool isSlime, bool captured, CaptureVerdict state) =>
            isSlime && !captured && state == CaptureVerdict.Ok;

        /// <summary>At take-off a captured slime in the ship is released. One outside is left behind.</summary>
        public static TakeoffOutcome AtTakeoff(bool captured, bool inShip) =>
            !captured ? TakeoffOutcome.None : inShip ? TakeoffOutcome.Release : TakeoffOutcome.LeaveBehind;

        /// <summary>What a slime of this kind does with its job when captured.</summary>
        public static CaptureJobAction JobAction(SlimeType kind)
        {
            switch (kind)
            {
                case SlimeType.Porter:
                case SlimeType.Forager:
                case SlimeType.Scavenger:
                case SlimeType.Scout: return CaptureJobAction.PutLoadDown;
                case SlimeType.Cooking: return CaptureJobAction.KeepContents;
                case SlimeType.Distraction: return CaptureJobAction.ReleaseMonster;
                case SlimeType.Lantern: return CaptureJobAction.KeepLight;
                default: return CaptureJobAction.None;
            }
        }

        public static CaptureVerdict CheckCapture(bool isHost, bool isSlime, bool dead, bool busy, bool tooBig, string? currentCaptor, string? captorId) =>
            CheckCapture(isHost, isSlime, new CaptureFacts { Dead = dead, HeldByPlayer = busy, TooBig = tooBig }, currentCaptor, captorId);

        /// <summary>Only the exact captor id releases. The compare is ordinal.</summary>
        public static CaptureVerdict CheckRelease(bool isHost, string? currentCaptor, string? captorId)
        {
            if (!isHost) return CaptureVerdict.NotHost;
            if (string.IsNullOrEmpty(currentCaptor)) return CaptureVerdict.NotCaptured;
            if (!ValidCaptorId(captorId) || !string.Equals(currentCaptor, captorId, StringComparison.Ordinal))
                return CaptureVerdict.WrongCaptor;
            return CaptureVerdict.Ok;
        }
    }
}
