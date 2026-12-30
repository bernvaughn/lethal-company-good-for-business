namespace GoodForBusiness.Logic
{
    public static class IndoorLastResort
    {
        public const int Attempts = 2;
        public const float GapSeconds = 30f;

        public static bool Due(int failures, float now, float lastAt) =>
            failures >= Attempts && now - lastAt >= GapSeconds;

        public static bool CanUseCorner(float meters, bool inside) =>
            inside && meters >= 3f && meters <= 15f;

        public static string Line(string kind, string target, string point, int failures) =>
            $"Slime indoor last resort ({kind}): teleport to {target} at {point}, {failures} failed tries. Next allowed in {GapSeconds} s.";
    }
}
