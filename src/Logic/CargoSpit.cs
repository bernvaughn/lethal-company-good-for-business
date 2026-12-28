using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>What a too-big slime does with one carried thing at the ship doorway.</summary>
    public enum CargoSpitStep { Spit, Deck, Place }

    /// <summary>
    /// Pure rules for a slime that is too big for the ship door. It cannot walk in, so it spits its cargo through the doorway,
    /// one thing at a time, or leaves it on the deck when there is no clear line.
    /// </summary>
    public static class CargoSpit
    {
        /// <summary>Seconds between two things leaving the slime.</summary>
        public const float GapSeconds = 0.4f;

        /// <summary>The one switch. Only the growth stage decides. A hurt giant that shrank small enough to fit still spits.</summary>
        public static bool UseSpit(bool tooBigByStage) => tooBigByStage;

        /// <summary>Spit when the door is open, the line is clear and a landing spot exists. Otherwise leave it on the deck, with the reason.</summary>
        public static CargoSpitStep Decide(bool doorOpen, bool lineClear, bool spotFound, out string reason)
        {
            reason = "";
            if (!doorOpen) { reason = "door shut"; return CargoSpitStep.Deck; }
            if (!lineClear) { reason = "doorway blocked"; return CargoSpitStep.Deck; }
            if (!spotFound) { reason = "no floor inside"; return CargoSpitStep.Deck; }
            return CargoSpitStep.Spit;
        }

        /// <summary>Forced spit: the item always ends on the ship floor. A clear line goes through the doorway, else it arcs over the hull.</summary>
        public static CargoSpitStep DecideForced(bool doorOpen, bool lineClear, bool spotFound, out string how)
        {
            how = "over the hull";
            if (doorOpen && lineClear && spotFound) { how = "through the doorway"; return CargoSpitStep.Spit; }
            return CargoSpitStep.Place;
        }

        public static string LandLine(string kind, string item, float x, float y, float z, string how) =>
            kind + " Slime: spat " + item + " " + how + " to ship-local (" + F(x) + ", " + F(y) + ", " + F(z) + ")";

        /// <summary>How far from the doorway a too-big slime may spit, in metres, plus its body radius.</summary>
        public const float SpitRangeMeters = 12f;

        public static float Range(float bodyRadius) => SpitRangeMeters + bodyRadius;

        /// <summary>True when the slime is near enough to the door threshold to spit from where it stands.</summary>
        public static bool InRange(float flatToThreshold, float bodyRadius) => flatToThreshold <= Range(bodyRadius);

        public static string RangeLine(float dist, float range) => "spits from " + F1(dist) + " m (range " + F1(range) + " m)";

        /// <summary>True when the next thing may leave now.</summary>
        public static bool GapElapsed(float now, float lastSpit) => now - lastSpit >= GapSeconds;

        /// <summary>
        /// Landing spots inside the ship, as (metres inside the threshold, metres to the side). They start 1.2 m inside, so they are
        /// clear of the doorway lane, and the nearest come first.
        /// </summary>
        public static IReadOnlyList<(float along, float lateral)> Candidates(float halfWidth)
        {
            float span = Math.Max(0.5f, halfWidth) + 1f;
            var list = new List<(float along, float lateral)>();
            foreach (float along in new[] { 1.2f, 1.8f, 2.4f, 3.0f, 3.5f })
                for (float lat = -span; lat <= span + 1e-3f; lat += 0.8f)
                    list.Add((along, (float)Math.Round(lat, 3)));
            list.Sort((a, b) => (a.along * a.along + a.lateral * a.lateral).CompareTo(b.along * b.along + b.lateral * b.lateral));
            return list;
        }

        public static string SpatLine(string kind, string item, int n, int m) => kind + " Slime: spat " + item + " into the ship (" + n + " of " + m + ")";

        public static string DeckLine(string kind, string item, string reason) => kind + " Slime: left " + item + " on the deck (" + reason + ")";

        public static string PutLine(string kind, string item, float x, float y, float z, string why) =>
            kind + " Slime: put " + item + " on the ship at ship-local (" + F(x) + ", " + F(y) + ", " + F(z) + ") (" + why + ")";

        private static string F1(float v) => v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        private static string F(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }
}
