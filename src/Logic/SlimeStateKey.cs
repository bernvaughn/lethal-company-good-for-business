using System;
using System.Text;

namespace GoodForBusiness.Logic
{
    /// <summary>Job and condition bits of a slime. Part of the packed state key.</summary>
    [Flags]
    public enum SlimeJobBits
    {
        None = 0,
        Porter = 1 << 0,
        Scavenger = 1 << 1,
        Casino = 1 << 2,
        PlayerTrip = 1 << 3,
        JobFlee = 1 << 4,
        GrownHome = 1 << 5,
        Floating = 1 << 6,
        Captured = 1 << 7,
        Dead = 1 << 8,
        InFacility = 1 << 9,
        Launching = 1 << 10,
    }

    /// <summary>
    /// Packs the state of one slime into one int, so the host tick can compare it to the last value.
    /// Layout: bits 0-3 mode, bits 4-7 travel mode, bits 8-18 job bits.
    /// </summary>
    public static class SlimeStateKey
    {
        private const int JobShift = 8;

        public static int Pack(int mode, int travelMode, SlimeJobBits jobs)
            => (mode & 0xF) | ((travelMode & 0xF) << 4) | ((int)jobs << JobShift);

        public static int Mode(int key) => key & 0xF;
        public static int TravelMode(int key) => (key >> 4) & 0xF;
        public static SlimeJobBits Jobs(int key) => (SlimeJobBits)(key >> JobShift);

        /// <summary>The job bits that started and that ended between two keys.</summary>
        public static void JobEdges(int oldKey, int newKey, out SlimeJobBits started, out SlimeJobBits ended)
        {
            var o = Jobs(oldKey);
            var n = Jobs(newKey);
            started = n & ~o;
            ended = o & ~n;
        }

        public static string Describe(int key)
        {
            var sb = new StringBuilder(48);
            sb.Append("mode ").Append(Mode(key)).Append(" travel ").Append(TravelMode(key));
            var jobs = Jobs(key);
            if (jobs != SlimeJobBits.None) sb.Append(' ').Append(jobs.ToString().Replace(", ", "+"));
            return sb.ToString();
        }
    }
}
