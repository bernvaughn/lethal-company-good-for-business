namespace GoodForBusiness.Logic
{
    /// <summary>What a stalled Casino Slime does. Pure.</summary>
    public static class CasinoStall
    {
        /// <summary>True when a stall inside the casino picks another spot and never makes a ladder jump.</summary>
        public static bool RepickInstead(bool fromInside, bool goalInside) => fromInside && goalInside;
    }

    /// <summary>Keeps hops on the casino floor. Pure.</summary>
    public static class CasinoFloor
    {
        public const float Tolerance = 0.3f;
        /// <summary>A height difference above this is a level change (see CasinoLevel). A plain hop never makes one.</summary>
        public const float StepTolerance = CasinoLevel.StepTolerance;
        public const float HopBackMeters = 10f;

        public static bool Accept(float floorY, float landingY, bool insideAtLanding)
            => insideAtLanding && System.Math.Abs(landingY - floorY) <= Tolerance;

        /// <summary>A slime pushed out walks back by hops when it is within 10 m of where it stood inside.</summary>
        public static bool HopBack(float distanceToLastInside) => distanceToLastInside <= HopBackMeters;
    }
}
