namespace GoodForBusiness.Logic
{
    /// <summary>Where the hull box in use came from.</summary>
    public enum HullSource { Measured, LastGood, Default }

    /// <summary>
    /// Accepts or rejects a measured ship hull box. A box built from runtime children (slimes on far orbits, bought furniture)
    /// can be hundreds of metres long. Such a box is rejected: the last good box is used, else the built-in default.
    /// </summary>
    public static class HullBoxRules
    {
        /// <summary>The longest side a believable ship outline has, in metres.</summary>
        public const float MaxSide = 60f;
        /// <summary>The built-in default outline (size of the ship at landing 1 of the play test).</summary>
        public const float DefaultSizeX = 23.4f, DefaultSizeZ = 21.7f;

        public static bool IsSane((float x, float z) min, (float x, float z) max)
        {
            float sx = max.x - min.x, sz = max.z - min.z;
            return !float.IsNaN(sx) && !float.IsNaN(sz) && sx > 0.5f && sz > 0.5f && sx <= MaxSide && sz <= MaxSide;
        }

        /// <summary>The default box around a ship-local centre.</summary>
        public static ((float x, float z) min, (float x, float z) max) DefaultAround((float x, float z) centre) =>
            ((centre.x - DefaultSizeX * 0.5f, centre.z - DefaultSizeZ * 0.5f), (centre.x + DefaultSizeX * 0.5f, centre.z + DefaultSizeZ * 0.5f));

        /// <summary>Picks the box to use. <paramref name="hasMeasured"/> false means nothing could be measured.</summary>
        public static HullSource Choose(bool hasMeasured, (float x, float z) measuredMin, (float x, float z) measuredMax,
            bool hasLast, (float x, float z) lastMin, (float x, float z) lastMax,
            (float x, float z) defaultMin, (float x, float z) defaultMax,
            out (float x, float z) min, out (float x, float z) max)
        {
            if (hasMeasured && IsSane(measuredMin, measuredMax)) { min = measuredMin; max = measuredMax; return HullSource.Measured; }
            if (hasLast && IsSane(lastMin, lastMax)) { min = lastMin; max = lastMax; return HullSource.LastGood; }
            min = defaultMin; max = defaultMax;
            return HullSource.Default;
        }
    }
}
