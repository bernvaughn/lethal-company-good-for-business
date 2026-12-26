using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>One bone floating inside a Scavenger Slime. Positions are in body units, where the body radius is 1.</summary>
    public struct BoneSpec
    {
        public float X, Y, Z;
        /// <summary>Rotation about the Z axis in degrees, so the bone lies tilted.</summary>
        public float TiltDegrees;
        public float Length;
        public float Radius;
    }

    /// <summary>Where the bones sit and how big they are. Pure data, so tests can check the bones stay inside the body.</summary>
    public static class BoneMesh
    {
        public const float KnobScale = 1.9f;

        public static IReadOnlyList<BoneSpec> Bones { get; } = new[]
        {
            new BoneSpec { X = -0.15f, Y = 0.05f, Z = 0.1f, TiltDegrees = 35f, Length = 0.55f, Radius = 0.045f },
            new BoneSpec { X = 0.2f, Y = -0.12f, Z = -0.05f, TiltDegrees = -60f, Length = 0.4f, Radius = 0.04f },
        };

        /// <summary>Furthest point of a bone from the body centre, with its knobs.</summary>
        public static float Reach(BoneSpec b)
        {
            float centre = (float)System.Math.Sqrt(b.X * b.X + b.Y * b.Y + b.Z * b.Z);
            return centre + b.Length * 0.5f + b.Radius * KnobScale;
        }
    }
}
