using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// One possible place for the ship exit, with what the probes found. Ship-local. No Unity types.
    /// </summary>
    public sealed class ExitCandidate
    {
        public string Source = "";
        /// <summary>Middle of the opening on the floor line.</summary>
        public P3 Threshold;
        public float NormalX, NormalZ;
        /// <summary>The threshold lies inside solid hull.</summary>
        public bool InWall;
        /// <summary>Null when a line from inside to outside passes; else the name of what blocks it.</summary>
        public string? Blocker;
        /// <summary>Metres from the threshold to the jamb on each side. Null when no jamb was hit.</summary>
        public float? JambLeft, JambRight;
        public float Floor, Top;
        /// <summary>The normal before it was snapped to a hull axis. Null when the normal is already an axis.</summary>
        public float? RawNormalX, RawNormalZ;
        /// <summary>What the jamb rays hit, for the log.</summary>
        public string? Detail;
        /// <summary>Flat distance from the door object, for tie breaks.</summary>
        public float DoorDistance;
        /// <summary>The rule this candidate broke. Set by <see cref="ExitPick.Check"/>.</summary>
        public string? Broke;
        /// <summary>How many rules it passed, from 0 to <see cref="ExitPick.RuleCount"/>.</summary>
        public int Passed;

        public float Width => (JambLeft ?? 0f) + (JambRight ?? 0f);
        public bool Ok => Broke == null;
    }

    /// <summary>
    /// The rules that decide which candidate is the real ship exit, and the choice among those that pass.
    /// </summary>
    public static class ExitPick
    {
        public const int RuleCount = 5;
        public const float MaxNormalDegrees = 15f;
        public const float MaxJambReach = 2f;
        public const float AgreeRadius = 1.5f;

        /// <summary>Angle in degrees between the flat normal and the nearest ship-local axis.</summary>
        public static float AxisAngle(float nx, float nz)
        {
            float l = (float)Math.Sqrt(nx * nx + nz * nz);
            if (l < 1e-4f) return 90f;
            float c = Math.Max(Math.Abs(nx), Math.Abs(nz)) / l;
            return (float)(Math.Acos(Math.Min(1f, c)) * 180.0 / Math.PI);
        }

        /// <summary>Runs the rules in order. Sets Broke and Passed, and returns Broke (null when the candidate is good).</summary>
        public static string? Check(ExitCandidate c)
        {
            c.Broke = null;
            c.Passed = RuleCount;
            if (c.InWall) return Fail(c, 0, "inside a wall");
            if (c.Blocker != null) return Fail(c, 1, $"no opening ({c.Blocker})");
            if (c.JambLeft == null || c.JambLeft > MaxJambReach) return Fail(c, 2, "no jamb on the left");
            if (c.JambRight == null || c.JambRight > MaxJambReach) return Fail(c, 2, "no jamb on the right");
            float w = c.Width;
            if (w < ExitRules.MinWidth || w > ExitRules.MaxWidth) return Fail(c, 3, FormattableString.Invariant($"width {w:0.00} m not in {ExitRules.MinWidth:0.0}..{ExitRules.MaxWidth:0.0} m"));
            float a = AxisAngle(c.RawNormalX ?? c.NormalX, c.RawNormalZ ?? c.NormalZ);
            if (a > MaxNormalDegrees) return Fail(c, 4, $"normal {a:0} deg from a hull axis (max {MaxNormalDegrees:0})");
            return null;
        }

        private static string Fail(ExitCandidate c, int passed, string why)
        {
            c.Broke = why;
            c.Passed = passed;
            return why;
        }

        /// <summary>
        /// The index of the chosen candidate, or -1 when the list is empty or none passes (with a warning for the latter). Checks every candidate first.
        /// Among those that pass: the "outside door point" one first, then the one most others agree with (threshold within <see cref="AgreeRadius"/>),
        /// then the nearest the door point, then the first in the list.
        /// </summary>
        public static int Choose(IList<ExitCandidate> list, out string? warning)
        {
            warning = null;
            if (list.Count == 0) return -1;
            foreach (var c in list) Check(c);
            int best = -1, bestScore = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                if (!c.Ok) continue;
                if (c.Source == "outside door point") return i;
                int score = 0;
                for (int j = 0; j < list.Count; j++)
                    if (j != i && list[j].Ok && Flat(c, list[j]) <= AgreeRadius) score++;
                if (best < 0 || score > bestScore || (score == bestScore && c.DoorDistance < list[best].DoorDistance - 1e-4f))
                {
                    best = i;
                    bestScore = score;
                }
            }
            if (best < 0) warning = "no ship exit candidate passed the rules; using the outside door point";
            return best;
        }

        private static float Flat(ExitCandidate a, ExitCandidate b)
        {
            float dx = a.Threshold.X - b.Threshold.X, dz = a.Threshold.Z - b.Threshold.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
