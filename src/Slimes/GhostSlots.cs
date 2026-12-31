using System.Reflection;
using GameNetcodeStuff;
using GoodForBusiness.Logic;
using HarmonyLib;

namespace GoodForBusiness.Slimes
{
    /// <summary>Clears item references in a player's slots that point at destroyed objects (a ghost left by an older build).</summary>
    public static class GhostSlots
    {
        private static readonly MethodInfo? GrabAnim = AccessTools.Method(typeof(PlayerControllerB), "SetSpecialGrabAnimationBool");

        /// <summary>Calls the game's private SetSpecialGrabAnimationBool(false, item).</summary>
        public static void SetGrabAnimation(PlayerControllerB player, GrabbableObject item)
        {
            GrabAnim?.Invoke(player, new object?[] { false, item });
        }

        /// <summary>One pass over the slots. It does nothing when no slot holds a destroyed object.</summary>
        public static void Sweep(PlayerControllerB? player)
        {
            if (player == null) return;
            var slots = player.ItemSlots;
            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    var item = slots[i];
                    bool alive = item != null;
                    if (item is null || !HeldSlots.IsGhost(true, alive)) continue;
                    slots[i] = null;
                    Clear(player, item, i);
                }
            }
            var util = player.ItemOnlySlot;
            bool utilAlive = util != null;
            if (util is not null && HeldSlots.IsGhost(true, utilAlive))
            {
                player.ItemOnlySlot = null;
                Clear(player, util, HeldSlots.UtilitySlot);
            }
        }

        private static void Clear(PlayerControllerB player, GrabbableObject ghost, int slot)
        {
            try
            {
                var hud = HUDManager.Instance;
                if (player.IsOwner && hud != null)
                {
                    if (slot == HeldSlots.UtilitySlot) HeldItems.SetIcon(hud.itemOnlySlotIcon);
                    else if (slot < hud.itemSlotIcons.Length) HeldItems.SetIcon(hud.itemSlotIcons[slot]);
                }
                bool wasHeld = (object?)player.currentlyHeldObjectServer == (object)ghost || (object?)player.currentlyHeldObject == (object)ghost;
                if (wasHeld)
                {
                    player.isHoldingObject = false;
                    player.twoHanded = false;
                    player.currentlyHeldObjectServer = null;
                    player.currentlyHeldObject = null;
                    if (player.IsOwner && hud != null) hud.holdingTwoHandedItem.enabled = false;
                }
                var props = ghost.itemProperties;
                float weight = props != null ? props.weight : 1f;
                player.carryWeight = HeldSlots.WeightAfter(player.carryWeight, weight);
                string name = props != null ? props.itemName : "item";
                ModLog.WarnEvery($"Cleared a ghost {name} from slot {HeldSlots.Label(slot)}");
            }
            catch (System.Exception e)
            {
                ModLog.WarnEvery($"Ghost slot cleanup failed: {e.Message}");
            }
        }
    }
}
