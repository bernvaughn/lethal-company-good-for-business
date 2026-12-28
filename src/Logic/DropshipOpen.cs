using System.Collections.Generic;
using System.Globalization;

namespace GoodForBusiness.Logic
{
    /// <summary>Pure rules for a too-big Porter that opens the dropship. No game types.</summary>
    public static class DropshipOpen
    {
        public const float FleeGiveUpSeconds = 20f;
        public const float BaseReachMeters = 4f;

        /// <summary>True when a landed, shut dropship has waited long enough for a Porter to open it.</summary>
        public static bool Ready(bool landed, bool opened, bool vehicle, bool enabled, float landedFor, float delay)
            => enabled && landed && !opened && !vehicle && landedFor >= delay;

        /// <summary>Open at once: the Porter is on its way, the dropship is landed and shut, the delay is over and it is in reach. Hopping or leaping does not matter.</summary>
        public static bool OpenNow(bool phaseToDropship, bool landed, bool opened, bool delayOver, bool inReach)
            => phaseToDropship && landed && !opened && delayOver && inReach;

        /// <summary>How close the Porter must be to open it: 4 m plus the body radius.</summary>
        public static float ReachMeters(float bodyRadius) => BaseReachMeters + System.Math.Max(0f, bodyRadius);

        /// <summary>Metres from the body surface to the nearest part of the dropship (lever or hull). 0 when touching.</summary>
        public static float SurfaceMeters(float toLever, float toHull, float bodyRadius)
            => System.Math.Max(0f, System.Math.Min(toLever, toHull) - System.Math.Max(0f, bodyRadius));

        /// <summary>True when the surface gap is within the 4 m reach.</summary>
        public static bool InReach(float surface) => surface <= BaseReachMeters;

        /// <summary>Flat distance from a point to the dropship's XZ footprint box. 0 inside.</summary>
        public static float FootprintMeters(float px, float pz, float minX, float maxX, float minZ, float maxZ)
        {
            float cx = (minX + maxX) * 0.5f, cz = (minZ + maxZ) * 0.5f;
            return InteractReach.BoxDistance(px - cx, 0f, pz - cz, (maxX - minX) * 0.5f, 0f, (maxZ - minZ) * 0.5f);
        }

        public const float WatchMeters = 2f;
        public const float WatchSeconds = 2f;

        /// <summary>Says why an assigned Porter stands at the dropship without opening it.</summary>
        public static string StuckLine(float surface, float lever, float hull, float radius, string blocker)
            => "at the dropship but has not opened it: " + F(surface) + " m from the surface (lever " + F(lever) + " m, hull " + F(hull)
               + " m), body radius " + F(radius) + " m, reach " + F(BaseReachMeters) + " m, blocked by: " + blocker;

        public static string GoLine(float landedFor) => "goes to open the dropship (landed " + F(landedFor) + " s ago)";
        public static string OpenedLine() => "opened the dropship";
        public static string CannotLine(string reason) => "cannot open the dropship: " + reason;

        private static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>Fires once per landing when the Porter has stayed within 2 m (surface) of a shut dropship for 2 s.</summary>
    public sealed class NearWatch
    {
        private float _since = -1f;
        private bool _fired;

        public bool Tick(float now, float surface, bool opened)
        {
            if (opened || surface > DropshipOpen.WatchMeters) { _since = -1f; return false; }
            if (_since < 0f) _since = now;
            if (_fired || now - _since < DropshipOpen.WatchSeconds) return false;
            _fired = true;
            return true;
        }

        public void Reset() { _since = -1f; _fired = false; }
    }

    /// <summary>Lets one Porter at a time own the job of opening one landed dropship.</summary>
    public sealed class DropshipClaim
    {
        private readonly HashSet<int> _failed = new HashSet<int>();
        private float _fleeStart = -1f;

        public int? Owner { get; private set; }
        /// <summary>A second Porter that goes when the owner cannot make it.</summary>
        public int? Backup { get; private set; }
        /// <summary>The Porter that the dispatch chose; others wait for it until <see cref="PreferredUntil"/>.</summary>
        public int? Preferred { get; private set; }
        public float PreferredUntil { get; private set; }
        public bool BackupWanted { get; private set; }
        public string BackupReason { get; private set; } = "";

        public void Prefer(int? id, float until) { Preferred = id; PreferredUntil = until; }

        /// <summary>The owner cannot make it: let one more Porter go.</summary>
        public void RequestBackup(string reason)
        {
            if (BackupWanted) return;
            BackupWanted = true;
            BackupReason = reason;
        }

        /// <summary>Gives the claim to <paramref name="id"/> when it is free and the id did not fail. True when it owns it. A backup role goes to one other Porter when it is wanted.</summary>
        public bool TryAssign(int id, float now)
        {
            if (Owner == id || Backup == id) return true;
            if (_failed.Contains(id)) return false;
            if (!Owner.HasValue)
            {
                Owner = id;
                _fleeStart = -1f;
                return true;
            }
            if (BackupWanted && !Backup.HasValue) { Backup = id; return true; }
            return false;
        }

        /// <summary>True when this id may take a job: it holds a role, or a role is free for it (the preferred Porter first).</summary>
        public bool CanTake(int id, float now = 0f)
        {
            if (Owner == id || Backup == id) return true;
            if (_failed.Contains(id)) return false;
            if (Preferred.HasValue && Preferred != id && now < PreferredUntil && !(Owner.HasValue && BackupWanted)) return false;
            return !Owner.HasValue || (BackupWanted && !Backup.HasValue);
        }

        public bool Holds(int id) => Owner == id || Backup == id;

        public void Release(int id, bool failed)
        {
            if (!Holds(id)) return;
            if (Backup == id) Backup = null;
            if (Owner == id)
            {
                Owner = null;
                _fleeStart = -1f;
            }
            if (failed) _failed.Add(id);
        }

        /// <summary>Call every tick for the owner. True once it has fled for more than 20 s in a row.</summary>
        public bool FleeTick(int id, bool fleeing, float now)
        {
            if (!Holds(id)) return false;
            if (!fleeing) { _fleeStart = -1f; return false; }
            if (_fleeStart < 0f) _fleeStart = now;
            return now - _fleeStart > DropshipOpen.FleeGiveUpSeconds;
        }

        /// <summary>A new landing, or the dropship opened: the job is gone.</summary>
        public void Reset()
        {
            Owner = null;
            Backup = null;
            Preferred = null;
            BackupWanted = false;
            BackupReason = "";
            _fleeStart = -1f;
            _failed.Clear();
        }
    }
}
