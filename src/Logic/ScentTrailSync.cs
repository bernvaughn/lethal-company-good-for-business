using System;

namespace GoodForBusiness.Logic
{
    public enum ScoutCloudState { OtherKind, OffMoon, Disabled, MissingHopper, On }

    /// <summary>Zero stops the trail. Only a matching copy can draw or answer a route request.</summary>
    public static class ScentTrailSync
    {
        public const float RetrySeconds = 5f;

        public static bool Matches(int current, int copy) => current != 0 && current == copy;

        public static bool Request(int current, int copy, int requested, float now, float retryAt)
            => current != 0 && current != copy && (requested != current || now >= retryAt);

        public static float Elapsed(double serverTime, double launch) => (float)Math.Max(0, serverTime - launch);

        public static ScoutCloudState Cloud(bool scout, bool giantOnMoon, bool enabled, bool hopper)
        {
            if (!scout) return ScoutCloudState.OtherKind;
            if (!giantOnMoon) return ScoutCloudState.OffMoon;
            if (!enabled) return ScoutCloudState.Disabled;
            return hopper ? ScoutCloudState.On : ScoutCloudState.MissingHopper;
        }

        public static string Received(int serial, int corners, float length)
            => $"Scent trail {serial} received, {corners} corners, route {length:0} m.";

        public static string Drawn(int serial, int count, string shader)
            => $"Scent trail {serial} first drawn, {count} motes, shader {shader}.";

        public static string Cleared(int serial, string reason) => $"Scent trail {serial} cleared ({reason}).";
    }
}
