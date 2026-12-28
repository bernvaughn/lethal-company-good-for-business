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

        /// <summary>
        /// The landing spit of a slime that must put its item on ground a player can reach (the casino chips): the slime is down, not
        /// above the roof, not waiting for a spot, not floating, and stands on ground. The 120 s clock does not run while it waits.
        /// </summary>
        public static bool ReadyOnGround(bool landed, bool launching, bool floating, bool hopping, bool aboveRoof, bool waitingForSpot, bool grounded) =>
            landed && !launching && !floating && !hopping && !aboveRoof && !waitingForSpot && grounded;

        /// <summary>True while the slime waits for a spot or floats: its queued spit keeps its place and the give-up clock starts again.</summary>
        public static bool ClockPaused(bool floating, bool aboveRoof, bool waitingForSpot) => floating || aboveRoof || waitingForSpot;

        public static bool Expired(float queuedAt, float now) => now - queuedAt > GiveUpSeconds;
    }
}
