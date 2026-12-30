using System;

namespace GoodForBusiness.Logic
{
    /// <summary>How far a player may be from a slime's feed prompt box when the host judges a feed or bite. Pure logic.</summary>
    public static class InteractReach
    {
        /// <summary>Extra metres for lag and movement between the client press and the host check.</summary>
        public const float Slack = 1.5f;
        public const float DefaultGrabDistance = 3f;

        /// <summary>Distance from a point (in the box's local axes, metres, relative to the centre) to an axis-aligned box. 0 inside.</summary>
        public static float BoxDistance(float dx, float dy, float dz, float halfX, float halfY, float halfZ)
        {
            float ox = Math.Max(Math.Abs(dx) - halfX, 0f);
            float oy = Math.Max(Math.Abs(dy) - halfY, 0f);
            float oz = Math.Max(Math.Abs(dz) - halfZ, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy + oz * oz);
        }

        /// <summary>The largest distance to the box surface that the host accepts.</summary>
        public static float Limit(float grabDistance)
        {
            float g = grabDistance > 0f ? grabDistance : DefaultGrabDistance;
            return Math.Max(g, 1f) + Slack;
        }

        public static bool InReach(float distance, float grabDistance) => distance <= Limit(grabDistance);

        public static string RefusalText(string action, string reason, float distance, float limit)
        {
            string d = distance < 0f ? "distance n/a" : FormattableString.Invariant($"distance {distance:0.0} m");
            string l = limit > 0f ? FormattableString.Invariant($", limit {limit:0.0} m") : "";
            return $"[GoodForBusiness] {action} refused: {reason} ({d}{l}).";
        }
    }
}
