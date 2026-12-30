using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Pure rules for the Casino Slime's lucky feed that pays part of the roll in chips. The host rolls the value (see <see cref="CasinoRules"/>),
    /// then rolls a split: a whole number of chips from 0 to the value, each equally likely. The rest feeds the slime.
    /// </summary>
    public static class LuckyChips
    {
        public const float MergeSeconds = 10f;
        public const float MergeMeters = 3f;
        public const float SpotMaxMeters = 2f;
        public static readonly float[] Rings = { 1.0f, 1.5f, 2.0f };
        public const int Directions = 8;

        /// <summary>chips = floor(roll * (value + 1)), clamped to 0..value. A bad roll (NaN, below 0) gives 0. Chips + Kept = value.</summary>
        public static (int Chips, int Kept) Split(int value, double roll)
        {
            if (value <= 0) return (0, Math.Max(0, value));
            if (double.IsNaN(roll) || roll < 0d) return (0, value);
            double f = Math.Floor(roll * (value + 1));
            int chips = f >= value ? value : (int)f;
            return (chips, value - chips);
        }

        /// <summary>True only when the setting is on and the casino Chips item exists. Otherwise the whole value is kept.</summary>
        public static bool Pays(bool settingOn, bool chipItemFound, int value) => settingOn && chipItemFound && value > 0;

        /// <summary>Points around the player, all within 2 m. Each ring lists the slime's side first, so the arc is short.</summary>
        public static List<(float x, float z)> SpotCandidates((float x, float z) player, (float x, float z) slime, float startAngle = 0f)
        {
            double toSlime = Math.Atan2(slime.z - player.z, slime.x - player.x);
            if (double.IsNaN(toSlime) || (Math.Abs(slime.x - player.x) < 1e-4f && Math.Abs(slime.z - player.z) < 1e-4f)) toSlime = startAngle;
            var list = new List<(float x, float z)>();
            foreach (float r in Rings)
            {
                var dirs = new List<(double off, double ang)>();
                for (int k = 0; k < Directions; k++)
                {
                    double off = k * 2d * Math.PI / Directions;
                    double wrapped = off > Math.PI ? 2d * Math.PI - off : off; // angular distance from the slime direction
                    dirs.Add((wrapped, toSlime + off));
                }
                dirs.Sort((a, b) => a.off.CompareTo(b.off));
                foreach (var d in dirs)
                    list.Add((player.x + (float)Math.Cos(d.ang) * r, player.z + (float)Math.Sin(d.ang) * r));
            }
            return list;
        }

        public readonly struct RecentBag
        {
            public readonly ulong BagId, SlimeId;
            public readonly float SpawnTime, X, Z;
            public RecentBag(ulong bagId, ulong slimeId, float spawnTime, float x, float z) { BagId = bagId; SlimeId = slimeId; SpawnTime = spawnTime; X = x; Z = z; }
        }

        /// <summary>The newest bag of this slime spat under 10 s ago, still on the floor and within 3 m of the feeder. Returns its index, or -1.</summary>
        public static int PickMerge(IReadOnlyList<RecentBag> list, ulong slimeId, float now, (float x, float z) feeder, Func<ulong, bool> onFloor)
        {
            int best = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i];
                if (b.SlimeId != slimeId) continue;
                if (now - b.SpawnTime >= MergeSeconds) continue;
                float dx = b.X - feeder.x, dz = b.Z - feeder.z;
                if (Math.Sqrt(dx * dx + dz * dz) >= MergeMeters) continue;
                if (!onFloor(b.BagId)) continue;
                if (best < 0 || b.SpawnTime >= list[best].SpawnTime) best = i;
            }
            return best;
        }

        /// <summary>Drops bags older than the merge window.</summary>
        public static void Prune(List<RecentBag> list, float now) => list.RemoveAll(b => now - b.SpawnTime >= MergeSeconds);

        /// <summary>One debug line per lucky feed. Pass bagValue &lt; 0 with no merge and no position for "no chips".</summary>
        public static string LogLine(string item, int value, int chips, int kept, int bagValue, (float x, float y, float z)? pos, bool merged, int fedNow, int fedNeeded)
        {
            var c = CultureInfo.InvariantCulture;
            string bag = chips <= 0 ? "no chips"
                : merged ? string.Format(c, "added to bag (now {0})", bagValue)
                : pos.HasValue ? string.Format(c, "chips bag {0} at ({1:0.0}, {2:0.0}, {3:0.0})", bagValue, pos.Value.x, pos.Value.y, pos.Value.z)
                : "no spot, kept as growth";
            return string.Format(c, "Casino Slime lucky feed {0}: value {1}, split {2} chips / {3} kept, {4}, fed {5} / {6}.", item, value, chips, kept, bag, fedNow, fedNeeded);
        }
    }
}
