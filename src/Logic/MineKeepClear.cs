using System;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>One leg of a Porter run, as the delivered-landmine rule sees it.</summary>
    public enum MineLeg { Fetch, Carry, Home, TrapWait, TrapEat }

    /// <summary>What a Porter does on a leg that meets a live delivered landmine.</summary>
    public enum MineStep { Go, WalkOut, Wait, Around }

    /// <summary>
    /// A live delivered landmine and its keep-clear disk: blast range plus body radius plus a margin. Every Porter leg stays outside
    /// it, except the last walk-in of the too-big Porter that eats this very mine once it has settled. No game types.
    /// </summary>
    public readonly struct MineDisk
    {
        private readonly float _x, _z, _range;

        public MineDisk(float x, float z, float bodyRadius)
        {
            _x = x;
            _z = z;
            _range = MineKeepClear.BlastMeters + bodyRadius + MineKeepClear.MarginMeters;
        }

        public float Range => _range;
        public float X => _x;
        public float Z => _z;

        public bool Inside(float x, float z) => Dist(x, z) <= _range;

        /// <summary>The target lies in the disk, or the straight leg from the slime to it crosses the disk.</summary>
        public bool Blocks(float fromX, float fromZ, float toX, float toZ)
        {
            if (Inside(toX, toZ)) return true;
            float dx = toX - fromX, dz = toZ - fromZ;
            float len2 = dx * dx + dz * dz;
            if (len2 < 1e-6f) return Inside(fromX, fromZ);
            float t = ((_x - fromX) * dx + (_z - fromZ) * dz) / len2;
            t = Math.Max(0f, Math.Min(1f, t));
            return Dist(fromX + dx * t, fromZ + dz * t) <= _range;
        }

        private float Dist(float x, float z)
        {
            float a = x - _x, b = z - _z;
            return (float)Math.Sqrt(a * a + b * b);
        }
    }

    public static class MineKeepClear
    {
        /// <summary>
        /// Vanilla landmine blast range. This is the value from public decompiles of Landmine.Detonate: GameLibs is a reference
        /// assembly, so the body cannot be read here. The explosion log (ExplosionScope.LastRange) shows the real value.
        /// </summary>
        public const float BlastMeters = 6f;
        public const float MarginMeters = 1f;

        public const string Reason = "a live delivered landmine, waits until it is eaten";

        /// <summary>
        /// The verdict for one leg. <paramref name="eater"/>: this Porter hunts this very mine. <paramref name="settled"/>: the mine lies still.
        /// <paramref name="targetInside"/>: the leg's target lies in the disk. <paramref name="legCrosses"/>: the straight leg crosses it.
        /// </summary>
        public static MineStep Step(MineLeg leg, bool eater, bool settled, bool slimeInside, bool targetInside, bool legCrosses)
        {
            if (leg == MineLeg.TrapEat && eater && settled) return MineStep.Go;
            if (slimeInside) return MineStep.WalkOut;
            switch (leg)
            {
                case MineLeg.Fetch:
                    if (targetInside) return MineStep.Wait;
                    return legCrosses ? MineStep.Around : MineStep.Go;
                case MineLeg.Carry:
                case MineLeg.Home:
                    return legCrosses || targetInside ? MineStep.Around : MineStep.Go;
                case MineLeg.TrapWait:
                    return MineStep.Wait;
                default: // TrapEat that is not the eater or not settled
                    return MineStep.Wait;
            }
        }

        /// <summary>The point on the slime's side of the mine, just outside the disk.</summary>
        public static (float x, float z) WaitSpot(float mineX, float mineZ, float slimeX, float slimeZ, float range)
        {
            float dx = slimeX - mineX, dz = slimeZ - mineZ;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len < 0.01f) { dx = 1f; dz = 0f; len = 1f; }
            float r = range + 1f;
            return (mineX + dx / len * r, mineZ + dz / len * r);
        }

        /// <summary>The longest hop toward the mine that still ends at or before eat reach, so a hop cannot land on the trigger.</summary>
        public static float LastStep(float meters, float eatReach) => Math.Max(0f, meters - eatReach);

        private static string M(float m) => m.ToString("0.0", CultureInfo.InvariantCulture);

        public static string KeepOutLine() => "keeps out of a live delivered landmine's blast range.";

        public static string WaitLine(float meters) => "waits outside the landmine's blast range while it deploys, " + M(meters) + " m away.";

        public static string SpentLine(string name) => "the landmine (" + name + ") already went off: not eaten, leaves the spent mine.";

        public const string SpentReason = "already went off";
    }
}
