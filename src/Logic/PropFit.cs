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
