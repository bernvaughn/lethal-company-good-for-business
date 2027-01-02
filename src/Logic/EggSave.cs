namespace GoodForBusiness.Logic
{
    /// <summary>
    /// The egg's save int. Bits 0-7 hold the kind id or a removed kind id. Bits 8-15 hold days + 1,
    /// so 0 means no timer (a save from before the timer existed).
    /// </summary>
    public static class EggSave
    {
        public static int Pack(int kindId, int days)
        {
            int d = days < 0 ? 0 : (days > EggTimer.DaysMax ? EggTimer.DaysMax : days) + 1;
            return (kindId & 0xFF) | (d << 8);
        }

        /// <summary><paramref name="days"/> is -1 when the save has no timer.</summary>
        public static void Unpack(int data, out int kindId, out int days)
        {
            kindId = data & 0xFF;
            int d = (data >> 8) & 0xFF;
            days = d - 1;
        }
    }
}
