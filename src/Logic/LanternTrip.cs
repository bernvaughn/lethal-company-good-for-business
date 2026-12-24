namespace GoodForBusiness.Logic
{
    public enum LanternAction { None, GoToDoor, Enter, Wander, FleeInside, TeleportHome }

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
        public float DistanceToDoor;
        public float SecondsGoingToDoor;
        public float NearestMonsterDistance;
        public float TurnBackDistance;
    }

    /// <summary>Rules for a grown Lantern Slime that goes into the facility. The game code only reads the answer.</summary>
    public static class LanternTrip
    {
        public const float EnterRadius = 2.5f;
        public const float GiveUpSeconds = 90f;

        public static LanternAction Decide(LanternInput i)
        {
            if (!i.IsLantern) return LanternAction.None;
            bool allowed = i.GoesInside && i.SlimesWander && !i.OnCompanyMoon && i.DoorsFound;
            if (i.InFacility)
            {
                if (i.RecallActive || !allowed) return LanternAction.TeleportHome;
                return i.NearestMonsterDistance < i.TurnBackDistance ? LanternAction.FleeInside : LanternAction.Wander;
            }
            if (!allowed || i.RecallActive || !i.ShipLanded || !i.DoorOpen) return LanternAction.None;
            if (i.NearestMonsterDistance < i.TurnBackDistance) return LanternAction.None;
            if (i.DistanceToDoor <= EnterRadius || i.SecondsGoingToDoor >= GiveUpSeconds) return LanternAction.Enter;
            if (i.CooldownActive) return LanternAction.None;
            return LanternAction.GoToDoor;
        }
    }
}
