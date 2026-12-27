namespace GoodForBusiness.Logic
{
    public enum LanternAction { None, GoToDoor, TeleportToDoor, Enter, Wander, FleeInside, TeleportHome,
        /// <summary>A monster is near on the way in. Back off, wait and try again.</summary>
        HoldBack }

    public struct LanternInput
    {
        public bool IsLantern;
        public bool GoesInside;
        public bool SlimesWander;
        public bool OnCompanyMoon;
        public bool ShipLanded;
        public bool DoorOpen;
        public bool RecallActive;
        public bool InFacility;
        public bool DoorsFound;
        public bool CooldownActive;
        public bool PlayerNearby;
        public float DistanceToDoor;
        public float SecondsGoingToDoor;
        public float NearestMonsterDistance;
        public float TurnBackDistance;
        /// <summary>The slime is on the ship, and there is a walkable route from it to the ground.</summary>
        public bool AboardWithRoute;
        /// <summary>Seconds since the slime last moved a metre while going to the door.</summary>
        public float NoProgressSeconds;
        /// <summary>The slime is on the ship.</summary>
        public bool Aboard;
        /// <summary>The slime gave up its retries, so the generic rule takes it home.</summary>
        public bool GaveUp;
        /// <summary>Inside, the slime is on its way out. The way out is not delayed.</summary>
        public bool LeavingFacility;
        /// <summary>Inside, the slime walks to a goal (Scout, Prospector, Rescue), so it may hold on the way in.</summary>
        public bool InsideRoute;
    }

    /// <summary>Rules for a grown Lantern Slime that goes into the facility. The game code only reads the answer.</summary>
    public static class LanternTrip
    {
        public const float EnterRadius = 2.5f;
        public const float GiveUpSeconds = 90f;
        /// <summary>A player this close, in metres, may see a slime vanish.</summary>
        public const float WatchDistance = 30f;

        public static LanternAction Decide(LanternInput i)
        {
            if (!i.IsLantern) return LanternAction.None;
            bool allowed = i.GoesInside && i.SlimesWander && !i.OnCompanyMoon && i.DoorsFound;
            if (i.InFacility)
            {
                if (i.RecallActive || !allowed) return LanternAction.TeleportHome;
                if (i.NearestMonsterDistance >= i.TurnBackDistance) return LanternAction.Wander;
                if (i.LeavingFacility) return LanternAction.Wander;
                return i.InsideRoute && !i.GaveUp ? LanternAction.HoldBack : LanternAction.FleeInside;
            }
            if (!allowed || i.RecallActive || !i.ShipLanded || !i.DoorOpen || i.GaveUp) return LanternAction.None;
            if (i.NearestMonsterDistance < i.TurnBackDistance) return i.Aboard || i.GaveUp ? LanternAction.None : LanternAction.HoldBack;
            // Only the door crossing is a teleport. A slime that cannot walk out of the ship jumps to the door
            // only when no player is near enough to see it vanish. It never jumps from the ship while a route exists, unless it has made no progress for the same time.
            if (i.DistanceToDoor <= EnterRadius) return LanternAction.Enter;
            if (i.SecondsGoingToDoor >= GiveUpSeconds && !i.PlayerNearby && (!i.AboardWithRoute || i.NoProgressSeconds >= GiveUpSeconds)) return LanternAction.TeleportToDoor;
            if (i.CooldownActive && i.SecondsGoingToDoor <= 0f) return LanternAction.None;
            return LanternAction.GoToDoor;
        }
    }
}
