using System;
using GoodForBusiness.Core;

namespace GoodForBusiness.Logic
{
    /// <summary>The small "Zzz" over a napping slime, as numbers. Pure. A mark drifts up from the head and fades.</summary>
    public static class NapZzz
    {
        public const float Range = 40f;
        public const int MaxSlimes = 8, MarksPerSlime = 3;
        public const float LifeSeconds = 3f, FadeInSeconds = 0.2f, FadeOutSeconds = 1f, RiseMeters = 0.6f;
        public const float SizeStart = 0.22f, SizeEnd = 0.40f;

        /// <summary>Seconds between marks for one slime: 2 to 3, from its id.</summary>
        public static float Interval(ulong id)
        {
            ulong h = id * 0xA24BAED4963EE407UL;
            h ^= h >> 31;
            return 2f + (h & 0xFFFF) / 65535f;
        }

        /// <summary>Marks alive at once for one slime at most.</summary>
        public static int MaxAlive => (int)Math.Ceiling(LifeSeconds / 2.0);

        public static float Alpha(float age)
        {
            if (age <= 0f || age >= LifeSeconds) return 0f;
            float a = Math.Min(1f, age / FadeInSeconds);
            float b = Math.Min(1f, (LifeSeconds - age) / FadeOutSeconds);
            return a * b;
        }

        /// <summary>Offset from the head top (x sideways, y up) in metres, for a body scale. Marks sway to alternate sides.</summary>
        public static (float X, float Y) Offset(float age, float bodyScale, int index)
        {
            float t = Math.Max(0f, Math.Min(1f, age / LifeSeconds));
            float s = ScaleFactor(bodyScale);
            float side = (index & 1) == 0 ? 1f : -1f;
            return (side * 0.08f * s * (float)Math.Sin(t * Math.PI * 1.5), RiseMeters * s * t);
        }

        public static float Size(float age, float bodyScale)
        {
            float t = Math.Max(0f, Math.Min(1f, age / LifeSeconds));
            return (SizeStart + (SizeEnd - SizeStart) * t) * ScaleFactor(bodyScale);
        }

        /// <summary>A big slime gets a bigger mark, but never a tiny or giant one.</summary>
        public static float ScaleFactor(float bodyScale) => Math.Max(0.8f, Math.Min(2f, bodyScale));

        /// <summary>The accent colour mixed half to white, or white when the kind has no accent.</summary>
        public static (float R, float G, float B) Color(SlimeType kind)
        {
            if (SlimeFace.EyeAccent(kind) is { } a) return ((a.R + 1f) * 0.5f, (a.G + 1f) * 0.5f, (a.B + 1f) * 0.5f);
            return (1f, 1f, 1f);
        }

        /// <summary>A bold "z" on a size by size grid: top bar, diagonal from the top right to the bottom left, bottom bar. Row 0 is the top, column 0 is the left. True is ink.</summary>
        public static bool[,] Glyph(int size)
        {
            var g = new bool[size, size];
            int m = Math.Max(1, size / 8), bar = Math.Max(2, size / 5);
            for (int y = 0; y < size; y++)
            for (int x = m; x < size - m; x++)
            {
                bool top = y < m + bar, bottom = y >= size - m - bar;
                float fx = (x - m) / (float)(size - 2 * m - 1);
                float fy = 1f - (y - m) / (float)(size - 2 * m - 1); // 1 at the top
                bool diag = Math.Abs(fx - fy) * size < bar * 0.8f && y >= m && y < size - m;
                g[y, x] = (top && y >= m) || (bottom && y < size - m) || diag;
            }
            return g;
        }

        /// <summary>The glyph in texture order: row 0 is the bottom row, index (size - 1 - y) * size + x. Columns are not flipped.</summary>
        public static bool[] GlyphTexels(int size)
        {
            var g = Glyph(size);
            var t = new bool[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t[(size - 1 - y) * size + x] = g[y, x];
            return t;
        }
    }
}
