using System;
using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    public enum HoldEventKind { Hold, Release, Pin }

    /// <summary>One change in the set of held turrets. The host turns it into a vanilla turret toggle and a log line.</summary>
    public struct HoldEvent
    {
        public HoldEventKind Kind;
        public ulong Turret;
        public ulong Slime;
        public float Distance;
        public float Range;
        public float ReenableSeconds;
    }

    /// <summary>A turret in range of a slime: who and how far, in 3D.</summary>
    public struct AuraContact
    {
        public ulong Turret;
        public ulong Slime;
        public float Distance;
        public float Range;
    }

    /// <summary>Pure rules for the Distraction Slime's turret aura. No game types.</summary>
    public static class TurretAura
    {
        /// <summary>
        /// The aura range of a Distraction Slime. A too-big slime covers the outdoors, a door-size one the inside of the facility.
        /// 0 means no aura: the setting is off, or the slime is on the wrong side for its size.
        /// </summary>
        public static float RangeFor(bool enabled, bool tooBig, bool inFacility, float tooBigRange, float doorRange)
        {
            if (!enabled) return 0f;
            if (tooBig) return inFacility ? 0f : Math.Max(0f, tooBigRange);
            return inFacility ? Math.Max(0f, doorRange) : 0f;
        }

        public const float HoldMarginMeters = 3f;

        public static bool InReach(float distance, float range, bool held)
            => range > 0f && distance <= range + (held ? HoldMarginMeters : 0f);

        public static string HoldLine(ulong turret, float distance, float range) =>
            string.Format(CultureInfo.InvariantCulture, "Distraction Slime holds Turret #{0}: in reach at {1:0.0} m (range {2:0.#}).", turret, distance, range);

        public static string PinLine(ulong turret, string slime, float meters) =>
            string.Format(CultureInfo.InvariantCulture, "Distraction Slime keeps Turret #{0} held: {1} in its fire, {2:0.0} m.", turret, slime, meters);

        public static string ReleaseLine(ulong turret, float seconds) =>
            string.Format(CultureInfo.InvariantCulture, "Distraction Slime releases Turret #{0}: no slime in range for {1:0.#} s, back on.", turret, seconds);
    }

    /// <summary>
    /// Which turrets the slimes hold. A turret in range is held. When the last slime leaves, the hold lasts
    /// the re-enable delay and ends then. A slime that comes back before that cancels the end, so a turret never flickers.
    /// </summary>
    public sealed class HoldBook
    {
        private sealed class Entry { public float ReleaseAt = -1f; public ulong Slime; public bool Pinned; }
        private readonly Dictionary<ulong, Entry> _held = new Dictionary<ulong, Entry>();

        public int Count => _held.Count;
        public bool IsHeld(ulong turret) => _held.ContainsKey(turret);

        /// <summary>Applies one scan. Every turret in contact is held, and held turrets with no contact are released after the delay.</summary>
        public List<HoldEvent> Update(float now, IReadOnlyList<AuraContact> contacts, float reenableSeconds, IReadOnlyCollection<ulong>? pinned = null)
        {
            var events = new List<HoldEvent>();
            var best = new Dictionary<ulong, AuraContact>();
            foreach (var c in contacts)
                if (TurretAura.InReach(c.Distance, c.Range, IsHeld(c.Turret))
                    && (!best.TryGetValue(c.Turret, out var b) || c.Distance < b.Distance)) best[c.Turret] = c;
            foreach (var kv in best)
            {
                if (_held.TryGetValue(kv.Key, out var e)) { e.ReleaseAt = -1f; e.Pinned = false; e.Slime = kv.Value.Slime; continue; }
                _held[kv.Key] = new Entry { Slime = kv.Value.Slime };
                events.Add(new HoldEvent { Kind = HoldEventKind.Hold, Turret = kv.Key, Slime = kv.Value.Slime, Distance = kv.Value.Distance, Range = kv.Value.Range, ReenableSeconds = reenableSeconds });
            }
            List<ulong>? done = null;
            foreach (var kv in _held)
            {
                if (best.ContainsKey(kv.Key)) continue;
                bool pin = pinned != null && ContainsId(pinned, kv.Key);
                if (pin)
                {
                    kv.Value.ReleaseAt = -1f;
                    if (!kv.Value.Pinned) events.Add(new HoldEvent { Kind = HoldEventKind.Pin, Turret = kv.Key, Slime = kv.Value.Slime, ReenableSeconds = reenableSeconds });
                    kv.Value.Pinned = true;
                    continue;
                }
                kv.Value.Pinned = false;
                if (kv.Value.ReleaseAt < 0f) kv.Value.ReleaseAt = now + Math.Max(0f, reenableSeconds);
                if (now < kv.Value.ReleaseAt) continue;
                (done ??= new List<ulong>()).Add(kv.Key);
                events.Add(new HoldEvent { Kind = HoldEventKind.Release, Turret = kv.Key, Slime = kv.Value.Slime, ReenableSeconds = reenableSeconds });
            }
            if (done != null) foreach (var id in done) _held.Remove(id);
            return events;
        }

        private static bool ContainsId(IReadOnlyCollection<ulong> set, ulong id)
        {
            foreach (var x in set) if (x == id) return true;
            return false;
        }

        /// <summary>Forgets one turret that is gone, with no event.</summary>
        public void Forget(ulong turret) => _held.Remove(turret);

        /// <summary>Releases every hold now (take-off, round end). Returns the turrets that were held.</summary>
        public List<ulong> ReleaseAll()
        {
            var ids = new List<ulong>(_held.Keys);
            _held.Clear();
            return ids;
        }
    }

    /// <summary>A held turret stays held while a slime is in its fire or on its way to work under the hold.</summary>
    public static class HoldPin
    {
        public static bool Pinned(DangerZone jobZone, float bodyR, IEnumerable<(float x, float z)> slimes, bool underHold)
        {
            if (underHold) return true;
            foreach (var p in slimes) if (DangerZones.Inside(jobZone, p, bodyR, null)) return true;
            return false;
        }
    }
}
