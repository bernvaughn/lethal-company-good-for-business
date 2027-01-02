using GameNetcodeStuff;
using GoodForBusiness.Core;
using GoodForBusiness.Egg;
using GoodForBusiness.Logic;

namespace GoodForBusiness.Slimes
{
    /// <summary>Helpers for items in a player's hands.</summary>
    public static class HeldItems
    {
        /// <summary>Clears the item from the holder's slot on this peer. This updates the HUD and the carry weight.</summary>
        public static bool RemoveFromHolder(PlayerControllerB? holder, GrabbableObject item)
            => RemoveFromHolder(holder, item, out _);

        /// <summary>Same as above. Also reports the slot: an ItemSlots index, 50 for the TAB slot, or -1 when the item is in none.</summary>
        public static bool RemoveFromHolder(PlayerControllerB? holder, GrabbableObject item, out int slot)
        {
            slot = -1;
            if (holder == null || item == null) return false;
            slot = HeldSlots.Find(holder.ItemSlots, holder.ItemOnlySlot, item);
            if (slot < 0) return false;
            if (slot == HeldSlots.UtilitySlot)
            {
                ClearUtilitySlot(holder, item);
                return true;
            }
            float before = holder.carryWeight;
            float weight = item.itemProperties != null ? item.itemProperties.weight : 1f;
            holder.DestroyItemInSlot(slot);
            // The game skips the weight for an item that was not in the hand. Fill that gap.
            if (HeldSlots.NeedsWeightFix(before, holder.carryWeight, weight))
                holder.carryWeight = HeldSlots.WeightAfter(before, weight);
            if (holder.IsOwner)
                SetIcon(HUDManager.Instance != null && slot < HUDManager.Instance.itemSlotIcons.Length ? HUDManager.Instance.itemSlotIcons[slot] : null);
            return true;
        }

        /// <summary>
        /// Frees the holder's hand of an item that the host removes another way (the baby Maneater: the enemy despawns with it).
        /// It copies the hand part of the game's DestroyItemInSlot. It never calls DiscardItemOnClient, which would start the
        /// prop's drop-baby RPC, and never despawns anything.
        /// </summary>
        public static bool ReleaseWithoutDespawn(PlayerControllerB? holder, GrabbableObject item)
        {
            if (holder == null || item == null) return false;
            int slot = HeldSlots.Find(holder.ItemSlots, holder.ItemOnlySlot, item);
            if (slot < 0) return false;
            bool owner = holder.IsOwner;
            var hud = HUDManager.Instance;
            float weight = item.itemProperties != null ? item.itemProperties.weight : 1f;
            holder.carryWeight = HeldSlots.WeightAfter(holder.carryWeight, weight);
            bool inHand = holder.isHoldingObject && holder.currentItemSlot == slot;
            if (inHand)
            {
                holder.isHoldingObject = false;
                holder.twoHanded = false;
            }
            try { GhostSlots.SetGrabAnimation(holder, item); }
            catch (System.Exception e) { ModLog.WarnEvery($"Release grab animation reset failed: {e.Message}"); }
            if (owner)
            {
                try
                {
                    if (inHand)
                    {
                        holder.playerBodyAnimator.SetBool("cancelHolding", true);
                        holder.playerBodyAnimator.SetTrigger("Throw");
                    }
                    holder.playerBodyAnimator.SetInteger("RockBaby", 0);
                    if (hud != null)
                    {
                        if (slot == HeldSlots.UtilitySlot) SetIcon(hud.itemOnlySlotIcon);
                        else if (slot < hud.itemSlotIcons.Length) SetIcon(hud.itemSlotIcons[slot]);
                        if (inHand) { hud.holdingTwoHandedItem.enabled = false; hud.ClearControlTips(); }
                    }
                }
                catch (System.Exception e) { ModLog.WarnEvery($"Release hand reset failed: {e.Message}"); }
                if (inHand) holder.activatingItem = false;
            }
            if (slot == HeldSlots.UtilitySlot) holder.ItemOnlySlot = null; else holder.ItemSlots[slot] = null;
            if (holder.currentlyHeldObjectServer == item) holder.currentlyHeldObjectServer = null;
            if (holder.currentlyHeldObject == item) holder.currentlyHeldObject = null;
            item.playerHeldBy = null;
            item.isHeld = false;
            item.isPocketed = false;
            item.heldByPlayerOnServer = false;
            try { item.EnableItemMeshes(false); }
            catch (System.Exception e) { ModLog.WarnEvery($"Release item meshes failed: {e.Message}"); }
            return true;
        }

        internal static void SetIcon(UnityEngine.UI.Image? icon)
        {
            if (icon != null && icon.enabled) icon.enabled = false;
        }

        /// <summary>Empties the TAB slot. It copies the game's DestroyItemInSlot, which indexes the icon list with 50 and throws.</summary>
        private static void ClearUtilitySlot(PlayerControllerB holder, GrabbableObject item)
        {
            float weight = item.itemProperties != null ? item.itemProperties.weight : 1f;
            holder.carryWeight = HeldSlots.WeightAfter(holder.carryWeight, weight);
            bool owner = holder.IsOwner;
            var hud = HUDManager.Instance;
            if (holder.isHoldingObject && holder.currentItemSlot == HeldSlots.UtilitySlot)
            {
                holder.isHoldingObject = false;
                holder.twoHanded = false;
                if (owner)
                {
                    try
                    {
                        holder.playerBodyAnimator.SetBool("cancelHolding", true);
                        holder.playerBodyAnimator.SetTrigger("Throw");
                        if (hud != null)
                        {
                            hud.holdingTwoHandedItem.enabled = false;
                            hud.ClearControlTips();
                        }
                    }
                    catch (System.Exception e) { ModLog.WarnEvery($"TAB slot hand reset failed: {e.Message}"); }
                    holder.activatingItem = false;
                }
            }
            if (owner && hud != null) SetIcon(hud.itemOnlySlotIcon);
            if (holder.currentlyHeldObjectServer == item)
            {
                if (owner)
                {
                    try
                    {
                        GhostSlots.SetGrabAnimation(holder, item);
                        item.DiscardItemOnClient();
                    }
                    catch (System.Exception e) { ModLog.WarnEvery($"TAB slot discard failed: {e.Message}"); }
                }
                holder.currentlyHeldObjectServer = null;
            }
            if (holder.currentlyHeldObject == item) holder.currentlyHeldObject = null;
            holder.ItemOnlySlot = null;
            if (holder.IsServer && item.NetworkObject != null && item.NetworkObject.IsSpawned) item.NetworkObject.Despawn();
        }

        /// <summary>Lucky feeds bypass fullness but still respect item restrictions.</summary>
        public static FeedVerdict CheckFeed(GrabbableObject? item, bool slimeFull, SlimeType kind = SlimeType.None, bool allowStoreTool = false, bool lucky = false)
        {
            if (item == null)
                return slimeFull ? FeedVerdict.AlreadyGrown : FeedVerdict.NothingHeld;
            var props = item.itemProperties;
            return FeedRules.Check(
                slimeFull,
                item is SlimeEggItem,
                item is RagdollGrabbableObject,
                props != null ? props.itemName : null,
                Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.AllowSlimedBeehive),
                IsNeverEat(item, kind),
                !allowStoreTool && props != null && FeedRules.IsStoreTool(props.isScrap, item is KeyItem),
                lucky);
        }

        /// <summary>Growth value of a held item before the food bonus. 0 when it has no scrap value.</summary>
        public static int FeedValue(GrabbableObject? item)
        {
            if (item == null) return 0;
            var props = item.itemProperties;
            return FeedRules.FeedValue(props != null && props.isScrap, item.scrapValue, item.deactivated);
        }

        private static string? _neverRaw;
        private static string[] _neverList = new string[0];

        /// <summary>True when the item name or prefab name contains an entry of the Never eat box.</summary>
        public static bool IsNeverEat(GrabbableObject item, SlimeType kind = SlimeType.None)
        {
            if (GoodForBusinessAPI.IsNeverEatByApi(item)) return true;
            var props = item.itemProperties;
            if (props == null) return false;
            var raw = Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.NeverEatNames);
            if (raw != _neverRaw)
            {
                _neverRaw = raw;
                _neverList = FoodRules.ParseNames(raw);
            }
            var list = CasinoRules.NeverEatEntries(_neverList, kind == SlimeType.Casino, Configuration.SessionSettings.Get(GoodForBusinessPlugin.ModConfig.CasinoEatsKeys));
            return FoodRules.NameMatches(list, props.itemName, props.spawnPrefab != null ? props.spawnPrefab.name : null);
        }

        /// <summary>True when a Casino Slime of this kind and stage gets a random amount for this item ("loves a loser").</summary>
        public static bool IsLucky(GrabbableObject? item, SlimeType kind, bool grown)
        {
            if (item == null || kind != SlimeType.Casino) return false;
            var props = item.itemProperties;
            return CasinoRules.IsLucky(kind, grown, props != null && props.isScrap, item.deactivated ? 0 : item.scrapValue, item is KeyItem);
        }

        /// <summary>True when the held item makes a slime excited: scrap with value, not an egg or a body.</summary>
        public static bool ExcitesSlime(GrabbableObject? item)
        {
            if (item == null) return false;
            var props = item.itemProperties;
            return SlimeEmotions.ExcitedBy(
                props != null && props.isScrap,
                item.scrapValue,
                item is SlimeEggItem,
                item is RagdollGrabbableObject);
        }
    }
}
