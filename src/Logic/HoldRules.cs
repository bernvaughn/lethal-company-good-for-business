using System;

namespace GoodForBusiness.Logic
{
    public enum HoldKind { None = 0, Hostile = 1, Friendly = 2 }

    public enum HoldEnd { None, SlimeDied, RoundEnd, HolderGone, PlayerPickup, GrewUp, CarryEnded }

    public enum HoldTakeoff { None, Release, LeaveBehind, ReleaseAndRecall }

    public enum SpawnBabyVerdict { Ok, NotHost, NoRound, NoPrefab, BadPosition }

    public enum ImplicitAction { None, Start, End }

    /// <summary>What the host knows about a held slime when it asks whether the hold must end.</summary>
    public struct HoldFacts
    {
        public HoldKind Kind;
        public bool Explicit;
        public bool IsBaby, Grown, SlimeDead, RoundEnded, HolderGone;
        public bool HeldByPlayer, CarriedByEnemy, CarrySeen;
    }

    /// <summary>
    /// Pure rules for both holds. No game types. The hold is one string: empty for none,
    /// else one kind character (H or F) followed by the holder id. An explicit hold has a non-empty id.
    /// The implicit hold (a creature carries a baby with no API call) is hostile with id "".
    /// </summary>
    public static class HoldRules
    {
        public const float LeapSpeed = 6f;
        public const float LandedSpeed = 1f;

        public static string Encode(HoldKind kind, string? holderId)
        {
            if (kind == HoldKind.None) return "";
            return (kind == HoldKind.Friendly ? "F" : "H") + (holderId ?? "");
        }

        public static HoldKind Decode(string? value, out string holderId)
        {
            holderId = "";
            if (string.IsNullOrEmpty(value)) return HoldKind.None;
            char c = value![0];
            if (c != 'H' && c != 'F') return HoldKind.None;
            holderId = value.Substring(1);
            return c == 'F' ? HoldKind.Friendly : HoldKind.Hostile;
        }

        public static bool IsExplicit(HoldKind kind, string? holderId) => kind != HoldKind.None && !string.IsNullOrEmpty(holderId);

        /// <summary>The only refusal order for starting a hold. A baby may be carried by a creature (that is how it is held).</summary>
        public static CaptureVerdict CheckHold(bool isHost, bool isSlime, HoldKind asked, bool isBaby, CaptureFacts facts,
            HoldKind currentKind, string? currentId, string? holderId, string? ownId = null)
        {
            if (!isHost) return CaptureVerdict.NotHost;
            if (!isSlime) return CaptureVerdict.NotSlime;
            if (asked != HoldKind.Hostile && asked != HoldKind.Friendly) return CaptureVerdict.BadKind;
            if (!CaptureRules.ValidCaptorId(holderId)) return CaptureVerdict.BadCaptorId;
            if (facts.Dead) return CaptureVerdict.Dead;
            bool implicitCarry = currentKind == HoldKind.Hostile && string.IsNullOrEmpty(currentId);
            // A rider in this mod's idle stack is a friendly hold that any other holder may take: the stack hops off first.
            bool ownStack = ownId != null && currentKind == HoldKind.Friendly && currentId == ownId && holderId != ownId;
            if (currentKind != HoldKind.None && !ownStack)
            {
                // A friendly mark may take over the unannounced carry of a baby.
                if (!(implicitCarry && isBaby && asked == HoldKind.Friendly)) return CaptureVerdict.AlreadyCaptured;
            }
            if (isBaby && facts.HeldByEnemy) facts.HeldByEnemy = false;
            return CaptureRules.StateVerdict(facts);
        }

        /// <summary>True when CanHold would succeed now. Same answer on every peer.</summary>
        public static bool CanHold(bool isSlime, HoldKind asked, bool isBaby, CaptureFacts facts, HoldKind currentKind, string? currentId, string? ownId = null) =>
            CheckHold(true, isSlime, asked, isBaby, facts, currentKind, currentId, "x", ownId) == CaptureVerdict.Ok;

        /// <summary>Only the exact holder id releases. <paramref name="hostileOnly"/> is the old Release name.</summary>
        public static CaptureVerdict CheckRelease(bool isHost, HoldKind currentKind, string? currentId, string? holderId, bool hostileOnly)
        {
            if (!isHost) return CaptureVerdict.NotHost;
            if (currentKind == HoldKind.None || (hostileOnly && currentKind != HoldKind.Hostile)) return CaptureVerdict.NotCaptured;
            return CaptureRules.CheckRelease(true, currentId, holderId);
        }

        /// <summary>The host starts the implicit hold when a creature carries a free baby, and ends it when the carry ends.</summary>
        public static ImplicitAction ImplicitStep(bool isBaby, bool carriedByEnemy, HoldKind currentKind, string? currentId)
        {
            if (isBaby && carriedByEnemy && currentKind == HoldKind.None) return ImplicitAction.Start;
            if (currentKind == HoldKind.Hostile && string.IsNullOrEmpty(currentId) && !carriedByEnemy) return ImplicitAction.End;
            return ImplicitAction.None;
        }

        /// <summary>Why a hold must end by itself now, or None. The first matching reason wins.</summary>
        public static HoldEnd ShouldEnd(in HoldFacts f)
        {
            if (f.Kind == HoldKind.None) return HoldEnd.None;
            if (f.SlimeDead) return HoldEnd.SlimeDied;
            if (f.RoundEnded) return HoldEnd.RoundEnd;
            if (f.HolderGone) return HoldEnd.HolderGone;
            if (f.Kind == HoldKind.Friendly && f.IsBaby)
            {
                if (f.HeldByPlayer) return HoldEnd.PlayerPickup;
                if (f.Grown) return HoldEnd.GrewUp;
                if (f.CarrySeen && !f.CarriedByEnemy) return HoldEnd.CarryEnded;
            }
            return HoldEnd.None;
        }

        /// <summary>
        /// Hostile: released aboard, left behind outside. Friendly: stays aboard, released and recalled outside.
        /// Babies never produce a lost notice. A baby outside at take-off is an item left outside: no notice, nothing recorded
        /// (it may be a loot bug nest baby that was never the crew's).
        /// </summary>
        public static HoldTakeoff AtTakeoff(HoldKind kind, bool inShip, bool isBaby)
        {
            if (isBaby && !inShip) return HoldTakeoff.None;
            switch (kind)
            {
                case HoldKind.Hostile:
                    return CaptureRules.AtTakeoff(true, inShip) == TakeoffOutcome.Release ? HoldTakeoff.Release : HoldTakeoff.LeaveBehind;
                case HoldKind.Friendly:
                    return inShip ? HoldTakeoff.None : HoldTakeoff.ReleaseAndRecall;
                default: return HoldTakeoff.None;
            }
        }

        /// <summary>The only refusal order for SpawnBaby. A bad position has NaN or infinity.</summary>
        public static SpawnBabyVerdict CheckSpawnBaby(bool isHost, bool hasRound, bool inShipPhase, bool hasPrefab, float x, float y, float z)
        {
            if (!isHost) return SpawnBabyVerdict.NotHost;
            if (!hasRound || inShipPhase) return SpawnBabyVerdict.NoRound;
            if (!hasPrefab) return SpawnBabyVerdict.NoPrefab;
            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z)) return SpawnBabyVerdict.BadPosition;
            return SpawnBabyVerdict.Ok;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        /// <summary>A player may pick a baby up unless an explicit hostile hold has it.</summary>
        public static bool Grabbable(bool grown, HoldKind kind, bool isExplicit) =>
            !grown && !(kind == HoldKind.Hostile && isExplicit);

        public static bool FeedAllowed(HoldKind kind, bool isExplicit) => !(kind == HoldKind.Hostile && isExplicit);

        /// <summary>The face a hold forces, or null for none.</summary>
        public static SlimeEmotion? Face(HoldKind kind) =>
            kind == HoldKind.Hostile ? SlimeEmotion.Scared : kind == HoldKind.Friendly ? SlimeEmotion.Happy : (SlimeEmotion?)null;

        /// <summary>True when the holder was fast and is now nearly still: a leap just ended.</summary>
        public static bool LandedFromLeap(float speedBefore, float speedNow) => speedBefore >= LeapSpeed && speedNow <= LandedSpeed;
    }
}
