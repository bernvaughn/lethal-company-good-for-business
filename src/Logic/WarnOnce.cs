using System.Collections.Generic;

namespace GoodForBusiness.Logic
{
    /// <summary>True once per key for the whole game session. Keeps a fault in a per-frame call to one warning.</summary>
    public static class WarnOnce
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        public static bool First(string key) => Seen.Add(key);
    }
}
