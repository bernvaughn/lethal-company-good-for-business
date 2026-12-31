using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// An indoor last resort that puts the slime back where the same refusal will happen again is no last resort.
    /// After <see cref="Max"/> for one goal in one landing, the slime drops that goal.
    /// </summary>
    public sealed class LastResortRepeat
    {
        public const int Max = 2;

        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
        private int _landing = int.MinValue;

        public bool Allowed(string goalKey, int landingId)
        {
            Sync(landingId);
            return !_counts.TryGetValue(goalKey, out int n) || n < Max;
        }

        public void Note(string goalKey, int landingId)
        {
            Sync(landingId);
            _counts.TryGetValue(goalKey, out int n);
            _counts[goalKey] = n + 1;
        }

        public void Forget(string goalKey) => _counts.Remove(goalKey);

        public void Clear() => _counts.Clear();

        private void Sync(int landingId)
        {
            if (landingId == _landing) return;
            _landing = landingId;
            _counts.Clear();
        }

        /// <summary>The goal key: the goal's name and its place rounded to 4 m.</summary>
        public static string Key(string goalName, float x, float y, float z) =>
            $"{goalName}@{System.Math.Round(x / 4f)},{System.Math.Round(y / 4f)},{System.Math.Round(z / 4f)}";

        public static string DropLine(string kind, string goalName, string next) =>
            $"Slime indoor last resort dropped ({kind}): {Max} last resorts for {goalName} already; {next}.";
    }
}
