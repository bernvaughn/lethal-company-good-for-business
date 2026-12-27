using System;
using UnityEngine;

namespace GoodForBusiness.Slimes
{
    /// <summary>
    /// A local view of the ship door opening for a slime shot out of it. Only the door animation is touched. The real door
    /// state, the door power and the game's door rules are never changed.
    /// </summary>
    internal static class ShipDoorView
    {
        private const string Param = "Closed";
        private static bool _warned;

        /// <summary>Plays the open animation when the real door is closed. Returns true when it did.</summary>
        public static bool Open(StartOfRound round, HangarShipDoor? door)
        {
            if (door == null || door.shipDoorsAnimator == null || !round.hangarDoorsClosed) return false;
            if (!HasParam(door.shipDoorsAnimator))
            {
                if (!_warned)
                {
                    _warned = true;
                    GoodForBusinessPlugin.Log.LogInfo("[GoodForBusiness] The ship door animator has no 'Closed' parameter. A shot slime passes the closed door.");
                }
                return false;
            }
            door.shipDoorsAnimator.SetBool(Param, false);
            return true;
        }

        /// <summary>Puts the animation back to the real door state. It reads the state again, so a button press during the view is kept.</summary>
        public static void Restore(StartOfRound round, HangarShipDoor? door)
        {
            if (door == null || door.shipDoorsAnimator == null || !HasParam(door.shipDoorsAnimator)) return;
            door.shipDoorsAnimator.SetBool(Param, round.hangarDoorsClosed);
        }

        private static bool HasParam(Animator a)
        {
            try
            {
                foreach (var p in a.parameters)
                    if (p.name == Param && p.type == AnimatorControllerParameterType.Bool) return true;
            }
            catch (Exception) { }
            return false;
        }
    }
}
