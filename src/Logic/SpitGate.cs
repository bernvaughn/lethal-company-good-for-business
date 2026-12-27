namespace GoodForBusiness.Logic
{
    /// <summary>
    /// When a slime may spit its landing item: only once the ship has landed and the slime stands (or waits above the roof) with
    /// both feet down. Never during the launch flight, the hop, or in orbit.
    /// </summary>
    public static class SpitGate
    {
        /// <summary>Seconds after which a queued spit is dropped (the slime never came down).</summary>
        public const float GiveUpSeconds = 120f;

        public static bool Ready(bool landed, bool launching, bool orbiting, bool hopping) => landed && !launching && !orbiting && !hopping;

        public static bool Expired(float queuedAt, float now) => now - queuedAt > GiveUpSeconds;
    }
}
