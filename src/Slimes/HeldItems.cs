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
        {
            if (holder == null || holder.ItemSlots == null) return false;
            for (int i = 0; i < holder.ItemSlots.Length; i++)
            {
                if (holder.ItemSlots[i] == item)
                {
                    holder.DestroyItemInSlot(i);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Applies the feed rules to a game item. A null item means nothing held. "Full" means the slime takes no food.</summary>
        public static FeedVerdict CheckFeed(GrabbableObject? item, bool slimeFull, SlimeType kind = SlimeType.None, bool allowStoreTool = false)
        {
            if (item == null)
                return slimeFull ? FeedVerdict.AlreadyGrown : FeedVerdict.NothingHeld;
            var props = item.itemProperties;
            return FeedRules.Check(
                slimeFull,
                item is SlimeEggItem,
                item is RagdollGrabbableObject,
                props != null ? props.itemName : null,
                GoodForBusinessPlugin.ModConfig.AllowSlimedBeehive.Value,
                IsNeverEat(item, kind),
                !allowStoreTool && props != null && FeedRules.IsStoreTool(props.isScrap, item is KeyItem));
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
            var raw = GoodForBusinessPlugin.ModConfig.NeverEatNames.Value;
            if (raw != _neverRaw)
            {
                _neverRaw = raw;
                _neverList = FoodRules.ParseNames(raw);
            }
            var list = CasinoRules.NeverEatEntries(_neverList, kind == SlimeType.Casino, GoodForBusinessPlugin.ModConfig.CasinoEatsKeys.Value);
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
