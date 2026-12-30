using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum TripEndReason { Aboard, TripTime, Recall, NoRoute, NoReachableDoor, Monster, Hurt, RefusedHop }

    /// <summary>The one log line at the end of a Scout trip, with the reason.</summary>
    public static class TripEnd
    {
        public static string Text(this TripEndReason r)
        {
            switch (r)
            {
                case TripEndReason.Aboard: return "back aboard";
                case TripEndReason.TripTime: return "trip time up";
                case TripEndReason.Recall: return "ship recall";
                case TripEndReason.NoRoute: return "no route";
                case TripEndReason.NoReachableDoor: return "no reachable door";
                case TripEndReason.Monster: return "monster";
                case TripEndReason.Hurt: return "hurt";
                case TripEndReason.RefusedHop: return "refused hop, nowhere to go";
                default: return "unknown";
            }
        }

        public static string Line(string kind, string reason, float seconds, bool enteredFacility) =>
            string.Format(CultureInfo.InvariantCulture, "Slime trip ended ({0}): {1}, {2:0} s, {3}", kind, reason, seconds, enteredFacility ? "went inside" : "never inside");

        public static string Line(string kind, TripEndReason reason, float seconds, bool enteredFacility) => Line(kind, reason.Text(), seconds, enteredFacility);
    }
}
