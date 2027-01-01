using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Version counters of the world inputs a job search reads. The host fills them once per check period for the whole herd.
    /// A napper stores the folded version of its kind when it falls asleep and wakes when the version changes (an edge, so a
    /// constant input does not keep it awake).
    /// </summary>
    public struct NapSignals
    {
        public int ItemGeneration, DropshipIncoming, ScavengerDeaths, TurretEaten;
        public int CasinoPresent, LandingId, CasinoInside;
        public int DoorState, Landed, AnyInFacility;
        public int AnyWrapped, AnyHurtPlayer;
        public int HeadHome, WanderSwitch;
        public int MonsterBand;

        /// <summary>
        /// Folds the counters a kind reads into one number. The hangar door state and the landed flag are in every kind: each job
        /// needs the door open and the ship landed. The same inputs give the same number.
        /// </summary>
        public static int VersionFor(SlimeType kind, bool tooBig, in NapSignals s)
        {
            int common = Fold(Fold(s.DoorState, s.Landed, s.MonsterBand), s.HeadHome, s.WanderSwitch);
            if (tooBig) return common;
            switch (kind)
            {
                case SlimeType.Porter:
                case SlimeType.Forager:
                    return Fold(common, s.ItemGeneration, s.DropshipIncoming);
                case SlimeType.Scavenger:
                    return Fold(common, s.ItemGeneration, s.ScavengerDeaths, s.TurretEaten);
                case SlimeType.Casino:
                    return Fold(common, s.CasinoPresent, s.LandingId, s.CasinoInside);
                case SlimeType.Distraction:
                    return common;
                case SlimeType.Scout:
                case SlimeType.Lantern:
                    return Fold(common, s.AnyInFacility);
                case SlimeType.Rescue:
                    return Fold(common, s.AnyWrapped);
                case SlimeType.Medic:
                    return Fold(common, s.AnyHurtPlayer);
                default:
                    return common;
            }
        }

        /// <summary>Name of the first counter a kind reads that differs between two snapshots, for the log. "none" when equal.</summary>
        public static string FirstChange(SlimeType kind, bool tooBig, in NapSignals a, in NapSignals b)
        {
            if (a.DoorState != b.DoorState) return "door";
            if (a.Landed != b.Landed) return "landed";
            if (a.HeadHome != b.HeadHome) return "head home";
            if (a.WanderSwitch != b.WanderSwitch) return "wander";
            if (a.MonsterBand != b.MonsterBand) return "monsters";
            if (tooBig) return "none";
            switch (kind)
            {
                case SlimeType.Porter:
                case SlimeType.Forager:
                    if (a.ItemGeneration != b.ItemGeneration) return "items";
                    if (a.DropshipIncoming != b.DropshipIncoming) return "dropship";
                    break;
                case SlimeType.Scavenger:
                    if (a.ItemGeneration != b.ItemGeneration) return "items";
                    if (a.ScavengerDeaths != b.ScavengerDeaths) return "deaths";
                    if (a.TurretEaten != b.TurretEaten) return "turret";
                    break;
                case SlimeType.Casino:
                    if (a.CasinoPresent != b.CasinoPresent) return "casino";
                    if (a.LandingId != b.LandingId) return "landing";
                    if (a.CasinoInside != b.CasinoInside) return "casino players";
                    break;
                case SlimeType.Scout:
                case SlimeType.Lantern:
                    if (a.AnyInFacility != b.AnyInFacility) return "facility";
                    break;
                case SlimeType.Rescue:
                    if (a.AnyWrapped != b.AnyWrapped) return "wrapped";
                    break;
                case SlimeType.Medic:
                    if (a.AnyHurtPlayer != b.AnyHurtPlayer) return "hurt";
                    break;
            }
            return "none";
        }

        private static int Fold(int a, int b = 0, int c = 0, int d = 0)
        {
            unchecked { return (((17 * 31 + a) * 31 + b) * 31 + c) * 31 + d; }
        }
    }
}
