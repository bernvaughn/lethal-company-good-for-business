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
        public int CasinoPresent, LandingId;
        public int DoorState, Landed, AnyInFacility, AnyPlayerNear30;
        public int AnyWrapped, AnyHurtPlayer;
        public int HeadHome, WanderSwitch;
        public int MonsterBand;

        /// <summary>Folds the counters a kind reads into one number. The same inputs give the same number.</summary>
        public static int VersionFor(SlimeType kind, bool tooBig, in NapSignals s)
        {
            if (tooBig) return Fold(s.Landed, s.HeadHome, s.WanderSwitch, s.MonsterBand);
            switch (kind)
            {
                case SlimeType.Porter:
                case SlimeType.Forager:
                    return Fold(s.ItemGeneration, s.DropshipIncoming, s.MonsterBand);
                case SlimeType.Scavenger:
                    return Fold(s.ItemGeneration, s.ScavengerDeaths, s.TurretEaten, s.MonsterBand);
                case SlimeType.Casino:
                    return Fold(s.CasinoPresent, s.LandingId, s.MonsterBand);
                case SlimeType.Distraction:
                    return Fold(s.MonsterBand, s.Landed);
                case SlimeType.Scout:
                case SlimeType.Lantern:
                    return Fold(s.DoorState + 7 * s.Landed, s.AnyInFacility, s.AnyPlayerNear30, s.MonsterBand);
                case SlimeType.Rescue:
                    return Fold(s.AnyWrapped, s.MonsterBand);
                case SlimeType.Medic:
                    return Fold(s.AnyHurtPlayer, s.MonsterBand);
                default:
                    return Fold(s.Landed, s.HeadHome, s.WanderSwitch, s.MonsterBand);
            }
        }

        private static int Fold(int a, int b = 0, int c = 0, int d = 0)
        {
            unchecked { return (((17 * 31 + a) * 31 + b) * 31 + c) * 31 + d; }
        }
    }
}
