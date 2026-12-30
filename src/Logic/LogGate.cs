using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    internal enum LogLevelKind { Info, Debug, Warn, Error }

    internal static class LogGate
    {
        public static bool Writes(LogLevelKind level, bool debugOn) => level != LogLevelKind.Debug || debugOn;
    }

    /// <summary>One window per call site. Changing positions and exception text cannot bypass the limit.</summary>
    internal sealed class LogRate
    {
        private readonly Dictionary<string, (double Next, int Hidden)> _windows = new Dictionary<string, (double, int)>();

        public bool Allow(string key, double now, double everySeconds, out string suffix)
        {
            suffix = "";
            if (_windows.TryGetValue(key, out var window) && now < window.Next)
            {
                _windows[key] = (window.Next, window.Hidden + 1);
                return false;
            }
            if (window.Hidden > 0)
                suffix = " (+" + window.Hidden.ToString(CultureInfo.InvariantCulture) + " more)";
            _windows[key] = (now + everySeconds, 0);
            return true;
        }
    }
}
