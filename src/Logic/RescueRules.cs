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
    }

    /// <summary>Pure rules for the Rescue Slime: who to cut down, what to eat, and the digest timing. No game types.</summary>
    public static class RescueRules
    {
        public const float DefaultRescueRange = 40f;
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
        /// The index of the nearest valid candidate, or -1. A candidate is skipped when it is carried, dormant, out of range,
        /// has no route, or has a live spider nearer than <paramref name="turnBack"/>. A tie goes to the lower id.
        /// </summary>
        public static int PickTarget(IReadOnlyList<RescueCandidate> list, float range, float turnBack)
        {
            int best = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (!IsTarget(c) || !c.RouteOk) continue;
                if (float.IsNaN(c.Distance) || c.Distance > range) continue;
                if (c.SpiderDistance < turnBack) continue;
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

    public enum RescueAction { None, GoToDoor, TeleportToDoor, Enter, GoToTarget, Wait, Free, TeleportToGoal, FleeInside, TeleportHome, HoldBack }

    public struct RescueInput
    {
        /// <summary>The outside and door rules. They are the Lantern rules, so the door crossing exists once.</summary>
        public LanternInput Trip;
        public bool HasTarget;
        public bool TargetInside;
        /// <summary>The slime is on the ship.</summary>
        public bool Aboard;
        public float DistanceToGoal;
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
            if (i.Aboard && !(trip.ShipLanded && trip.DoorOpen && trip.AboardWithRoute)) return RescueAction.None;
            return Leg(i);
        }

        private static RescueAction Leg(RescueInput i)
        {
            if (i.DistanceToGoal <= ArriveRadius) return i.SecondsBeside >= i.RescueSeconds ? RescueAction.Free : RescueAction.Wait;
            return i.SecondsInLeg >= ScoutRoute.StuckSeconds && !i.PlayerNearby ? RescueAction.TeleportToGoal : RescueAction.GoToTarget;
        }
    }
}
