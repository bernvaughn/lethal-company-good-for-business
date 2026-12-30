namespace GoodForBusiness.Logic
{
    public enum DeathTrip { None, Walk, Reach, Enter }

    public static class ScavengerDeathRules
    {
        // KillPlayer can clear isInsideFactory. Only positions decide the side.
        public static (bool inside, string source) Decide(bool? body, bool? cocoon, bool player)
        {
            if (body.HasValue) return (body.Value, "body position");
            if (cocoon.HasValue) return (cocoon.Value, "cocoon position");
            return (player, "player position");
        }

        public static string? BodyProblem(bool exists, bool deactivated, bool held)
        {
            if (!exists) return "there is no body to take";
            if (deactivated) return "the body is gone";
            if (held) return "a player or monster holds the body";
            return null;
        }

        /// <summary>Everything <see cref="Pick"/> needs, so a log can say which input failed.</summary>
        public struct DeathInputs
        {
            public bool Inside;
            public string? Problem;
            public int Items;
            /// <summary>A grown Scavenger that is free (aboard or outside).</summary>
            public bool FreeGrown;
            /// <summary>A too-big Scavenger that is free and has landed.</summary>
            public bool FreeBig;
            /// <summary>A too-big Scavenger waits above the roof or in orbit. It is not free.</summary>
            public bool BigWaiting;
            public bool MainDoorReachable;
            public bool EntersFacility;
            public int EntranceCount;
            public int ReachableEntrances;
            public string? NearestEntrance;
            public string? NearestWhy;
        }

        public static (DeathTrip trip, string reason) Pick(DeathInputs i)
        {
            if (i.Problem != null && i.Items == 0) return (DeathTrip.None, i.Problem);
            if (i.FreeBig && !i.Inside) return (DeathTrip.Walk, "a too-big Scavenger walks to the load");
            if (i.FreeBig && i.MainDoorReachable) return (DeathTrip.Reach, "a too-big Scavenger reaches from the main entrance");
            if (!i.Inside) return (DeathTrip.None, i.BigWaiting ? BigWaitingText : "no free too-big Scavenger outside");
            if (i.Problem != null) return (DeathTrip.None, i.Problem + " and no too-big Scavenger can fetch the items");
            if (i.FreeGrown)
            {
                if (!i.EntersFacility) return (DeathTrip.None, "EntersFacility is off");
                if (i.ReachableEntrances > 0) return (DeathTrip.Enter, "a grown Scavenger enters the facility");
                if (i.EntranceCount == 0) return (DeathTrip.None, "no entrance in the list (0 known)");
                return (DeathTrip.None, $"{i.EntranceCount} entrance(s) known but none reachable; nearest {i.NearestEntrance ?? "unknown"}: {i.NearestWhy ?? "no reason"}");
            }
            if (i.FreeBig) return (DeathTrip.None, "the too-big Scavenger has no main entrance to reach from");
            return (DeathTrip.None, i.BigWaiting ? BigWaitingText + " and no grown Scavenger is free" : "no grown Scavenger is free");
        }

        public const string BigWaitingText = "the too-big Scavenger has not landed (waiting above the roof)";

        /// <summary>One debug line with every input of the pick.</summary>
        public static string InputsLine(int player, DeathInputs i) =>
            $"Scavenger: crewmate {player} inputs: inside {Flag(i.Inside)}, free grown {Flag(i.FreeGrown)}, free too-big {Flag(i.FreeBig)}, " +
            $"too-big waiting {Flag(i.BigWaiting)}, entrances known {i.EntranceCount}, entrances reachable {i.ReachableEntrances}, " +
            $"main door reachable {Flag(i.MainDoorReachable)}, EntersFacility {Flag(i.EntersFacility)}.";

        private static string Flag(bool b) => b ? "yes" : "no";

        public static string Line(int player, bool inside, string source, bool flag, bool wrapped, bool hung, int items, string result)
        {
            string web = wrapped ? (hung ? ", wrapped and hung by Hung to Dry" : ", wrapped by Hung to Dry") : "";
            return $"Scavenger: crewmate {player} died {(inside ? "inside" : "outside")} by {source} " +
                $"(game flag said {(flag ? "inside" : "outside")}{web}), {items} item(s) were held. {result}.";
        }
    }
}
