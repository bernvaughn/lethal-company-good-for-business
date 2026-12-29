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

        public static (DeathTrip trip, string reason) Pick(bool inside, string? problem, int items,
            bool freeBig, bool mainDoor, bool freeGrown, bool enters, bool entrances)
        {
            if (problem != null && items == 0) return (DeathTrip.None, problem);
            if (freeBig && !inside) return (DeathTrip.Walk, "a too-big Scavenger walks to the load");
            if (freeBig && mainDoor) return (DeathTrip.Reach, "a too-big Scavenger reaches from the main entrance");
            if (!inside) return (DeathTrip.None, "no free too-big Scavenger outside");
            if (problem != null) return (DeathTrip.None, problem + " and no too-big Scavenger can fetch the items");
            if (freeGrown && !enters) return (DeathTrip.None, "EntersFacility is off");
            if (freeGrown && entrances) return (DeathTrip.Enter, "a grown Scavenger enters the facility");
            return (DeathTrip.None, freeGrown || freeBig ? "no entrance found" : "no free Scavenger");
        }

        public static string Line(int player, bool inside, string source, bool flag, bool wrapped, bool hung, int items, string result)
        {
            string web = wrapped ? (hung ? ", wrapped and hung by Hung to Dry" : ", wrapped by Hung to Dry") : "";
            return $"Scavenger: crewmate {player} died {(inside ? "inside" : "outside")} by {source} " +
                $"(game flag said {(flag ? "inside" : "outside")}{web}), {items} item(s) were held. {result}.";
        }
    }
}
