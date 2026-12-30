using System.Collections.Generic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// The turrets that Distraction Slimes hold off, on every peer. The host keeps an entry until the hold ends.
    /// A client keeps an entry for a few seconds after the last message, so a lost release never holds a turret off for good.
    /// </summary>
    internal static class TurretAuraHold
    {
        /// <summary>Seconds a client trusts one hold message. The host refreshes it more often.</summary>
        public const float ClientTrustSeconds = 10f;
        public const float RefreshSeconds = 4f;
        private static readonly Dictionary<ulong, float> Until = new Dictionary<ulong, float>();
        private static readonly HashSet<ulong> Swallowed = new HashSet<ulong>();

        public static bool IsHeld(Turret t)
        {
            if (t == null || t.NetworkObject == null) return false;
            ulong id = t.NetworkObject.NetworkObjectId;
            if (!Until.TryGetValue(id, out float until)) return false;
            if (Time.time <= until) return true;
            Until.Remove(id);
            return false;
        }

        public static void Set(ulong id, bool held, bool host)
        {
            if (held) Until[id] = host ? float.MaxValue : Time.time + ClientTrustSeconds;
            else Until.Remove(id);
        }

        /// <summary>The block swallowed a vanilla enable (a terminal cooldown ended) while held.</summary>
        public static void NoteSwallowed(Turret t)
        {
            if (t != null && t.NetworkObject != null) Swallowed.Add(t.NetworkObject.NetworkObjectId);
        }

        public static bool TakeSwallowed(ulong id) => Swallowed.Remove(id);

        public static void Clear() { Until.Clear(); Swallowed.Clear(); }
    }
}
