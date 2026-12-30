using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>One entrance, as one slime sees it for one player inside.</summary>
    public struct PlayerTripDoor
    {
        public int Id;
        /// <summary>Walk length outside from the slime to the door, or null when there is no walking route.</summary>
        public float? OutsideWalk;
        public float OutsideStraight;
        /// <summary>Route length inside from the entrance to the player, or null when there is none.</summary>
        public float? InsideRoute;
    }

    /// <summary>A slime that could go for a player, with the door it would use.</summary>
    public struct TripCandidate
    {
        public bool DoorSize;
        public bool Free;
        public bool Alive;
        /// <summary>This slime gave up on this player a short while ago.</summary>
        public bool GaveUp;
        public int Door;
        /// <summary>Metres of the outside leg to the door.</summary>
        public float Leg;
    }

    public struct TripPlayer
    {
        public int Health;
        /// <summary>Another slime already goes to this player.</summary>
        public bool Claimed;
        public float Straight;
    }

    public enum TripStep { ToDoor, Enter, ToPlayer, AtPlayer, Stop }

    public enum TripStop
    {
        None, PlayerFine, PlayerDead, PlayerOut, NoDoor, NoRoute, TripTime, SettingOff, Recall, JobDone,
    }

    public struct TripInput
    {
        public bool SettingOn;
        public bool Recall;
        public bool PlayerAlive;
        public bool PlayerInside;
        /// <summary>The caller's rule: the Medic passes "health is under the limit", the Rescue story "the flea is on them".</summary>
        public bool NeedsHelp;
        /// <summary>The slime cannot give what the player needs (a Medic too small to bite).</summary>
        public bool TooSmall;
        public bool SlimeInside;
        public bool AtDoor;
        public bool AtPlayer;
        public float SecondsAtPlayer;
        public float StaySeconds;
        public float TripSeconds;
        public float TripLimitSeconds;
        /// <summary>Outside: every door was tried and none is left.</summary>
        public bool NoDoorLeft;
        /// <summary>Inside: the indoor retries are used up.</summary>
        public bool NoRouteInside;
    }

    public enum WaitStep { Go, Wait, Stop }

    public struct TooBigWaitInput
    {
        public bool SettingOn;
        public bool Recall;
        public bool PlayerAlive;
        public bool PlayerInside;
        public bool NeedsHelp;
        /// <summary>An entrance is in reach of the slime.</summary>
        public bool DoorInReach;
        public bool AtDoor;
    }

    /// <summary>
    /// A slime outside goes into the facility for a player who needs help: the entrance nearest the player by inside route,
    /// then the player, then home. Shared by the Medic and the Rescue story. Pure logic.
    /// </summary>
    public static class PlayerInsideTrip
    {
        /// <summary>Seconds a slime that gave up on a player stays off that player.</summary>
        public const float GaveUpSeconds = 60f;

        /// <summary>The entrance with the smallest inside route that the slime can reach, then the smaller outside leg. -1 for none.</summary>
        public static int PickDoor(IReadOnlyList<PlayerTripDoor> doors, float range, float jumpReach, ICollection<int>? exclude = null)
        {
            int best = -1;
            float bestIn = 0f, bestOut = 0f;
            foreach (var d in doors)
            {
                if (!d.InsideRoute.HasValue || exclude != null && exclude.Contains(d.Id)) continue;
                float leg = d.OutsideWalk ?? d.OutsideStraight;
                if (!HelperJump.InReach(leg, d.OutsideStraight, range, jumpReach)) continue;
                float inn = d.InsideRoute.Value;
                if (best < 0 || inn < bestIn - 0.01f || Math.Abs(inn - bestIn) <= 0.01f && leg < bestOut)
                {
                    best = d.Id; bestIn = inn; bestOut = leg;
                }
            }
            return best;
        }

        /// <summary>The nearest free, alive, door-size slime that has not given up on this player. -1 for none.</summary>
        public static int PickSlime(IReadOnlyList<TripCandidate> slimes)
        {
            int best = -1;
            for (int i = 0; i < slimes.Count; i++)
            {
                var s = slimes[i];
                if (!s.DoorSize || !s.Free || !s.Alive || s.GaveUp || s.Door < 0) continue;
                if (best < 0 || s.Leg < slimes[best].Leg) best = i;
            }
            return best;
        }

        /// <summary>The most hurt player nobody goes to, then the nearest. -1 for none.</summary>
        public static int PickPlayer(IReadOnlyList<TripPlayer> players, int level)
        {
            int best = -1;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p.Claimed || p.Health >= level) continue;
                if (best < 0 || p.Health < players[best].Health || p.Health == players[best].Health && p.Straight < players[best].Straight) best = i;
            }
            return best;
        }

        /// <summary>One slime for each hurt player, the most hurt first. A slime goes to one player only.</summary>
        public static List<(int player, int slime, int door)> Assign(IReadOnlyList<TripPlayer> players, int slimeCount, int level,
            Func<int, int, TripCandidate> candidate)
        {
            var result = new List<(int, int, int)>();
            var taken = new HashSet<int>();
            var used = new HashSet<int>();
            while (true)
            {
                var view = new List<TripPlayer>(players.Count);
                for (int i = 0; i < players.Count; i++)
                {
                    var p = players[i];
                    if (used.Contains(i)) p.Claimed = true;
                    view.Add(p);
                }
                int pi = PickPlayer(view, level);
                if (pi < 0) break;
                used.Add(pi);
                var cands = new List<TripCandidate>(slimeCount);
                for (int s = 0; s < slimeCount; s++)
                {
                    var c = candidate(pi, s);
                    if (taken.Contains(s)) c.Free = false;
                    cands.Add(c);
                }
                int pick = PickSlime(cands);
                if (pick < 0) continue;
                taken.Add(pick);
                result.Add((pi, pick, cands[pick].Door));
            }
            return result;
        }

        /// <summary>What the trip does now. The first reason that holds ends it.</summary>
        public static (TripStep step, TripStop stop) Decide(TripInput i)
        {
            if (!i.SettingOn) return (TripStep.Stop, TripStop.SettingOff);
            if (i.Recall) return (TripStep.Stop, TripStop.Recall);
            if (!i.PlayerAlive) return (TripStep.Stop, TripStop.PlayerDead);
            if (!i.PlayerInside) return (TripStep.Stop, TripStop.PlayerOut);
            if (!i.NeedsHelp) return (TripStep.Stop, TripStop.PlayerFine);
            if (i.TooSmall) return (TripStep.Stop, TripStop.JobDone);
            if (i.TripLimitSeconds > 0f && i.TripSeconds >= i.TripLimitSeconds) return (TripStep.Stop, TripStop.TripTime);
            if (!i.SlimeInside)
            {
                if (i.NoDoorLeft) return (TripStep.Stop, TripStop.NoDoor);
                return (i.AtDoor ? TripStep.Enter : TripStep.ToDoor, TripStop.None);
            }
            if (i.NoRouteInside) return (TripStep.Stop, TripStop.NoRoute);
            if (!i.AtPlayer) return (TripStep.ToPlayer, TripStop.None);
            return i.SecondsAtPlayer >= i.StaySeconds ? (TripStep.Stop, TripStop.JobDone) : (TripStep.AtPlayer, TripStop.None);
        }

        /// <summary>A too-big slime does not come in. It goes to the entrance nearest the player and waits there.</summary>
        public static (WaitStep step, TripStop stop) DoorWait(TooBigWaitInput i)
        {
            if (!i.SettingOn) return (WaitStep.Stop, TripStop.SettingOff);
            if (i.Recall) return (WaitStep.Stop, TripStop.Recall);
            if (!i.PlayerAlive) return (WaitStep.Stop, TripStop.PlayerDead);
            if (!i.PlayerInside) return (WaitStep.Stop, TripStop.PlayerOut);
            if (!i.NeedsHelp) return (WaitStep.Stop, TripStop.PlayerFine);
            if (!i.DoorInReach) return (WaitStep.Stop, TripStop.NoDoor);
            return (i.AtDoor ? WaitStep.Wait : WaitStep.Go, TripStop.None);
        }

        /// <summary>True when the stop is a give-up. False when the job is done (the player is fine, the stay time passed).</summary>
        public static bool IsGiveUp(TripStop stop) => stop != TripStop.PlayerFine && stop != TripStop.JobDone && stop != TripStop.None;

        public static string ReasonText(TripStop stop)
        {
            switch (stop)
            {
                case TripStop.PlayerFine: return "the player does not need help now";
                case TripStop.PlayerDead: return "the player is dead";
                case TripStop.PlayerOut: return "the player is out of the facility";
                case TripStop.NoDoor: return "no entrance is in reach";
                case TripStop.NoRoute: return "no route to the player after the retries";
                case TripStop.TripTime: return "the trip took too long";
                case TripStop.SettingOff: return "the setting is off";
                case TripStop.Recall: return "the ship is leaving";
                case TripStop.JobDone: return "the stay time passed or the slime can give no more";
                default: return "unknown";
            }
        }

        private static string M(float v) => v.ToString("0", CultureInfo.InvariantCulture);

        public static string SetsOffLine(string kind, string player, int health, float straight, string door, float outsideMeters, float insideMeters) =>
            $"{kind} Slime sets off for {player} inside ({health} health, {M(straight)} m): door {door}, {M(outsideMeters)} m to it, {M(insideMeters)} m inside.";

        public static string AtDoorLine(string kind, string door, string how) => $"{kind} Slime is at the {door} ({how}).";

        public static string InsideLine(string kind, string player, float route) => $"{kind} Slime is inside, walking to {player} (route {M(route)} m).";

        public static string AtPlayerLine(string kind, string player) => $"{kind} Slime is at {player}.";

        public static string HealedLine(string player, int amount, int before, int after) =>
            $"Medic Slime healed {player} by {amount} ({before} -> {after} health).";

        public static string StopLine(string kind, string player, TripStop stop) =>
            IsGiveUp(stop) ? $"{kind} Slime gave up on {player} inside: {ReasonText(stop)}." : $"{kind} Slime is done with {player} inside: {ReasonText(stop)}.";

        public static string WaitsAtDoorLine(string kind, string player, string door) =>
            $"{kind} Slime is too big to go in: it waits at the {door} for {player}.";
    }
}
