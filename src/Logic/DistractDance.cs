using System;

namespace GoodForBusiness.Logic
{
    /// <summary>The host side of the distraction dance: on from the "draws" moment until the lure ends. Start and End return the log line once, then null.</summary>
    public class DistractDance
    {
        private float _since;

        public bool On { get; private set; }

        public string? Start(float now, string monster, float meters)
        {
            if (On) return null;
            On = true;
            _since = now;
            return $"Distraction Slime dance: start ({monster}, {meters:0} m)";
        }

        public string? End(float now, string reason)
        {
            if (!On) return null;
            On = false;
            return FormattableString.Invariant($"Distraction Slime dance: end ({reason}, {now - _since:0.#} seconds)");
        }
    }
}
