using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The inside of a casino: a box turned about the vertical axis, with a height band. Pure.</summary>
    public readonly struct CasinoInterior
    {
        public readonly float CenterX, CenterZ, HalfX, HalfZ, MinY, MaxY, YawDegrees;

        public CasinoInterior(float centerX, float centerZ, float halfX, float halfZ, float yawDegrees, float minY, float maxY)
        {
            CenterX = centerX; CenterZ = centerZ; HalfX = Math.Abs(halfX); HalfZ = Math.Abs(halfZ);
            YawDegrees = yawDegrees; MinY = minY; MaxY = maxY;
        }

        /// <summary>True when the point is inside the box. The margin grows the box on every side (use a negative one to shrink).</summary>
        public bool Contains(float x, float y, float z, float margin = 0f)
        {
            if (!ContainsXZ(x, z, margin)) return false;
            return y >= MinY - margin && y <= MaxY + margin;
        }

        public bool ContainsXZ(float x, float z, float margin = 0f)
        {
            double r = YawDegrees * Math.PI / 180.0;
            double c = Math.Cos(r), s = Math.Sin(r);
            double dx = x - CenterX, dz = z - CenterZ;
            // Unity yaw turns +z toward +x. Undo it.
            double lx = dx * c - dz * s, lz = dx * s + dz * c;
            return Math.Abs(lx) <= HalfX + margin && Math.Abs(lz) <= HalfZ + margin;
        }

        /// <summary>The box that holds this one, axis aligned: minX, minZ, maxX, maxZ.</summary>
        public (float minX, float minZ, float maxX, float maxZ) Aabb()
        {
            double r = YawDegrees * Math.PI / 180.0;
            double c = Math.Abs(Math.Cos(r)), s = Math.Abs(Math.Sin(r));
            float ex = (float)(HalfX * c + HalfZ * s), ez = (float)(HalfX * s + HalfZ * c);
            return (CenterX - ex, CenterZ - ez, CenterX + ex, CenterZ + ez);
        }

        public string Describe()
        {
            var a = Aabb();
            return FormattableString.Invariant($"x {a.minX:0.0}..{a.maxX:0.0}, z {a.minZ:0.0}..{a.maxZ:0.0}, y {MinY:0.0}..{MaxY:0.0}");
        }
    }
}
