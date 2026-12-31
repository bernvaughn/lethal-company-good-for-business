using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum ScavPhase { Idle, ToTarget, Reach, Carry, ToDoor, Inside, CarryOut, Leave }

    public enum ScavAction
    {
        Stay,
        /// <summary>Idle with something to fetch, but no route. The game side logs this once and stays on the deck.</summary>
        NoRoute,
        /// <summary>Hop to the target (a body outside, or the main door for a death inside).</summary>
        GoToTarget,
        /// <summary>At the main door. Start the tendril.</summary>
        StartReach,
        /// <summary>Keep the tendril out and wait.</summary>
        KeepReaching,
        /// <summary>Take what is there and start carrying.</summary>
        Take,
        /// <summary>Hop toward the ship floor by the door.</summary>
        CarryOn,
        /// <summary>Put the load down on the deck.</summary>
        Deliver,
        /// <summary>Put the load down where the slime stands.</summary>
        Drop,
        /// <summary>End the trip with nothing carried.</summary>
        Abort,
        /// <summary>A monster is near on the way to the target. Back off, wait and try again.</summary>
        HoldBack,
        /// <summary>Hop to the outside point of the entrance.</summary>
        GoToDoor,
        /// <summary>At the outside door. Go in.</summary>
        EnterFacility,
        /// <summary>Hop to the inside point of the exit.</summary>
        GoToExit,
        /// <summary>At the inside exit. Go out.</summary>
        ExitFacility,
        /// <summary>Stuck with nobody to see it. Jump to the goal.</summary>
        TeleportToGoal,
        /// <summary>Carrying a load, no progress toward the ship. Use the shared carrier fallback (other approach, then place or spit).</summary>
        Unstick,
        /// <summary>No progress to the outside door for a while and another entrance exists. Switch to it.</summary>
        OtherEntrance,
        /// <summary>No progress to the outside door for long, nobody sees it. Jump to the door.</summary>
        TeleportToDoor,
        /// <summary>The ship takes off and pulls the slime aboard with its load. Not a delivered trip.</summary>
        PulledAboard
    }

    public struct ScavengerInput
    {
        public ScavPhase Phase;
        public bool ShipLanded;
        /// <summary>The ship is leaving or the slime is being pulled back.</summary>
        public bool RecallActive;
        public bool SlimeDead;
        public bool Fleeing;
        /// <summary>A live monster is closer than the turn-back distance.</summary>
        public bool MonsterNear;
        /// <summary>The slime gave up its retries, so the trip ends.</summary>
        public bool GaveUp;
        /// <summary>Something is queued to fetch (a body, or a death).</summary>
        public bool HasCandidate;
        /// <summary>The target still exists and is free to take.</summary>
        public bool TargetAvailable;
        /// <summary>The death was inside the facility.</summary>
        public bool TargetInside;
        public bool RouteOk;
        /// <summary>Outside: within reach of the body. Inside: at the main door.</summary>
        public bool AtTarget;
        public bool AtDeliver;
        public float ReachElapsed;
        public float ReachSeconds;
        /// <summary>At the entrance point of the current leg (outside door, or the inside exit).</summary>
        public bool AtDoor;
        /// <summary>Seconds with no gain toward the current goal.</summary>
        public float StuckSeconds;
        /// <summary>A player is near, so a jump would be seen.</summary>
        public bool PlayerNearby;
        /// <summary>Another entrance has not been tried yet this trip.</summary>
        public bool HasOtherEntrance;
        /// <summary>The moon is the Company. The Scavenger job is off there.</summary>
        public bool OnCompanyMoon;
    }

    /// <summary>Pure rules for the Scavenger Slime trip. The game code only reads the answer.</summary>
    public static class ScavengerTrip
    {
        public const string CompanyOffLine = "Scavenger job is off on the Company moon.";

        /// <summary>The whole load was despawned (a desk sold it): nothing is left to bring.</summary>
        public static bool LoadGone(int liveItems, bool carriesPlayer) => liveItems == 0 && !carriesPlayer;

        public const float DefaultHaulRangeMeters = 350f;
        public const float DefaultHaulRangeMetersTooBig = 500f;

        public static float RangeFor(bool tooBig, float range, float rangeTooBig) => tooBig ? rangeTooBig : range;

        /// <summary>Seconds with no progress inside the facility before an unseen jump to the goal.</summary>
        public const float StuckTeleportSeconds = 60f;

        /// <summary>Seconds with no progress to the outside door before the Scavenger tries another entrance.</summary>
        public const float DoorNoProgressSeconds = 30f;

        /// <summary>Seconds with no progress to the outside door before the unseen jump to it.</summary>
        public const float DoorTeleportSeconds = LanternTrip.GiveUpSeconds;

        /// <summary>Seconds with no progress to the outside door before the trip is given up.</summary>
        public const float DoorAbortSeconds = 2f * LanternTrip.GiveUpSeconds;

        public static string StageLine(string stage, string? detail = null) => string.IsNullOrEmpty(detail) ? stage + "." : stage + " " + detail + ".";

        public static string ReachedDoorLine(string door, string how) => "reached the " + door + " (" + how + ").";
        public static string InsideLine(string body, float routeMeters) => "inside, walking to " + body + " (route " + routeMeters.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m).";
        public static string AtBodyLine(string body) => "at " + body + ".";
        public static string PickedUpLine(string body) => "picked up " + body + ".";
        public static string OutLine(string door) => "out by the " + door + ".";
        public static string DeliveredLine(string body) => "delivered " + body + ".";
        public static string OtherEntranceLine(string from, string to, float stuckSeconds) =>
            "no progress to the " + from + " for " + stuckSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s, trying the " + to + ".";
        public static string AbortDoorReason(string door, float stuckSeconds) =>
            "cannot reach the " + door + ": no progress for " + stuckSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s";

        public static bool AfterNoRoute(bool recordedInside, bool insideNow) =>
            !recordedInside && insideNow;

        public static ScavAction Decide(ScavengerInput i)
        {
            if (i.Phase == ScavPhase.CarryOut)
            {
                if (i.SlimeDead || i.Fleeing || i.RecallActive) return ScavAction.Drop;
                if (i.AtDoor) return ScavAction.ExitFacility;
                if (i.StuckSeconds >= StuckTeleportSeconds && !i.PlayerNearby) return ScavAction.TeleportToGoal;
                return ScavAction.GoToExit;
            }
            if (i.Phase == ScavPhase.Leave)
            {
                if (i.SlimeDead || i.Fleeing || i.RecallActive) return ScavAction.Stay;
                if (i.AtDoor) return ScavAction.ExitFacility;
                if (i.StuckSeconds >= StuckTeleportSeconds && !i.PlayerNearby) return ScavAction.TeleportToGoal;
                return ScavAction.GoToExit;
            }
            if (i.Phase == ScavPhase.Carry)
            {
                if (i.SlimeDead || i.Fleeing) return ScavAction.Drop;
                // A recall pulls the slime to the deck with its load. That is counted apart from a delivery.
                if (i.RecallActive) return ScavAction.PulledAboard;
                if (i.AtDeliver) return ScavAction.Deliver;
                if (i.StuckSeconds >= PorterStuck.OtherApproachSeconds) return ScavAction.Unstick;
                return ScavAction.CarryOn;
            }
            if (i.SlimeDead) return i.Phase == ScavPhase.Idle ? ScavAction.Stay : ScavAction.Abort;
            if (i.Phase == ScavPhase.Idle)
            {
                if (i.OnCompanyMoon) return ScavAction.Stay;
                if (!i.HasCandidate || !i.ShipLanded || i.RecallActive || i.Fleeing || i.MonsterNear || i.GaveUp) return ScavAction.Stay;
                return i.RouteOk ? ScavAction.GoToTarget : ScavAction.NoRoute;
            }
            if (!i.ShipLanded || i.RecallActive || i.Fleeing || i.GaveUp || !i.TargetAvailable) return ScavAction.Abort;
            if (i.Phase == ScavPhase.Inside)
            {
                if (i.AtTarget) return ScavAction.Take;
                if (i.StuckSeconds >= StuckTeleportSeconds && !i.PlayerNearby) return ScavAction.TeleportToGoal;
                return ScavAction.GoToTarget;
            }
            if (i.MonsterNear) return ScavAction.HoldBack;
            if (i.Phase == ScavPhase.ToDoor)
            {
                if (i.AtDoor) return ScavAction.EnterFacility;
                if (i.StuckSeconds >= DoorAbortSeconds) return ScavAction.Abort;
                if (i.StuckSeconds >= DoorTeleportSeconds && !i.PlayerNearby) return ScavAction.TeleportToDoor;
                if (i.StuckSeconds >= DoorNoProgressSeconds && i.HasOtherEntrance) return ScavAction.OtherEntrance;
                return ScavAction.GoToDoor;
            }
            if (i.Phase == ScavPhase.ToTarget)
            {
                if (!i.AtTarget) return ScavAction.GoToTarget;
                return i.TargetInside ? ScavAction.StartReach : ScavAction.Take;
            }
            // Reach
            return i.ReachElapsed >= i.ReachSeconds ? ScavAction.Take : ScavAction.KeepReaching;
        }

        public struct Body
        {
            public int Id;
            public float X, Y, Z;
            public bool Held;
            public bool InShip;
            /// <summary>A Dead Slime item. Taken after every monster body.</summary>
            public bool DeadSlime;
            /// <summary>Lies inside the facility. Never picked by <see cref="PickBody"/>.</summary>
            public bool Inside;
            /// <summary>Left for now: a turret's fire covers it and the turret rules say wait. Never picked by <see cref="PickBody"/>.</summary>
            public bool Skip;
        }

        /// <summary>Why this body is left alone now, or null when it is a candidate. A body that only waits because another is nearer gives null.</summary>
        public static string? LeftWhy(Body b, float shipMeters, float range, bool claimed, float ignoredSeconds, string? turretReason)
        {
            if (b.Held) return "held";
            if (b.InShip) return "in the ship";
            if (b.Inside) return "inside the facility";
            if (shipMeters > range) return "out of haul range (" + shipMeters.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m, limit " + range.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m)";
            if (claimed) return "claimed by another Scavenger";
            if (ignoredSeconds > 0f) return "tried and failed, retry in " + ignoredSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s";
            if (b.Skip) return turretReason ?? "turret fire";
            return null;
        }

        public static string SkipLine(string name, string reason) => "leaves " + name + ": " + reason + ".";

        /// <summary>The nearest free body outside the facility and the ship, within range of the ship. Monster bodies come before Dead Slimes. Returns its Id, or -1.</summary>
        public static int PickBody(IReadOnlyList<Body> bodies, float shipX, float shipY, float shipZ, float range, float fromX, float fromY, float fromZ)
        {
            int best = -1;
            bool bestSlime = true;
            float bestD = float.MaxValue;
            float r2 = range * range;
            foreach (var b in bodies)
            {
                if (b.Held || b.InShip || b.Inside || b.Skip) continue;
                if (Sq(b.X - shipX, b.Y - shipY, b.Z - shipZ) > r2) continue;
                float d = Sq(b.X - fromX, b.Y - fromY, b.Z - fromZ);
                if (best < 0 || (bestSlime && !b.DeadSlime) || (bestSlime == b.DeadSlime && d < bestD)) { bestD = d; best = b.Id; bestSlime = b.DeadSlime; }
            }
            return best;
        }

        /// <summary>A body inside the facility, with the best entrance for it.</summary>
        public struct InsideBody
        {
            public int Id;
            public bool DeadSlime;
            /// <summary>Walking route from the entrance's inside point to the body.</summary>
            public float? RouteMeters;
            /// <summary>The whole route: to the outside door plus the inside leg.</summary>
            public float TotalMeters;
        }

        /// <summary>The body to fetch from inside. Skips bodies with no route or a route over the limit. Monster bodies first, then the shortest total. -1 when none.</summary>
        public static int PickInside(IReadOnlyList<InsideBody> list, float maxRouteMeters)
        {
            int best = -1;
            bool bestSlime = true;
            float bestD = float.MaxValue;
            foreach (var b in list)
            {
                if (!b.RouteMeters.HasValue || b.RouteMeters.Value > maxRouteMeters) continue;
                if (best < 0 || (bestSlime && !b.DeadSlime) || (bestSlime == b.DeadSlime && b.TotalMeters < bestD)) { best = b.Id; bestSlime = b.DeadSlime; bestD = b.TotalMeters; }
            }
            return best;
        }

        /// <summary>The index of the entrance with the shortest total route. Both legs must have a route. A fire exit wins only when it is shorter. -1 when none.</summary>
        public static int PickEntrance(IReadOnlyList<(float? outside, float? inside)> legs)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int k = 0; k < legs.Count; k++)
            {
                if (!legs[k].outside.HasValue || !legs[k].inside.HasValue) continue;
                float d = legs[k].outside!.Value + legs[k].inside!.Value;
                if (d < bestD) { bestD = d; best = k; }
            }
            return best;
        }

        /// <summary>
        /// The outside leg to an entrance. A walking route wins. Without one, a super jump in range counts, as the Scout does.
        /// Null meters when neither works.
        /// </summary>
        public static (float? meters, bool jump) OutsideLeg(float? walk, float flatMeters, bool jumpOn, float jumpMaxMeters)
        {
            if (walk.HasValue) return (walk, false);
            if (jumpOn && flatMeters <= jumpMaxMeters) return (flatMeters, true);
            return (null, false);
        }

        /// <summary>A grown Scavenger goes in only when nothing waits outside, the setting is on and a body lies inside.</summary>
        public static bool GoesInside(bool grown, bool tooBig, bool entersFacility, bool somethingOutside, bool doorsFound, bool landed, bool recall, bool hasInsideCandidate) =>
            grown && !tooBig && entersFacility && !somethingOutside && doorsFound && landed && !recall && hasInsideCandidate;

        private static float Sq(float x, float y, float z) => x * x + y * y + z * z;
    }

    /// <summary>The crewmates who died, oldest death first. One is worked at a time.</summary>
    public sealed class DeathQueue
    {
        private readonly List<(int Player, float Time)> _entries = new List<(int, float)>();

        public int Count => _entries.Count;

        /// <summary>Adds a death. A player already in the queue is not added twice.</summary>
        public void Add(int player, float time)
        {
            foreach (var e in _entries) if (e.Player == player) return;
            _entries.Add((player, time));
        }

        /// <summary>The oldest death, or -1.</summary>
        public int Next() => Next(_ => true);

        public int Next(Func<int, bool> accept)
        {
            int best = -1;
            for (int k = 0; k < _entries.Count; k++)
            {
                if (best >= 0 && _entries[k].Time >= _entries[best].Time) continue;
                if (accept(_entries[k].Player)) best = k;
            }
            return best < 0 ? -1 : _entries[best].Player;
        }

        public void Remove(int player) => _entries.RemoveAll(e => e.Player == player);

        public void Clear() => _entries.Clear();
    }

    /// <summary>What a too-big Scavenger Slime brings back for one death.</summary>
    public static class ScavengerLoad
    {
        /// <summary>The body is fetched only when the game has one. Without it the trip still runs and brings only the items.</summary>
        public static bool FetchBody(bool bodyExists, bool bodyDeactivated) => bodyExists && !bodyDeactivated;

        /// <summary>What a load holds, by name. A monster body is never called "no body".</summary>
        public static string Describe(bool playerBody, bool monsterBody, int items, bool deadSlime = false)
        {
            string body = playerBody ? "1 crewmate body" : deadSlime ? "1 Dead Slime" : monsterBody ? "1 monster body" : "no body";
            return body + ", " + items + " item" + (items == 1 ? "" : "s");
        }
    }
}
