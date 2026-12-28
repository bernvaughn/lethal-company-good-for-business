using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>A leaf floating inside a Forager Slime. Positions are in body units, where the body radius is 1.</summary>
    public struct LeafSpec
    {
        public float X, Y, Z;
        public float TiltDegrees, TurnDegrees;
        public float Length, Width;
    }

    /// <summary>A berry floating inside a Forager Slime.</summary>
    public struct BerrySpec
    {
        public float X, Y, Z;
        public float Radius;
    }

    /// <summary>Where the leaves and berries sit. Pure data, so tests can check they stay inside the body.</summary>
    public static class ForagerMesh
    {
        public static IReadOnlyList<LeafSpec> Leaves { get; } = new[]
        {
            new LeafSpec { X = -0.2f, Y = 0.1f, Z = 0.15f, TiltDegrees = 30f, TurnDegrees = 20f, Length = 0.42f, Width = 0.22f },
            new LeafSpec { X = 0.22f, Y = -0.05f, Z = 0.1f, TiltDegrees = -40f, TurnDegrees = 120f, Length = 0.38f, Width = 0.2f },
            new LeafSpec { X = 0.0f, Y = 0.25f, Z = -0.2f, TiltDegrees = 10f, TurnDegrees = 250f, Length = 0.36f, Width = 0.2f },
            new LeafSpec { X = -0.1f, Y = -0.22f, Z = -0.12f, TiltDegrees = -20f, TurnDegrees = 200f, Length = 0.34f, Width = 0.18f },
        };

        public static IReadOnlyList<BerrySpec> Berries { get; } = new[]
        {
            new BerrySpec { X = 0.12f, Y = 0.12f, Z = 0.25f, Radius = 0.07f },
            new BerrySpec { X = -0.28f, Y = -0.08f, Z = -0.05f, Radius = 0.065f },
            new BerrySpec { X = 0.05f, Y = -0.25f, Z = 0.2f, Radius = 0.06f },
        };

        /// <summary>Furthest point of a leaf from the body centre.</summary>
        public static float Reach(LeafSpec l)
            => (float)System.Math.Sqrt(l.X * l.X + l.Y * l.Y + l.Z * l.Z) + l.Length * 0.5f;

        public static float Reach(BerrySpec b)
            => (float)System.Math.Sqrt(b.X * b.X + b.Y * b.Y + b.Z * b.Z) + b.Radius;
    }
}
