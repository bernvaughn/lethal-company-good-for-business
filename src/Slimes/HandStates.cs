using System.Collections.Generic;
using GameNetcodeStuff;
using GoodForBusiness.Logic;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>Reads a player's hand state for <see cref="HandGuard"/> and remembers when each item was picked up (host memory).</summary>
    public static class HandStates
    {
        private static readonly Dictionary<ulong, float> HeldSince = new Dictionary<ulong, float>();

        public static void NoteGrabbed(ulong networkObjectId) => HeldSince[networkObjectId] = Time.time;

        public static void Forget(ulong networkObjectId) => HeldSince.Remove(networkObjectId);

        public static void Clear() => HeldSince.Clear();

        /// <summary>Seconds since the item was picked up. An item the mod never saw picked up counts as held long ago.</summary>
        public static float HeldSeconds(GrabbableObject? item)
        {
            if (item == null || item.NetworkObject == null) return float.MaxValue;
            return HeldSince.TryGetValue(item.NetworkObject.NetworkObjectId, out float t) ? Time.time - t : float.MaxValue;
        }

        public static HandState Of(PlayerControllerB? p, GrabbableObject? item)
        {
            var s = new HandState();
            if (p == null) return s;
            s.GrabbingAnim = p.isGrabbingObjectAnimation;
            s.GrabbingObject = p.currentlyGrabbingObject != null;
            s.ThrowingObject = p.throwingObject;
            s.ActivatingItem = p.activatingItem;
            s.TypingChat = p.isTypingChat;
            s.InTerminal = p.inTerminalMenu;
            s.InSpecialInteract = p.inSpecialInteractAnimation;
            s.HeldReady = item != null && item.isHeld && item.playerHeldBy == p;
            s.HeldSeconds = HeldSeconds(item);
            return s;
        }

        /// <summary>The local player's busy reason for the item in hand (client side, flags are owner-local).</summary>
        public static HandBusy LocalBusy(PlayerControllerB? local, GrabbableObject? item) => HandGuard.Check(Of(local, item));

        /// <summary>The host's busy reason for any player (owner-local flags read as clear for a remote player).</summary>
        public static HandBusy HostBusy(PlayerControllerB? p, GrabbableObject? item) => HandGuard.HostCheck(Of(p, item));
    }
}
