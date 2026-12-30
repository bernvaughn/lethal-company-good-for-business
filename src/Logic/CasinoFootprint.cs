namespace GoodForBusiness.Logic
{
    /// <summary>The box of the casino building. Pure: no Unity types.</summary>
    public readonly struct CasinoFootprint
    {
        public readonly float MinX, MaxX, MinY, MaxY, MinZ, MaxZ;

        public CasinoFootprint(float minX, float maxX, float minY, float maxY, float minZ, float maxZ)
        {
            MinX = minX; MaxX = maxX; MinY = minY; MaxY = maxY; MinZ = minZ; MaxZ = maxZ;
        }

        /// <summary>True when the point lies in the box grown by the margin on x and z. Height has 3 m below and 2 m above.</summary>
        public bool Holds(float x, float y, float z, float margin)
            => x >= MinX - margin && x <= MaxX + margin
               && z >= MinZ - margin && z <= MaxZ + margin
               && y >= MinY - 3f && y <= MaxY + 2f;
    }
}
