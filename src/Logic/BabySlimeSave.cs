using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Packs the state of a baby slime into the one int the game saves with an item.
    /// Bits 0-3 hold the kind. Bit 4 holds grown. Bits 5 and up hold the total fed.
    /// </summary>
    public static class BabySlimeSave
    {
        private const int KindMask = 0xF;
        private const int GrownBit = 1 << 4;
        private const int FedShift = 5;
        public const int MaxFed = int.MaxValue >> FedShift;

        public static int Pack(SlimeType kind, int fed, bool grown)
        {
            if (fed < 0) fed = 0;
            if (fed > MaxFed) fed = MaxFed;
            return ((int)kind & KindMask) | (grown ? GrownBit : 0) | (fed << FedShift);
        }

        /// <summary>
        /// Reads a saved value. A bad value gives false and the Equipment kind, so the slime still builds.
        /// </summary>
        public static bool TryUnpack(int data, out SlimeType kind, out int fed, out bool grown)
        {
            kind = EggKinds.FromSave(data & KindMask);
            grown = (data & GrownBit) != 0;
            fed = data < 0 ? 0 : data >> FedShift;
            if (data >= 0 && kind != SlimeType.None) return true;
            if (kind == SlimeType.None) kind = SlimeType.Equipment;
            if (data < 0) { grown = false; fed = 0; }
            return false;
        }
    }
}
