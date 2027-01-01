using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>What the pad rules need to know about one slime. Host only.</summary>
    public struct PadFacts
    {
        public bool TooBig;
        public bool Alive;
        public bool Spawned;
        public bool InFacility;
        public bool Held;
        public bool Captured;
        public bool SeatedRider;
        public bool Launching;
        public bool Floating;
    }

    /// <summary>
    /// When a slime may be moved by a LethalThings teleporter pad. A stack base may go: its riders hop off first.
    /// A too-big slime does not fit a pad.
    /// </summary>
    public static class PadRules
    {
        public static bool CanGo(in PadFacts f, out string reason)
        {
            if (f.TooBig) { reason = "too big"; return false; }
            if (!f.Spawned) { reason = "not spawned"; return false; }
            if (!f.Alive) { reason = "dead"; return false; }
            if (f.Captured) { reason = "captured"; return false; }
            if (f.Held) { reason = "held"; return false; }
            if (!f.InFacility) { reason = "not in the facility"; return false; }
            if (f.SeatedRider) { reason = "riding a stack"; return false; }
            if (f.Launching) { reason = "launching"; return false; }
            if (f.Floating) { reason = "floating"; return false; }
            reason = "";
            return true;
        }

        /// <summary>A spot counts as a repeat for this long after the move. The pad's own cooldown is 5 s.</summary>
        public const float RepeatSeconds = 5f;
        public const float RepeatMeters = 0.1f;
    }

    /// <summary>
    /// The trap calls its move twice at the host with the same spot: from the coroutine, then from its own ClientRpc.
    /// The trap has already written the slime's position on the first call, so the slime's place says nothing.
    /// The last spot that was handled decides.
    /// </summary>
    public sealed class PadRepeat
    {
        private bool _has;
        private float _x, _y, _z, _at;

        /// <summary>True when this spot was handled a moment ago. Otherwise it remembers the spot and returns false.</summary>
        public bool Seen(float x, float y, float z, float now)
        {
            if (_has && now - _at <= PadRules.RepeatSeconds)
            {
                float dx = x - _x, dy = y - _y, dz = z - _z;
                if (dx * dx + dy * dy + dz * dz <= PadRules.RepeatMeters * PadRules.RepeatMeters) return true;
            }
            _has = true; _x = x; _y = y; _z = z; _at = now;
            return false;
        }
    }

    /// <summary>The trap's destination pick: a random inside AI node, then a navmesh point within 10 m of it.</summary>
    public static class PadDestination
    {
        public const float Radius = 10f;

        /// <summary>Index of the node for a roll in [0, 1). -1 when there are no inside nodes (the trap then does nothing).</summary>
        public static int NodeIndex(int nodeCount, double roll)
        {
            if (nodeCount <= 0) return -1;
            int i = (int)(roll * nodeCount);
            return i < 0 ? 0 : i >= nodeCount ? nodeCount - 1 : i;
        }
    }

    public static class PadLines
    {
        public static string Teleported(string kind, string from, string to) =>
            string.Format(CultureInfo.InvariantCulture, "Teleporter pad moved a slime ({0}): from {1} to {2}.", kind, from, to);

        public static string Baby(string from, string to) =>
            string.Format(CultureInfo.InvariantCulture, "Teleporter pad moved a baby slime: from {0} to {1}.", from, to);
    }
}
