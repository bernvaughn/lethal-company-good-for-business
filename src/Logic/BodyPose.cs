using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The effect that poses the body of a slime this frame.</summary>
    public enum BodyEffect { None, DoorShot, DoorSqueeze, Dance, EatSquash, Hop, Bob, Held, Bounce }

    /// <summary>
    /// Multipliers for the body child. X, Y, Z multiply the built body scale. Lift multiplies the built body height offset.
    /// PosXZ multiplies the sideways offset. A neutral pose is all ones. No Unity types.
    /// </summary>
    public readonly struct BodyPoseResult
    {
        public readonly float X, Y, Z, Lift, PosXZ;
        public BodyPoseResult(float x, float y, float z, float lift, float posXZ = 1f) { X = x; Y = y; Z = z; Lift = lift; PosXZ = posXZ; }
        public static BodyPoseResult Neutral => new BodyPoseResult(1f, 1f, 1f, 1f);
        public bool IsNeutral => X == 1f && Y == 1f && Z == 1f && Lift == 1f && PosXZ == 1f;
    }

    /// <summary>
    /// The one place that turns an active effect into body multipliers. Effects only ever touch the body child, never the pivot,
    /// and each frame starts from the built body scale. So an effect that ends or is cut short leaves nothing behind.
    /// </summary>
    public static class BodyPose
    {
        /// <param name="effect">The active effect. None and Held give a neutral pose.</param>
        /// <param name="squish">The SlimeSquish setting. With false every effect is neutral.</param>
        /// <param name="stretch">The stretch factor of a dance, eat squash, hop or bob.</param>
        /// <param name="door">The (lateral, height, depth) look of a door shot or squeeze.</param>
        public static BodyPoseResult Resolve(BodyEffect effect, bool squish, float stretch, (float lateral, float height, float depth) door)
        {
            if (!squish) return BodyPoseResult.Neutral;
            switch (effect)
            {
                case BodyEffect.DoorShot:
                case BodyEffect.DoorSqueeze:
                    return new BodyPoseResult(door.lateral, door.height, door.depth, door.height);
                case BodyEffect.Dance:
                case BodyEffect.EatSquash:
                case BodyEffect.Hop:
                case BodyEffect.Bounce:
                case BodyEffect.Bob:
                    var (xz, y) = SlimeSquash.Scale(stretch);
                    return new BodyPoseResult(xz, y, xz, SlimeSquash.BodyLift(1f, stretch));
                default:
                    return BodyPoseResult.Neutral;
            }
        }

        /// <summary>The door fade shrinks the posed body to a speck. A factor of 1 changes nothing.</summary>
        public static BodyPoseResult WithFade(BodyPoseResult p, float f)
            => new BodyPoseResult(p.X * f, p.Y * f, p.Z * f, p.Lift * f, p.PosXZ * f);

        /// <summary>The body scale for a pose.</summary>
        public static (float x, float y, float z) Scale((float x, float y, float z) built, BodyPoseResult p)
            => (built.x * p.X, built.y * p.Y, built.z * p.Z);

        /// <summary>The pivot scale: the draw scale, the item root fix, and the death factor only while dying. Effects never enter it.</summary>
        public static float PivotScale(float drawScale, float rootFix, bool dying, float deathFactor)
            => drawScale * rootFix * (dying ? deathFactor : 1f);
    }
}
