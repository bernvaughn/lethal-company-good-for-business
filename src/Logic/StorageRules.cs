using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    public enum StorageChoice { Storage, Floor }

    /// <summary>What the host knows when the Equipment Slime picks storage or floor.</summary>
    public readonly struct StorageInput
    {
        public bool ConfigOn { get; }
        public bool ModLoaded { get; }
        public bool UnitFound { get; }
        public bool Aboard { get; }
        public bool TooBig { get; }
        /// <summary>Why the storage refuses the item, or null when it does not.</summary>
        public string? RefuseWhy { get; }
        /// <summary>The slot the item would use. -1 means the storage is full.</summary>
        public int Slot { get; }
        public float ElapsedSeconds { get; }

        public StorageInput(bool configOn, bool modLoaded, bool unitFound, bool aboard, bool tooBig, string? refuseWhy, int slot, float elapsedSeconds)
        {
            ConfigOn = configOn;
            ModLoaded = modLoaded;
            UnitFound = unitFound;
            Aboard = aboard;
            TooBig = tooBig;
            RefuseWhy = refuseWhy;
            Slot = slot;
            ElapsedSeconds = elapsedSeconds;
        }
    }

    /// <summary>Pure rules for putting the daily item into Self Sorting Storage. No Unity types.</summary>
    public static class StorageRules
    {
        public const float ReachTimeoutSeconds = 20f;
        public const string Empty = "INVALID";

        /// <summary>Checks run in this order. The first failure gives the reason.</summary>
        public static StorageChoice Decide(StorageInput i, out string reason)
        {
            reason = "";
            if (!i.ConfigOn) { reason = "config off"; return StorageChoice.Floor; }
            if (!i.ModLoaded) { reason = "mod not installed"; return StorageChoice.Floor; }
            if (!i.UnitFound) { reason = "no storage unit on the ship"; return StorageChoice.Floor; }
            if (!i.Aboard) { reason = "slime not aboard"; return StorageChoice.Floor; }
            if (i.TooBig) { reason = "slime too big"; return StorageChoice.Floor; }
            if (i.RefuseWhy != null) { reason = "item refused: " + i.RefuseWhy; return StorageChoice.Floor; }
            if (i.Slot < 0) { reason = "storage full"; return StorageChoice.Floor; }
            if (i.ElapsedSeconds >= ReachTimeoutSeconds) { reason = "not reached within 20 s"; return StorageChoice.Floor; }
            return StorageChoice.Storage;
        }

        /// <summary>True when the floor choice is expected and needs no log line: the mod is missing and the config is default.</summary>
        public static bool IsSilent(StorageInput i) => i.ConfigOn && !i.ModLoaded;

        /// <summary>The slot that holds the same id (a stack), else the first free slot not ignored, else -1. Mirrors SmartMemory.StoreData.</summary>
        public static int PredictSlot(IReadOnlyList<string> slotIds, IReadOnlyCollection<int> ignore, string id)
        {
            int free = -1;
            for (int s = 0; s < slotIds.Count; s++)
            {
                if (slotIds[s] == Empty)
                {
                    if (free == -1 && !Contains(ignore, s)) free = s;
                }
                else if (slotIds[s] == id) return s;
            }
            return free;
        }

        private static bool Contains(IReadOnlyCollection<int> set, int v)
        {
            foreach (var x in set) if (x == v) return true;
            return false;
        }

        /// <summary>Why the storage refuses a store item, or null. Names match exactly, like the storage mod.</summary>
        public static string? RefuseReason(string itemName, bool isScrap, bool scrapAllowed, IReadOnlyCollection<string> blacklist)
        {
            foreach (var b in blacklist) if (b == itemName) return "blacklisted";
            if (itemName == "Belt bag") return "belt bag";
            if (isScrap && !scrapAllowed) return "scrap not allowed";
            return null;
        }
    }
}
