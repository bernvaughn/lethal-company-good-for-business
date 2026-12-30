namespace GoodForBusiness.Logic
{
    public enum InsideAction { None, GoToDoor, Enter, Stay, GoOut }

    public struct InsideInput
    {
        /// <summary>The slime is a grown (door-size) Distraction Slime. A too-big one never goes in.</summary>
        public bool DoorSize;
        public bool SlimesWander;
        public bool OnCompanyMoon;
        public bool ShipLanded;
        public bool DoorOpen;
        public bool RecallActive;
        public bool DoorsFound;
        public bool InFacility;
        /// <summary>It draws a monster outdoors now.</summary>
        public bool HasOutdoorDraw;
        public bool CrewInside;
        /// <summary>Seconds since a crew member was last inside. 0 while one is.</summary>
        public float SecondsNoCrew;
        public float DistanceToDoor;
        public bool CooldownActive;
    }

    /// <summary>Rules for a door-size Distraction Slime that follows the crew into the facility.</summary>
    public static class DistractInsideTrip
    {
        public const float EnterRadius = 2.5f;
        /// <summary>Seconds with nobody inside before the slime walks out.</summary>
        public const float EmptySeconds = 5f;

        public static InsideAction Decide(InsideInput i)
        {
            if (!i.DoorSize) return InsideAction.None;
            bool allowed = i.SlimesWander && !i.OnCompanyMoon && i.DoorsFound && i.ShipLanded && i.DoorOpen && !i.RecallActive;
            if (i.InFacility)
            {
                if (!allowed || i.SecondsNoCrew >= EmptySeconds) return InsideAction.GoOut;
                return InsideAction.Stay;
            }
            if (!allowed || i.HasOutdoorDraw || !i.CrewInside) return InsideAction.None;
            if (i.DistanceToDoor <= EnterRadius) return InsideAction.Enter;
            return InsideAction.GoToDoor;
        }
    }
}
