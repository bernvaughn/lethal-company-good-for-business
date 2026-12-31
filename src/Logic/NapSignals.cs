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
            int common = Fold(s.DoorState, s.Landed, s.MonsterBand);
            if (tooBig) return Fold(common, s.HeadHome, s.WanderSwitch);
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
                    return Fold(common, s.HeadHome, s.WanderSwitch);
            }
        }

        private static int Fold(int a, int b = 0, int c = 0, int d = 0)
        {
            unchecked { return (((17 * 31 + a) * 31 + b) * 31 + c) * 31 + d; }
        }
    }
}
