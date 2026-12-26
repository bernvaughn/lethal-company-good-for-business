namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure rules that fit a cloned grab prop to its visible body. The donor root has a small scale.
    /// A box set on the root shrinks by that scale, so the rules turn a world size into a local one.
    /// </summary>
    public static class PropFit
    {
        /// <summary>The smallest world size of a grab box on any axis, in metres. A thin puddle stays easy to aim at.</summary>
        public const float MinAxis = 0.1f;

        /// <summary>A root scale under this is treated as 1, as the item views do.</summary>
        public const float MinScale = 0.001f;

        /// <summary>The world size of the grab box (clamped) and the local size and centre to give the box collider.</summary>
        public static void LocalBox(
            float sx, float sy, float sz, float cx, float cy, float cz,
            float rx, float ry, float rz,
            out float lsx, out float lsy, out float lsz, out float lcx, out float lcy, out float lcz)
        {
            // Raise a thin axis to the minimum. Keep the bottom of the box where it was.
            float bottomY = cy - sy * 0.5f;
            sx = Clamp(sx);
            sy = Clamp(sy);
            sz = Clamp(sz);
            cy = bottomY + sy * 0.5f;
            lsx = sx / Safe(rx);
            lsy = sy / Safe(ry);
            lsz = sz / Safe(rz);
            lcx = cx / Safe(rx);
            lcy = cy / Safe(ry);
            lcz = cz / Safe(rz);
        }

        /// <summary>The factor to apply to a world length on one axis, so that it holds in the root's local space.</summary>
        public static float InverseScale(float rootScale) => 1f / Safe(rootScale);

        /// <summary>
        /// The world up of the body's local Y after vanilla's rest rotation Euler(restX, yaw + floorYOffset + 90, restZ).
        /// With a rest of (0, 0) it is (0, 1, 0) for every yaw.
        /// </summary>
        public static void RestUp(float restX, float restZ, float yawDegrees, out float x, out float y, out float z)
        {
            const float Rad = 0.017453292f;
            // Unity applies Z, then X, then Y. The local up (0,1,0) goes through the same steps.
            float a = restZ * Rad;
            float ux = -(float)System.Math.Sin(a);
            float uy = (float)System.Math.Cos(a);
            float uz = 0f;
            float b = restX * Rad;
            float y2 = uy * (float)System.Math.Cos(b) - uz * (float)System.Math.Sin(b);
            float z2 = uy * (float)System.Math.Sin(b) + uz * (float)System.Math.Cos(b);
            float c = (yawDegrees + 90f) * Rad;
            x = ux * (float)System.Math.Cos(c) + z2 * (float)System.Math.Sin(c);
            y = y2;
            z = -ux * (float)System.Math.Sin(c) + z2 * (float)System.Math.Cos(c);
        }

        private static float Clamp(float v) => v < MinAxis ? MinAxis : v;
        private static float Safe(float scale) => scale > MinScale ? scale : 1f;
    }

    /// <summary>The Dead Slime puddle in world metres. The body view and the grab box both read these.</summary>
    public static class DeadSlimeBox
    {
        public const float Diameter = 0.22f;       // the live slime ball
        public const float FloorY = -0.35f;        // in unit-sphere space, where the bottom is cut flat
        public const float WidthFactor = 1.3f;
        public const float HeightFactor = 0.4f;

        public const float Width = Diameter * WidthFactor;
        public const float Height = (1f - FloorY) * Diameter * HeightFactor;
    }
}
