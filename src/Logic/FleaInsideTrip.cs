using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum NoTripWhy { NoRescueSlime, AllTooBig, AllBusy, NoDoorInRange, NoRouteInside, AllGaveUp }

    public enum FleaTripEnd { Ate, FleaLetGo, FleaGone, PlayerDied, PlayerLeftFacility, NoProgress, NoWayToDoor, SlimeBusy, SettingOff }

    /// <summary>
    /// A grown Rescue Slime outside (or on the ship) goes into the facility for a player with a Snare Flea, when no slime
    /// inside can come. Pure logic: who goes, which door, when it gives up, and the log lines.
    /// </summary>
    public static class FleaInsideTrip
    {
        public const float TieMeters = 1f;

        public struct Entrance { public int Id; public float? OutsideMeters; public float? InsideMeters; }

        public struct Tripper
        {
            public bool IsRescue, TooBig, Inside, Free, GaveUp;
            public int Entrance;
            public float? Outside, InsideRoute;
        }

        public struct TripState
        {
            public bool SettingOn, FleaAlive, Clinging, SamePlayer, PlayerDead, PlayerInside, SlimeEligible, Ate;
            public float SecondsNoProgress;
            public float NoProgressLimit;
            public bool NoDoor;
        }

        public static bool Wanted(bool settingOn, bool playerInside, bool insideComerFound) => settingOn && playerInside && !insideComerFound;

        /// <summary>The entrance with the shortest inside route, the outside leg in range. -1 for none. A tie within 1 m goes to the shorter outside leg.</summary>
        public static int PickEntrance(IList<Entrance> doors, float rangeMeters)
        {
            int best = -1;
            if (doors == null) return best;
            for (int i = 0; i < doors.Count; i++)
            {
                var d = doors[i];
                if (!d.OutsideMeters.HasValue || d.OutsideMeters.Value > rangeMeters || !d.InsideMeters.HasValue) continue;
                if (best < 0) { best = i; continue; }
                var b = doors[best];
                float diff = d.InsideMeters.Value - b.InsideMeters!.Value;
                if (diff < -TieMeters || (diff <= TieMeters && d.OutsideMeters.Value < b.OutsideMeters!.Value)) best = i;
            }
            return best;
        }

        /// <summary>The slime that goes: the shortest outside plus inside total. -1 for none, with the reason.</summary>
        public static int PickTripper(IList<Tripper> list, float rangeMeters, out NoTripWhy why)
        {
            why = NoTripWhy.NoRescueSlime;
            int best = -1;
            bool rescue = false, big = false, busy = false, gave = false, door = false;
            if (list == null) return -1;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (!t.IsRescue || t.Inside) continue;
                rescue = true;
                if (t.TooBig) { big = true; continue; }
                if (!t.Free) { busy = true; continue; }
                if (t.GaveUp) { gave = true; continue; }
                if (t.Entrance < 0 || !t.Outside.HasValue || t.Outside.Value > rangeMeters) { door = true; continue; }
                if (!t.InsideRoute.HasValue) continue;
                if (best < 0 || t.Outside.Value + t.InsideRoute.Value < list[best].Outside!.Value + list[best].InsideRoute!.Value) best = i;
            }
            if (best >= 0) return best;
            why = !rescue ? NoTripWhy.NoRescueSlime : gave ? NoTripWhy.AllGaveUp : busy ? NoTripWhy.AllBusy : door ? NoTripWhy.NoDoorInRange
                : big ? NoTripWhy.AllTooBig : NoTripWhy.NoRouteInside;
            return -1;
        }

        /// <summary>Why the trip ends now, or null to go on.</summary>
        public static FleaTripEnd? Check(in TripState s)
        {
            if (s.Ate) return FleaTripEnd.Ate;
            if (!s.SettingOn) return FleaTripEnd.SettingOff;
            if (s.PlayerDead) return FleaTripEnd.PlayerDied;
            if (!s.PlayerInside) return FleaTripEnd.PlayerLeftFacility;
            if (!s.FleaAlive) return FleaTripEnd.FleaGone;
            if (!s.Clinging || !s.SamePlayer) return FleaTripEnd.FleaLetGo;
            if (s.NoDoor) return FleaTripEnd.NoWayToDoor;
            if (!s.SlimeEligible) return FleaTripEnd.SlimeBusy;
            if (s.NoProgressLimit > 0f && s.SecondsNoProgress > s.NoProgressLimit) return FleaTripEnd.NoProgress;
            return null;
        }

        public static string Reason(FleaTripEnd e)
        {
            switch (e)
            {
                case FleaTripEnd.Ate: return "ate the flea";
                case FleaTripEnd.FleaLetGo: return "the flea let go";
                case FleaTripEnd.FleaGone: return "the flea is gone";
                case FleaTripEnd.PlayerDied: return "the player died";
                case FleaTripEnd.PlayerLeftFacility: return "the player left the facility";
                case FleaTripEnd.NoProgress: return "no progress";
                case FleaTripEnd.NoWayToDoor: return "no way to the door";
                case FleaTripEnd.SlimeBusy: return "the slime is busy";
                default: return "the setting is off";
            }
        }

        public static string Reason(NoTripWhy w)
        {
            switch (w)
            {
                case NoTripWhy.NoRescueSlime: return "no Rescue Slime";
                case NoTripWhy.AllTooBig: return "too big for the door";
                case NoTripWhy.AllBusy: return "every Rescue Slime is busy";
                case NoTripWhy.NoDoorInRange: return "no door in range";
                case NoTripWhy.NoRouteInside: return "no route inside from any door";
                default: return "every Rescue Slime gave up";
            }
        }

        private static string Head(string player) => "Rescue Slime trip for the Snare Flea on " + player + ": ";

        public static string SetsOffLine(string player, string kind, string door, float outsideM, float insideM, string how)
            => string.Format(CultureInfo.InvariantCulture, "{0}{1} sets off by the {2} ({3:0} m outside, {4:0} m inside), {5}", Head(player), kind, door, outsideM, insideM, how);

        public static string AtDoorLine(string player, string door) => Head(player) + "at the " + door;

        public static string InsideLine(string player, float insideM)
            => string.Format(CultureInfo.InvariantCulture, "{0}inside, {1:0} m to the player", Head(player), insideM);

        public static string AtPlayerLine(string player) => Head(player) + "at the player";

        public static string AteLine(string player) => Head(player) + "ate the flea";

        public static string GaveUpLine(string player, FleaTripEnd why) => Head(player) + "gave up: " + Reason(why);

        public static string NoTripLine(string player, NoTripWhy why) => Head(player) + "no slime goes in: " + Reason(why);
    }
}
