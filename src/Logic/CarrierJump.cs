namespace GoodForBusiness.Logic
{
    public enum CarrierLeg { Fetch, CarryHome, Dropship, Trap, Hive }

    /// <summary>Job checks before the shared distance, cooldown, landing and arc checks.</summary>
    public static class CarrierJump
    {
        public static bool CanStart(CarrierLeg leg, bool ownsTarget, bool covered, int load, bool inFacility)
        {
            if (inFacility || covered) return false;
            return leg == CarrierLeg.CarryHome ? load > 0 : ownsTarget;
        }

        // A walking carrier still needs exclusive access to its target.
        public static bool KeepClaim(bool jumped, bool canWalk) => jumped || canWalk;

        public static string Reason(CarrierLeg leg, string target)
        {
            string action = leg switch
            {
                CarrierLeg.CarryHome => "carry home",
                CarrierLeg.Dropship => "dropship",
                CarrierLeg.Trap => "trap",
                CarrierLeg.Hive => "hive",
                _ => "fetch",
            };
            return action + ", target " + target;
        }
    }
}
