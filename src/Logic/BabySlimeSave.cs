using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Packs the state of a baby slime into the one int the game saves with an item.
    /// The bit layout is a promise to other mods (the API state is this int): only add bits, never move them.
    /// Bits 0-3 hold the kind. Bit 4 holds grown. Bits 5-23 hold the total fed. Bits 24-30 hold the size code (0 = none, reads as factor 1).
    /// </summary>
    public static class BabySlimeSave
    {
        private const int KindMask = 0xF;
        private const int GrownBit = 1 << 4;
        private const int FedShift = 5;
        private const int FedBits = 19;
        private const int SizeShift = 24;
        public const int MaxFed = (1 << FedBits) - 1;

        public static int Pack(SlimeType kind, int fed, bool grown) => Pack(kind, fed, grown, 1f);

        public static int Pack(SlimeType kind, int fed, bool grown, float sizeFactor)
        {
            if (fed < 0) fed = 0;
            if (fed > MaxFed) fed = MaxFed;
            return ((int)kind & KindMask) | (grown ? GrownBit : 0) | (fed << FedShift) | (SlimeSize.Encode(sizeFactor) << SizeShift);
        }

        /// <summary>True when the saved kind bits hold a removed kind (the data is not negative).</summary>
        public static bool IsRemovedKind(int data) => data >= 0 && RemovedKinds.IsRemoved(data & KindMask);

        /// <summary>
        /// Reads a saved value. A bad value gives false and the Equipment kind, so the slime still builds.
        /// </summary>
        public static bool TryUnpack(int data, out SlimeType kind, out int fed, out bool grown)
            => TryUnpack(data, out kind, out fed, out grown, out _);

        public static bool TryUnpack(int data, out SlimeType kind, out int fed, out bool grown, out float sizeFactor)
        {
            sizeFactor = data < 0 ? 1f : SlimeSize.Decode((data >> SizeShift) & 0x7F);
            kind = EggKinds.FromSave(data & KindMask);
            grown = (data & GrownBit) != 0;
            fed = data < 0 ? 0 : (data >> FedShift) & MaxFed;
            if (data >= 0 && kind != SlimeType.None) return true;
            if (kind == SlimeType.None || data < 0) kind = SlimeType.Equipment; // a negative value is bad data, whatever its kind bits say
            if (data < 0) { grown = false; fed = 0; }
            return false;
        }

        /// <summary>
        /// Reads an API state. Never throws and always gives a kind that exists. A retired kind (6, 7, 8),
        /// an unknown kind or a negative value gives a plain Equipment baby: fed 0, not grown, size 1.
        /// </summary>
        public static void ReadState(int data, out SlimeType kind, out int fed, out bool grown, out float sizeFactor)
        {
            kind = SlimeType.Equipment; fed = 0; grown = false; sizeFactor = 1f;
            if (data < 0 || IsRemovedKind(data)) return;
            if (!TryUnpack(data, out var k, out var f, out var g, out var s)) return;
            kind = k; fed = f; grown = g; sizeFactor = s;
        }
    }
}
