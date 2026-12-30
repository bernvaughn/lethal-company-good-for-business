namespace GoodForBusiness.Logic
{
    public enum IndoorRetryStep { RePath, OtherDirection, LastResort, Home }

    /// <summary>
    /// A Scout inside that cannot hop one way tries its trail by other routes first: the nav path again, another direction, the indoor last resort.
    /// It goes home only when the trip time is up or all three are used. No Unity types.
    /// </summary>
    public static class IndoorRetry
    {
        public const int Steps = 3;
        /// <summary>Seconds inside after which a refused hop sends the slime home at once.</summary>
        public const float TripSeconds = 240f;

        public static IndoorRetryStep Next(int triesThisTrip, bool tripTimeUp, bool hasOtherNode, bool lastResortAvailable)
        {
            if (tripTimeUp) return IndoorRetryStep.Home;
            if (triesThisTrip <= 0) return IndoorRetryStep.RePath;
            if (triesThisTrip == 1) return hasOtherNode ? IndoorRetryStep.OtherDirection : (lastResortAvailable ? IndoorRetryStep.LastResort : IndoorRetryStep.Home);
            if (triesThisTrip == 2) return lastResortAvailable ? IndoorRetryStep.LastResort : IndoorRetryStep.Home;
            return IndoorRetryStep.Home;
        }
    }
}
