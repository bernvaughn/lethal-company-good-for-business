using System;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Which nappers the shared ticker checks this frame. Each napper has a phase from its id inside the check period,
    /// so a herd of nappers is spread over the period and the checks per frame stay near n / (period * fps).
    /// </summary>
    public static class NapWheel
    {
        /// <summary>True when this napper is checked in the frame that spans [prev, now). One check per period.</summary>
        public static bool Due(ulong id, float prev, float now, float period)
        {
            if (period <= 0f) return true;
            float phase = Phase(id) * period;
            double a = Math.Floor((prev - phase) / period);
            double b = Math.Floor((now - phase) / period);
            return b > a;
        }

        public static float Phase(ulong id)
        {
            ulong h = id * 0x9E3779B97F4A7C15UL;
            h ^= h >> 29;
            return (h & 0xFFFF) / 65536f;
        }
    }
}
