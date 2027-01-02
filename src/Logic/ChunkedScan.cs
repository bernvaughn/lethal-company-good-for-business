using System;
using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>
    /// Splits a scan of <c>total</c> items into chunks, so a sliced job can yield between chunks. Each item lies in exactly one chunk,
    /// in order, and no chunk is larger than <c>size</c>.
    /// </summary>
    public static class ChunkedScan
    {
        /// <summary>The [start, end) ranges that cover 0..total.</summary>
        public static IEnumerable<(int start, int end)> Chunks(int total, int size)
        {
            if (size < 1) throw new ArgumentOutOfRangeException(nameof(size));
            for (int s = 0; s < total; s += size) yield return (s, Math.Min(total, s + size));
        }
    }
}
