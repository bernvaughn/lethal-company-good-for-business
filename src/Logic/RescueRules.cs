using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>A wrapped or hanging player, as the rescue rules see them. The game code fills it in.</summary>
    public struct RescueCandidate
    {
        public ulong Id;
        /// <summary>Walking distance from the slime to the player, in metres.</summary>
        public float Distance;
        public bool Hung;
        public bool OnGround;
        public bool Buried;
        public bool Dormant;
        /// <summary>Distance from the player's cocoon to the nearest live monster that is a danger to the slime.</summary>
        public float SpiderDistance;
        public bool RouteOk;
        /// <summary>Straight (flat) distance from the slime to the player, in metres. For the log.</summary>
        public float Straight;
        public float JumpReach;
        /// <summary>How the route was judged. For the log.</summary>
        public RescueRouteWhy RouteWhy;
        /// <summary>Name of the nearest monster that is a danger to this slime. For the log.</summary>
        public string? Guard;
    }

    /// <summary>How a rescue route was judged.</summary>
    public enum RescueRouteWhy { Nav, StraightNoNav, Launch, Walk, InFacility, NoFacilityTrip, TooBigInside, NoWalkNoLaunch, NoNavPath }

    /// <summary>Why a Rescue Slime does or does not go to a wrapped player.</summary>
    public enum RescueSkip { Goes, Carried, Dormant, NoRoute, OutOfRange, SpiderNear, NotNearest }

    /// <summary>Pure rules for the Rescue Slime: who to cut down, what to eat, and the digest timing. No game types.</summary>
    public static class RescueRules
    {
        public const float DefaultRescueRange = 350f;
        public const float DefaultRescueRangeTooBig = 500f;
        public const float DefaultRescueSeconds = 8f;
        public const float DefaultEatRange = 4f;
        public const float DefaultDigestSeconds = 120f;
        public const string DefaultValueRange = "40-90";
        public const int DefaultValueMin = 40, DefaultValueMax = 90;
        public const int ValueCap = 10000;
        /// <summary>Bunker Spider is the vanilla wrapper. The rest are the Hung to Dry spiders.</summary>
        public const string DefaultEats = "Bunker Spider," + SlimeCombat.HungToDrySpiders;
        /// <summary>Seconds the spider takes to be pulled in and shrink. The host kills it when this ends.</summary>
        public const float EatShowSeconds = 1.2f;

        /// <summary>
        /// A player can be cut down when the player is hung, or lies on the ground or is buried. A player a live spider
        /// carries, and a dormant cocoon, are not targets.
        /// </summary>
        public static bool IsTarget(RescueCandidate c) => !c.Dormant && (c.Hung || c.OnGround || c.Buried);

        /// <summary>
        /// Hung to Dry's tarantula does not hang or drop its victim, so the bite state says whether they can be reached:
        /// let go, held at the burrow, or collapsed and not yet picked up. One it is dragging counts as carried.
        /// A grown slime waits like a crewmate while the player is held at the burrow. A too-big one is stronger and
        /// frees them there (owner, 2026-12-31).
        /// </summary>
        public static bool IsBittenTarget(string? venomState, bool inJaws, bool tooBig)
            => venomState == "LetGo" || (venomState == "HeldAtBurrow" && tooBig) || (venomState == "Collapsed" && !inJaws);

        /// <summary>The range for this slime: a too-big one has its own, longer range.</summary>
        public static float RangeFor(bool tooBig, float range, float rangeTooBig) => tooBig ? rangeTooBig : range;

        /// <summary>Why this candidate is or is not a target. <see cref="RescueSkip.NotNearest"/> is never returned here.</summary>
        public static RescueSkip Explain(RescueCandidate c, float range, float turnBack)
        {
            if (c.Dormant) return RescueSkip.Dormant;
            if (!IsTarget(c)) return RescueSkip.Carried;
            if (!c.RouteOk) return RescueSkip.NoRoute;
            if (!HelperJump.InReach(c.Distance, c.Straight, range, c.JumpReach)) return RescueSkip.OutOfRange;
            if (c.SpiderDistance < turnBack) return RescueSkip.SpiderNear;
            return RescueSkip.Goes;
        }

        /// <summary>The words for a skip reason, with the numbers behind it.</summary>
        public static string Describe(RescueSkip skip, RescueCandidate c, float range, float turnBack, bool tooBig)
        {
            string size = tooBig ? "too big" : "grown";
            string nums = $"straight {c.Straight:0} m, route {c.Distance:0} m, range {range:0} m, jump {c.JumpReach:0} m, route {(c.RouteOk ? "ok" : "no")} ({c.RouteWhy}), {size}";
            switch (skip)
            {
                case RescueSkip.Goes: return "goes: " + nums;
                case RescueSkip.Carried: return "waits, a spider still carries the player: " + nums;
                case RescueSkip.Dormant: return "skips a dormant cocoon: " + nums;
                case RescueSkip.NoRoute: return "cannot reach the player: " + nums;
                case RescueSkip.OutOfRange: return "too far: " + nums;
                case RescueSkip.SpiderNear: return $"turns back, {c.Guard ?? "a monster"} {c.SpiderDistance:0} m from the cocoon (limit {turnBack:0} m): " + nums;
                default: return "another player is nearer: " + nums;
            }
        }

        /// <summary>True when the skip means the slime wants to go but cannot. The slime shows it tried.</summary>
        public static bool ShowsTried(RescueSkip skip) => skip == RescueSkip.OutOfRange || skip == RescueSkip.NoRoute || skip == RescueSkip.SpiderNear;

        /// <summary>
        /// The index of the nearest valid candidate, or -1. A candidate is skipped when it is carried, dormant, out of range,
        /// has no route, or has a live spider nearer than <paramref name="turnBack"/>. A tie goes to the lower id.
        /// </summary>
        public static int PickTarget(IReadOnlyList<RescueCandidate> list, float range, float turnBack)
        {
            int best = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (Explain(c, range, turnBack) != RescueSkip.Goes) continue;
                if (best < 0 || c.Distance < list[best].Distance || (c.Distance == list[best].Distance && c.Id < list[best].Id)) best = i;
            }
            return best;
        }

        /// <summary>Reads "40-90". A bad string gives the default. A reversed range swaps. Both ends are clamped to 1..10000.</summary>
        public static (int Min, int Max) ParseValueRange(string? text)
        {
            if (text != null)
            {
                var parts = text.Split(new[] { '-' }, StringSplitOptions.None);
                if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out int a) && int.TryParse(parts[1].Trim(), out int b))
                {
                    if (a > b) { int t = a; a = b; b = t; }
                    return (Clamp(a), Clamp(b));
                }
                // A single number is a fixed value.
                if (parts.Length == 1 && int.TryParse(parts[0].Trim(), out int one)) return (Clamp(one), Clamp(one));
            }
            return (DefaultValueMin, DefaultValueMax);
        }

        private static int Clamp(int v) => v < 1 ? 1 : v > ValueCap ? ValueCap : v;

        /// <summary>The scrap value for a roll in 0..1.</summary>
        public static int ValueFor((int Min, int Max) range, double roll)
        {
            if (roll < 0) roll = 0;
            if (roll > 1) roll = 1;
            int v = range.Min + (int)Math.Round((range.Max - range.Min) * roll);
            return Clamp(v);
        }

        /// <summary>
        /// True when the slime eats this monster now: it is on the list, it attacks the slime or is within the eat range,
        /// and the slime is not digesting. <paramref name="digestUntil"/> is a time, or a negative number for none.
        /// </summary>
        public static bool ShouldEat(string? name, ISet<string> eatList, float distance, float eatRange, bool attacking, float digestUntil, float now)
        {
            if (IsDigesting(digestUntil, now)) return false;
            if (!SlimeCombat.CanAttack(name, eatList)) return false;
            return attacking || distance <= eatRange;
        }

        public static bool IsDigesting(float digestUntil, float now) => digestUntil >= 0f && now < digestUntil;

        /// <summary>True on the tick the digest is over. The slime spits the Silk Bundle then.</summary>
        public static bool DigestDone(float digestUntil, float now) => digestUntil >= 0f && now >= digestUntil;
    }

    public enum RescueAction { None, GoToDoor, TeleportToDoor, Enter, GoToTarget, Wait, Free, TeleportToGoal, FleeInside, TeleportHome, HoldBack, LaunchOut }

    public struct RescueInput
    {
        /// <summary>The outside and door rules. They are the Lantern rules, so the door crossing exists once.</summary>
        public LanternInput Trip;
        public bool HasTarget;
        public bool TooBig;
        public bool TargetInside;
        /// <summary>The slime is on the ship.</summary>
        public bool Aboard;
        /// <summary>The slime can leave the ship by the launch (launch on, nothing busy).</summary>
        public bool CanLaunch;
        public float DistanceToGoal;
        public float BodyRadius;
        public float SecondsInLeg;
        public bool PlayerNearby;
        /// <summary>Seconds the slime has been beside the target. 0 when it is not there yet.</summary>
        public float SecondsBeside;
        public float RescueSeconds;
    }

    /// <summary>Route rules for a grown Rescue Slime. The game code only reads the answer.</summary>
    public static class RescueRoute
    {
        public const float ArriveRadius = 2.5f;

        /// <summary>Replace even a roaming goal immediately, without resetting hop progress on each retry.</summary>
        public static bool StartWalk(TravelPlan plan, (float x, float z) goal, bool changedLeg)
        {
            if (!changedLeg && plan.Mode == TravelMode.Travelling && plan.Goal == goal) return false;
            plan.SetGoal(goal, false);
            return true;
        }

        public static RescueAction Decide(RescueInput i)
        {
            var trip = i.Trip;
            trip.IsLantern = true;
            bool inFacility = trip.InFacility;
            trip.InsideRoute = true;
            trip.Aboard |= i.Aboard;
            if (!i.HasTarget) return inFacility ? RescueAction.TeleportHome : RescueAction.None;
            if (trip.RecallActive || !trip.SlimesWander || trip.OnCompanyMoon) return inFacility ? RescueAction.TeleportHome : RescueAction.None;

            if (i.TargetInside)
            {
                switch (LanternTrip.Decide(trip))
                {
                    case LanternAction.GoToDoor: return RescueAction.GoToDoor;
                    case LanternAction.TeleportToDoor: return RescueAction.TeleportToDoor;
                    case LanternAction.Enter: return RescueAction.Enter;
                    case LanternAction.FleeInside: return RescueAction.FleeInside;
                    case LanternAction.HoldBack: return RescueAction.HoldBack;
                    case LanternAction.TeleportHome: return RescueAction.TeleportHome;
                    case LanternAction.Wander: return Leg(i);
                    default: return RescueAction.None;
                }
            }
            // The target is outside or on the ship.
            if (inFacility) return RescueAction.TeleportHome;
            if (trip.GaveUp) return RescueAction.None;
            if (trip.NearestMonsterDistance < trip.TurnBackDistance) return i.Aboard || trip.GaveUp ? RescueAction.None : RescueAction.HoldBack;
            if (i.Aboard && !(trip.ShipLanded && trip.DoorOpen && trip.AboardWithRoute))
                return trip.ShipLanded && trip.DoorOpen && i.CanLaunch ? RescueAction.LaunchOut : RescueAction.None;
            return Leg(i);
        }

        private static RescueAction Leg(RescueInput i)
        {
            if (i.DistanceToGoal <= ArriveRadius + i.BodyRadius) return i.SecondsBeside >= i.RescueSeconds ? RescueAction.Free : RescueAction.Wait;
            // A long outside walk must not teleport a too-big body onto the player.
            if (i.TooBig && !i.Trip.InFacility) return RescueAction.GoToTarget;
            return i.SecondsInLeg >= ScoutRoute.StuckSeconds && !i.PlayerNearby ? RescueAction.TeleportToGoal : RescueAction.GoToTarget;
        }
    }
}
